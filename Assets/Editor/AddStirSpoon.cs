using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Places the grabbable wooden stirring spoon + a simple utensil holder next to the
/// stove in AdoboScene, textures the spoon, and removes the old auto-orbiting steel
/// ladle rig (StirLadleRig) which is being replaced by the hand-attached spoon.
///
/// Idempotent. Menu: Tools -> Monster Chef -> Add Stir Spoon (wooden + holder)
/// </summary>
public static class AddStirSpoon
{
    const string SPOON_FBX  = "Assets/Models/wooden_spoon.fbx";
    const string BASECOLOR  = "Assets/Models/AdoboTex/woodenspoon_basecolor.jpg";
    const string NORMAL     = "Assets/Models/AdoboTex/woodenspoon_normal.jpg";
    const string SPOON_MAT  = "Assets/Models/AdoboTex/WoodenSpoon_Mat.mat";
    const float  SPOON_LEN  = 0.32f;   // target spoon length, meters

    [MenuItem("Tools/Monster Chef/Add Stir Spoon (wooden + holder)")]
    public static void Build()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/AdoboScene.unity", OpenSceneMode.Single);

        // ── Remove the old steel-ladle auto-orbit rig ─────────────────────
        var oldRig = GameObject.Find("StirLadleRig");
        if (oldRig != null) Object.DestroyImmediate(oldRig);

        // ── Material (real wood texture) ──────────────────────────────────
        var ni = AssetImporter.GetAtPath(NORMAL) as TextureImporter;
        if (ni != null && ni.textureType != TextureImporterType.NormalMap)
        { ni.textureType = TextureImporterType.NormalMap; ni.SaveAndReimport(); }

        var mat = AssetDatabase.LoadAssetAtPath<Material>(SPOON_MAT);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Standard"));
            mat.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(BASECOLOR));
            var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>(NORMAL);
            if (nrm != null) { mat.SetTexture("_BumpMap", nrm); mat.EnableKeyword("_NORMALMAP"); }
            mat.SetFloat("_Glossiness", 0.25f);
            mat.SetFloat("_Metallic", 0f);
            AssetDatabase.CreateAsset(mat, SPOON_MAT);
        }

        // ── Stove anchor (place holder + spoon beside it) ─────────────────
        var stove = GameObject.Find("GasStove1");
        Vector3 stoveTop;
        if (stove != null)
        {
            var sr = stove.GetComponentInChildren<Renderer>(true);
            stoveTop = sr != null ? new Vector3(sr.bounds.min.x - 0.12f, sr.bounds.max.y, sr.bounds.center.z)
                                  : stove.transform.position;
        }
        else stoveTop = new Vector3(1.0f, 1.05f, 2.7f);

        // ── Utensil holder (simple cylinder crock) ────────────────────────
        var oldHolder = GameObject.Find("UtensilHolder");
        if (oldHolder != null) Object.DestroyImmediate(oldHolder);
        var holder = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        holder.name = "UtensilHolder";
        Object.DestroyImmediate(holder.GetComponent<Collider>());
        holder.transform.position   = stoveTop + new Vector3(0f, 0.06f, 0f);
        holder.transform.localScale = new Vector3(0.07f, 0.06f, 0.07f);
        var holderMat = new Material(Shader.Find("Standard"));
        holderMat.color = new Color(0.35f, 0.22f, 0.12f);   // terracotta/clay
        holderMat.SetFloat("_Glossiness", 0.2f);
        holder.GetComponent<Renderer>().sharedMaterial = holderMat;
        AssetDatabase.CreateAsset(holderMat, "Assets/Models/AdoboTex/UtensilHolder_Mat.mat");
        holder.GetComponent<Renderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Models/AdoboTex/UtensilHolder_Mat.mat");

        // ── Spoon (grabbable) standing in the holder ──────────────────────
        var oldSpoon = GameObject.Find("KitchenSpoon");
        if (oldSpoon != null) Object.DestroyImmediate(oldSpoon);

        var src = AssetDatabase.LoadAssetAtPath<GameObject>(SPOON_FBX);
        if (src == null) { Debug.LogError("[AddStirSpoon] wooden_spoon.fbx missing"); return; }
        var spoon = (GameObject)PrefabUtility.InstantiatePrefab(src);
        PrefabUtility.UnpackPrefabInstance(spoon, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        spoon.name = "KitchenSpoon";

        // Fit to target length using MESH bounds (renderer.bounds is 0 in edit mode
        // before a render pass, which silently broke the scale — the Tripo mesh imports
        // ~1 cm tall, so it needs a big multiplier).
        var mf = spoon.GetComponentInChildren<MeshFilter>(true);
        float meshMax = mf != null && mf.sharedMesh != null
            ? Mathf.Max(mf.sharedMesh.bounds.size.x, mf.sharedMesh.bounds.size.y, mf.sharedMesh.bounds.size.z)
            : 1f;
        if (meshMax > 1e-6f) spoon.transform.localScale = Vector3.one * (SPOON_LEN / meshMax);

        // Stand it up in the holder, bowl-end up, tilted slightly.
        spoon.transform.position = stoveTop + new Vector3(0f, 0.14f, 0f);
        spoon.transform.rotation = Quaternion.Euler(10f, 0f, 8f);

        // Material + grab component.
        foreach (var r in spoon.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = mat;
        foreach (var c in spoon.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        spoon.AddComponent<SpoonGrabbable>();

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        Debug.Log($"[AddStirSpoon] Spoon + holder placed at {stoveTop}; old StirLadleRig removed.");
    }

    static Bounds CombinedBounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one * 0.01f);
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }
}
