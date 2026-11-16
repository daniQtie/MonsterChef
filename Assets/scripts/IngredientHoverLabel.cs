using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Singleton floating name label. When the player's gaze reticle lands on an
/// <see cref="IngredientInteractable"/>, its readable name is shown above the
/// ingredient in world space; when the gaze leaves, the label is hidden.
///
/// Auto-spawns on first access — no manual scene setup needed. Uses a world-space
/// TMP canvas so it renders in both eyes of the split-screen stereo rig.
/// </summary>
public class IngredientHoverLabel : MonoBehaviour
{
    static IngredientHoverLabel instance;
    public static IngredientHoverLabel Instance
    {
        get
        {
            if (instance == null)
            {
                var go = new GameObject("IngredientHoverLabel");
                instance = go.AddComponent<IngredientHoverLabel>();
                DontDestroyOnLoad(go);
            }
            return instance;
        }
    }

    [Tooltip("Meters above the ingredient's bounds top the label floats.")]
    public float verticalOffset = 0.08f;
    [Tooltip("World-space height (meters) the text is sized to.")]
    public float worldHeight = 0.085f;   // was 0.06 — too small to read through the VR lens

    Canvas canvas;
    RectTransform rect;
    TextMeshProUGUI text;
    Transform followTarget;
    Camera cam;
    GrabSystem grab;
    Vector3 targetTopOffset;   // captured on Show so it doesn't jitter each frame

    void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        Build();
    }

    void Build()
    {
        var canvasGO = new GameObject("Canvas");
        canvasGO.transform.SetParent(transform, false);
        canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvasGO.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 30f;

        rect = canvas.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(600f, 120f);
        rect.localScale = Vector3.one * (worldHeight / rect.sizeDelta.y);   // fit height

        // Backing pill for readability against warm kitchen lighting.
        var bgGO = new GameObject("BG");
        bgGO.transform.SetParent(canvas.transform, false);
        var img = bgGO.AddComponent<Image>();
        img.color = new Color(0f, 0f, 0f, 0.6f);
        var bgRT = img.rectTransform;
        bgRT.anchorMin = Vector2.zero; bgRT.anchorMax = Vector2.one;
        bgRT.offsetMin = new Vector2(-30f, -10f); bgRT.offsetMax = new Vector2(30f, 10f);

        // Text
        var txtGO = new GameObject("Text");
        txtGO.transform.SetParent(canvas.transform, false);
        text = txtGO.AddComponent<TextMeshProUGUI>();
        text.text = "";
        text.alignment = TextAlignmentOptions.Center;
        text.fontSize = 90f;
        text.fontStyle = FontStyles.Bold;
        text.color = Color.white;
        text.enableWordWrapping = false;
        var trt = text.rectTransform;
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
        trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;

        canvas.gameObject.SetActive(false);
    }

    /// <summary>Show the label above `target` with the given display name.</summary>
    public void Show(Transform target, string name)
    {
        if (canvas == null) return;
        followTarget = target;
        text.text = Prettify(name);

        // Position at top of the target's combined renderer bounds.
        var r = target != null ? target.GetComponentInChildren<Renderer>(true) : null;
        if (r != null)
        {
            Vector3 top = new Vector3(r.bounds.center.x, r.bounds.max.y, r.bounds.center.z);
            targetTopOffset = top - target.position;
        }
        else targetTopOffset = Vector3.zero;

        canvas.gameObject.SetActive(true);
    }

    /// <summary>Hide the label — call from OnGazeExit.</summary>
    public void Hide(Transform target)
    {
        if (canvas == null) return;
        // Only hide if the label is still following this target (avoids exit-then-enter races).
        if (followTarget == target || followTarget == null) canvas.gameObject.SetActive(false);
    }

    void LateUpdate()
    {
        if (canvas == null || !canvas.gameObject.activeSelf || followTarget == null) return;
        if (cam == null) cam = Camera.main;

        // While a tool (sandok/knife) is held the camera is POV-locked over the pot/board and
        // the gaze label only gets in the way (the "Pot" card's dark backing used to cut
        // diagonally across the kaldero while stirring). Hide it without losing the target.
        if (grab == null) grab = FindFirstObjectByType<GrabSystem>();
        bool toolHeld = grab != null && (grab.HoldingSpoon || grab.HoldingKnife);
        if (canvas.enabled == toolHeld) canvas.enabled = !toolHeld;
        if (toolHeld) return;

        Vector3 pos = followTarget.position + targetTopOffset + Vector3.up * verticalOffset;
        rect.position = pos;

        // Billboard toward the camera so both eyes read the label the same way.
        if (cam != null)
        {
            Vector3 toCam = cam.transform.position - pos;
            toCam.y = 0f;
            if (toCam.sqrMagnitude > 1e-5f)
                rect.rotation = Quaternion.LookRotation(-toCam.normalized, Vector3.up);
        }
    }

    // Turn identifiers like "SoySauce" / "BayLeaves" into "Soy Sauce" / "Bay Leaves".
    static string Prettify(string s)
    {
        if (string.IsNullOrEmpty(s)) return s;
        var sb = new System.Text.StringBuilder(s.Length + 4);
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (i > 0 && char.IsUpper(c) && !char.IsUpper(s[i - 1])) sb.Append(' ');
            sb.Append(c);
        }
        return sb.ToString();
    }
}
