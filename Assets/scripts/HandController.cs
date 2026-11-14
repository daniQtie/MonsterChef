using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Procedural hand controller for the VR cooking hand.
///
/// Two independent layers, both written in LateUpdate (after any other system):
///   1. WHOLE-HAND MOTION — Chop / Stir / Pour swings, played by interpolating
///      keyframe curves onto the VRHand ROOT (transform) so the held knife/bottle,
///      which is parented to HandAttachPoint under this root, swings along WITH the
///      hand. The curves below were authored + previewed in Blender (bake_hand_anims.py)
///      and approved there, then transcribed here as view-space rotation keyframes so
///      they play reliably on the existing scene hand (no FBX re-import / Animator
///      binding needed). Rotations are applied around the player's view axes
///      (right/up/forward) and composed onto the tuned rest pose, exactly like the
///      original chop did — that's why the chop reads as "down" regardless of the
///      hand's twisted rest orientation.
///   2. FINGER CURL — procedural fist close around the held item; rotates each finger
///      joint about curlAxis by curlPerJoint * grab. Independent of layer 1 (different
///      transforms), so a fist can hold a knife WHILE the wrist chops.
///
/// No animation clips / Animator required.
/// </summary>
public class HandController : MonoBehaviour
{
    [Tooltip("Smoothing speed for grab (fist) transition")]
    public float lerpSpeed = 12f;

    [Tooltip("How tight the fist closes when grabbing (degrees per joint).")]
    public float curlPerJoint = 60f;

    [Tooltip("Manual override curl axis. (-1,0,0) curls inward into a fist on this rig.")]
    public Vector3 curlAxis = new Vector3(0, 0, 1);

    [Tooltip("Try to auto-detect curl axis per joint from rig geometry.")]
    public bool autoDetectAxis = false;  // off by default — manual is more predictable

    [Tooltip("Where a held ingredient should snap to.")]
    public Transform handAttachPoint;

    [Header("Whole-hand motion (Blender-authored, view-space degrees)")]
    [Tooltip("Global speed multiplier for the Chop/Stir/Pour playback (1 = authored speed).")]
    public float motionSpeed = 1f;

    [Header("Stir circular orbit (position, while stirring)")]
    [Tooltip("Radius of the little circle the hand+spoon traces while stirring (meters).")]
    public float stirOrbitRadius = 0.05f;
    [Tooltip("Orbits per second while stirring.")]
    public float stirOrbitSpeed = 1.0f;
    [Tooltip("Slight downward dip added while stirring so the spoon stays in the sauce (m).")]
    public float stirDip = 0.02f;

    [Header("Debug (read-only)")]
    public float currentGrab;
    public float targetGrab;
    public string activeMotion = "(none)";

    [Header("Edit rest pose (Play mode)")]
    [Tooltip("ON in Play mode = stop pinning the hand to its captured rest rotation, so you " +
             "can drag the VRHand root with the Rotate gizmo to retune the rest pose. When " +
             "you're happy, copy the transform's rotation and paste it back in edit mode " +
             "(or ask Claude to bake it from hand_rest_pose.txt).")]
    public bool editRestPose = false;

    Quaternion restLocalRot;   // tuned rest pose (set by FixHandOrientation)
    /// <summary>Rest local rotation (before the chop/stir/pour swing offset). FirstPersonArms builds
    /// its held-item hand frames against this so the swing still moves the hand.</summary>
    public Quaternion RestLocalRotation => restLocalRot;
    Vector3    restLocalPos;   // captured rest position (for the stir orbit offset)
    float      stirOrbitAngle; // advances while the Stir motion is active
    float      stirOrbitBlend; // 0..1 ease so the orbit fades in/out, no snap

    struct JointRest
    {
        public Transform t;
        public Quaternion restRot;
        public Vector3 axis;   // local-space curl axis for this joint
    }
    readonly List<JointRest> joints = new List<JointRest>();

