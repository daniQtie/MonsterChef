using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>
/// Adds the Cardboard-style lens composite (CardboardLensView) to every stereo game
/// scene (MainMenu + the 4 cooking scenes), wiring the eye cameras and the material
/// assets it needs. Materials are ASSETS (not runtime Shader.Find) so Unlit/Texture
/// and Unlit/Color are guaranteed to ship in the Android build.
///
/// Idempotent — re-running just re-affirms the wiring.
/// Menu: Tools -> Monster Chef -> Add Cardboard Lens View (all game scenes)
/// </summary>
public static class AddCardboardLensView
{
    static readonly string[] Scenes =
    {
        "Assets/Scenes/MainMenu.unity",
        "Assets/Scenes/AdoboScene.unity",
        "Assets/Scenes/SinigangScene.unity",
        "Assets/Scenes/KalderetaScene.unity",
        "Assets/Scenes/CurryScene.unity",
    };

    [MenuItem("Tools/Monster Chef/Add Cardboard Lens View (all game scenes)")]
    public static void Run()
    {
        var eyeMat = EnsureMaterial("Assets/Materials/LensEye.mat", "Unlit/Texture", Color.white);
        var divMat = EnsureMaterial("Assets/Materials/LensDivider.mat", "Unlit/Color", new Color(1f, 1f, 1f, 1f));
        if (eyeMat == null || divMat == null)
        {
            Debug.LogError("[AddCardboardLensView] Could not create the lens materials — aborting.");
            return;
        }

        string prevScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
        int touched = 0;

        foreach (var path in Scenes)
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);

            var rig = Object.FindFirstObjectByType<VRStereoRig>();
            if (rig == null)
            {
                Debug.LogWarning($"[AddCardboardLensView] {scene.name}: no VRStereoRig — skipped.");
                continue;
            }

            var lens = rig.GetComponent<CardboardLensView>();
            if (lens == null) lens = rig.gameObject.AddComponent<CardboardLensView>();

            lens.leftEye = rig.leftEye;
            lens.rightEye = rig.rightEye;
            lens.eyeMaterialTemplate = eyeMat;
            lens.dividerMaterialTemplate = divMat;
            EditorUtility.SetDirty(lens);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            touched++;
            Debug.Log($"[AddCardboardLensView] {scene.name}: CardboardLensView wired (eyes + materials).");
        }

        if (!string.IsNullOrEmpty(prevScene))
            EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);

        Debug.Log($"[AddCardboardLensView] DONE — {touched}/{Scenes.Length} scene(s) updated.");
    }

    static Material EnsureMaterial(string assetPath, string shaderName, Color color)
    {
        var existing = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
        if (existing != null) return existing;

        var shader = Shader.Find(shaderName);
        if (shader == null)
        {
            Debug.LogError($"[AddCardboardLensView] Shader '{shaderName}' not found.");
            return null;
        }

        var dir = System.IO.Path.GetDirectoryName(assetPath)!.Replace('\\', '/');
        if (!AssetDatabase.IsValidFolder(dir))
        {
            var parent = System.IO.Path.GetDirectoryName(dir)!.Replace('\\', '/');
            var leaf = System.IO.Path.GetFileName(dir);
            AssetDatabase.CreateFolder(parent, leaf);
        }

        var mat = new Material(shader) { color = color };
        AssetDatabase.CreateAsset(mat, assetPath);
        AssetDatabase.SaveAssets();
        return mat;
    }
}
