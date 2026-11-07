using UnityEngine;

/// <summary>
/// Proximity-based "chop zone" that nudges the player toward a ChopAnchor when
/// they are inside the trigger AND holding the knife. Layers on top of the
/// FOV-zoom + board-tilt of <see cref="ChopCloseUp"/>.
///
/// Design notes:
///   • Position nudge is applied additively in LateUpdate, AFTER HoldToWalk
///     writes its locomotion step in Update. Each frame we undo last frame's
///     offset, ease toward the new target offset, and re-apply. Locomotion is
///     never blocked — the player can still walk normally; we just add a small
///     fixed offset on top while in chop state.
///   • Camera rotation is NOT touched. HeadTracking owns CameraRig.localRotation;
///     a snap-turn (when enabled) rotates the PLAYER ROOT yaw once per chop entry,
///     which doesn't fight gyro tracking (gyro is relative to the rig parent).
///   • Triggers on entry/exit pulse the <see cref="VignetteOverlay"/>.
/// </summary>
[RequireComponent(typeof(SphereCollider))]
public class ChopZone : MonoBehaviour
{
    [Header("Zone shape (auto-synced to the SphereCollider)")]
    [Tooltip("Local-space center of the zone trigger on this GameObject.")]
    public Vector3 localCenter = Vector3.zero;
    [Tooltip("Radius (meters) of the activation sphere.")]
    public float radius = 0.75f;

    [Header("Anchor")]
    [Tooltip("Point the player nudges TOWARD when both conditions are met. " +
             "Place near the chop spot in the scene; usually an empty GameObject.")]
    public Transform chopAnchor;

    [Header("Refs (auto-found if blank)")]
    public GrabSystem grab;
    [Tooltip("The player rig root that HoldToWalk drives (First Person Controller).")]
    public Transform playerRig;

    [Header("Position nudge")]
    [Tooltip("Maximum distance the rig is pulled toward chopAnchor (meters).")]
    public float nudgeDistance = 0.20f;
    [Tooltip("Seconds to ease in (entry) and out (exit). Same value for both.")]
    public float duration = 0.35f;

    [Header("Optional comfort snap")]
    [Tooltip("When ON, instantly snaps the player rig's yaw toward the anchor at the " +
             "moment chop state begins — but ONLY if the current facing is off by more " +
             "than the threshold. Single-frame snap, never a gradual rotation.")]
    public bool snapTurnEnabled = false;
    [Tooltip("Snap only triggers when the player is mis-facing by more than this many " +
             "degrees. Below the threshold, no snap (avoids tiny pointless rotations).")]
    public float snapAngleThreshold = 30f;

    [Header("Vignette")]
    [Tooltip("Peak vignette alpha during entry/exit pulse (0 = none, 1 = black).")]
    [Range(0f, 1f)] public float vignettePeakAlpha = 0.35f;
    [Tooltip("Pulse duration on entry/exit (seconds).")]
    public float vignetteDuration = 0.20f;
    [Tooltip("Longer, deeper pulse used on the snap-turn moment (only when snap fires).")]
    public float snapVignetteDuration = 0.18f;
    [Range(0f, 1f)] public float snapVignettePeakAlpha = 0.55f;

    // ── runtime state ─────────────────────────────────────────────────────
    SphereCollider trigger;
    bool inZone;
    bool prevBoth;
    float t01;                      // 0 = idle, 1 = full nudge (un-eased)
    Vector3 nudgeVector;            // direction × distance, captured at entry
    Vector3 appliedOffset;          // what we added to playerRig.position last frame

    void Awake()
    {
        trigger = GetComponent<SphereCollider>();
        SyncTrigger();
    }

    void OnValidate()
    {
        if (TryGetComponent(out SphereCollider sc)) { trigger = sc; SyncTrigger(); }
    }

    void SyncTrigger()
    {
        if (trigger == null) return;
        trigger.isTrigger = true;
        trigger.center    = localCenter;
        trigger.radius    = radius;
    }

    void Start()
    {
        if (grab == null) grab = FindFirstObjectByType<GrabSystem>();
        if (playerRig == null)
        {
            var walk = FindFirstObjectByType<HoldToWalk>();
            if (walk != null) playerRig = walk.transform;
        }
        // Force the vignette singleton to spawn before anyone might pulse it mid-game.
        var _ = VignetteOverlay.Instance;
    }

    void OnTriggerEnter(Collider other) { if (IsPlayer(other)) inZone = true; }
    void OnTriggerExit (Collider other) { if (IsPlayer(other)) inZone = false; }

    bool IsPlayer(Collider c)
    {
        if (playerRig == null) return false;
        return c.transform == playerRig || c.transform.IsChildOf(playerRig);
    }

    void LateUpdate()
    {
        if (playerRig == null || grab == null) return;

        bool both = inZone && grab.HoldingKnife;

        // ── Edge: just ENTERED chop state ────────────────────────────────
        if (both && !prevBoth)
        {
            if (chopAnchor != null)
            {
                Vector3 d = chopAnchor.position - playerRig.position;
                d.y = 0f;                                              // XZ-flat
                float dist = d.magnitude;
                nudgeVector = (dist > 1e-4f)
                    ? d.normalized * Mathf.Min(nudgeDistance, dist)    // never overshoot
                    : Vector3.zero;

                if (snapTurnEnabled && dist > 1e-4f)
                {
                    float currentYaw = playerRig.eulerAngles.y;
                    float targetYaw  = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                    float delta      = Mathf.DeltaAngle(currentYaw, targetYaw);
                    if (Mathf.Abs(delta) > snapAngleThreshold)
                    {
                        playerRig.Rotate(0f, delta, 0f, Space.World);
                        if (VignetteOverlay.Instance != null)
                            VignetteOverlay.Instance.Pulse(snapVignetteDuration, snapVignettePeakAlpha);
                    }
                    else
                    {
                        PulseEntryVignette();
                    }
                }
                else
                {
                    PulseEntryVignette();
                }
            }
            else
            {
                nudgeVector = Vector3.zero;
                PulseEntryVignette();
            }
        }
        // ── Edge: just LEFT chop state ───────────────────────────────────
        else if (!both && prevBoth)
        {
            PulseEntryVignette();   // same gentle pulse on the way out
        }
        prevBoth = both;

        // ── Ease the t01 progress (input to the smoothstep) ──────────────
        float target = both ? 1f : 0f;
        float step   = duration > 1e-4f ? Time.deltaTime / duration : 1f;
        t01 = Mathf.MoveTowards(t01, target, step);
        float e = Mathf.SmoothStep(0f, 1f, t01);

        // ── Apply offset additively (after HoldToWalk's Update) ──────────
        playerRig.position    -= appliedOffset;
        appliedOffset          = nudgeVector * e;
        playerRig.position    += appliedOffset;
    }

    void PulseEntryVignette()
    {
        if (VignetteOverlay.Instance != null)
            VignetteOverlay.Instance.Pulse(vignetteDuration, vignettePeakAlpha);
    }

#if UNITY_EDITOR
    void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.2f, 0.9f, 0.4f, 0.20f);
        Gizmos.DrawSphere(transform.TransformPoint(localCenter), radius);
        Gizmos.color = new Color(0.2f, 0.9f, 0.4f, 0.8f);
        Gizmos.DrawWireSphere(transform.TransformPoint(localCenter), radius);
        if (chopAnchor != null)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(chopAnchor.position, 0.08f);
            Gizmos.DrawLine(transform.TransformPoint(localCenter), chopAnchor.position);
        }
    }
#endif
}