    // ── Whole-hand motion curves ──────────────────────────────────────────────
    // Each key is (time in seconds, rotation in degrees about view right/up/forward).
    // Transcribed 1:1 from bake_hand_anims.py (30 fps): frame N -> (N-1)/30 s.
    struct Key { public float t; public Vector3 e; public Key(float t, float x, float y, float z) { this.t = t; e = new Vector3(x, y, z); } }

    sealed class Motion
    {
        public string name;
        public Key[] keys;
        public bool loop;
        public float Duration => keys[keys.Length - 1].t;
    }

    // CHOP — SLOW-MO SLICE (~1.1s, 34 frames @ 30fps).
    // Baseline rest is slightly bent forward (+10° X) so the pose reads as leaning
    // into the board. Pure X-axis motion for a clean up-and-down slice, not a swing.
    // Transcribed from Blender bake_hand_anims.py (frame N → (N-1)/30 s).
    static readonly Motion Chop = new Motion
    {
        name = "Chop", loop = false,
        keys = new[] {
            new Key(0.000f,  10,  0,  0),   // rest — slight forward bend
            new Key(0.300f, -22,  0,  0),   // WIND-UP: knife raised straight up
            new Key(0.733f,  68,  0,  0),   // SLAM DOWN: deep slice through
            new Key(0.900f,  62,  0,  0),   // hold briefly at bottom (slow-mo bite)
            new Key(1.100f,  10,  0,  0),   // ease back to rest
        }
    };

    // STIR — the CIRCLE now comes from a position orbit (stirOrbitRadius, applied in
    // LateUpdate), so this rotation curve just keeps a steady forward dip + a small
    // synced wrist roll so the spoon leans into the direction of travel. LOOPED.
    static readonly Motion Stir = new Motion
    {
        name = "Stir", loop = true,
        keys = new[] {
            new Key(0.000f, 22,  0,  10),
            new Key(0.500f, 22,  0, -10),
            new Key(1.000f, 22,  0,  10),   // == frame 1 for a seamless loop
        }
    };

    // POUR — roll 75° about view-forward (bottle tips), hold, return upright. (30f)
    static readonly Motion Pour = new Motion
    {
        name = "Pour", loop = false,
        keys = new[] {
            new Key(0.000f,   0, 0,  0),
            new Key(0.300f, -10, 0, 75),   // tip
            new Key(0.633f, -10, 0, 75),   // hold while pouring
            new Key(0.967f,   0, 0,  0),   // return upright
        }
    };

    Motion current;
    float motionTime;

    void Awake()
    {
        restLocalRot = transform.localRotation;   // tuned rest pose (set by FixHandOrientation)
        restLocalPos = transform.localPosition;
        CaptureFingerJoints();
        EnsureAttachPoint();
    }

    // ── Public motion API (called by GrabSystem / stations) ────────────────────
    /// <summary>Play one chop swing (the whole hand + held knife pitches down then back).</summary>
    public void PlayChop() => StartMotion(Chop);

    /// <summary>Play one pour (the whole hand + held bottle tips to the side, then back).</summary>
    public void PlayPour() => StartMotion(Pour);

    /// <summary>Start/stop the LOOPING stir motion. Called every frame with `active`
    /// set to true while the player is stirring (toggle-driven by StirStation).</summary>
    public void PlayStir(bool active)
    {
        if (active) { if (current != Stir) StartMotion(Stir); }
        else if (current == Stir) StopMotion();
    }

    /// <summary>[Legacy] plays one stir cycle — kept for callers that expect it.</summary>
    public void PlayStirOnce() => StartMotion(Stir);

