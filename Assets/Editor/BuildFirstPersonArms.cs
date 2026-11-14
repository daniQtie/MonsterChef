using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Replaces the single floating hand with two realistic first-person arms (Mixamo "Remy").
///
/// 1. Bakes arms-only skinned meshes from Remy.fbx (skin = Body tris on Arm/ForeArm/Hand bones,
///    sleeve = Tops tris on Arm). Weights on any other bone are folded into that side's Arm bone,
///    so nothing stretches back to the (unused, far away) torso bones.
/// 2. Builds Standard materials from the extracted Remy textures (assets — survive Android stripping).
/// 3. In each cooking scene: adds CameraRig/FPArms (Remy skeleton + the 4 arm meshes +
///    FirstPersonArms IK), scaled so the palm matches the old hand; hides the old hand mesh.
///    VRHand itself stays (HandController motions + HandAttachPoint for held tools).
///
/// Idempotent. Menu: Tools -> Monster Chef -> Build First-Person Arms (all cooking scenes)
/// </summary>
public static class BuildFirstPersonArms
{
    const string Fbx = "Assets/Models/arms/Remy.fbx";
    const string TexDir = "Assets/Models/arms/Textures";
    const string GenDir = "Assets/Models/arms/Generated";

    static readonly string[] CookingScenes =
    {
        "Assets/Scenes/AdoboScene.unity",
        "Assets/Scenes/SinigangScene.unity",
        "Assets/Scenes/KalderetaScene.unity",
        "Assets/Scenes/CurryScene.unity",
    };

    [MenuItem("Tools/Monster Chef/Build First-Person Arms (all cooking scenes)")]
    public static void Run()
    {
        var remy = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
        if (remy == null) { Debug.LogError($"[FPArms] {Fbx} not found"); return; }

        if (!AssetDatabase.IsValidFolder(GenDir)) AssetDatabase.CreateFolder("Assets/Models/arms", "Generated");
        var skinMat  = MakeMat("RemyArmSkin",  "Remy_Body_Diffuse", "Remy_Body_Normal", 0.30f);
        var shirtMat = MakeMat("RemyArmShirt", "Remy_Top_Diffuse",  "Remy_Top_Normal",  0.15f);

        // Bake meshes once (from the FBX asset's own SMRs).
        var src = remy.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        var body = src.First(s => s.name == "Body");
        var tops = src.First(s => s.name == "Tops");
        var baked = new Dictionary<string, Mesh>
        {
            ["R_Skin"]  = Bake(body, "Right", sleeve: false, "FPArm_R_Skin"),
            ["R_Shirt"] = Bake(tops, "Right", sleeve: true,  "FPArm_R_Shirt"),
            ["L_Skin"]  = Bake(body, "Left",  sleeve: false, "FPArm_L_Skin"),
            ["L_Shirt"] = Bake(tops, "Left",  sleeve: true,  "FPArm_L_Shirt"),
        };
        AssetDatabase.SaveAssets();

        string current = EditorSceneManager.GetActiveScene().path;
        if (!string.IsNullOrEmpty(current)) EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());

