using UnityEngine;

/// <summary>
/// VR-friendly movement: joystick input moves player in direction of head/camera gaze.
/// Push joystick forward → walk toward where you're looking.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class JoystickMovement : MonoBehaviour
{
    [Header("Speed")]
    public float walkSpeed = 3f;
    public float runSpeed = 5f;
    public KeyCode runKey = KeyCode.LeftShift;

    [Header("Refs")]
    public Camera headCamera;   // assign the FPC's camera (auto-find if null)

    Rigidbody rb;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.freezeRotation = true;
        if (headCamera == null)
            headCamera = GetComponentInChildren<Camera>();
    }

    void Start()
    {
        var names = Input.GetJoystickNames();
        Debug.Log($"[Joystick] Detected joysticks: {names.Length}");
        for (int i = 0; i < names.Length; i++)
            Debug.Log($"  [{i}] {names[i]}");
    }

    void FixedUpdate()
    {
        // Read all possible inputs
        float h = Input.GetAxis("Horizontal");
        float v = Input.GetAxis("Vertical");

        // Fallback: explicit keys (some controllers send arrow keys/WASD)
        if (h == 0)
        {
            if (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D)) h = 1f;
            else if (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A)) h = -1f;
        }
        if (v == 0)
        {
            if (Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.W)) v = 1f;
            else if (Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.S)) v = -1f;
        }

        // Fallback 2: raw joystick axes (some controllers use non-standard axes)
        if (h == 0) h = Input.GetAxis("Mouse X") * 0.5f;
        if (v == 0) v = Input.GetAxis("Mouse Y") * 0.5f;

        // Debug log when input detected
        if (h != 0 || v != 0)
            Debug.Log($"[Joystick] h={h:F2} v={v:F2}");

        // Dead zone
        if (Mathf.Abs(h) < 0.1f) h = 0f;
        if (Mathf.Abs(v) < 0.1f) v = 0f;

        // Use camera forward/right projected on horizontal plane
        Vector3 fwd, right;
        if (headCamera != null)
        {
            fwd = headCamera.transform.forward;
            right = headCamera.transform.right;
        }
        else
        {
            fwd = transform.forward;
            right = transform.right;
        }
        fwd.y = 0; right.y = 0;
        fwd.Normalize(); right.Normalize();

        Vector3 moveDir = right * h + fwd * v;
        float speed = Input.GetKey(runKey) ? runSpeed : walkSpeed;

        Vector3 targetVel = moveDir * speed;
        targetVel.y = rb.linearVelocity.y; // preserve gravity

        rb.linearVelocity = targetVel;
    }
}
