using UnityEngine;

/// <summary>
/// Cinematic chop close-up WITHOUT moving the camera (VR-safe).
///
/// On knife grab: zooms BOTH eye cameras' FOV inward and slides the cutting
/// board slightly forward + tilted up toward the player. On release: reverts.
///
/// Does NOT touch CameraRig rotation or HeadTracking — only the cameras' fov
/// and the board's local transform. Both eyes get identical FOV values so the
/// VRStereoRig's stereo convergence stays correct.
///
/// Triggers off GrabSystem.HoldingKnife — no changes to GrabSystem needed.
/// </summary>
public class ChopCloseUp : MonoBehaviour
{
    [Header("Refs (auto-found if left blank)")]
    public VRStereoRig rig;
    public GrabSystem grab;
    public Transform board;

    [Header("FOV zoom")]
    [Tooltip("Target field of view (degrees) both eye cameras zoom to while the " +
             "knife is held. Lower = tighter framing. Spec range: 70-75.")]
    public float closeUpFov = 72f;

    [Header("Board move")]
    [Tooltip("Local-space offset added to the board's resting position while " +
             "holding the knife. Default: ~17 cm toward the player on -Z.")]
    public Vector3 boardLocalOffset = new Vector3(0f, 0f, -0.17f);
    [Tooltip("Upward tilt (degrees around the board's local X axis) so the food " +
             "surface angles toward the player. Spec range: 5-10.")]
    public float tiltDegrees = 7f;

    [Header("Transition")]
    [Tooltip("Seconds to ease in (grab) or out (release). Same value for both.")]
    public float duration = 0.3f;

    // ── captured defaults ─────────────────────────────────────────────────
    float       origFov;
    Vector3     origBoardLocalPos;
    Quaternion  origBoardLocalRot;
    float       t01;   // 0 = idle, 1 = full close-up (un-eased)

    void Start()
    {
        if (rig == null)   rig   = FindFirstObjectByType<VRStereoRig>();
        if (grab == null)  grab  = FindFirstObjectByType<GrabSystem>();
        if (board == null)
        {
            var go = GameObject.Find("CuttingBoard_low_J");
            if (go != null) board = go.transform;
        }

        // Capture defaults after VRStereoRig.Start has set the cameras' fov.
        // Read from the rig's serialized field — the source of truth.
        origFov = rig != null ? rig.fov : 90f;
        if (board != null)
        {
            origBoardLocalPos = board.localPosition;
            origBoardLocalRot = board.localRotation;
        }
    }

    void Update()
    {
        if (rig == null || grab == null) return;

        float target = grab.HoldingKnife ? 1f : 0f;
        float step   = duration > 1e-4f ? Time.deltaTime / duration : 1f;
        t01 = Mathf.MoveTowards(t01, target, step);

        // Smoothstep ease (ease-in-out). Spec allowed SmoothStep or EaseOutCubic.
        float e = Mathf.SmoothStep(0f, 1f, t01);

        // FOV: write the SAME value to both eyes so stereo convergence is preserved.
        float fov = Mathf.Lerp(origFov, closeUpFov, e);
        if (rig.leftEye  != null) rig.leftEye.fieldOfView  = fov;
        if (rig.rightEye != null) rig.rightEye.fieldOfView = fov;

        // Board: slide forward and tilt up — both relative to its captured rest pose.
        if (board != null)
        {
            board.localPosition = origBoardLocalPos + boardLocalOffset * e;
            board.localRotation = origBoardLocalRot * Quaternion.Euler(tiltDegrees * e, 0f, 0f);
        }
    }
}
