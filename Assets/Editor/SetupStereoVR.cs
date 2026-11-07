#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class SetupStereoVR
{
    [MenuItem("Tools/Monster Chef/Setup Stereo VR Cameras (ALL scenes)")]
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
        }

        EditorUtility.DisplayDialog("Stereo VR Done",
            "Proper left+right eye cameras set up.\nIPD = 0.063m (default).\nAdjust on VRStereoRig component if needed.", "OK");
    }

    [MenuItem("Tools/Monster Chef/Setup Stereo VR Cameras (current scene)")]
    public static void Apply()
    {
        var fpc = GameObject.Find("First Person Controller Minimal") ?? GameObject.Find("VRPlayer");
        if (fpc == null)
        {
            Debug.LogWarning("No player in scene");
            return;
        }

        // ── 1. Remove duplicate Main Camera at root level ──
        var rootCam = GameObject.Find("Main Camera");
        if (rootCam != null && rootCam.transform.parent == null)
        {
            Debug.Log("[Stereo] Removing duplicate root Main Camera");
            Object.DestroyImmediate(rootCam);
        }

        // ── 2. Find existing camera under FPC ──
        var existingCams = fpc.GetComponentsInChildren<Camera>();
        Camera primaryCam = null;
        foreach (var c in existingCams)
        {
            if (c.gameObject.name.ToLower().Contains("camera") && c.transform.parent == fpc.transform)
            {
                primaryCam = c;
                break;
            }
        }
        if (primaryCam == null && existingCams.Length > 0)
            primaryCam = existingCams[0];

        // ── 3. Create a CameraRig parent ──
        Transform rigParent = primaryCam != null ? primaryCam.transform.parent : fpc.transform;
        var oldRig = fpc.transform.Find("CameraRig");
        if (oldRig != null) Object.DestroyImmediate(oldRig.gameObject);

        var rig = new GameObject("CameraRig");
        rig.transform.SetParent(fpc.transform, false);
        rig.transform.localPosition = primaryCam != null ? primaryCam.transform.localPosition : new Vector3(0, 1.5f, 0);
        rig.transform.localRotation = Quaternion.identity;

        // Move VRHeadTracking to rig
        var oldTracker = primaryCam != null ? primaryCam.GetComponent<VRHeadTracking>() : null;
        if (oldTracker != null)
        {
            Object.DestroyImmediate(oldTracker);
        }
        rig.AddComponent<VRHeadTracking>();

        // ── 4. Create Left + Right eye cameras ──
        GameObject leftGO = new GameObject("LeftEye");
        leftGO.transform.SetParent(rig.transform, false);
        var leftCam = leftGO.AddComponent<Camera>();
        leftCam.nearClipPlane = 0.05f;
        leftCam.allowMSAA = true;

        GameObject rightGO = new GameObject("RightEye");
        rightGO.transform.SetParent(rig.transform, false);
        var rightCam = rightGO.AddComponent<Camera>();
        rightCam.nearClipPlane = 0.05f;
        rightCam.allowMSAA = true;

        // Only Left has AudioListener
        var audio = leftGO.AddComponent<AudioListener>();

        // ── 5. Remove old camera ──
        if (primaryCam != null)
        {
            Object.DestroyImmediate(primaryCam.gameObject);
        }

        // ── 6. Add VRStereoRig component to manage IPD ──
        var stereoRig = rig.AddComponent<VRStereoRig>();
        var so = new SerializedObject(stereoRig);
        so.FindProperty("leftEye").objectReferenceValue = leftCam;
        so.FindProperty("rightEye").objectReferenceValue = rightCam;
        so.ApplyModifiedProperties();
        stereoRig.Apply();

        // ── 7. Update GazeLocomotion / GrabSystem / HoldToWalk to use LeftEye as primary cam ──
        UpdateScriptCamera<GazeLocomotion>(fpc, leftCam);
        UpdateScriptCamera<GrabSystem>(fpc, leftCam);
        UpdateScriptCamera<HoldToWalk>(fpc, leftCam);
        UpdateScriptCamera<JoystickMovement>(fpc, leftCam);

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());

        Debug.Log("[Stereo] ✓ Proper stereo VR rig set up");
    }

    static void UpdateScriptCamera<T>(GameObject fpc, Camera cam) where T : MonoBehaviour
    {
        var script = fpc.GetComponent<T>();
        if (script == null) return;
        var so = new SerializedObject(script);
        var prop = so.FindProperty("headCamera");
        if (prop != null) { prop.objectReferenceValue = cam; so.ApplyModifiedProperties(); }
        else
        {
            // GazeLocomotion uses different field name "cam" via GetComponentInChildren — no manual set needed
        }
    }
}
#endif
