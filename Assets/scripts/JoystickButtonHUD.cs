using UnityEngine;

/// <summary>
/// On-screen overlay that shows the last detected JoystickButton press. Use on Android
/// to discover what KeyCode the physical buttons of a BT gamepad send (mappings differ
/// from PC). Add this component to any scene GameObject; the HUD only renders if the
/// `showHud` flag is on.
/// </summary>
public class JoystickButtonHUD : MonoBehaviour
{
    public bool showHud = true;
    public int maxHistory = 8;

    readonly System.Collections.Generic.Queue<string> history = new();
    string lastPressed = "(none yet)";
    float lastT = -999f;
    GUIStyle style;

    void Update()
    {
        if (!Input.anyKeyDown) return;
        for (int i = 330; i < 510; i++)   // joystick button range
        {
            KeyCode kc = (KeyCode)i;
            if (Input.GetKeyDown(kc))
            {
                lastPressed = $"{kc} (code={i})";
                lastT = Time.unscaledTime;
                history.Enqueue($"[{Time.unscaledTime:F1}] {lastPressed}");
                while (history.Count > maxHistory) history.Dequeue();
            }
        }
    }

    void OnGUI()
    {
        if (!showHud) return;
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.box);
            style.fontSize = 22;
            style.alignment = TextAnchor.UpperLeft;
            style.normal.textColor = Color.yellow;
            style.normal.background = Texture2D.blackTexture;
            style.padding = new RectOffset(8, 8, 8, 8);
        }

        string text = $"LAST JOYSTICK: {lastPressed}\n--- history ---";
        foreach (var line in history) text += "\n" + line;

        // Top-left corner, small-ish box (works in stereo split-screen because OnGUI is per-screen).
        GUI.Box(new Rect(10, 10, 520, 30 + maxHistory * 26), text, style);
    }
}
