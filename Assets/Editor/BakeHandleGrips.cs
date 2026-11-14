#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>
/// Finds the HANDLE of handled ingredients (the pan) from their mesh and bakes it into
/// IngredientInteractable.hasHandle / handlePoint / handleAxis + handGrip = Handle, so
/// FirstPersonArms holds them by the handle (fist like the knife) instead of palm-up.
///
/// Detection: along the mesh's longest axis, the end whose cross-section is THINNER is the
/// handle; the grip point is the centroid of the vertices ~12% of the length in from that end.
/// Values are in the item's rotation frame (world metres from the pivot) like FitIntoPalm uses.
/// </summary>
public static class BakeHandleGrips
{
    static readonly string[] HandleItems = { "Pan" };
    static readonly string[] Scenes =
    {
        "Assets/Scenes/AdoboScene.unity",
        "Assets/Scenes/AdoboPrepScene.unity",
        "Assets/Scenes/Templates/AdoboKitchen_Large.unity",
    };

    [MenuItem("Tools/Monster Chef/Bake Handle Grips (pan)")]
    public static void Menu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        RunAll();
    }

    public static void RunAll()
    {
        foreach (var p in Scenes)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(p) == null) continue;
            var s = EditorSceneManager.OpenScene(p, OpenSceneMode.Single);
            int n = BakeOpenScene();
            if (n > 0) { EditorSceneManager.MarkSceneDirty(s); EditorSceneManager.SaveScene(s); }
            Debug.Log($"[Handle] {p}: baked {n}");
        }
    }

    public static int BakeOpenScene()
    {
        int n = 0;
        foreach (var ii in Object.FindObjectsByType<IngredientInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (System.Array.IndexOf(HandleItems, ii.ingredientName) >= 0 && Bake(ii)) n++;
        return n;
    }

    public static bool Bake(IngredientInteractable ii)
    {
        var t = ii.transform;
        Quaternion inv = Quaternion.Inverse(t.rotation);
        var pts = new List<Vector3>();
        foreach (var mf in t.GetComponentsInChildren<MeshFilter>(true))
        {
            var m = mf.sharedMesh; if (m == null) continue;
            Vector3[] v;
            try { v = m.vertices; } catch { continue; }
            var mat = mf.transform.localToWorldMatrix;
            int stride = Mathf.Max(1, v.Length / 20000);
            for (int i = 0; i < v.Length; i += stride) pts.Add(inv * (mat.MultiplyPoint3x4(v[i]) - t.position));
        }
        if (pts.Count < 50) { Debug.LogWarning("[Handle] no readable vertices for " + ii.name); return false; }

        Vector3 mn = pts[0], mx = pts[0];
        foreach (var q in pts) { mn = Vector3.Min(mn, q); mx = Vector3.Max(mx, q); }
        Vector3 size = mx - mn;
        int ax = size.x >= size.y && size.x >= size.z ? 0 : (size.y >= size.z ? 1 : 2);
        float lo = mn[ax], hi = mx[ax], len = hi - lo;

        float Spread(float a, float b, out Vector3 cen)
        {
            cen = Vector3.zero; int c = 0;
            foreach (var q in pts) if (q[ax] >= a && q[ax] <= b) { cen += q; c++; }
            if (c == 0) return float.MaxValue;
            cen /= c;
            float s = 0f; var cc = cen;
            foreach (var q in pts) if (q[ax] >= a && q[ax] <= b) { var d = q - cc; d[ax] = 0f; s += d.magnitude; }
            return s / c;
        }
        float sLo = Spread(lo, lo + len * 0.15f, out _);
        float sHi = Spread(hi - len * 0.15f, hi, out _);
        bool handleAtHi = sHi < sLo;

        float g = handleAtHi ? hi - len * 0.12f : lo + len * 0.12f;
        Spread(g - len * 0.04f, g + len * 0.04f, out Vector3 grip);
        Vector3 axis = Vector3.zero; axis[ax] = handleAtHi ? 1f : -1f;

        Undo.RecordObject(ii, "Bake handle grip");
        ii.hasHandle = true;
        ii.handlePoint = grip;
        ii.handleAxis = axis;
        ii.handGrip = IngredientInteractable.HandGrip.Handle;
        EditorUtility.SetDirty(ii);
        Debug.Log($"[Handle] {ii.name}: len={len:F2} handleAxis={axis} grip={grip} (spread lo={sLo:F3} hi={sHi:F3})");
        return true;
    }
}
#endif
