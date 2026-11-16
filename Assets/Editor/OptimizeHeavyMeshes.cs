#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>
/// Fixes the live-stream freeze ("naghahang ang live kapag humaharap sa side ng stove/table"):
/// the deep_porcelain_plate.glb model is ~500k triangles PER PLATE (5 sub-objects of ~120k)
/// and AdoboScene has 3 of them (1.5M of the scene's 1.8M tris), every frame drawn by the
/// left eye, right eye AND the WebRTC shadow camera. Facing them chokes the phone GPU and the
/// stream (GPU readback) stalls.
///
/// This tool replaces every mesh above <see cref="HeavyTris"/> in the game scenes with a
/// vertex-clustered (grid-welded) low-poly copy saved under Assets/Models/Generated/LowPoly/.
/// Clustering keeps UV seams (UV is part of the weld key) and normal direction, so smooth
/// objects like the plate look the same. Original FBX/GLB files are untouched. Idempotent:
/// already-generated meshes are reused; the scene's renderers/colliders just point at them.
/// </summary>
public static class OptimizeHeavyMeshes
{
    // Only the truly absurd meshes (the plate pieces are ~120k each). Mid-size hard-surface
    // meshes (pan 65k, plated adobo 40k) showed clustering artifacts and aren't the bottleneck.
    const int HeavyTris = 100000;
    const string OUT_DIR = "Assets/Models/Generated/LowPoly";

    static readonly string[] Scenes =
    {
        "Assets/Scenes/AdoboScene.unity",
        "Assets/Scenes/AdoboPrepScene.unity",
        "Assets/Scenes/Templates/AdoboKitchen_Large.unity",
        "Assets/Scenes/CurryScene.unity",
        "Assets/Scenes/SinigangScene.unity",
        "Assets/Scenes/KalderetaScene.unity",
        "Assets/Scenes/MainMenu.unity",
    };

    [MenuItem("Tools/Monster Chef/Optimize Heavy Meshes (fix live-stream lag)")]
    public static void Menu()
    {
        if (!EditorUtility.DisplayDialog("Optimize Heavy Meshes",
            "Papalitan ng low-poly na kopya ang mga sobrang bigat na mesh (hal. plato ~500k triangles) sa lahat ng game scenes. Hindi gagalawin ang original na model files. Ituloy?",
            "Ituloy", "Cancel")) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Run();
    }

