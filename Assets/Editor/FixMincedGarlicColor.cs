using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>
/// C6 QA (Niel, 2026-11-23): the minced garlic looked like white "bubog" (glass shards) — the
/// FBX-embedded "MincedGarlic" material is almost pure white (0.97,0.96,0.91) and fairly glossy.
/// This gives every minced bit a matte cream-with-a-little-yellow material (0.93,0.86,0.62) and
/// matches the cut-face (cap) colour. Idempotent. Applied to every cooking scene that has garlic.
/// BuildCurryScene / BuildSinigangScene copy AdoboScene, so they inherit it.
/// </summary>
public static class FixMincedGarlicColor
{
    const string MAT_PATH = "Assets/Materials/Kitchen/MincedGarlic_Cream.mat";
    public static readonly Color Cream = new Color(0.93f, 0.86f, 0.62f, 1f);
    static readonly string[] Scenes =
    {
        "Assets/Scenes/AdoboScene.unity",
        "Assets/Scenes/CurryScene.unity",
    };

    [MenuItem("Tools/Monster Chef/Fix Minced Garlic Colour (cream, all scenes)")]
    public static void Run()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        foreach (var s in Scenes)
        {
            if (!System.IO.File.Exists(s)) continue;
            var scene = EditorSceneManager.OpenScene(s);
            int n = ApplyToOpenScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[FixMincedGarlicColor] {s}: {n} renderers");
        }
    }

    public static Material GetMaterial()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(MAT_PATH);
        if (m == null)
        {
            System.IO.Directory.CreateDirectory("Assets/Materials/Kitchen");
            m = new Material(Shader.Find("Standard")) { name = "MincedGarlic_Cream" };
            AssetDatabase.CreateAsset(m, MAT_PATH);
        }
        m.color = Cream;
        m.SetFloat("_Glossiness", 0.12f);
        m.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>Re-materials the minced bits of every Garlic in the open scene. Returns renderer count.</summary>
    public static int ApplyToOpenScene()
    {
        var mat = GetMaterial();
        int n = 0;
        foreach (var si in Object.FindObjectsByType<SlicedIngredient>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!si.name.StartsWith("Garlic")) continue;
            var chunks = si.transform.Find("_SlicedChunks");
            if (chunks == null) continue;
            foreach (var r in chunks.GetComponentsInChildren<Renderer>(true))
            {
                var arr = r.sharedMaterials;
                for (int i = 0; i < arr.Length; i++) arr[i] = mat;
                r.sharedMaterials = arr;
                n++;
            }
            si.interiorColor = Cream;
            EditorUtility.SetDirty(si);
        }
        return n;
    }
}
