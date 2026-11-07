using UnityEngine;

/// <summary>
/// Hold the WALK button → player moves forward in the direction they're looking.
/// Designed for VR cardboard with cheap BT controllers (no joystick mapping).
///
/// Walking is applied directly via transform.position (bypassing Rigidbody) because
/// other scripts on the player root were silently overriding linearVelocity each
/// FixedUpdate, leaving the player frozen even though velocity was being set.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class HoldToWalk : MonoBehaviour
{
    [Header("Movement")]
    public float walkSpeed = 3f;

    [Header("Walk key candidates (any one triggers walking)")]
    public KeyCode[] walkKeys = new[] {
        KeyCode.C,             // literal C key on keyboard
        KeyCode.Tab,
        KeyCode.LeftControl,
        KeyCode.RightControl,
        KeyCode.JoystickButton2,
        // JoystickButton3 removed — reserved for SLICE/POUR (chop button)
        KeyCode.JoystickButton7,
        KeyCode.Menu,
        // KeyCode.Return removed — reserved for grab/confirm action
    };

    [Header("Refs")]
    public Camera headCamera;

    [Header("Mode")]
    public bool toggleMode = true;       // true = tap to start/stop; false = hold/tap-burst

    [Header("Tap-walk window (hold mode only)")]
    public float walkDuration = 0.5f;

    [Header("Stop keys (toggle mode)")]
    public KeyCode[] stopKeys = new[] {
        KeyCode.Backspace, KeyCode.Delete,   // D button
        KeyCode.Escape, KeyCode.JoystickButton1,
    };

    Rigidbody rb;
    CapsuleCollider capsule;
    GrabSystem grabSystem;
    float walkUntil = 0f;
    bool walkingToggle = false;
    float lastLogTime = 0f;

    const float SkinWidth = 0.05f;
    const int MaxSlideIterations = 4;
    static readonly Collider[] s_overlap = new Collider[16];

    static bool IsJoyKey(KeyCode k) { int i = (int)k; return i >= 330 && i < 510; }

    void Awake()
    {
        // Pick the joystick "A" code that this platform's BT pad reports for the A button.
        // Same physical button sends a different KeyCode on PC vs Android.
        KeyCode joyA = Application.isMobilePlatform ? KeyCode.JoystickButton3 : KeyCode.JoystickButton4;
        var list = new System.Collections.Generic.List<KeyCode>();
        foreach (var k in walkKeys) if (!IsJoyKey(k)) list.Add(k);   // keep keyboard keys
        if (!list.Contains(joyA)) list.Add(joyA);
        walkKeys = list.ToArray();

        rb = GetComponent<Rigidbody>();
        // Locomotion is fully script-authoritative (transform writes). A *dynamic*
        // Rigidbody fights this: teleporting into a thin wall makes PhysX depenetrate
        // the player out the far side → wall tunneling. Force kinematic + no gravity so
        // PhysX never moves the player itself; CollideAndSlide is the sole collision authority.
        rb.isKinematic = true;
        rb.useGravity = false;
        rb.freezeRotation = true;
        // Continuous/ContinuousDynamic are invalid on kinematic bodies (logs a warning);
        // Speculative is the supported continuous mode for kinematic.
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        capsule = GetComponent<CapsuleCollider>();
        if (headCamera == null)
            headCamera = GetComponentInChildren<Camera>();
        grabSystem = FindFirstObjectByType<GrabSystem>();
    }

    void Update()
    {
        // Log key presses for debugging — includes joystick buttons (330..509)
        if (Input.anyKeyDown)
        {
            for (int i = 0; i < 510; i++)
            {
                KeyCode kc = (KeyCode)i;
                if (Input.GetKeyDown(kc))
                    Debug.Log($"[HoldToWalk] Key pressed: {kc} (code={i})");
            }
        }

        if (toggleMode)
        {
            // Toggle: any walk-key press flips state
            foreach (var k in walkKeys)
            {
                if (Input.GetKeyDown(k))
                {
                    walkingToggle = !walkingToggle;
                    Debug.Log($"[HoldToWalk] Walking = {walkingToggle}");
                    break;
                }
            }
            // Stop keys force-stop
            foreach (var k in stopKeys)
            {
                if (Input.GetKeyDown(k)) { walkingToggle = false; break; }
            }
        }
        else
        {
            // Hold/tap-burst window
            foreach (var k in walkKeys)
            {
                if (Input.GetKey(k) || Input.GetKeyDown(k))
                {
                    walkUntil = Time.time + walkDuration;
                    break;
                }
            }
        }

        // ── Movement lock: while holding the stirring spoon OR the knife, the player is
        // anchored (spoon = at the pot for the stir, knife = at the board for chopping).
        // Grab-lookup is cached in Awake.
        if (grabSystem != null && (grabSystem.HoldingSpoon || grabSystem.HoldingKnife))
        {
            walkingToggle = false;    // also clear any toggle so it doesn't resume on release
            return;
        }

        // ── Walk — direct transform.position (bypasses Rigidbody velocity overrides) ──
        bool walking = toggleMode ? walkingToggle : (Time.time < walkUntil);
        if (walking && headCamera != null)
        {
            Vector3 fwd = headCamera.transform.forward;
            fwd.y = 0;
            fwd.Normalize();
            Vector3 step = fwd * walkSpeed * Time.deltaTime;

            // Collision-aware move: capsule-cast in step direction, slide along walls.
            Vector3 moved = CollideAndSlide(step);
            transform.position += moved;

            if (Time.time - lastLogTime > 1f)
            {
                lastLogTime = Time.time;
                Debug.Log($"[HoldToWalk] Walking step: pos={transform.position}");
            }
        }
    }

    /// <summary>
    /// Collision-aware horizontal move. Returns the delta (always y=0) the caller should
    /// add to transform.position. Sweeps the player capsule, stops short of walls, and
    /// slides along them. Also depenetrates first so a player already clipping a wall is
    /// pushed back out instead of slipping through.
    /// </summary>
    public Vector3 CollideAndSlide(Vector3 step)
    {
        if (capsule == null) capsule = GetComponent<CapsuleCollider>();
        if (capsule == null) return step;

        Vector3 startPos = transform.position;
        Vector3 pos = startPos;

        // 1) Depenetration — if we start overlapping a blocker, push out first.
        pos += Depenetrate(pos);

        // 2) Iterative collide-and-slide on the horizontal step.
        Vector3 remaining = step; remaining.y = 0f;
        for (int i = 0; i < MaxSlideIterations; i++)
        {
            float dist = remaining.magnitude;
            if (dist < 1e-5f) break;
            Vector3 dir = remaining / dist;

            GetCapsule(pos, out Vector3 p1, out Vector3 p2, out float radius);
            if (Physics.CapsuleCast(p1, p2, radius, dir, out RaycastHit hit, dist + SkinWidth,
                    ~0, QueryTriggerInteraction.Ignore)
                && !IsSelf(hit.collider))
            {
                float safe = Mathf.Max(0f, hit.distance - SkinWidth);
                pos += dir * safe;

                // Project the leftover travel onto the wall plane and keep sliding.
                Vector3 leftover = dir * (dist - safe);
                remaining = Vector3.ProjectOnPlane(leftover, hit.normal);
                remaining.y = 0f;
            }
            else
            {
                pos += remaining;
                break;
            }
        }

        Vector3 delta = pos - startPos;
        delta.y = 0f; // keep locomotion strictly planar
        return delta;
    }

    /// <summary>Push the capsule out of any non-trigger blocker it currently overlaps.</summary>
    Vector3 Depenetrate(Vector3 pos)
    {
        Vector3 offset = Vector3.zero;
        GetCapsule(pos, out Vector3 p1, out Vector3 p2, out float radius);
        int n = Physics.OverlapCapsuleNonAlloc(p1, p2, radius, s_overlap, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            Collider c = s_overlap[i];
            if (c == null || IsSelf(c)) continue;
            if (Physics.ComputePenetration(
                    capsule, pos + offset, transform.rotation,
                    c, c.transform.position, c.transform.rotation,
                    out Vector3 dir, out float depth))
            {
                offset += dir * depth;
            }
        }
        offset.y = 0f; // don't shove the player vertically off the floor
        return offset;
    }

    /// <summary>World-space capsule endpoints + radius for a given base position.</summary>
    void GetCapsule(Vector3 basePos, out Vector3 p1, out Vector3 p2, out float radius)
    {
        Vector3 ls = transform.lossyScale;
        float scaleXZ = Mathf.Max(Mathf.Abs(ls.x), Mathf.Abs(ls.z));
        float scaleY = Mathf.Abs(ls.y);
        radius = capsule.radius * scaleXZ;
        float height = Mathf.Max(capsule.height * scaleY, radius * 2f);
        Vector3 worldCenter = basePos + transform.rotation * Vector3.Scale(capsule.center, ls);
        float half = height * 0.5f - radius;
        p1 = worldCenter + Vector3.up * half;
        p2 = worldCenter - Vector3.up * half;
    }

    bool IsSelf(Collider c)
    {
        return c != null && c.transform.root == transform.root;
    }
}
