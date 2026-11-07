using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Sets the VRHand (under CameraRig) to a single, hand-tuned local transform across all
/// four cooking scenes, so the held-hand pose looks correct and identical everywhere.
/// Values were dialed in by hand in AdoboScene. Re-run after changing the pose in one
/// scene: update the constants below, then apply.
/// Idempotent. Menu: Tools -> Monster Chef -> Fix Hand Orientation (all cooking scenes)
/// </summary>
public static class FixHandOrientation
{
    static readonly Vector3 HandLocalPos   = new Vector3(0.2360f, -0.2770f, 0.4611f);
    static readonly Vector3 HandLocalEuler = new Vector3(340.1810f, 346.9304f, 71.9985f);
    static readonly Vector3 HandLocalScale = new Vector3(1.5f, 1.5f, 1.5f);

    // Finger-curl direction for HandController. (-1,0,0) curls inward into a fist on this
    // rig; (1,0,0) curls the wrong (backward) way.
    static readonly Vector3 HandCurlAxis = new Vector3(-1f, 0f, 0f);

    static readonly string[] CookingScenes =
    {
        "Assets/Scenes/AdoboScene.unity",
        "Assets/Scenes/SinigangScene.unity",
        "Assets/Scenes/KalderetaScene.unity",
        "Assets/Scenes/CurryScene.unity",
    };

    [MenuItem("Tools/Monster Chef/Fix Hand Orientation (all cooking scenes)")]
    public static void Apply()
    {
        string current = EditorSceneManager.GetActiveScene().path;
        if (!string.IsNullOrEmpty(current))
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());

        int updated = 0;
        foreach (var path in CookingScenes)
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            var hand = FindVRHand();
            if (hand == null) { Debug.LogWarning($"[FixHandOrientation] VRHand NOT found in {path}"); continue; }

            hand.localPosition = HandLocalPos;
            hand.localEulerAngles = HandLocalEuler;
            hand.localScale = HandLocalScale;

            // Also fix the finger-curl direction on the HandController (if present).
            var hc = hand.GetComponent("HandController") as MonoBehaviour;
            if (hc != null)
            {
                var so = new SerializedObject(hc);
                var axisProp = so.FindProperty("curlAxis");
                if (axisProp != null) { axisProp.vector3Value = HandCurlAxis; so.ApplyModifiedPropertiesWithoutUndo(); }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            updated++;
            Debug.Log($"[FixHandOrientation] Applied VRHand transform + curl axis to {path}");
        }

        if (!string.IsNullOrEmpty(current))
            EditorSceneManager.OpenScene(current, OpenSceneMode.Single);

        Debug.Log($"[FixHandOrientation] Done. Scenes updated: {updated}/{CookingScenes.Length}");
    }

    static Transform FindVRHand()
    {
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t.name == "VRHand") return t;
        return null;
    }
}