        int ok = 0;
        foreach (var path in CookingScenes)
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            if (Install(remy, body, tops, baked, skinMat, shirtMat, path)) ok++;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
        if (!string.IsNullOrEmpty(current)) EditorSceneManager.OpenScene(current, OpenSceneMode.Single);
        Debug.Log($"[FPArms] Done. Scenes updated: {ok}/{CookingScenes.Length}");
    }

    // ── scene install ────────────────────────────────────────────────────
    static bool Install(GameObject remy, SkinnedMeshRenderer body, SkinnedMeshRenderer tops,
                        Dictionary<string, Mesh> baked, Material skin, Material shirt, string path)
    {
        var all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var vrHand = all.FirstOrDefault(t => t.name == "VRHand");
        if (vrHand == null || vrHand.parent == null) { Debug.LogWarning($"[FPArms] VRHand not found in {path}"); return false; }
        var rig = vrHand.parent;

        var old = rig.Find("FPArms");
        if (old != null) Object.DestroyImmediate(old.gameObject);

        // Old-hand frame in VRHand space (wrist -> middle knuckle, pinky -> index knuckle).
        var hb = vrHand.GetComponentsInChildren<Transform>(true);
        Transform Find(string prefix) => hb.FirstOrDefault(t => t.name.ToLowerInvariant().StartsWith(prefix));
        var oHand = Find("hand_r"); var oMid = Find("middle01"); var oIdx = Find("index01"); var oPin = Find("pinky01");
        if (oHand == null || oMid == null || oIdx == null || oPin == null) { Debug.LogWarning($"[FPArms] old hand bones missing in {path}"); return false; }
        Vector3 oldFinger = vrHand.InverseTransformVector(oMid.position - oHand.position);
        Vector3 oldSide   = vrHand.InverseTransformVector(oIdx.position - oPin.position);
        float oldPalm = Vector3.Distance(oHand.position, oMid.position);

        // Remy skeleton instance (meshes removed — replaced by the baked arm meshes).
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(remy);
        PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        inst.name = "FPArms";
        foreach (var a in inst.GetComponentsInChildren<Animator>(true)) Object.DestroyImmediate(a);
        foreach (var s in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true).ToArray()) Object.DestroyImmediate(s.gameObject);
        inst.transform.SetParent(rig, false);
        inst.transform.localPosition = Vector3.zero;
        inst.transform.localRotation = Quaternion.identity;
        inst.transform.localScale = Vector3.one;

        var bones = inst.GetComponentsInChildren<Transform>(true)
            .GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
        float remyPalm = Vector3.Distance(bones["mixamorig:RightHand"].position, bones["mixamorig:RightHandMiddle1"].position);
        inst.transform.localScale = Vector3.one * (oldPalm / Mathf.Max(1e-5f, remyPalm));

        AddSmr(inst, "RightArm_Skin",  baked["R_Skin"],  body, bones, skin);
        AddSmr(inst, "RightArm_Shirt", baked["R_Shirt"], tops, bones, shirt);
        AddSmr(inst, "LeftArm_Skin",   baked["L_Skin"],  body, bones, skin);
        AddSmr(inst, "LeftArm_Shirt",  baked["L_Shirt"], tops, bones, shirt);

        var fp = inst.AddComponent<FirstPersonArms>();
        fp.cameraRig = rig;
        fp.rightTarget = vrHand;
        fp.rightHandController = vrHand.GetComponent<HandController>();
        fp.grab = Object.FindFirstObjectByType<GrabSystem>();
        fp.oldFingerDirLocal = oldFinger;
        fp.oldSideDirLocal = oldSide;
        // Left idle = mirror of the right rest pose across the rig's YZ plane.
        Vector3 rp = vrHand.localPosition;
        fp.leftIdlePos = new Vector3(-rp.x, rp.y, rp.z - 0.04f);
        Vector3 fR = rig.InverseTransformVector(vrHand.TransformVector(oldFinger));
        Vector3 sR = rig.InverseTransformVector(vrHand.TransformVector(oldSide));
        fp.leftIdleFingerDir = new Vector3(-fR.x, fR.y, fR.z);
        fp.leftIdleSideDir   = new Vector3(-sR.x, sR.y, sR.z);

        // Hide the old hand mesh (its skeleton + HandController + attach point keep working).
        foreach (var r in vrHand.GetComponentsInChildren<SkinnedMeshRenderer>(true)) r.enabled = false;

        Debug.Log($"[FPArms] Installed in {path} (scale {inst.transform.localScale.x:F3}, palm {oldPalm:F3} m)");
        return true;
    }

    static void AddSmr(GameObject root, string name, Mesh mesh, SkinnedMeshRenderer src,
                       Dictionary<string, Transform> bones, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root.transform, false);
        var smr = go.AddComponent<SkinnedMeshRenderer>();
        smr.sharedMesh = mesh;
        smr.bones = src.bones.Select(b => b != null && bones.TryGetValue(b.name, out var t) ? t : null).ToArray();
        smr.rootBone = bones.TryGetValue("mixamorig:Hips", out var hips) ? hips : root.transform;
        smr.sharedMaterial = mat;
        smr.updateWhenOffscreen = true;   // bones are IK-moved far from the rest bounds
        smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        smr.quality = SkinQuality.Bone4;
    }

    // ── mesh bake ────────────────────────────────────────────────────────
    static Mesh Bake(SkinnedMeshRenderer smr, string side, bool sleeve, string assetName)
    {
        var src = smr.sharedMesh;
        var names = smr.bones.Select(b => b != null ? b.name.Replace("mixamorig:", "") : "").ToArray();
        bool Allowed(int bi)
        {
            string n = names[bi];
            if (!n.StartsWith(side)) return false;
            if (sleeve) return n == side + "Arm" || n == side + "ForeArm";
            return n == side + "Arm" || n == side + "ForeArm" || n.StartsWith(side + "Hand");
        }
        int armBone = System.Array.IndexOf(names, side + "Arm");

        var bw = src.boneWeights;
        var tris = src.triangles;
        var keep = new List<int>();
        for (int i = 0; i < tris.Length; i += 3)
            if (Allowed(bw[tris[i]].boneIndex0) && Allowed(bw[tris[i + 1]].boneIndex0) && Allowed(bw[tris[i + 2]].boneIndex0))
            { keep.Add(tris[i]); keep.Add(tris[i + 1]); keep.Add(tris[i + 2]); }

        var remap = new Dictionary<int, int>();
        var vs = src.vertices; var ns = src.normals; var ts = src.tangents; var uv = src.uv;
        var nV = new List<Vector3>(); var nN = new List<Vector3>(); var nT = new List<Vector4>(); var nU = new List<Vector2>();
        var nW = new List<BoneWeight>(); var nTri = new List<int>();
        foreach (int v in keep)
        {
            if (!remap.TryGetValue(v, out int nv))
            {
                nv = nV.Count; remap[v] = nv;
                nV.Add(vs[v]);
                if (ns.Length == vs.Length) nN.Add(ns[v]);
                if (ts.Length == vs.Length) nT.Add(ts[v]);
                if (uv.Length == vs.Length) nU.Add(uv[v]);
                nW.Add(Clean(bw[v], Allowed, armBone));
            }
            nTri.Add(nv);
        }

        var m = new Mesh { name = assetName };
        m.SetVertices(nV);
        if (nN.Count == nV.Count) m.SetNormals(nN);
        if (nT.Count == nV.Count) m.SetTangents(nT);
        if (nU.Count == nV.Count) m.SetUVs(0, nU);
        m.boneWeights = nW.ToArray();
        m.bindposes = src.bindposes;
        m.SetTriangles(nTri, 0);
        m.RecalculateBounds();

        string p = $"{GenDir}/{assetName}.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(p);
        if (existing != null) { EditorUtility.CopySerialized(m, existing); Object.DestroyImmediate(m); m = existing; EditorUtility.SetDirty(m); }
        else AssetDatabase.CreateAsset(m, p);
        Debug.Log($"[FPArms] Baked {assetName}: {nV.Count} verts, {nTri.Count / 3} tris");
        return m;
    }

    // Keep only weights on allowed bones (others folded into the side's Arm bone), renormalized.
    static BoneWeight Clean(BoneWeight w, System.Func<int, bool> allowed, int armBone)
    {
        var acc = new Dictionary<int, float>();
        void Add(int i, float x) { if (x <= 0f) return; int k = allowed(i) ? i : armBone; acc[k] = (acc.TryGetValue(k, out var y) ? y : 0f) + x; }
        Add(w.boneIndex0, w.weight0); Add(w.boneIndex1, w.weight1); Add(w.boneIndex2, w.weight2); Add(w.boneIndex3, w.weight3);
        var top = acc.OrderByDescending(kv => kv.Value).Take(4).ToList();
        float sum = top.Sum(kv => kv.Value); if (sum <= 0f) sum = 1f;
        var r = new BoneWeight();
        if (top.Count > 0) { r.boneIndex0 = top[0].Key; r.weight0 = top[0].Value / sum; }
        if (top.Count > 1) { r.boneIndex1 = top[1].Key; r.weight1 = top[1].Value / sum; }
        if (top.Count > 2) { r.boneIndex2 = top[2].Key; r.weight2 = top[2].Value / sum; }
        if (top.Count > 3) { r.boneIndex3 = top[3].Key; r.weight3 = top[3].Value / sum; }
        return r;
    }

    // ── materials ────────────────────────────────────────────────────────
    static Material MakeMat(string name, string diffuse, string normal, float smooth)
    {
        string p = $"{GenDir}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (mat == null) { mat = new Material(Shader.Find("Standard")) { name = name }; AssetDatabase.CreateAsset(mat, p); }
        var albedo = Tex(diffuse, false);
        var nrm = Tex(normal, true);
        mat.SetTexture("_MainTex", albedo);
        mat.SetColor("_Color", Color.white);
        if (nrm != null) { mat.SetTexture("_BumpMap", nrm); mat.EnableKeyword("_NORMALMAP"); }
        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_Glossiness", smooth);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Texture2D Tex(string file, bool isNormal)
    {
        string p = $"{TexDir}/{file}.png";
        var imp = AssetImporter.GetAtPath(p) as TextureImporter;
        if (imp == null) { Debug.LogWarning($"[FPArms] missing texture {p}"); return null; }
        bool dirty = false;
        if (isNormal && imp.textureType != TextureImporterType.NormalMap) { imp.textureType = TextureImporterType.NormalMap; dirty = true; }
        var android = imp.GetPlatformTextureSettings("Android");
        if (!android.overridden || android.maxTextureSize != 1024)
        {
            android.overridden = true; android.maxTextureSize = 1024;
            android.format = TextureImporterFormat.ASTC_6x6;
            imp.SetPlatformTextureSettings(android); dirty = true;
        }
        if (dirty) imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
    }
}
