#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class AddWebRTCStreamer
{
    [MenuItem("Tools/Monster Chef/Firebase/Add WebRTC Streamer (ALL game scenes)")]
    public static void AddAll()
    {
        string[] scenes = {
            "Assets/Scenes/MainMenu.unity",
            "Assets/Scenes/AdoboScene.unity",
            "Assets/Scenes/SinigangScene.unity",
            "Assets/Scenes/KalderetaScene.unity",
            "Assets/Scenes/CurryScene.unity",
        };

        foreach (var path in scenes)
        {
            var s = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);

            // Remove old streamer if any
            var old = GameObject.Find("WebRTCStreamerGO");
            if (old != null) Object.DestroyImmediate(old);

            var go = new GameObject("WebRTCStreamerGO");
            go.AddComponent<WebRTCStreamer>();

            EditorSceneManager.MarkSceneDirty(s);
            EditorSceneManager.SaveScene(s);
            Debug.Log($"[WebRTC] Added to {path}");
        }

        EditorUtility.DisplayDialog("WebRTC Streamer Added",
            "Added to MainMenu + 4 cooking scenes.\nStudent will respond to teacher view requests.", "OK");
    }
}
#endif