    void StartMotion(Motion m)
    {
        // Blend in from wherever the hand is (no snap into the stir dip).
        blendFrom = transform.localRotation * Quaternion.Inverse(restLocalRot);
        blendT = 0f;
        current = m; motionTime = 0f; activeMotion = m.name;
    }
    void StopMotion()
    {
        // Stopping a LOOP (stir) mid-swing used to snap the hand from the 22° dip straight back
        // to rest ("nabebend / pangit ang galaw after stir") — fade out from the last offset instead.
        if (current != null && current.loop)
        {
            blendFrom = transform.localRotation * Quaternion.Inverse(restLocalRot);
            blendT = 0f;
        }
        else blendT = 1f;
        current = null; activeMotion = "(none)";
    }

    // Smooth in/out between rest and a motion (fixes the snap at stir start/stop).
    Quaternion blendFrom = Quaternion.identity;
    float blendT = 1f;
    [Tooltip("Seconds to ease into / out of a looping motion (stir).")]
    public float motionBlendTime = 0.3f;

    void CaptureFingerJoints()
    {
        joints.Clear();
        var allTransforms = GetComponentsInChildren<Transform>(true);

        // Find the hand root (parent of finger bases) for the palm-up reference axis
        Transform handRoot = null;
        foreach (var t in allTransforms) if (t.name == "hand_R") { handRoot = t; break; }

        foreach (var t in allTransforms)
        {
            var n = t.name.ToLowerInvariant();
            if (!(n.EndsWith("01_r") || n.EndsWith("02_r") || n.EndsWith("03_r"))) continue;
            if (!(n.StartsWith("index") || n.StartsWith("middle") || n.StartsWith("ring")
                  || n.StartsWith("pinky") || n.StartsWith("thumb"))) continue;

            Vector3 axis = curlAxis;
            if (autoDetectAxis)
            {
                Transform childJoint = null;
                foreach (Transform c in t)
                {
                    var cn = c.name.ToLowerInvariant();
                    if (cn.EndsWith("02_r") || cn.EndsWith("03_r") || cn.EndsWith("04_r"))
                    { childJoint = c; break; }
                }
                if (childJoint != null)
                {
                    Vector3 dirLocal = t.InverseTransformDirection(
                        (childJoint.position - t.position).normalized);
                    Vector3 up = handRoot != null
                        ? t.InverseTransformDirection(handRoot.up)
                        : Vector3.up;
                    axis = Vector3.Cross(dirLocal, up).normalized;
                    if (axis.sqrMagnitude < 0.0001f)
                        axis = curlAxis;  // fall back to manual
                }
            }

            joints.Add(new JointRest
            {
                t = t,
                restRot = t.localRotation,
                axis = axis,
            });
        }
    }

    void EnsureAttachPoint()
    {
        if (handAttachPoint != null) return;
        Transform handRoot = null;
        foreach (var t in GetComponentsInChildren<Transform>(true))
            if (t.name == "hand_R") { handRoot = t; break; }
        if (handRoot == null) handRoot = transform;
        var go = new GameObject("HandAttachPoint");
        go.transform.SetParent(handRoot, false);
        go.transform.localPosition = new Vector3(0.05f, 0f, 0f);
        handAttachPoint = go.transform;
    }

    /// <summary>Set the target grab amount (0 = open hand, 1 = closed fist).</summary>
    public void SetGrab(float t) => targetGrab = Mathf.Clamp01(t);

