using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

/// <summary>
/// Level 1 of Adobo — "Preparing the Dish" (NC II: mise en place).
/// The player takes every ingredient/tool needed for adobo out of the REF, CABINET and
/// SHELF and puts it on the prep table. No score: getting ALL the correct items on the
/// table is the requirement to unlock the next level (AdoboScene).
///  - Correct item released while looking at the table → it lands on the next free slot.
///  - Distractor (not used in adobo) → feedback message, item flies back home.
///  - All required items placed → GOOD JOB panel with a NEXT LEVEL gaze button.
/// Hooks: GrabSystem.Release calls <see cref="TryPlace"/>; IngredientInteractable asks
/// <see cref="IsAccessible"/> / <see cref="IsPlaced"/> while this level is active.
/// </summary>
public class PrepLevelManager : MonoBehaviour
{
    public static PrepLevelManager Active { get; private set; }

    [System.Serializable]
    public class PrepItem
    {
        public string ingredientName;   // matches IngredientInteractable.ingredientName
        public string label;            // Taglish name shown in the checklist / messages
        public bool required = true;    // false = distractor (hindi kailangan sa adobo)
    }

    [Header("Items")]
    public List<PrepItem> items = new List<PrepItem>();

    [Header("Prep table zone")]
    [Tooltip("Centre of the prep area ON the table top. Local X/Z axes span the area.")]
    public Transform tableZone;
    public Vector2 zoneSize = new Vector2(0.8f, 2.6f);
    public float placeReach = 3.2f;
    public Transform[] slots;

    [Header("UI")]
    public TextMeshProUGUI checklistText;
    [Tooltip("Optional second column (long lists): required items are split half/half between the two texts.")]
    public TextMeshProUGUI checklistText2;
    public TextMeshProUGUI hudTitle;
    public TextMeshProUGUI hudFeedback;
    public GameObject completePanel;
    public float completeDelay = 1.2f;
    public string nextScene = "AdoboScene";
    [Tooltip("Dish name used in the HUD / checklist / MALI messages (e.g. Adobo, Sinigang).")]
    public string dishName = "Adobo";

    [TextArea] public string defaultHint =
        "Kunin sa <b>REF</b>, <b>CABINET</b> at <b>SHELF</b>, ilagay sa <b>MESA</b> (Prep Area).";

    readonly HashSet<IngredientInteractable> placed = new HashSet<IngredientInteractable>();
    readonly HashSet<string> placedNames = new HashSet<string>();
    readonly Dictionary<IngredientInteractable, PrepContainerDoor> containerOf =
        new Dictionary<IngredientInteractable, PrepContainerDoor>();
    int nextSlot;
    float feedbackUntil;
    bool complete, loading;

    // The head-locked HUD card is shown ONLY while a message is up (MALI!/TAMA!/intro) —
    // the checklist on the wall is the permanent list (user: the card covered the screen).
    Canvas hudCanvas;

    [Header("Crouch at low containers")]
    [Tooltip("How far the camera drops while the player is near an OPEN cabinet (crouchWhenOpen), so its inside is visible.")]
    public float crouchDepth = 0.45f;
    public float crouchRange = 1.8f;
    public float crouchSpeed = 2.5f;
    Transform rig;
    Vector3 rigBaseLocal;
    float crouch, crouchVel;   // current offset (m) + SmoothDamp velocity

    int RequiredCount { get { int n = 0; foreach (var i in items) if (i.required) n++; return n; } }

    void Awake()
    {
        Active = this;
        if (completePanel) completePanel.SetActive(false);
        foreach (var ing in FindObjectsByType<IngredientInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var door = ing.GetComponentInParent<PrepContainerDoor>();
            if (door != null) containerOf[ing] = door;
        }
    }

    void OnDestroy() { if (Active == this) Active = null; }

    IEnumerator Start()
    {
        RefreshUI();
        hudCanvas = hudTitle != null ? hudTitle.GetComponentInParent<Canvas>(true) : null;
        if (hudCanvas != null) hudCanvas.gameObject.SetActive(false);   // hidden until a message
        var ht = FindFirstObjectByType<HeadTracking>();
        if (ht != null) { rig = ht.transform; rigBaseLocal = rig.localPosition; }
        // Wait for the Safety Briefing to be dismissed before the level intro.
        yield return null;
        while (SafetyBriefing.IsShowing) yield return null;
        Feedback("<color=#FFD45A>LEVEL 1: PREPARING THE DISH</color>\nKunin sa REF, CABINET at SHELF, ilagay sa MESA.", 5f);
    }

