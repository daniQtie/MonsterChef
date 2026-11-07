#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class EnableJoystickMovement
{
    [MenuItem("Tools/Monster Chef/Enable Hold-To-Walk (ALL cooking scenes)")]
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
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            ApplyInternal();
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[HoldToWalk] ✓ Applied to {path}");
        }

        EditorUtility.DisplayDialog("Done",
            "Hold-To-Walk added to all 4 cooking scenes.", "OK");
    }

    static void ApplyInternal()
    {
        var fpc = GameObject.Find("First Person Controller Minimal") ?? GameObject.Find("VRPlayer");
        if (fpc == null) { Debug.LogWarning("[HoldToWalk] No player in scene"); return; }

        var oldMove = fpc.GetComponent<FirstPersonMovement>();
        if (oldMove != null) oldMove.enabled = false;

        var oldJoy = fpc.GetComponent<JoystickMovement>();
        if (oldJoy != null) oldJoy.enabled = false;

        var hw = fpc.GetComponent<HoldToWalk>();
        if (hw == null) hw = fpc.AddComponent<HoldToWalk>();

        var cam = fpc.GetComponentInChildren<Camera>();
        if (cam != null)
        {
            var so = new SerializedObject(hw);
            so.FindProperty("headCamera").objectReferenceValue = cam;
            so.ApplyModifiedProperties();
        }

        if (fpc.GetComponent<CharacterController>() == null
            && fpc.GetComponent<CapsuleCollider>() == null)
        {
            var cap = fpc.AddComponent<CapsuleCollider>();
            cap.height = 1.8f;
            cap.radius = 0.3f;
            cap.center = new Vector3(0, 0.9f, 0);
        }

        var rb = fpc.GetComponent<Rigidbody>();
        if (rb == null) rb = fpc.AddComponent<Rigidbody>();
        rb.freezeRotation = true;
    }


    [MenuItem("Tools/Monster Chef/Enable Hold-To-Walk (current scene)")]
    public static void Apply()
    {
        var fpc = GameObject.Find("First Person Controller Minimal") ?? GameObject.Find("VRPlayer");
        if (fpc == null)
        {
            EditorUtility.DisplayDialog("Error", "No player found in scene.", "OK");
            return;
        }

        // Disable conflicting movement scripts
        var oldMove = fpc.GetComponent<FirstPersonMovement>();
        if (oldMove != null) oldMove.enabled = false;

        var oldJoy = fpc.GetComponent<JoystickMovement>();
        if (oldJoy != null) oldJoy.enabled = false;

        // Add HoldToWalk if missing
        var hw = fpc.GetComponent<HoldToWalk>();
        if (hw == null) hw = fpc.AddComponent<HoldToWalk>();

        // Auto-wire camera
        var cam = fpc.GetComponentInChildren<Camera>();
        if (cam != null)
        {
            var so = new SerializedObject(hw);
            so.FindProperty("headCamera").objectReferenceValue = cam;
            so.ApplyModifiedProperties();
        }

        // Ensure CapsuleCollider exists (so player doesn't fall)
        if (fpc.GetComponent<CharacterController>() == null
            && fpc.GetComponent<CapsuleCollider>() == null)
        {
            var cap = fpc.AddComponent<CapsuleCollider>();
            cap.height = 1.8f;
            cap.radius = 0.3f;
            cap.center = new Vector3(0, 0.9f, 0);
        }

        // Ensure Rigidbody freezes rotation
        var rb = fpc.GetComponent<Rigidbody>();
        if (rb == null) rb = fpc.AddComponent<Rigidbody>();
        rb.freezeRotation = true;

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());

        Debug.Log("[HoldToWalk] Enabled on " + fpc.name);
        EditorUtility.DisplayDialog("Hold-To-Walk Enabled",
            "Hold C button (or any walk key) → walk forward.\nDirection follows your head.\nApply to all cooking scenes.", "OK");
    }
}
#endif
