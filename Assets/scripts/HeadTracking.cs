using UnityEngine;

/// <summary>
/// Reads the phone's gyroscope and rotates this Transform to match.
/// Attach to the CameraRig (or whatever parent contains the LeftEye/RightEye).
/// In Editor with no gyro, this script does nothing — the camera rotation
/// stays as-set in the scene, so you can place the rig manually for testing.
///
/// Reference: standard Cardboard-style VR head tracking. The gyro's attitude
/// quaternion is in a right-handed device-local space (X right, Y up,
/// Z towards user); Unity is left-handed. We flip Z/W to convert, then apply
/// a fixed offset so phone-portrait = world-forward.
/// </summary>
public class HeadTracking : MonoBehaviour
{
    [Tooltip("Recenter (zero out) the tracking when this key/button is pressed in Play Mode.")]
    public KeyCode recenterKey = KeyCode.JoystickButton1;

    [Tooltip("Freeze the camera (ignore gyro) while the player is holding the stirring " +
             "spoon, so the view stays locked on the pot during a stir.")]
    public bool lockWhileHoldingSpoon = true;
    [Tooltip("Freeze the camera while the player is holding the knife, so the view stays " +
             "locked on the cutting board during chopping.")]
    public bool lockWhileHoldingKnife = true;

    Quaternion baseOffset = Quaternion.identity;
    GrabSystem grabSystem;

    void Start()
    {
        if (SystemInfo.supportsGyroscope)
        {
            Input.gyro.enabled = true;
        }
        grabSystem = FindFirstObjectByType<GrabSystem>();
    }

    void Update()
    {
        // Camera lock: while holding the spoon or the knife, don't apply gyro — the view
        // stays frozen (on the pot for stir / on the board for chop) so the player can't
        // turn the camera away mid-action.
        if (grabSystem != null &&
            ((lockWhileHoldingSpoon && grabSystem.HoldingSpoon) ||
             (lockWhileHoldingKnife && grabSystem.HoldingKnife))) return;

        if (!SystemInfo.supportsGyroscope) return;
        if (!Input.gyro.enabled) Input.gyro.enabled = true;

        // Get raw gyro attitude (right-handed, device space)
        Quaternion raw = Input.gyro.attitude;

        // Convert to Unity's left-handed coordinate space
        Quaternion unityRot = new Quaternion(raw.x, raw.y, -raw.z, -raw.w);

        // For landscape-left: the device's "up" (volume-button side) becomes world-right.
        // Rotate 90° around X so phone-screen-normal = world-forward.
        // Then 180° around Y so looking-through-phone = looking-into-scene.
        Quaternion landscapeAdj = Quaternion.Euler(90f, 180f, 0f);

        // Apply base offset (set on recenter)
        transform.localRotation = baseOffset * landscapeAdj * unityRot;

        // Recenter when player presses B (JoystickButton1) — sets current orientation as zero
        if (Input.GetKeyDown(recenterKey))
        {
            // Compute offset so current orientation becomes identity
            Quaternion current = landscapeAdj * unityRot;
            baseOffset = Quaternion.Inverse(current);
        }
    }
}