    void Update()
    {
        if (feedbackUntil > 0f && Time.time > feedbackUntil)
        {
            feedbackUntil = 0f;
            if (hudCanvas != null) hudCanvas.gameObject.SetActive(false);
        }
    }

    // Crouch: drop the camera while standing near an open low cabinet (look inside it).
    void LateUpdate()
    {
        if (rig == null) return;
        float want = 0f;
        Vector3 eye = rig.position;
        foreach (var d in PrepContainerDoor.All)
        {
            if (d == null || !d.crouchWhenOpen || !d.IsOpenEnough) continue;
            Vector3 to = d.transform.position - eye; to.y = 0f;
            if (to.magnitude <= crouchRange) want = Mathf.Max(want, d.crouchAmount > 0f ? d.crouchAmount : crouchDepth);
        }
        crouch = Mathf.SmoothDamp(crouch, want, ref crouchVel, 1f / Mathf.Max(0.1f, crouchSpeed));   // smooth in/out
        rig.localPosition = rigBaseLocal + Vector3.down * crouch;
    }

    // ── Queries used by IngredientInteractable / GrabSystem ──

    public bool IsPlaced(IngredientInteractable ing) => placed.Contains(ing);

    /// <summary>False while the item sits inside a closed ref/cabinet.</summary>
    public bool IsAccessible(IngredientInteractable ing)
    {
        if (placed.Contains(ing)) return true;
        return !containerOf.TryGetValue(ing, out var d) || d == null || d.IsOpenEnough;
    }

    /// <summary>True when the player is looking at the prep table (close enough to set something down).</summary>
    public bool PlayerAtTable(Camera cam)
    {
        if (tableZone == null || cam == null) return false;
        Vector3 o = cam.transform.position, f = cam.transform.forward;
        Vector3 c = tableZone.position;
        float half = Mathf.Max(zoneSize.x, zoneSize.y) * 0.5f;
        if ((c - o).magnitude > placeReach + half) return false;

        // Gaze ray hits the table plane inside the (slightly padded) prep area?
        if (f.y < -0.05f)
        {
            float t = (c.y - o.y) / f.y;
            if (t > 0f && t <= placeReach + 0.5f)
            {
                Vector3 local = tableZone.InverseTransformPoint(o + f * t);
                if (Mathf.Abs(local.x) <= zoneSize.x * 0.5f + 0.35f &&
                    Mathf.Abs(local.z) <= zoneSize.y * 0.5f + 0.35f) return true;
            }
        }
        // Fallback: roughly facing the zone centre.
        return Vector3.Angle(f, c - o) <= 35f && (c - o).magnitude <= placeReach;
    }

    /// <summary>Called by GrabSystem on release while at the table. True = item kept on the table.</summary>
    public bool TryPlace(IngredientInteractable ing)
    {
        if (ing == null || complete) return false;
        var item = items.Find(i => i.ingredientName == ing.ingredientName);
        string label = item != null && !string.IsNullOrEmpty(item.label) ? item.label : ing.ingredientName;

        if (item == null || !item.required)
        {
            Feedback($"<color=#FF7A6B>MALI!</color> Hindi ginagamit ang <b>{label}</b> sa {dishName}.\nIbinalik ito sa lagayan.", 3.5f);
            return false;
        }
        if (placedNames.Contains(ing.ingredientName))
        {
            Feedback($"Nasa mesa na ang <b>{label}</b>.", 2.5f);
            return false;
        }

        placedNames.Add(ing.ingredientName);
        placed.Add(ing);
        ing.heldBySystem = false;
        ing.RestoreOriginalScale();
        ing.SetColliders(true);

        Transform slot = (slots != null && nextSlot < slots.Length) ? slots[nextSlot++] : tableZone;
        StartCoroutine(FlyToSlot(ing, slot));

        int n = placedNames.Count, total = RequiredCount;
        Feedback($"<color=#8BE08B>TAMA!</color> <b>{label}</b> - nasa mesa na.  ({n}/{total})", 2.5f);
        RefreshUI();
        if (n >= total) StartCoroutine(Complete());
        return true;
    }

