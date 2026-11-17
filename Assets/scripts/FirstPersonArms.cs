using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Two realistic first-person arms (Mixamo "Remy", cut to arms only by
/// Assets/Editor/BuildFirstPersonArms.cs) driven by 2-bone IK.
///
/// RIGHT arm: the existing VRHand stays the gameplay "target" — HandController still plays
/// Chop/Stir/Pour on it and held tools stay parented to its HandAttachPoint. This script only
/// makes the visible Remy hand FOLLOW that target (wrist at VRHand origin, palm/finger frame
/// copied from the old hand so every baked grip pose still lines up) and solves the elbow.
/// Finger curl mirrors HandController.currentGrab.
///
/// LEFT arm: visual + support only (never grabs). Rests in an idle pose, and moves to a
/// "support" pose (palm down on the board) while the right hand holds the knife.
///
/// Runs late (after HandController / StirCameraLock / AdoboServeToHand) so it reads final poses.
/// </summary>
[DefaultExecutionOrder(200)]
public class FirstPersonArms : MonoBehaviour
{
    [Header("Refs (wired by BuildFirstPersonArms.cs)")]
    public Transform cameraRig;          // shoulders + left targets are expressed in this space
    public Transform rightTarget;        // VRHand
    public HandController rightHandController;
    public GrabSystem grab;

    [Header("Old-hand frame in VRHand space (baked from the old mesh)")]
    public Vector3 oldFingerDirLocal = new Vector3(0.02f, 0.01f, 0.09f);   // wrist -> middle knuckle
    public Vector3 oldSideDirLocal   = new Vector3(0.01f, 0.06f, 0.01f);   // pinky knuckle -> index knuckle

    [Header("Shoulders (camera-rig space)")]
    public Vector3 rightShoulder = new Vector3(0.17f, -0.22f, -0.06f);
    public Vector3 leftShoulder  = new Vector3(-0.17f, -0.22f, -0.06f);
    [Tooltip("Direction the elbow bends toward (camera-rig space). Mirrored for the left arm.")]
    public Vector3 rightElbowHint = new Vector3(0.6f, -1f, -0.2f);

    [Header("Left hand poses (camera-rig space)")]
    public Vector3 leftIdlePos = new Vector3(-0.22f, -0.30f, 0.40f);
    public Vector3 leftIdleFingerDir = new Vector3(0.2f, 0.1f, 1f);
    public Vector3 leftIdleSideDir   = new Vector3(0.1f, 1f, 0f);
    [Range(0f, 1f)] public float leftIdleCurl = 0.35f;
    [Space]
    // While chopping the camera is locked looking DOWN at the board (ChopPovAnchor, ~1 m away —
    // out of arm's reach), so the support hand hovers palm-down in the lower-left of the view.
    public Vector3 leftSupportPos = new Vector3(-0.15f, -0.20f, 0.42f);
    public Vector3 leftSupportFingerDir = new Vector3(0.35f, -0.45f, 1f);
    public Vector3 leftSupportSideDir   = new Vector3(1f, 0.2f, 0f);
    [Range(0f, 1f)] public float leftSupportCurl = 0.15f;
    public float leftBlendSpeed = 4f;
    [Tooltip("ON = left hand switches to the support pose while the knife is held.")]
    public bool supportWhileChopping = true;
    [Tooltip("ON = left hand steadies the pan (support pose) while the sandok is held.")]
    public bool supportWhileStirring = true;
    [Tooltip("ON = hide the short sleeves while the knife is held. The chop close-up POV leans over the board so the sleeve rims sit at the camera near-plane and show up as black shards in the bottom corners.")]
    public bool hideSleevesWhileChopping = false;   // hiding them exposed the open upper-arm skin end — the shoulder drop below is the fix
    readonly List<Renderer> sleeves = new List<Renderer>();
    [Tooltip("While the knife is held, move the shoulders this far DOWN / BACK (m, yaw frame) so the upper arm leaves the pitched-down chop close-up view (otherwise its open end shows in the bottom corners).")]
    public float chopShoulderDrop = 0.10f, chopShoulderBack = 0.08f;
    float chopShoulderW;

    [Tooltip("Shoulders follow only the head's yaw (not pitch) — keeps the arms natural when looking down into the pan / at the board.")]
    public bool uprightShoulders = true;

    [Header("Fingers")]
    public float curlPerJoint = 60f;
    [Tooltip("Degrees the thumb swings ACROSS the palm at full grip (closes the thumb over the item).")]
    public float thumbOppose = 45f;
    [Tooltip("Thumb joint curl relative to the fingers.")]
    public float thumbCurlScale = 0.75f;
    [Range(0f, 1f)] public float forearmTwistShare = 0.5f;

    [System.Serializable]
    public class ToolGrip
    {
        public bool enabled = true;
        [Tooltip("Wrist position in VRHand-local space while this tool is held.")]
        public Vector3 wristLocal;
        [Tooltip("Wrist -> middle knuckle direction (VRHand-local).")]
        public Vector3 fingerLocal = Vector3.forward;
        [Tooltip("Pinky -> index direction (VRHand-local) — the handle runs along this.")]
        public Vector3 sideLocal = Vector3.up;
        [Range(0f, 1f)] public float curl = 0.85f;
    }

    [Header("Tool grips (hand wraps the handle; computed from each tool's geometry)")]
    public ToolGrip knifeGrip = new ToolGrip
    {
        wristLocal = new Vector3(-0.0206f, 0.0711f, 0.0406f),
        fingerLocal = new Vector3(0.0979f, -0.9540f, 0.2832f),
        sideLocal = new Vector3(0.2061f, 0.2978f, 0.9321f),
        curl = 1f,
    };
    public ToolGrip spoonGrip = new ToolGrip
    {
        wristLocal = new Vector3(-0.0502f, 0.0636f, 0.0850f),
        fingerLocal = new Vector3(0.7735f, -0.5338f, 0.3417f),
        sideLocal = new Vector3(-0.1396f, 0.3823f, 0.9134f),
        curl = 1f,
    };
    public float gripBlendSpeed = 6f;

    [Header("Hand-washing (driven by SafetyMonitor at the sink)")]
    [Tooltip("0 = normal arms, 1 = both hands in the basin rubbing together. Set by SafetyMonitor.")]
    [HideInInspector] public float washWeight;
    [HideInInspector] public Vector3 washCenter;          // world point: middle of the basin water
    public float washRubSpeed = 8f;
    public float washCurl = 0.2f;

    [Header("Held-item fitting (ingredients, plate, dish, pan)")]
    [Tooltip("ON = every held ingredient / the served dish is placed INTO the realistic palm and the " +
             "fingers wrap it (the per-item heldLocalPos/Euler were tuned for the old white hand).")]
    public bool fitHeldItems = true;
    [Tooltip("Palm-up 'tray' hold (plate, cooked dish, whole chicken, meat cuts): wrist offset below the VRHand (m).")]
    public float trayDrop = 0.03f;
    [Tooltip("Tray hold: finger direction yaw toward the view centre (deg).")]
    public float trayYaw = -25f;
    [Tooltip("Tray hold: fingers tipped down (deg).")]
    public float trayPitch = 8f;
    [Range(0f, 1f)] public float trayCurl = 0.15f;
    [Tooltip("Tray hold: how high above the palm the item sits, in palm lengths (clears the thumb).")]
    public float trayLift = 0.5f;
    [Range(0f, 1f)] public float handleCurl = 1f;

    KnifeGrabbable knife;
    SpoonGrabbable spoon;
    [Tooltip("Wrap hold ('handshake': palm toward the view centre, thumb up): finger yaw / downward pitch (deg).")]
    public float wrapYaw = -15f;
    public float wrapPitch = 20f;

    float knifeW, spoonW, trayW, handleW, wrapW, fitW;
    float fitCurl;

    // ── runtime ───────────────────────────────────────────────────────
    class Arm
    {
        public Transform upper, lower, hand;
        public Quaternion upperRest, lowerRest, handRest;
        public Quaternion frameInHand;          // hand-bone-local finger/side frame
        public float lenUpper, lenLower;
        public float palmLen;                   // wrist -> middle knuckle (world m)
        public readonly List<Transform> joints = new List<Transform>();
        public readonly List<Quaternion> jointRest = new List<Quaternion>();
        public readonly List<Vector3> jointAxis = new List<Vector3>();
        public readonly List<int> jointFinger = new List<int>();     // 0 Thumb … 4 Pinky
        public int thumbJoints;                 // first N entries of joints are the thumb
        public Vector3 thumbOpposeAxis = Vector3.forward;   // thumb1-local axis that swings the thumb across the palm
        public bool ok;
    }

    Arm right, left;
    float leftBlend;   // 0 idle, 1 support

    static readonly string[] Fingers = { "Thumb", "Index", "Middle", "Ring", "Pinky" };

    void Awake()
    {
        if (cameraRig == null) cameraRig = transform.parent;
        if (grab == null) grab = FindFirstObjectByType<GrabSystem>();
        knife = FindFirstObjectByType<KnifeGrabbable>();
        spoon = FindFirstObjectByType<SpoonGrabbable>();
        right = BuildArm("Right");
        left = BuildArm("Left");
        foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if (r.name.EndsWith("_Shirt")) sleeves.Add(r);
    }

    void UpdateSleeves()
    {
        bool knifeHeld = grab != null && grab.HoldingKnife;
        chopShoulderW = Mathf.MoveTowards(chopShoulderW, knifeHeld ? 1f : 0f, Time.deltaTime * 4f);
        bool hide = hideSleevesWhileChopping && knifeHeld;
        for (int i = 0; i < sleeves.Count; i++)
            if (sleeves[i] != null && sleeves[i].enabled == hide) sleeves[i].enabled = !hide;
    }

    Transform Bone(string n)
    {
        foreach (var t in GetComponentsInChildren<Transform>(true))
            if (t.name == "mixamorig:" + n) return t;
        return null;
    }

    static Quaternion Frame(Vector3 finger, Vector3 side)
    {
        if (finger.sqrMagnitude < 1e-8f) finger = Vector3.forward;
        side = Vector3.ProjectOnPlane(side, finger.normalized);
        if (side.sqrMagnitude < 1e-8f) side = Vector3.up;
        return Quaternion.LookRotation(finger.normalized, side.normalized);
    }

    Arm BuildArm(string s)
    {
        var a = new Arm
        {
            upper = Bone(s + "Arm"), lower = Bone(s + "ForeArm"), hand = Bone(s + "Hand")
        };
        var mid1 = Bone(s + "HandMiddle1"); var idx1 = Bone(s + "HandIndex1"); var pin1 = Bone(s + "HandPinky1");
        if (a.upper == null || a.lower == null || a.hand == null || mid1 == null || idx1 == null || pin1 == null)
        {
            Debug.LogWarning($"[FirstPersonArms] Missing {s} bones — arm disabled.");
            return a;
        }
        a.upperRest = a.upper.localRotation; a.lowerRest = a.lower.localRotation; a.handRest = a.hand.localRotation;
        a.lenUpper = Vector3.Distance(a.upper.position, a.lower.position);
        a.lenLower = Vector3.Distance(a.lower.position, a.hand.position);

        Vector3 F = mid1.position - a.hand.position;
        Vector3 S = idx1.position - pin1.position;
        a.palmLen = F.magnitude;
        a.frameInHand = Quaternion.Inverse(a.hand.rotation) * Frame(F, S);

        // Palm-inside normal (right: F x S, left: S x F) — used to auto-detect each joint's curl axis.
        Vector3 n = (s == "Right" ? Vector3.Cross(F, S) : Vector3.Cross(S, F)).normalized;
        for (int fi = 0; fi < Fingers.Length; fi++)
        {
            string f = Fingers[fi];
            var tip = Bone(s + "Hand" + f + "4");
            for (int i = 1; i <= 3; i++)
            {
                var j = Bone(s + "Hand" + f + i);
                if (j == null) continue;
                Transform probe = tip != null ? tip : j;
                Quaternion rest = j.localRotation;
                Vector3 p0 = probe.position, best = Vector3.right; float bestScore = float.MinValue;
                foreach (var ax in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back })
                {
                    j.localRotation = rest * Quaternion.AngleAxis(30f, ax);
                    float sc = Vector3.Dot(probe.position - p0, n);
                    if (sc > bestScore) { bestScore = sc; best = ax; }
                }
                j.localRotation = rest;
                a.joints.Add(j); a.jointRest.Add(rest); a.jointAxis.Add(best); a.jointFinger.Add(fi);
                if (f == "Thumb") a.thumbJoints++;
            }
        }
        // Thumb opposition: the thumb-base axis that brings the thumb tip closest to the middle
        // finger (closing the thumb OVER the held item instead of sticking out).
        var th1 = Bone(s + "HandThumb1"); var thTip = Bone(s + "HandThumb4") ?? Bone(s + "HandThumb3");
        var mid2 = Bone(s + "HandMiddle2");
        if (th1 != null && thTip != null && mid2 != null)
        {
            Quaternion rest = th1.localRotation; float bestD = float.MaxValue;
            foreach (var ax in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back })
            {
                th1.localRotation = rest * Quaternion.AngleAxis(35f, ax);
                float dd = Vector3.Distance(thTip.position, mid2.position);
                if (dd < bestD) { bestD = dd; a.thumbOpposeAxis = ax; }
            }
            th1.localRotation = rest;
        }
        a.ok = true;
        return a;
    }

    [Header("Body frame (no arm spin when looking up)")]
    [Tooltip("The hands follow the head's pitch only within this range (deg, + = looking down). " +
             "Looking further UP than the min no longer drags the hands/elbows up and behind " +
             "the shoulders (that made the arms spin / fold).")]
    public float handPitchMin = -5f, handPitchMax = 75f;
    [Tooltip("Arm reach used before the target is pulled in (fraction of upper+lower arm). Keeps the " +
             "held knife/tool IN the hand instead of floating ahead of an out-of-reach wrist.")]
    [Range(0.8f, 1f)] public float maxReach = 0.96f;
    Quaternion bodyRot = Quaternion.identity, yawRot = Quaternion.identity;

    void ComputeBodyFrames()
    {
        Vector3 f = cameraRig.forward;
        Vector3 flat = new Vector3(f.x, 0f, f.z);
        if (flat.sqrMagnitude < 0.04f)
        {   // looking almost straight up/down: use the rig's up to find the facing direction
            Vector3 u = cameraRig.up; flat = new Vector3(u.x, 0f, u.z) * (f.y > 0f ? -1f : 1f);
        }
        if (flat.sqrMagnitude < 1e-6f) flat = Vector3.forward;
        yawRot = Quaternion.LookRotation(flat.normalized, Vector3.up);
        float pitch = Mathf.Asin(Mathf.Clamp(-f.y, -1f, 1f)) * Mathf.Rad2Deg;   // + = looking down
        bodyRot = yawRot * Quaternion.Euler(Mathf.Clamp(pitch, handPitchMin, handPitchMax), 0f, 0f);
    }

    /// Re-express a rig-attached pose in the clamped body frame (identical while looking ahead/down;
    /// stops the hands following the gaze UP).
    Vector3 BodyPoint(Vector3 world) => cameraRig.position + bodyRot * (Quaternion.Inverse(cameraRig.rotation) * (world - cameraRig.position));
    Quaternion BodyRot(Quaternion world) => bodyRot * (Quaternion.Inverse(cameraRig.rotation) * world);

    /// Pull a too-far target back inside the arm's reach. Returns the applied shift.
    Vector3 ClampReach(Arm a, Vector3 shoulder, ref Vector3 target)
    {
        float max = (a.lenUpper + a.lenLower) * maxReach;
        Vector3 d = target - shoulder;
        if (d.magnitude <= max) return Vector3.zero;
        Vector3 nt = shoulder + d.normalized * max;
        Vector3 shift = nt - target;
        target = nt;
        return shift;
    }

    void LateUpdate()
    {
        if (cameraRig == null) return;
        UpdateSleeves();
        ComputeBodyFrames();

        // RIGHT: follow the VRHand target exactly (wrist at its origin, old-hand frame).
        if (right.ok && rightTarget != null)
        {
            // Hands don't follow the gaze up (no spinning/folding arms when looking at the ceiling).
            // Only for the free rig-attached hand: POV locks / washing set their own poses.
            if (washWeight <= 0f)
                rightTarget.SetPositionAndRotation(BodyPoint(rightTarget.position), BodyRot(rightTarget.rotation));
            KnifeOverCutLine();

            // What is in the hand? (prep level: knife / sandok are plain ingredients named so)
            var ing = grab != null ? grab.HeldIngredient : null;
            bool prepKnife = ing != null && ing.ingredientName == "Knife";
            bool prepSpoon = ing != null && ing.ingredientName == "Sandok";
            // GrabSystem is the authority on what is held (the knife's own heldBySystem flag can
            // drop between the chicken and garlic Cut steps → open hand, knife floating).
            bool hasKnife = ((grab != null && grab.HoldingKnife) || (knife != null && knife.heldBySystem) || prepKnife) && knifeGrip.enabled;
            bool hasSpoon = ((grab != null && grab.HoldingSpoon) || (spoon != null && spoon.heldBySystem) || prepSpoon) && spoonGrip.enabled;

            Transform held = null; Quaternion restRot = Quaternion.identity;
            IngredientInteractable.HandGrip kind = IngredientInteractable.HandGrip.None;
            if (fitHeldItems)
            {
                if (ing != null && !prepKnife && !prepSpoon && !ing.editPose && ing.handGrip != IngredientInteractable.HandGrip.None)
                {
                    held = ing.transform; restRot = ing.HomeRotation; kind = ing.handGrip;
                    if (kind == IngredientInteractable.HandGrip.Handle && !ing.hasHandle) kind = IngredientInteractable.HandGrip.Auto;
                }
                else if (AdoboServeToHand.HeldDish != null)
                {
                    held = AdoboServeToHand.HeldDish; restRot = AdoboServeToHand.DishRestRotation;
                    kind = IngredientInteractable.HandGrip.Tray;
                }
            }
            Vector3 dims = Vector3.zero, center = Vector3.zero;
            if (held != null)
            {
                LocalBounds(held, out center, out dims);
                if (kind == IngredientInteractable.HandGrip.Auto) kind = Classify(dims);
            }

            float step = Time.deltaTime * gripBlendSpeed;
            knifeW = Mathf.MoveTowards(knifeW, hasKnife ? 1f : 0f, step);
            spoonW = Mathf.MoveTowards(spoonW, hasSpoon ? 1f : 0f, step);
            trayW = Mathf.MoveTowards(trayW, kind == IngredientInteractable.HandGrip.Tray ? 1f : 0f, step);
            bool vHandle = kind == IngredientInteractable.HandGrip.Handle && ing != null && ing.handleVertical;
            handleW = Mathf.MoveTowards(handleW, kind == IngredientInteractable.HandGrip.Handle && !vHandle ? 1f : 0f, step);
            wrapW = Mathf.MoveTowards(wrapW, kind == IngredientInteractable.HandGrip.Wrap || vHandle ? 1f : 0f, step);
            fitW = Mathf.MoveTowards(fitW, held != null ? 1f : 0f, step);
            if (held != null) fitCurl = GripCurl(kind, dims);

            Vector3 pos = Vector3.zero;
            Quaternion frame = Frame(oldFingerDirLocal, oldSideDirLocal);
            float g = rightHandController != null ? rightHandController.currentGrab : 0f;
            ApplyGrip(knifeGrip, knifeW, ref pos, ref frame, ref g);
            ApplyGrip(spoonGrip, spoonW, ref pos, ref frame, ref g);
            ApplyGrip(knifeGrip, handleW, ref pos, ref frame, ref g);   // pan handle: same fist as the knife
            ApplyTray(trayW, ref pos, ref frame);
            ApplyWorldFrame(wrapW, wrapYaw, wrapPitch, false, 0f, ref pos, ref frame);
            if (fitW > 0f) g = Mathf.Lerp(g, fitCurl, Mathf.SmoothStep(0f, 1f, fitW));

            Vector3 tgt = rightTarget.TransformPoint(pos);
            Quaternion rot = rightTarget.rotation * frame * Quaternion.Inverse(right.frameInHand);

            // ── MANUAL pose (Hand Pose Editor / HandPoseLibrary) on top of the auto grip ──
            ResolveManualPose(ing, prepKnife, prepSpoon);
            var mp = ManualPose;
            if (mp != null && mp.overrideHand)
            {
                Quaternion hf = rot * right.frameInHand;                   // palm frame (F fwd, S up)
                tgt += hf * mp.handPos;
                rot = hf * Quaternion.Euler(mp.handEuler) * Quaternion.Inverse(right.frameInHand);
            }
            LastCurl = g;
            BlendWash(right, true, ref tgt, ref rot, ref g);
            Vector3 rs = WashShoulder(cameraRig.TransformPoint(rightShoulder), true);
            // Out of reach → move the VRHand itself in, so the knife/sandok (its children) stay in the hand.
            Vector3 shiftR = ClampReach(right, rs, ref tgt);
            if (shiftR != Vector3.zero) rightTarget.position += shiftR;
            Solve(right, rs, tgt, rot, yawRot * rightElbowHint);   // elbow hint in the BODY frame (not the pitched head)
            if (mp != null && mp.overrideFingers && washWeight <= 0f) CurlManual(right, mp);
            else Curl(right, g);

            if (held != null) FitIntoPalm(held, ing, kind, restRot, center, dims);
            if (mp != null && mp.overrideItem && !PoseIsTool && PoseItem != null && washWeight <= 0f)
            {
                Quaternion hf = right.hand.rotation * right.frameInHand;
                PoseItem.SetPositionAndRotation(right.hand.position + hf * mp.itemPos, hf * Quaternion.Euler(mp.itemEuler));
            }
        }

        // LEFT: idle <-> support blend.
        if (left.ok)
        {
            bool support = grab != null &&
                           ((supportWhileChopping && grab.HoldingKnife) || (supportWhileStirring && grab.HoldingSpoon));
            leftBlend = Mathf.MoveTowards(leftBlend, support ? 1f : 0f, Time.deltaTime * leftBlendSpeed);
            float e = Mathf.SmoothStep(0f, 1f, leftBlend);
            Vector3 pos = Vector3.Lerp(leftIdlePos, leftSupportPos, e);
            Quaternion fr = Quaternion.Slerp(Frame(leftIdleFingerDir, leftIdleSideDir),
                                             Frame(leftSupportFingerDir, leftSupportSideDir), e);
            Vector3 hint = new Vector3(-rightElbowHint.x, rightElbowHint.y, rightElbowHint.z);
            Vector3 tgt = BodyPoint(cameraRig.TransformPoint(pos));
            Quaternion rot = BodyRot(cameraRig.rotation * fr) * Quaternion.Inverse(left.frameInHand);
            float c = Mathf.Lerp(leftIdleCurl, leftSupportCurl, e);

            // World-anchored left hand: holds the PAN HANDLE while stirring, and rests on the
            // ingredient on the cutting board (claw grip) while the knife is held.
            if (LeftWorldTarget(out Vector3 wPos, out Quaternion wRot, out float wCurl))
            {
                leftWorldPos = wPos; leftWorldRot = wRot; leftWorldCurl = wCurl;
                leftWorldW = Mathf.MoveTowards(leftWorldW, 1f, Time.deltaTime * leftBlendSpeed);
            }
            else leftWorldW = Mathf.MoveTowards(leftWorldW, 0f, Time.deltaTime * leftBlendSpeed);
            if (leftWorldW > 0f)
            {
                float we = Mathf.SmoothStep(0f, 1f, leftWorldW);
                tgt = Vector3.Lerp(tgt, leftWorldPos, we);
                rot = Quaternion.Slerp(rot, leftWorldRot, we);
                c = Mathf.Lerp(c, leftWorldCurl, we);
            }
            BlendWash(left, false, ref tgt, ref rot, ref c);
            Vector3 ls = WashShoulder(cameraRig.TransformPoint(leftShoulder), false);
            ClampReach(left, ls, ref tgt);
            Solve(left, ls, tgt, rot, yawRot * hint);
            Curl(left, c);
        }
    }

    /// <summary>
    /// Hand-washing pose: both wrists just above the basin water, fingers forward-down,
    /// palms facing each other (thumbs up), rubbing back and forth in opposite phase.
    /// </summary>
    /// <summary>
    /// While washing, the shoulders "lean over the sink" (move towards the basin) so the
    /// 0.56 m arms can actually reach the water instead of stretching.
    /// </summary>
    Vector3 WashShoulder(Vector3 shoulder, bool isRight)
    {
        // Shoulders follow the head's YAW only, never its pitch/roll. Looking down (stir / chop
        // POV locks ~37°, looking into the pan) used to swing the rig-space shoulders forward-up
        // in front of the face → giant upper arm in view + bent/stretched arm while stirring.
        if (uprightShoulders)
        {
            Vector3 f = cameraRig.forward; f.y = 0f;
            if (f.sqrMagnitude < 1e-4f) f = Vector3.forward;
            Quaternion yaw = Quaternion.LookRotation(f.normalized, Vector3.up);
            Vector3 local = isRight ? rightShoulder : leftShoulder;
            shoulder = cameraRig.position + yaw * local;
            if (chopShoulderW > 0f)
            {
                float w = Mathf.SmoothStep(0f, 1f, chopShoulderW);
                shoulder += yaw * new Vector3(0f, -chopShoulderDrop, -chopShoulderBack) * w;
            }
        }
        if (washWeight <= 0f) return shoulder;
        Vector3 F = cameraRig.forward; F.y = 0f;
        if (F.sqrMagnitude < 1e-4f) F = Vector3.forward;
        F.Normalize();
        Vector3 R = Vector3.Cross(Vector3.up, F);
        // Upright shoulders relative to the (pitched-down) wash camera: just below + slightly behind
        // the eyes, ignoring the camera pitch — so they stay outside the view (no floating sleeves)
        // while the wash camera is close enough to the basin for the 0.56 m arms to reach.
        Vector3 lean = cameraRig.position - Vector3.up * 0.25f - F * 0.15f + R * (isRight ? 0.17f : -0.17f);
        return Vector3.Lerp(shoulder, lean, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(washWeight)));
    }

    void BlendWash(Arm a, bool isRight, ref Vector3 pos, ref Quaternion rot, ref float curl)
    {
        if (washWeight <= 0f) return;
        Vector3 F = cameraRig.forward; F.y = 0f;
        if (F.sqrMagnitude < 1e-4f) F = Vector3.forward;
        F.Normalize();
        Vector3 R = Vector3.Cross(Vector3.up, F);
        float s = isRight ? 1f : -1f;
        float t = Time.time * washRubSpeed;
        float rub = Mathf.Sin(t), bob = Mathf.Cos(t * 0.5f);
        Vector3 p = washCenter
                  + R * s * (0.065f + 0.012f * rub)
                  + F * (-0.07f + 0.035f * rub * s)
                  + Vector3.up * (0.025f + 0.012f * bob);   // palms just at the water surface
        Vector3 finger = (F * 0.85f - Vector3.up * 0.45f - R * s * 0.12f).normalized;
        Quaternion r = Frame(finger, Vector3.up) * Quaternion.Inverse(a.frameInHand);
        float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(washWeight));
        pos = Vector3.Lerp(pos, p, e);
        rot = Quaternion.Slerp(rot, r, e);
        curl = Mathf.Lerp(curl, washCurl, e);
    }

    // ───────────────────── left hand on the world ─────────────────────

    [Header("Left hand on the pan handle / on the ingredient being cut")]
    public bool leftHoldsPanWhileStirring = true;
    public bool leftHoldsIngredientWhileCutting = true;
    [Tooltip("Small food (garlic/onion): how far LEFT of it the left palm rests, in palm lengths (0.45 = fingertips on it).")]
    public float smallHoldGap = 0.45f;
    [Tooltip("Small food: pull the left hand back toward the player by this many palm lengths.")]
    public float smallHoldBack = 0f;
    [Range(0f, 1f)] public float leftHandleCurl = 0.8f;
    [Range(0f, 1f)] public float leftClawCurl = 0.55f;
    float leftWorldW, leftWorldCurl;
    Vector3 leftWorldPos; Quaternion leftWorldRot = Quaternion.identity;
    IngredientInteractable panCache; CuttingStation cuttingCache; bool cachesSearched;

    bool LeftWorldTarget(out Vector3 pos, out Quaternion rot, out float curl)
    {
        pos = Vector3.zero; rot = Quaternion.identity; curl = 0f;
        if (grab == null || !left.ok) return false;
        if (!cachesSearched || (panCache == null && cuttingCache == null))
        {
            cachesSearched = true;
            foreach (var ii in FindObjectsByType<IngredientInteractable>(FindObjectsSortMode.None))
                if (ii.hasHandle && ii.ingredientName == "Pan") { panCache = ii; break; }
            cuttingCache = FindFirstObjectByType<CuttingStation>();
        }
        float pl = left.palmLen;

        // ── Stirring: grip the pan handle (palm on top, fingers wrapping it) ──
        if (leftHoldsPanWhileStirring && grab.HoldingSpoon && panCache != null && panCache.isActiveAndEnabled && !panCache.heldBySystem)
        {
            var t = panCache.transform;
            Vector3 grip = t.position + t.rotation * panCache.handlePoint;
            Vector3 toEnd = (t.rotation * panCache.handleAxis).normalized;     // toward the handle end
            Vector3 S = Vector3.ProjectOnPlane(-toEnd, Vector3.up).normalized; // pinky -> index: toward the pan
            if (S.sqrMagnitude < 1e-4f) return false;
            Vector3 N = Vector3.down;                                          // palm on top of the handle
            Vector3 F = Vector3.Cross(N, S);                                  // left hand: N = S x F
            pos = grip + Vector3.up * 0.025f - F * (pl * 0.55f);
            rot = Frame(F, S) * Quaternion.Inverse(left.frameInHand);
            curl = leftHandleCurl;
            return true;
        }

        // ── Cutting: rest on the ingredient on the board (claw grip, away from the knife) ──
        bool knifeHeld = grab.HoldingKnife || grab.HeldIngredientName == "Knife";
        if (leftHoldsIngredientWhileCutting && knifeHeld && cuttingCache != null && cuttingCache.Placed != null)
        {
            var ing = cuttingCache.Placed;
            bool has = false; Bounds b = new Bounds(ing.transform.position, Vector3.zero);
            // Measure only the WHOLE (uncut) mesh — the cut pieces are children too and fly off to
            // the plate on the right, which dragged the left hand over to the knife (crossed arms).
            var whole = ing.GetComponent<SlicedIngredient>()?.wholeRenderer;
            if (whole != null && whole.enabled) { b = whole.bounds; has = true; }
            else
                foreach (var r in ing.GetComponentsInChildren<Renderer>(false))
                {
                    if (!r.enabled || r.name == "CutCap") continue;
                    if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds);
                }
            if (!has) return false;
            Vector3 f = cameraRig.forward; f.y = 0f;
            if (f.sqrMagnitude < 1e-4f) f = Vector3.forward;
            f.Normalize();
            Vector3 leftDir = -Vector3.Cross(Vector3.up, f);
            Vector3 F = Quaternion.AngleAxis(20f, Vector3.up) * f;           // fingers forward, slightly inward
            Vector3 N = Vector3.down;                                         // palm down on the food
            Vector3 S = Vector3.Cross(F, N);                                  // left hand: N = S x F
            // On the far-LEFT part of the food (away from the knife), so the forearm comes in from
            // the lower-left instead of across the middle of the view. Small things (garlic):
            // fingertips steady it from the LEFT SIDE so the hand doesn't cover it.
            float big = Mathf.Max(b.extents.x, b.extents.z);
            bool small = big < 0.06f;
            Vector3 palm = small
                ? new Vector3(b.center.x, b.max.y + 0.01f, b.center.z) + leftDir * (big + pl * smallHoldGap) - f * (pl * smallHoldBack)
                : new Vector3(b.center.x, b.max.y + 0.012f, b.center.z) + leftDir * (big * 0.6f) - f * (Mathf.Min(b.extents.x, b.extents.z) * 0.3f);
            // Never let the hand drift onto/over the cut line (the knife moves left every chop and
            // used to reach the hand → crossed arms from chop 3): keep the palm a safe gap on the
            // REMAINING side of the next cut, sliding toward the left end as the food shortens.
            var si = ing.GetComponent<SlicedIngredient>();
            if (si != null && si.NextCutWorld(out Vector3 cutP, out Vector3 cutN))
            {
                cutN.y = 0f;
                if (cutN.sqrMagnitude > 1e-4f)
                {
                    cutN.Normalize();
                    float gap = Mathf.Max(0.07f, pl * 0.75f);
                    float along = Vector3.Dot(palm - cutP, cutN);       // + = on the side being cut off
                    if (along > -gap) palm -= cutN * (along + gap);
                }
            }
            pos = palm - F * (pl * 0.55f) + Vector3.up * 0.02f;
            rot = Frame(F, S) * Quaternion.Inverse(left.frameInHand);
            curl = leftClawCurl;
            return true;
        }
        return false;
    }

    [Header("Knife over the cut line")]
    [Tooltip("While chopping, move the knife hand so the blade sits right above where the next slice happens.")]
    public bool knifeOverCutLine = true;
    public float knifeHover = 0.07f;
    [Tooltip("Slide the knife back toward the handle by this much (m) so the food is cut by the front part of the blade and the hand sits further from it. 0 = blade centre on the cut (Adobo).")]
    public float knifeCutTowardTip = 0f;
    float knifeLineW; Vector3 knifeLineOffset;
    Vector3 bladeLocal; bool bladeCaptured;

    /// Moves the VRHand (gameplay target; the knife is parented under it) so the knife blade
    /// hovers over the next cut line. HandController's chop swing then brings it down onto it.
    void KnifeOverCutLine()
    {
        bool active = false; Vector3 want = Vector3.zero;
        if (grab == null || !grab.HoldingKnife) bladeCaptured = false;
        if (knifeOverCutLine && grab != null && grab.HoldingKnife && knife != null && rightTarget != null)
        {
            if (cuttingCache == null) cuttingCache = FindFirstObjectByType<CuttingStation>();
            var placed = cuttingCache != null ? cuttingCache.Placed : null;
            var si = placed != null ? placed.GetComponent<SlicedIngredient>() : null;
            var kr = knife.GetComponentInChildren<Renderer>();
            if (si != null && kr != null && si.NextCutWorld(out Vector3 p, out Vector3 n))
            {
                // Knife geometry in VRHand space (captured once): blade axis (handle -> tip),
                // blade thickness axis, blade centre.
                if (!bladeCaptured) CaptureBlade(kr);
                // Blade lies IN the cut plane, horizontal, pointing away from the right hand;
                // its flat faces the cut normal → edge down onto the cut line.
                Vector3 bladeW = Vector3.Cross(Vector3.up, n).normalized;
                if (Vector3.Dot(bladeW, cameraRig.right) > 0f) bladeW = -bladeW;   // tip toward the left/centre
                Vector3 f = cameraRig.forward; f.y = 0f;
                if (Vector3.Dot(bladeW, f) < -0.2f) bladeW = -bladeW;               // never at the player
                Quaternion q = MapAxes(bladeAxisL, bladeW, bladeFlatL, n);
                // keep HandController's chop swing on top: final = (P·O·P⁻¹)·q
                Quaternion restWorld = rightTarget.rotation;
                if (rightHandController != null && rightTarget.parent != null)
                    restWorld = BodyRot(rightTarget.parent.rotation * rightHandController.RestLocalRotation);
                Quaternion swing = rightTarget.rotation * Quaternion.Inverse(restWorld);
                knifeLineRot = swing * q;
                want = p + Vector3.up * knifeHover - q * Vector3.Scale(bladeLocal, rightTarget.lossyScale) - bladeW * knifeCutTowardTip;
                active = true;
            }
        }
        knifeLineW = Mathf.MoveTowards(knifeLineW, active ? 1f : 0f, Time.deltaTime * 3f);
        if (active) knifeLineOffset = want - rightTarget.position;
        if (knifeLineW > 0f)
        {
            float e = Mathf.SmoothStep(0f, 1f, knifeLineW);
            rightTarget.SetPositionAndRotation(rightTarget.position + knifeLineOffset * e,
                                               Quaternion.Slerp(rightTarget.rotation, knifeLineRot, e));
        }
    }

    Vector3 bladeAxisL = Vector3.forward, bladeFlatL = Vector3.right;
    Quaternion knifeLineRot = Quaternion.identity;

    void CaptureBlade(Renderer kr)
    {
        bladeCaptured = true;
        bladeLocal = rightTarget.InverseTransformPoint(kr.bounds.center);
        var mf = kr.GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return;
        Vector3 sz = Vector3.Scale(mf.sharedMesh.bounds.size, kr.transform.lossyScale);
        int a = 0, c = 0;
        for (int i = 1; i < 3; i++) { if (sz[i] > sz[a]) a = i; if (sz[i] < sz[c]) c = i; }
        Vector3 la = Vector3.zero; la[a] = 1f; Vector3 lc = Vector3.zero; lc[c] = 1f;
        bladeAxisL = rightTarget.InverseTransformDirection(kr.transform.TransformDirection(la)).normalized;
        bladeFlatL = rightTarget.InverseTransformDirection(kr.transform.TransformDirection(lc)).normalized;
        if (Vector3.Dot(bladeAxisL, bladeLocal) < 0f) bladeAxisL = -bladeAxisL;   // hand -> tip
    }

    // ───────────────────── held-item fitting ─────────────────────

    /// Bounds of the item's visible meshes in its ROTATION frame (world metres, origin = pivot).
    static void LocalBounds(Transform t, out Vector3 center, out Vector3 size)
    {
        bool has = false; Vector3 mn = Vector3.zero, mx = Vector3.zero;
        Quaternion inv = Quaternion.Inverse(t.rotation);
        // Cut-able food (radish with its big leaves, onion with its tip): grip the WHOLE body mesh only,
        // the leaves/stem made the item float ~10 cm above the palm.
        var si = t.GetComponent<SlicedIngredient>();
        Renderer only = si != null && si.wholeRenderer != null && si.wholeRenderer.enabled ? si.wholeRenderer : null;
        foreach (var mf in t.GetComponentsInChildren<MeshFilter>(false))
        {
            if (mf.sharedMesh == null) continue;
            if (only != null && mf.gameObject != only.gameObject) continue;
            var r = mf.GetComponent<Renderer>(); if (r == null || !r.enabled) continue;
            var b = mf.sharedMesh.bounds; var m = mf.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 q = inv * (m.MultiplyPoint3x4(c) - t.position);
                if (!has) { mn = mx = q; has = true; } else { mn = Vector3.Min(mn, q); mx = Vector3.Max(mx, q); }
            }
        }
        center = (mn + mx) * 0.5f; size = mx - mn;
    }

    static void SortAxes(Vector3 d, out int a, out int b, out int c)   // a = longest … c = shortest
    {
        a = 0; b = 1; c = 2;
        if (d[b] > d[a]) { int t = a; a = b; b = t; }
        if (d[c] > d[a]) { int t = a; a = c; c = t; }
        if (d[c] > d[b]) { int t = b; b = c; c = t; }
    }

    static Vector3 Ax(int i) => i == 0 ? Vector3.right : (i == 1 ? Vector3.up : Vector3.forward);

    /// Round / bottle / small → Wrap (fist around it). Flat or big → Tray (palm-up under it).
    static IngredientInteractable.HandGrip Classify(Vector3 d)
    {
        SortAxes(d, out int a, out int b, out int c);
        // bottle, carrot, chili: long with a ROUND cross-section (a thin slice like pork is not)
        if (d[a] > 2.2f * d[b] && d[c] > 0.5f * d[b] && d[a] < 0.5f) return IngredientInteractable.HandGrip.Wrap;
        if (d[a] > 0.22f || (d[c] < 0.35f * d[a] && d[a] > 0.10f)) return IngredientInteractable.HandGrip.Tray;
        return IngredientInteractable.HandGrip.Wrap;
    }

    float GripCurl(IngredientInteractable.HandGrip k, Vector3 d)
    {
        if (k == IngredientInteractable.HandGrip.Tray) return trayCurl;
        if (k == IngredientInteractable.HandGrip.Handle) return handleCurl;
        SortAxes(d, out int a, out int b, out int c);
        // thinner things → tighter fist (egg/bottle ~0.8, onion ~0.65, cabbage ~0.4)
        return Mathf.Lerp(0.82f, 0.35f, Mathf.InverseLerp(0.03f, 0.16f, d[b]));
    }

    /// Palm-up hand frame (relative to the VRHand target): fingers forward toward the view centre.
    void ApplyTray(float w, ref Vector3 pos, ref Quaternion frame)
    {
        ApplyWorldFrame(w, trayYaw, trayPitch, true, trayDrop, ref pos, ref frame);
    }

    /// Hand frame built in world space from the view: fingers forward (yaw toward the centre,
    /// pitched down), palm either UP (tray) or facing the view centre / thumb up (wrap, "handshake").
    void ApplyWorldFrame(float w, float yaw, float pitch, bool palmUp, float drop, ref Vector3 pos, ref Quaternion frame)
    {
        if (w <= 0f || rightTarget == null) return;
        Vector3 fwd = cameraRig.forward; fwd.y = 0f;
        if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
        fwd = Quaternion.AngleAxis(yaw, Vector3.up) * fwd.normalized;
        Vector3 rgt = Vector3.Cross(Vector3.up, fwd);
        Vector3 F = Quaternion.AngleAxis(pitch, rgt) * fwd;
        Vector3 N = palmUp ? Vector3.ProjectOnPlane(Vector3.up, F).normalized    // palm faces up
                           : Vector3.ProjectOnPlane(-rgt, F).normalized;         // palm faces left (centre)
        Vector3 S = Vector3.Cross(N, F);                                          // right hand: N = F x S
        // Against the REST rotation, so HandController's pour/chop swing (applied on top of the
        // rest pose) still tilts the hand + held bottle: final = P·O·P⁻¹·W.
        Quaternion restWorld = rightTarget.rotation;
        if (rightHandController != null && rightTarget.parent != null)
            restWorld = BodyRot(rightTarget.parent.rotation * rightHandController.RestLocalRotation);
        Quaternion fl = Quaternion.Inverse(restWorld) * Frame(F, S);
        Vector3 pl = rightTarget.InverseTransformPoint(rightTarget.position + Vector3.down * drop);
        float e = Mathf.SmoothStep(0f, 1f, w);
        pos = Vector3.Lerp(pos, pl, e);
        frame = Quaternion.Slerp(frame, fl, e);
    }

    static Quaternion MapAxes(Vector3 uA, Vector3 wA, Vector3 uB, Vector3 wB)
    {
        wB = Vector3.ProjectOnPlane(wB, wA); uB = Vector3.ProjectOnPlane(uB, uA);
        if (wB.sqrMagnitude < 1e-8f || uB.sqrMagnitude < 1e-8f) return Quaternion.FromToRotation(uA, wA);
        return Quaternion.LookRotation(wA, wB) * Quaternion.Inverse(Quaternion.LookRotation(uA, uB));
    }

    /// Place the held item IN the solved realistic palm (overrides the old-hand held pose).
    void FitIntoPalm(Transform held, IngredientInteractable ing, IngredientInteractable.HandGrip kind,
                     Quaternion restRot, Vector3 center, Vector3 dims)
    {
        Quaternion hf = right.hand.rotation * right.frameInHand;
        Vector3 F = hf * Vector3.forward, S = hf * Vector3.up;
        Vector3 N = Vector3.Cross(F, S).normalized;                  // palm-inside normal
        Vector3 wrist = right.hand.position;
        float pl = right.palmLen;
        SortAxes(dims, out int a, out int b, out int c);
        Vector3 uL = Ax(a), uS = Ax(c);
        Quaternion rot; Vector3 C, anchor = center;

        if (kind == IngredientInteractable.HandGrip.Tray)
        {
            if (Vector3.Dot(restRot * uS, Vector3.up) < 0f) uS = -uS;     // its resting "up" faces up
            rot = MapAxes(uS, N, uL, S);
            // a bit toward the fingers and lifted above the thumb (it stands ~4 cm off the palm)
            C = wrist + F * (pl * 0.75f) + N * (dims[c] * 0.5f + pl * trayLift);
        }
        else if (kind == IngredientInteractable.HandGrip.Handle && ing != null && ing.handleVertical)
        {
            // Pitcher / mug: thumb-up fist around the vertical bar, the body sticks out PAST the fingers
            // (along the palm-inside normal), kept upright.
            Vector3 body = -ing.handleAxis.normalized;                    // handle -> body (object space)
            Vector3 upL = Vector3.ProjectOnPlane(Quaternion.Inverse(restRot) * Vector3.up, body);
            Vector3 bodyW = Vector3.ProjectOnPlane(N, Vector3.up);
            if (bodyW.sqrMagnitude < 1e-4f) bodyW = Vector3.ProjectOnPlane(F, Vector3.up);
            rot = MapAxes(upL, Vector3.up, body, bodyW.normalized);
            C = wrist + F * (pl * 0.55f) + N * (pl * 0.22f);
            anchor = ing.handlePoint;
        }
        else if (kind == IngredientInteractable.HandGrip.Handle && ing != null)
        {
            Vector3 body = -ing.handleAxis.normalized;                    // grip point -> pan body
            Vector3 upL = Vector3.ProjectOnPlane(Quaternion.Inverse(restRot) * Vector3.up, body);
            // Keep the pan LEVEL: body points along the horizontal part of the handle direction
            // (pinky -> index), its rest "up" stays world-up. The handle still runs through the fist.
            Vector3 bodyW = Vector3.ProjectOnPlane(S, Vector3.up);
            if (bodyW.sqrMagnitude < 1e-4f) bodyW = Vector3.ProjectOnPlane(F, Vector3.up);
            rot = MapAxes(upL, Vector3.up, body, bodyW.normalized);
            C = wrist + F * (pl * 0.6f) + N * (pl * 0.16f);
            anchor = ing.handlePoint;
        }
        else   // Wrap: long axis across the palm (pinky -> index), broad face against the palm
        {
            if (Vector3.Dot(restRot * uL, Vector3.up) < 0f) uL = -uL;     // bottle neck toward the thumb
            rot = MapAxes(uL, S, uS, N);
            C = wrist + F * (pl * 0.55f) + N * (dims[c] * 0.5f + pl * 0.18f);
        }
        held.SetPositionAndRotation(C - rot * anchor, rot);
    }

    static void ApplyGrip(ToolGrip tg, float w, ref Vector3 pos, ref Quaternion frame, ref float curl)
    {
        if (w <= 0f) return;
        float e = Mathf.SmoothStep(0f, 1f, w);
        pos = Vector3.Lerp(pos, tg.wristLocal, e);
        frame = Quaternion.Slerp(frame, Frame(tg.fingerLocal, tg.sideLocal), e);
        curl = Mathf.Lerp(curl, tg.curl, e);
    }

    void Solve(Arm a, Vector3 shoulder, Vector3 target, Quaternion handRot, Vector3 hint)
    {
        // Start from rest each frame (deterministic, no twist drift).
        a.upper.localRotation = a.upperRest;
        a.lower.localRotation = a.lowerRest;
        a.upper.position = shoulder;

        Vector3 toT = target - shoulder;
        float d = Mathf.Clamp(toT.magnitude, 1e-4f, (a.lenUpper + a.lenLower) * 0.999f);
        Vector3 dir = toT.normalized;
        // Elbow on the hint side of the shoulder->target line.
        Vector3 bend = Vector3.ProjectOnPlane(hint, dir);
        if (bend.sqrMagnitude < 1e-6f) bend = Vector3.ProjectOnPlane(Vector3.down, dir);
        bend.Normalize();
        float x = (d * d + a.lenUpper * a.lenUpper - a.lenLower * a.lenLower) / (2f * d);
        float h = Mathf.Sqrt(Mathf.Max(0f, a.lenUpper * a.lenUpper - x * x));
        Vector3 elbow = shoulder + dir * x + bend * h;

        Aim(a.upper, a.lower.position, elbow);
        Aim(a.lower, a.hand.position, shoulder + dir * d);

        // Wrist: exact orientation; share part of the twist with the forearm to avoid candy-wrapping.
        Quaternion L  = Quaternion.Inverse(a.lower.rotation) * handRot;
        Quaternion D  = L * Quaternion.Inverse(a.handRest);
        Vector3 axis  = a.hand.localPosition.normalized;
        Vector3 v     = new Vector3(D.x, D.y, D.z);
        Vector3 proj  = axis * Vector3.Dot(v, axis);
        Quaternion tw = new Quaternion(proj.x, proj.y, proj.z, D.w);
        float mag = Mathf.Sqrt(tw.x * tw.x + tw.y * tw.y + tw.z * tw.z + tw.w * tw.w);
        if (mag > 1e-6f)
        {
            tw = new Quaternion(tw.x / mag, tw.y / mag, tw.z / mag, tw.w / mag);
            a.lower.localRotation = a.lower.localRotation * Quaternion.Slerp(Quaternion.identity, tw, forearmTwistShare);
        }
        a.hand.rotation = handRot;
        a.hand.position = target;
    }

    static void Aim(Transform bone, Vector3 childNow, Vector3 childWant)
    {
        Vector3 from = childNow - bone.position, to = childWant - bone.position;
        if (from.sqrMagnitude < 1e-10f || to.sqrMagnitude < 1e-10f) return;
        bone.rotation = Quaternion.FromToRotation(from, to) * bone.rotation;
    }

    // ───────────────────── manual poses (HandPoseLibrary) ─────────────────────

    /// Key of what the right hand holds now (null = nothing): ingredient name, "Knife (tool)",
    /// "Sandok (tool)" or "AdoboDish". Read by the Hand Pose Editor.
    public string PoseKey { get; private set; }
    /// The held object (item override target).
    public Transform PoseItem { get; private set; }
    /// Knife / sandok: their placement is gameplay-owned (cut line, stir) → only hand + fingers.
    public bool PoseIsTool { get; private set; }
    /// The manual entry applied this frame (null = fully automatic).
    public HandPoseLibrary.Entry ManualPose { get; private set; }
    /// Automatic finger curl of the right hand this frame (before any manual override).
    public float LastCurl { get; private set; }
    public float RightPalmLength => right != null ? right.palmLen : 0.1f;

    void ResolveManualPose(IngredientInteractable ing, bool prepKnife, bool prepSpoon)
    {
        PoseKey = null; PoseItem = null; PoseIsTool = false;
        if (ing != null) { PoseKey = ing.ingredientName; PoseItem = ing.transform; }
        else if (grab != null && grab.HoldingKnife) { PoseKey = "Knife (tool)"; PoseItem = knife != null ? knife.transform : null; PoseIsTool = true; }
        else if (grab != null && grab.HoldingSpoon) { PoseKey = "Sandok (tool)"; PoseItem = spoon != null ? spoon.transform : null; PoseIsTool = true; }
        else if (AdoboServeToHand.HeldDish != null) { PoseKey = "AdoboDish"; PoseItem = AdoboServeToHand.HeldDish; }
        var lib = HandPoseLibrary.Instance;
        ManualPose = PoseKey != null && lib != null ? lib.Resolve(gameObject.scene.name, PoseKey) : null;
    }

    /// World palm frame of the solved right hand (wrist position; F = forward, S = up = pinky->index).
    public bool TryGetPalmFrame(out Vector3 wrist, out Quaternion frame)
    {
        wrist = Vector3.zero; frame = Quaternion.identity;
        if (right == null || !right.ok) return false;
        wrist = right.hand.position; frame = right.hand.rotation * right.frameInHand;
        return true;
    }

    void CurlManual(Arm a, HandPoseLibrary.Entry e)
    {
        for (int i = 0; i < a.joints.Count; i++)
        {
            int f = a.jointFinger[i];
            float k = e.curls != null && f < e.curls.Length ? Mathf.Clamp01(e.curls[f]) : 0.8f;
            bool thumb = f == 0;
            Quaternion r = a.jointRest[i];
            if (thumb && i == 0) r = r * Quaternion.AngleAxis(e.thumbOppose * k, a.thumbOpposeAxis);
            a.joints[i].localRotation = r * Quaternion.AngleAxis(curlPerJoint * k * (thumb ? e.thumbCurlScale : 1f), a.jointAxis[i]);
        }
    }

    void Curl(Arm a, float amount)
    {
        float k = Mathf.Clamp01(amount);
        float deg = curlPerJoint * k;
        for (int i = 0; i < a.joints.Count; i++)
        {
            bool thumb = i < a.thumbJoints;
            Quaternion r = a.jointRest[i];
            // Thumb: swing across the palm (opposition) at its base, then curl its joints, so a
            // gripping hand CLOSES the thumb over the item (it used to stay bent outward).
            if (thumb && i == 0) r = r * Quaternion.AngleAxis(thumbOppose * k, a.thumbOpposeAxis);
            a.joints[i].localRotation = r * Quaternion.AngleAxis(deg * (thumb ? thumbCurlScale : 1f), a.jointAxis[i]);
        }
    }
}