    public static void Run()
    {
        EnsureFolder(OUT_DIR);
        var cache = new Dictionary<Mesh, Mesh>();
        foreach (var path in Scenes)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null) continue;
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            int swapped = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    var lp = LowPolyFor(mf.sharedMesh, cache);
                    if (lp == null) continue;
                    mf.sharedMesh = lp;
                    EditorUtility.SetDirty(mf);
                    swapped++;
                }
                foreach (var mc in root.GetComponentsInChildren<MeshCollider>(true))
                {
                    var lp = LowPolyFor(mc.sharedMesh, cache);
                    if (lp == null) continue;
                    mc.sharedMesh = lp;
                    EditorUtility.SetDirty(mc);
                    swapped++;
                }
            }
            if (swapped > 0)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            Debug.Log($"[LowPoly] {path}: {swapped} heavy mesh references replaced.");
        }
        AssetDatabase.SaveAssets();
    }

    static Mesh LowPolyFor(Mesh src, Dictionary<Mesh, Mesh> cache)
    {
        if (src == null) return null;
        if (cache.TryGetValue(src, out var done)) return done;
        if (AssetDatabase.GetAssetPath(src).StartsWith(OUT_DIR)) return null;   // already low-poly
        if (TriCount(src) < HeavyTris) { cache[src] = null; return null; }   // (editor can read imported meshes even if not CPU-readable)

        string file = $"{OUT_DIR}/{Sanitize(AssetDatabase.GetAssetPath(src))}_{Sanitize(src.name)}_lp.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(file);
        if (existing != null) { cache[src] = existing; return existing; }

        int srcTris = TriCount(src);
        int target = 3000;
        var lp = Simplify(src, target);
        lp.name = src.name + "_lp";
        AssetDatabase.CreateAsset(lp, file);
        Debug.Log($"[LowPoly] {src.name}: {srcTris} -> {TriCount(lp)} tris  ({file})");
        cache[src] = lp;
        return lp;
    }

    // ── vertex clustering ──

    internal static Mesh Simplify(Mesh src, int targetTris)
    {
        Mesh best = null;
        // Increase grid resolution until we reach the target (first result >= target wins).
        for (float k = 24f; k <= 600f; k *= 1.2f)
        {
            var m = Cluster(src, k);
            best = m;
            if (TriCount(m) >= targetTris) break;
        }
        return best;
    }

    static Mesh Cluster(Mesh src, float cellsAcross)
    {
        var v = src.vertices;
        var n = src.normals;
        var uv = src.uv;
        bool hasN = n != null && n.Length == v.Length;
        bool hasUV = uv != null && uv.Length == v.Length;
        var b = src.bounds;
        float cell = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)) / cellsAcross;
        if (cell <= 0f) cell = 1e-4f;

        var map = new Dictionary<(int, int, int, int, int, int), int>();
        var remap = new int[v.Length];
        var sumP = new List<Vector3>(); var sumN = new List<Vector3>(); var sumUV = new List<Vector2>(); var cnt = new List<int>();
        for (int i = 0; i < v.Length; i++)
        {
            Vector3 q = (v[i] - b.min) / cell;
            int uq = 0, vq = 0, no = 0;
            if (hasUV) { uq = Mathf.FloorToInt(uv[i].x * 48f); vq = Mathf.FloorToInt(uv[i].y * 48f); }
            if (hasN) no = (n[i].x >= 0 ? 1 : 0) | (n[i].y >= 0 ? 2 : 0) | (n[i].z >= 0 ? 4 : 0);
            var key = (Mathf.FloorToInt(q.x), Mathf.FloorToInt(q.y), Mathf.FloorToInt(q.z), uq * 1024 + vq, no, 0);
            if (!map.TryGetValue(key, out int id))
            {
                id = sumP.Count; map[key] = id;
                sumP.Add(Vector3.zero); sumN.Add(Vector3.zero); sumUV.Add(Vector2.zero); cnt.Add(0);
            }
            remap[i] = id;
            sumP[id] += v[i];
            if (hasN) sumN[id] += n[i];
            if (hasUV) sumUV[id] += uv[i];
            cnt[id]++;
        }

        var outV = new Vector3[sumP.Count]; var outN = new Vector3[sumP.Count]; var outUV = new Vector2[sumP.Count];
        for (int i = 0; i < outV.Length; i++)
        {
            outV[i] = sumP[i] / cnt[i];
            outN[i] = sumN[i].sqrMagnitude > 1e-12f ? sumN[i].normalized : Vector3.up;
            outUV[i] = sumUV[i] / cnt[i];
        }

        var m = new Mesh { indexFormat = outV.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        m.vertices = outV;
        if (hasN) m.normals = outN;
        if (hasUV) m.uv = outUV;
        m.subMeshCount = src.subMeshCount;
        for (int s = 0; s < src.subMeshCount; s++)
        {
            var t = src.GetTriangles(s);
            var seen = new HashSet<(int, int, int)>();
            var o = new List<int>(t.Length / 4);
            for (int i = 0; i + 2 < t.Length; i += 3)
            {
                int a = remap[t[i]], c1 = remap[t[i + 1]], c2 = remap[t[i + 2]];
                if (a == c1 || c1 == c2 || a == c2) continue;
                // canonical rotation (keeps winding) for duplicate removal
                (int, int, int) k = a < c1 && a < c2 ? (a, c1, c2) : (c1 < c2 ? (c1, c2, a) : (c2, a, c1));
                if (!seen.Add(k)) continue;
                o.Add(a); o.Add(c1); o.Add(c2);
            }
            m.SetTriangles(o, s);
        }
        if (!hasN) m.RecalculateNormals();
        m.RecalculateBounds();
        m.RecalculateTangents();
        return m;
    }

    static int TriCount(Mesh m)
    {
        long t = 0;
        for (int i = 0; i < m.subMeshCount; i++) t += m.GetIndexCount(i) / 3;
        return (int)t;
    }

    static string Sanitize(string s)
    {
        s = System.IO.Path.GetFileNameWithoutExtension(s);
        foreach (char c in System.IO.Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
        return s.Replace(' ', '_').Replace('.', '_');
    }

    static void EnsureFolder(string path)
    {
        string[] parts = path.Split('/');
        string cur = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = cur + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(cur, parts[i]);
            cur = next;
        }
    }
}
#endif
