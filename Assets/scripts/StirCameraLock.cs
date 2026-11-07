using UnityEngine;

/// <summary>
/// While the player is holding the stirring spoon, snaps the camera rig to a fixed
/// POV anchor (position + look angle) and holds it there — a stable "look into the pot"
/// shot for stirring. Releasing the spoon restores normal head tracking.
///
/// Runs in LateUpdate so it overrides HeadTracking (which writes CameraRig.localRotation
/// in Update) and HoldToWalk. The POV is defined by an anchor Transform you can place +
/// aim in the Scene view — no code editing to retune the shot.
/// </summary>
public class StirCameraLock : MonoBehaviour
{
    [Header("Refs (auto-found if blank)")]
    [Tooltip("The camera rig whose world pose is overridden while stirring (the parent of the eyes).")]
    public Transform cameraRig;
    public GrabSystem grab;

    [Header("POV anchors")]
    [Tooltip("Empty GameObject placed + rotated in the Scene view to frame the pot. " +
             "While holding the SPOON, the camera snaps here.")]
    public Transform povAnchor;
    [Tooltip("Empty GameObject placed + rotated to frame the cutting board. " +
             "While holding the KNIFE, the camera snaps here. Leave null to skip.")]
    public Transform chopPovAnchor;

    [Tooltip("Seconds to smoothly blend into / out of the locked POV (0 = instant snap).")]
    public float blendTime = 0.25f;

    float blend;   // 0 = free, 1 = fully locked
    Vector3    freePos;
    Quaternion freeRot;

    void Start()
    {
        if (grab == null) grab = FindFirstObjectByType<GrabSystem>();
        if (cameraRig == null)
        {
            var rigGO = GameObject.Find("CameraRig");
            if (rigGO != null) cameraRig = rigGO.transform;
        }
    }

    void LateUpdate()
    {
        if (cameraRig == null || grab == null) return;

        // Pick the anchor that matches what the player is holding.
        Transform anchor =
              grab.HoldingSpoon                                        ? povAnchor
            : grab.HoldingKnife && chopPovAnchor != null               ? chopPovAnchor
            :                                                            null;

        float target = anchor != null ? 1f : 0f;
        float step = blendTime > 1e-3f ? Time.deltaTime / blendTime : 1f;
        blend = Mathf.MoveTowards(blend, target, step);
        if (blend <= 0.001f || anchor == null) return;

        // Capture the "free" pose (what HeadTracking/rig produced this frame) so we can
        // blend smoothly from it into the anchor, and back out on release.
        freePos = cameraRig.position;
        freeRot = cameraRig.rotation;

        float e = Mathf.SmoothStep(0f, 1f, blend);
        cameraRig.SetPositionAndRotation(
            Vector3.Lerp(freePos, anchor.position, e),
            Quaternion.Slerp(freeRot, anchor.rotation, e));
    }
}
