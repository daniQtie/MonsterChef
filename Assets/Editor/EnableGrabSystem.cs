#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class EnableGrabSystem
{
    [MenuItem("Tools/Monster Chef/Enable Grab System (ALL cooking scenes)")]
    public static void ApplyAll()
    {
        string[] scenes = {
            "Assets/Scenes/AdoboScene.unity",
            "Assets/Scenes/SinigangScene.unity",
            "Assets/Scenes/KalderetaScene.unity",
            "Assets/Scenes/CurryScene.unity",
        };

        foreach (var path in scenes)
        {
            var s = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            Apply();
            EditorSceneManager.SaveScene(s);
            Debug.Log($"[GrabSystem] Applied to {path}");
        }

        EditorUtility.DisplayDialog("Grab System Enabled",
            "Trigger button now grabs ingredients.\nApplied to all 4 scenes.", "OK");
    }

    [MenuItem("Tools/Monster Chef/Enable Grab System (current scene)")]
    public static void Apply()
    {
        var fpc = GameObject.Find("First Person Controller Minimal") ?? GameObject.Find("VRPlayer");
        if (fpc == null) { Debug.LogWarning("No player in scene"); return; }

        var gs = fpc.GetComponent<GrabSystem>();
        if (gs == null) gs = fpc.AddComponent<GrabSystem>();

        var cam = fpc.GetComponentInChildren<Camera>();
        var pot = GameObject.Find("CookingPot_Active");

        var so = new SerializedObject(gs);
        if (cam != null) so.FindProperty("headCamera").objectReferenceValue = cam;
        if (pot != null) so.FindProperty("potTransform").objectReferenceValue = pot.transform;
        so.ApplyModifiedProperties();

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());

        Debug.Log("[GrabSystem] Enabled");
    }
}
#endif