    void LateUpdate()
    {
        // Edit-rest-pose mode: let the user drag the hand root with the Rotate gizmo.
        // Read the live rotation back into restLocalRot AND mirror to hand_rest_pose.txt
        // so it can be baked into the scene after Play stops.
        if (editRestPose)
        {
            restLocalRot = transform.localRotation;
            WriteRestPoseFile();
            // Fall through to finger-curl only; skip the whole-hand motion + rest pin.
            RunFingerCurl();
            return;
        }

        // ── Layer 1: whole-hand motion onto the root ──
        blendT = Mathf.Min(1f, blendT + Time.deltaTime / Mathf.Max(0.01f, motionBlendTime));
        float be = blendT * blendT * (3f - 2f * blendT);
        if (current != null)
        {
            motionTime += Time.deltaTime * Mathf.Max(0.01f, motionSpeed);
            float dur = current.Duration;
            float te = current.loop ? Mathf.Repeat(motionTime, dur) : motionTime;
            Quaternion off = MotionOffset(Sample(current, te));
            if (current.loop) off = Quaternion.Slerp(blendFrom, off, be);   // ease into the stir
            transform.localRotation = off * restLocalRot;
            if (!current.loop && motionTime >= dur)
            {
                transform.localRotation = restLocalRot;   // settle exactly on rest
                StopMotion();
            }
        }
        else
        {
            // ease out of a stopped loop instead of snapping to rest
            transform.localRotation = Quaternion.Slerp(blendFrom, Quaternion.identity, be) * restLocalRot;
        }

        // ── Layer 1b: circular position orbit (only while stirring) ──
        // The hand ROOT traces a small circle so the attached spoon actually swirls
        // through the sauce, rather than just twisting the wrist in place. Eases in/out.
        bool stirring = current == Stir;
        float targetOrbit = stirring ? 1f : 0f;
        stirOrbitBlend = Mathf.MoveTowards(stirOrbitBlend, targetOrbit, Time.deltaTime * 4f);
        if (stirOrbitBlend > 0.001f)
        {
            stirOrbitAngle += stirOrbitSpeed * 360f * Time.deltaTime;
            float r = stirOrbitAngle * Mathf.Deg2Rad;
            // Circle in the hand's local XZ plane, plus a small constant dip.
            Vector3 offset = new Vector3(Mathf.Cos(r) * stirOrbitRadius,
                                         -stirDip,
                                         Mathf.Sin(r) * stirOrbitRadius) * stirOrbitBlend;
            transform.localPosition = restLocalPos + offset;
        }
        else
        {
            transform.localPosition = restLocalPos;
        }

        // ── Layer 2: finger curl (independent of root rotation above) ──
        RunFingerCurl();
    }

    void RunFingerCurl()
    {
        currentGrab = Mathf.MoveTowards(currentGrab, targetGrab, lerpSpeed * Time.deltaTime);
        float curlDeg = curlPerJoint * currentGrab;
        foreach (var j in joints)
            j.t.localRotation = j.restRot * Quaternion.AngleAxis(curlDeg, j.axis);
    }

    void WriteRestPoseFile()
    {
        try
        {
            Vector3 e = transform.localEulerAngles;
            Vector3 p = transform.localPosition;
            System.IO.File.WriteAllText(
                System.IO.Path.Combine(Application.dataPath, "..", "hand_rest_pose.txt"),
                $"transform.localPosition=({p.x:F4}, {p.y:F4}, {p.z:F4})\n" +
                $"transform.localEulerAngles=({e.x:F3}, {e.y:F3}, {e.z:F3})\n");
        }
        catch { }
    }

    // Compose a view-space rotation (degrees about right/up/forward) from a keyed Euler.
    static Quaternion MotionOffset(Vector3 e) =>
        Quaternion.AngleAxis(e.z, Vector3.forward) *
        Quaternion.AngleAxis(e.y, Vector3.up) *
        Quaternion.AngleAxis(e.x, Vector3.right);

    // Smoothstep-interpolated sample of a motion's keyframes at time t (seconds).
    static Vector3 Sample(Motion m, float t)
    {
        var k = m.keys;
        if (t <= k[0].t) return k[0].e;
        if (t >= k[k.Length - 1].t) return k[k.Length - 1].e;
        for (int i = 0; i < k.Length - 1; i++)
        {
            if (t >= k[i].t && t <= k[i + 1].t)
            {
                float span = Mathf.Max(1e-4f, k[i + 1].t - k[i].t);
                float u = (t - k[i].t) / span;
                u = u * u * (3f - 2f * u);   // smoothstep ease
                return Vector3.Lerp(k[i].e, k[i + 1].e, u);
            }
        }
        return k[k.Length - 1].e;
    }
}
