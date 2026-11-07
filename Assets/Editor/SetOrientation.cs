#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class SetOrientation
{
    [MenuItem("Tools/Monster Chef/Fix Orientations (Login=Portrait, Game=Landscape)")]
    public static void Fix()
    {
        // ── 1. PlayerSettings: allow both orientations ──
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToPortrait = true;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.useAnimatedAutorotation = false;

        // ── 2. Apply OrientationLock per scene ──
        AddLock("Assets/Scenes/LoginScene.unity",     OrientationLock.Mode.Portrait);
        AddLock("Assets/Scenes/ProfileScene.unity",   OrientationLock.Mode.Portrait);
        AddLock("Assets/Scenes/MainMenu.unity",       OrientationLock.Mode.LandscapeLeft);
        AddLock("Assets/Scenes/AdoboScene.unity",     OrientationLock.Mode.LandscapeLeft);
        AddLock("Assets/Scenes/SinigangScene.unity",  OrientationLock.Mode.LandscapeLeft);
        AddLock("Assets/Scenes/KalderetaScene.unity", OrientationLock.Mode.LandscapeLeft);
        AddLock("Assets/Scenes/CurryScene.unity",     OrientationLock.Mode.LandscapeLeft);

        AssetDatabase.SaveAssets();

        Debug.Log("[Orientation] All scenes configured");
        EditorUtility.DisplayDialog("Orientation Fixed",
            "• LoginScene + ProfileScene → Portrait\n" +
            "• MainMenu + cooking scenes → Landscape\n\n" +
            "Build & install para makita sa phone.", "OK");
    }

    static void AddLock(string scenePath, OrientationLock.Mode mode)
    {
        if (!System.IO.File.Exists(scenePath))
        {
            Debug.LogWarning($"[Orientation] Skipping (not found): {scenePath}");
            return;
        }

        var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

        // Find or create OrientationLockGO
        var go = GameObject.Find("OrientationLockGO");
        if (go == null)
        {
            go = new GameObject("OrientationLockGO");
        }

        var lockComp = go.GetComponent<OrientationLock>();
        if (lockComp == null) lockComp = go.AddComponent<OrientationLock>();
        lockComp.mode = mode;

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"[Orientation] {scenePath} → {mode}");
    }
}
#endif
