using UnityEngine;

/// <summary>
/// Centralized VR Bluetooth controller input for VR Box + gamepad setup.
/// Joystick mapping (standard BT VR gamepad):
///   JoystickButton0 = A / trigger (confirm/interact)
///   JoystickButton1 = B (back/cancel)
///   Axis 1 = Left stick Horizontal
///   Axis 2 = Left stick Vertical
/// </summary>
public class VRControllerInput : MonoBehaviour
{
    public static VRControllerInput Instance { get; private set; }

    // Fired this frame
    public bool ConfirmPressed  => Input.GetKeyDown(KeyCode.JoystickButton0) || Input.GetMouseButtonDown(0)
                                   || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return);
    public bool BackPressed     => Input.GetKeyDown(KeyCode.JoystickButton1) || Input.GetKeyDown(KeyCode.Escape)
                                   || Input.GetKeyDown(KeyCode.Backspace) || Input.GetKeyDown(KeyCode.Delete);

    // Held this frame
    public bool ConfirmHeld     => Input.GetKey(KeyCode.JoystickButton0) || Input.GetMouseButton(0)
                                   || Input.GetKey(KeyCode.Space);

    // Joystick axes (fallback to keyboard WASD for editor testing)
    public float Horizontal => Input.GetAxis("Horizontal");   // maps joystick axis 1 automatically
    public float Vertical   => Input.GetAxis("Vertical");     // maps joystick axis 2 automatically

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }
}
