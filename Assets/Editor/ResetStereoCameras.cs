#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class ResetStereoCameras
{
    [MenuItem("Tools/Monster Chef/Reset Stereo Cameras (current scene)")]
    public static void Reset()
    {
        var fpc = GameObject.Find("First Person Controller Minimal") ?? GameObject.Find("VRPlayer");
        if (fpc == null)
        {
            EditorUtility.DisplayDialog("Error", "No player in scene.", "OK");
            return;
        }

        // ── 1. Destroy ALL cameras under FPC + any leftover ──
        var allCams = Object.FindObjectsByType<Camera>(FindObjectsSortMode.None);
        foreach (var c in allCams)
        {
            // Keep scene camera, destroy game cameras
            if (c.cameraType == CameraType.Game)
            {
                Debug.Log($"[Reset] Destroying camera: {c.gameObject.name}");
                Object.DestroyImmediate(c.gameObject);
            }
        }

        // Remove old CameraRig if exists
        var oldRig = fpc.transform.Find("CameraRig");
        if (oldRig != null) Object.DestroyImmediate(oldRig.gameObject);

        // Remove old AudioListeners (we'll re-add one)
        foreach (var al in Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
            Object.DestroyImmediate(al);

        // ── 2. Create fresh CameraRig ──
        var rig = new GameObject("CameraRig");
        rig.transform.SetParent(fpc.transform, false);
        rig.transform.localPosition = new Vector3(0, 1.55f, 0);  // eye height
        rig.transform.localRotation = Quaternion.identity;

        // Head tracking on rig
        rig.AddComponent<VRHeadTracking>();

        float ipd = 0.063f;
        float fov = 90f;

        // ── 3. Create LEFT eye ──
        var leftGO = new GameObject("LeftEye");
        leftGO.transform.SetParent(rig.transform, false);
        leftGO.transform.localPosition = new Vector3(-ipd / 2f, 0, 0);
        leftGO.transform.localRotation = Quaternion.identity;
        var leftCam = leftGO.AddComponent<Camera>();
        ConfigCamera(leftCam, new Rect(0, 0, 0.5f, 1), fov);
        leftGO.tag = "MainCamera";
        leftGO.AddComponent<AudioListener>();

        // ── 4. Create RIGHT eye ──
        var rightGO = new GameObject("RightEye");
        rightGO.transform.SetParent(rig.transform, false);
        rightGO.transform.localPosition = new Vector3(ipd / 2f, 0, 0);
        rightGO.transform.localRotation = Quaternion.identity;
        var rightCam = rightGO.AddComponent<Camera>();
        ConfigCamera(rightCam, new Rect(0.5f, 0, 0.5f, 1), fov);

        // ── 5. Set up VRStereoRig component ──
        var stereo = rig.GetComponent<VRStereoRig>();
        if (stereo == null) stereo = rig.AddComponent<VRStereoRig>();
        var so = new SerializedObject(stereo);
        so.FindProperty("leftEye").objectReferenceValue = leftCam;
        so.FindProperty("rightEye").objectReferenceValue = rightCam;
        so.FindProperty("ipd").floatValue = ipd;
        so.FindProperty("fov").floatValue = fov;
        so.ApplyModifiedProperties();

        // ── 6. Update gameplay scripts to use left camera as reference ──
        var gaze = fpc.GetComponent<GazeLocomotion>();
        var grab = fpc.GetComponent<GrabSystem>();
        var hold = fpc.GetComponent<HoldToWalk>();
        var joy = fpc.GetComponent<JoystickMovement>();

        SetCamRef(grab, leftCam);
        SetCamRef(hold, leftCam);
        SetCamRef(joy, leftCam);
        // GazeLocomotion uses GetComponentInChildren<Camera>() internally, finds left first

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());

        Debug.Log("[Reset] Stereo cameras rebuilt from scratch");
        EditorUtility.DisplayDialog("Stereo Reset",
            "Both eyes rebuilt cleanly.\nIPD = 0.063m, FOV = 90.\nPress Play to test.", "OK");
    }

    [MenuItem("Tools/Monster Chef/Reset Stereo Cameras (ALL scenes)")]
    public static void ResetAll()
    {
        string[] scenes = {
            "Assets/Scenes/AdoboScene.unity",
            "Assets/Scenes/SinigangScene.unity",
            "Assets/Scenes/KalderetaScene.unity",
            "Assets/Scenes/CurryScene.unity",
        };
        foreach (var p in scenes)
        {
            var s = EditorSceneManager.OpenScene(p, OpenSceneMode.Single);
            Reset();
            EditorSceneManager.SaveScene(s);
        }
        EditorUtility.DisplayDialog("Done", "All 4 scenes — stereo cameras reset.", "OK");
    }

    static void ConfigCamera(Camera c, Rect viewport, float fov)
    {
        c.clearFlags = CameraClearFlags.Skybox;
        c.backgroundColor = new Color(0.05f, 0.05f, 0.08f);
        c.cullingMask = -1;          // everything
        c.fieldOfView = fov;
        c.nearClipPlane = 0.05f;
        c.farClipPlane = 100f;
        c.rect = viewport;
        c.depth = 0;
        c.renderingPath = RenderingPath.UsePlayerSettings;
        c.allowMSAA = true;
        c.allowHDR = false;
        c.stereoTargetEye = StereoTargetEyeMask.None;
    }

    static void SetCamRef(MonoBehaviour script, Camera cam)
    {
        if (script == null) return;
        var so = new SerializedObject(script);
        var prop = so.FindProperty("headCamera");
        if (prop != null)
        {
            prop.objectReferenceValue = cam;
            so.ApplyModifiedProperties();
        }
    }
}
#endif
