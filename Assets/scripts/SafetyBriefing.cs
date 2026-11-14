using UnityEngine;
using TMPro;

/// <summary>
/// "KALIGTASAN SA KUSINA" briefing panel shown at the start of the Adobo prep level.
/// Grabbing is blocked while it is up; the NAIINTINDIHAN KO gaze button appears after a
/// short minimum read time. The panel lazily follows the player's view (yaw only).
/// </summary>
public class SafetyBriefing : MonoBehaviour
{
    public static bool IsShowing { get; private set; }

    public GameObject continueButton;
    public TextMeshProUGUI countdownText;
    public float minReadSeconds = 6f;
    public float distance = 1.45f;
    public float followAngle = 35f;

    GrabSystem grab;
    Camera cam;
    Canvas canvas;
    float shownAt;
    int releaseFrame = -1;
    bool dismissed;

    void Start()
    {
        grab = FindFirstObjectByType<GrabSystem>();
        cam = grab != null && grab.headCamera != null ? grab.headCamera : Camera.main;
        canvas = GetComponent<Canvas>();
        if (canvas != null && cam != null) canvas.worldCamera = cam;
        IsShowing = true;
        if (grab != null) grab.serveHoldActive = true;   // block grab/chop while reading
        if (continueButton) continueButton.SetActive(false);
        shownAt = Time.time;
        Place(true);
    }

    void OnDestroy() { if (!dismissed) IsShowing = false; }

    void Update()
    {
        if (dismissed)
        {
            // Release the grab block a frame later so the same B press doesn't also grab.
            if (Time.frameCount > releaseFrame)
            {
                if (grab != null) grab.serveHoldActive = false;
                enabled = false;
            }
            return;
        }

        float left = minReadSeconds - (Time.time - shownAt);
        if (left > 0f)
        {
            if (countdownText) countdownText.text = $"Basahin muna nang mabuti...  ({Mathf.CeilToInt(left)})";
        }
        else if (continueButton && !continueButton.activeSelf)
        {
            continueButton.SetActive(true);
            if (countdownText) countdownText.text = "Tumingin sa button nang 2 segundo, o pindutin ang B";
        }
        Place(false);
    }

    void Place(bool snap)
    {
        if (cam == null) return;
        Vector3 fwd = cam.transform.forward; fwd.y = 0f;
        if (fwd.sqrMagnitude < 1e-4f) return;
        fwd.Normalize();
        Vector3 toPanel = transform.position - cam.transform.position; toPanel.y = 0f;
        if (!snap && Vector3.Angle(fwd, toPanel) < followAngle) return;
        Vector3 target = cam.transform.position + fwd * distance + Vector3.down * 0.05f;
        Quaternion rot = Quaternion.LookRotation(fwd);
        if (snap) transform.SetPositionAndRotation(target, rot);
        else transform.SetPositionAndRotation(Vector3.Lerp(transform.position, target, Time.deltaTime * 3f),
                                              Quaternion.Slerp(transform.rotation, rot, Time.deltaTime * 3f));
    }

    /// <summary>NAIINTINDIHAN KO button (GazeButton.onGaze).</summary>
    public void Dismiss()
    {
        if (dismissed) return;
        dismissed = true;
        IsShowing = false;
        releaseFrame = Time.frameCount + 1;
        if (canvas != null) canvas.enabled = false;
        foreach (var gr in GetComponentsInChildren<UnityEngine.UI.GraphicRaycaster>()) gr.enabled = false;
        if (continueButton) continueButton.SetActive(false);
    }
}