    IEnumerator FlyToSlot(IngredientInteractable ing, Transform slot)
    {
        Transform tr = ing.transform;
        Vector3 startPos = tr.position;
        Quaternion startRot = tr.rotation;

        // Work out the final pose: upright (original orientation), bounds-bottom on the table.
        tr.rotation = ing.HomeRotation;
        tr.position = slot.position;
        Vector3 finalPos = slot.position;
        var rends = ing.GetComponentsInChildren<Renderer>();
        if (rends.Length > 0)
        {
            Bounds b = rends[0].bounds;
            foreach (var r in rends) b.Encapsulate(r.bounds);
            finalPos += new Vector3(slot.position.x - b.center.x, slot.position.y - b.min.y + 0.002f, slot.position.z - b.center.z);
        }
        Quaternion finalRot = tr.rotation;
        tr.SetPositionAndRotation(startPos, startRot);

        const float dur = 0.4f;
        for (float t = 0f; t < 1f; t += Time.deltaTime / dur)
        {
            float e = Mathf.SmoothStep(0f, 1f, t);
            Vector3 p = Vector3.Lerp(startPos, finalPos, e);
            p.y += Mathf.Sin(e * Mathf.PI) * 0.12f;   // small hop
            tr.SetPositionAndRotation(p, Quaternion.Slerp(startRot, finalRot, e));
            yield return null;
        }
        tr.SetPositionAndRotation(finalPos, finalRot);
        ing.CaptureHome();
    }

    IEnumerator Complete()
    {
        complete = true;
        yield return new WaitForSeconds(completeDelay);
        if (completePanel == null)
        {
            Feedback("<color=#FFD45A>GOOD JOB!</color> Kumpleto na ang mga kailangan.", 2.5f);
            yield break;
        }
        // The GOOD JOB panel already says it — showing the HUD card too stacked 3 panels (HUD card + panel +
        // wall checklist) and hid the NEXT LEVEL text (C7 QA, 2026-11-20). Hide the HUD card instead.
        if (hudCanvas != null) hudCanvas.gameObject.SetActive(false);
        feedbackUntil = 0f;
        // The panel spawns in front of the wall checklist and has the same dark/gold style → both became
        // unreadable where they overlap (C7 QA 2026-11-23). The list is complete and the panel says so
        // ("Level 1 [OK]"), so hide the board while the panel is up.
        var board = checklistText != null ? checklistText.GetComponentInParent<Canvas>(true) : null;
        if (board != null) board.rootCanvas.gameObject.SetActive(false);

        var cam = Camera.main;
        if (cam != null)
        {
            Vector3 fwd = cam.transform.forward; fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            fwd.Normalize();
            completePanel.transform.SetPositionAndRotation(
                cam.transform.position + fwd * 1.5f + Vector3.down * 0.05f,
                Quaternion.LookRotation(fwd));
            var canvas = completePanel.GetComponent<Canvas>();
            if (canvas != null) canvas.worldCamera = cam;
        }
        completePanel.SetActive(true);
    }

    /// <summary>NEXT LEVEL button (GazeButton.onGaze).</summary>
    public void GoNextLevel()
    {
        if (loading) return;
        loading = true;
        SceneManager.LoadScene(nextScene);
    }

    // ── UI ──

    void Feedback(string msg, float seconds)
    {
        if (hudFeedback == null) return;
        hudFeedback.text = msg;
        feedbackUntil = Time.time + seconds;
        if (hudCanvas != null && !SafetyBriefing.IsShowing) hudCanvas.gameObject.SetActive(true);
    }

    void RefreshUI()
    {
        int n = placedNames.Count, total = RequiredCount;
        if (hudTitle != null)
            hudTitle.text = $"IHANDA ANG KAILANGAN SA {dishName.ToUpper()}   <color=#FFD45A>{n}/{total}</color>";

        if (checklistText == null) return;
        var sb = new System.Text.StringBuilder();
        sb.Append("<b>KAILANGAN SA ").Append(dishName.ToUpper()).Append("</b>  <color=#FFD45A>").Append(n).Append('/').Append(total).Append("</color>\n");
        var req = new List<PrepItem>();
        foreach (var it in items) if (it.required) req.Add(it);
        int split = checklistText2 != null ? (req.Count + 1) / 2 : req.Count;
        var sb2 = new System.Text.StringBuilder("\n");   // keeps column 2 aligned under the header line
        for (int k = 0; k < req.Count; k++)
        {
            var i = req[k];
            bool done = placedNames.Contains(i.ingredientName);
            (k < split ? sb : sb2).Append(done ? "<color=#8BE08B>[OK]  <s>" : "<color=#F3E7D3>[  ]  ")
              .Append(i.label)
              .Append(done ? "</s></color>\n" : "</color>\n");
        }
        checklistText.text = sb.ToString();
        if (checklistText2 != null) checklistText2.text = sb2.ToString();
    }
}
