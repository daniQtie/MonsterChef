using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// LAPTOP MODE — mouse + keyboard controls for testing in the Unity editor (Play mode) so
/// phone issues can be reproduced on the laptop. EDITOR ONLY: everything is inside
/// #if UNITY_EDITOR, so it is not even compiled into the Android build — the phone /
/// gamepad / gyro controls are untouched.
///
///   Mouse          = look around (replaces the phone gyro)
///   Left-click     = GRAB / RELEASE  (B)   — also presses gaze buttons (Next Level, etc.)
///   Right-click, F = ACTION          (C)   — chop / pour / stir / sink / gas knob
///   W A S D        = walk
///   Esc            = free the mouse cursor (click the Game view to capture it again)
///   F1             = laptop mode ON / OFF (OFF = normal VR split view, no mouse-look)
///
/// Auto-starts ON in every Play session (self-installs; no scene changes needed).
/// Single full-screen view while ON: CardboardLensView + right eye are switched off and the
/// left eye renders the whole screen; switching OFF restores the VR view.
/// </summary>
public class LaptopControls : MonoBehaviour
{
#if UNITY_EDITOR
    public static bool Enabled = true;

    public float mouseSensitivity = 2.2f;
    public float maxPitch = 80f;

    static LaptopControls instance;

    Transform rig;
    Camera leftEye, rightEye;
    CardboardLensView lens;
    bool lensWasEnabled;
    GrabSystem grab;
    HoldToWalk walker;
    float yaw, pitch;
    bool sceneReady, appliedView;
    GUIStyle hintStyle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        if (instance != null) return;
        var go = new GameObject("[LaptopControls]");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<LaptopControls>();
    }

    void OnEnable()  { SceneManager.sceneLoaded += OnSceneLoaded; Bind(); }
    void OnDisable() { SceneManager.sceneLoaded -= OnSceneLoaded; }
    void OnSceneLoaded(Scene s, LoadSceneMode m) { appliedView = false; Bind(); }

    void Bind()
    {
        var ht = FindFirstObjectByType<HeadTracking>();
        rig = ht != null ? ht.transform : GameObject.Find("CameraRig")?.transform;
        var stereo = FindFirstObjectByType<VRStereoRig>();
        leftEye = stereo != null ? stereo.leftEye : null;
        rightEye = stereo != null ? stereo.rightEye : null;
        lens = FindFirstObjectByType<CardboardLensView>();
        grab = FindFirstObjectByType<GrabSystem>();
        walker = FindFirstObjectByType<HoldToWalk>();
        sceneReady = rig != null && leftEye != null;
        if (rig != null)
        {
            Vector3 e = rig.localEulerAngles;
            yaw = e.y;
            pitch = e.x > 180f ? e.x - 360f : e.x;
        }
        if (sceneReady && Enabled) Cursor.lockState = CursorLockMode.Locked;
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.F1))
        {
            Enabled = !Enabled;
            if (!Enabled) RestoreVRView();
            else appliedView = false;
            Cursor.lockState = Enabled && sceneReady ? CursorLockMode.Locked : CursorLockMode.None;
        }
        if (!Enabled || !sceneReady) return;

        // Cursor capture: Esc frees it, clicking the Game view captures it again.
        if (Input.GetKeyDown(KeyCode.Escape)) Cursor.lockState = CursorLockMode.None;
        else if (Cursor.lockState != CursorLockMode.Locked && Input.GetMouseButtonDown(0)) Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = Cursor.lockState != CursorLockMode.Locked;

        // Right-click = ACTION (same list GrabSystem / StirStation / SafetyMonitor read).
        if (grab != null && System.Array.IndexOf(grab.chopKeys, KeyCode.Mouse1) < 0)
        {
            var list = new System.Collections.Generic.List<KeyCode>(grab.chopKeys) { KeyCode.Mouse1 };
            grab.chopKeys = list.ToArray();
        }

        bool toolLock = grab != null && (grab.HoldingKnife || grab.HoldingSpoon);   // same as phone: view + walk freeze

        // Mouse look (replaces the gyro, which does nothing in the editor).
        if (!toolLock && Cursor.lockState == CursorLockMode.Locked && rig != null)
        {
            yaw += Input.GetAxisRaw("Mouse X") * mouseSensitivity;
            pitch = Mathf.Clamp(pitch - Input.GetAxisRaw("Mouse Y") * mouseSensitivity, -maxPitch, maxPitch);
            rig.localRotation = Quaternion.Euler(pitch, yaw, 0f);
        }

        // WASD walk (collision-aware, through HoldToWalk like the phone walk).
        if (!toolLock && walker != null && walker.enabled && leftEye != null)
        {
            float v = (Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.S) ? 1f : 0f);
            float h = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);
            if (v != 0f || h != 0f)
            {
                Vector3 f = leftEye.transform.forward; f.y = 0f; f.Normalize();
                Vector3 r = leftEye.transform.right; r.y = 0f; r.Normalize();
                Vector3 step = (f * v + r * h).normalized * walker.walkSpeed * Time.deltaTime;
                walker.transform.position += walker.CollideAndSlide(step);
            }
        }
    }

    void LateUpdate()
    {
        if (!Enabled || !sceneReady) return;
        // Single full-screen view.
        if (!appliedView)
        {
            lensWasEnabled = lens != null && lens.enabled;
            if (lens != null && lens.enabled) lens.enabled = false;   // its teardown restores plain cameras
            appliedView = true;
        }
        if (leftEye != null && leftEye.rect != new Rect(0, 0, 1, 1)) leftEye.rect = new Rect(0, 0, 1, 1);
        if (rightEye != null && rightEye.enabled) rightEye.enabled = false;
    }

    void RestoreVRView()
    {
        if (rightEye != null) rightEye.enabled = true;
        var stereo = FindFirstObjectByType<VRStereoRig>();
        if (stereo != null) stereo.Apply();
        if (lens != null && lensWasEnabled) lens.enabled = true;
        appliedView = false;
    }

    void OnGUI()
    {
        if (!sceneReady) return;
        if (hintStyle == null)
        {
            hintStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, richText = true };
            hintStyle.normal.textColor = Color.white;
        }
        if (!Enabled)
        {
            GUI.Label(new Rect(10, 8, 600, 22), "<b>VR MODE</b>  (F1 = laptop mode)", hintStyle);
            return;
        }
        // Centre dot = where the gaze / grab cone points.
        float cx = Screen.width / 2f, cy = Screen.height / 2f;
        GUI.color = new Color(1f, 1f, 1f, 0.9f);
        GUI.DrawTexture(new Rect(cx - 3, cy - 3, 6, 6), Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.Box(new Rect(6, 6, 610, 26), GUIContent.none);
        GUI.Label(new Rect(12, 9, 610, 22),
            "<b>LAPTOP MODE</b> (F1)   Mouse: tingin | L-click: Grab | R-click/F: Action | WASD: lakad | Esc: cursor",
            hintStyle);
    }
#endif
}
