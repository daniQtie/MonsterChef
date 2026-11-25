using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

/// <summary>
/// Head-locked "SCORE 100" pill at the top-centre of the view (replaces the old wall board,
/// which is hidden until the tutorial is built). Flashes red with a floating "-10" when
/// points are deducted, and spawns a world-space RESULT card (score, stars, BACK TO MENU)
/// in front of the player when the recipe completes.
/// </summary>
public class ScoreHUD : MonoBehaviour
{
    [Header("Pill")]
    public TextMeshProUGUI scoreText;
    public TextMeshProUGUI deltaText;
    public Image pillBorder;

    [Header("Result card (world-space, starts hidden)")]
    public GameObject resultCard;
    public TextMeshProUGUI resultTitle;
    public TextMeshProUGUI resultBody;
    public string menuScene = "MainMenu";
    [Tooltip("Result card pitch range (deg, + = below eye level). The card follows the gaze inside this range.")]
    public float resultMinPitch = -10f, resultMaxPitch = 30f;
    [Tooltip("Degrees the result card sits ABOVE the gaze, so the placed dish under it stays visible.")]
    public float resultLiftDeg = 16f;

    static readonly Color Gold = new Color(1f, 0.83f, 0.35f);
    static readonly Color Red  = new Color(1f, 0.35f, 0.30f);

    RecipeManager rm;
    int last = int.MinValue;
    float deltaUntil;
    bool resultShown, loading;

    void Start()
    {
        rm = FindFirstObjectByType<RecipeManager>();
        if (resultCard) resultCard.SetActive(false);
        if (deltaText) deltaText.text = "";
    }

    void Update()
    {
        if (rm == null) { rm = FindFirstObjectByType<RecipeManager>(); if (rm == null) return; }
        int s = rm.Score;
        if (last == int.MinValue) last = s;
        if (s != last)
        {
            int d = s - last;
            if (deltaText) { deltaText.text = (d > 0 ? "+" : "") + d; deltaText.color = d < 0 ? Red : new Color(0.55f, 0.9f, 0.55f); }
            deltaUntil = Time.time + 1.6f;
            last = s;
        }

        bool flashing = Time.time < deltaUntil;
        if (scoreText) scoreText.text = $"SCORE  <color=#{(flashing ? "FF5A4D" : "FFD45A")}>{s}</color>";
        if (pillBorder) pillBorder.color = flashing ? Red : Gold;
        if (deltaText && !flashing && deltaText.text != "") deltaText.text = "";

        if (rm.IsComplete && !resultShown)
        {
            // Let the last safety pop-up (e.g. "TAMA! PINATAY ANG GAS" / "NAKALIMUTANG PATAYIN ANG GAS")
            // finish first — the card used to spawn on top of it and both became unreadable.
            if (completeAt < 0f)
            {
                completeAt = Time.time;
                // C6 QA: the last safety pop-up is lifted above the placed dish (SafetyMonitor.completeLift)
                // and would sit under this pill; its title already carries the (-10), so hide the pill now.
                foreach (Transform ch in transform) ch.gameObject.SetActive(false);
            }
            var sm = SafetyMonitor.Instance;
            bool popupBusy = sm != null && sm.IsPopupShowing;
            if (!popupBusy || Time.time - completeAt > maxWaitForPopup) ShowResult();
        }
    }

    [Tooltip("Max seconds the result card waits for a safety pop-up to close.")]
    public float maxWaitForPopup = 6f;
    float completeAt = -1f;

    /// <summary>True once the result card is on screen (checked by the playthrough test).</summary>
    public bool ResultShown => resultShown;

    void ShowResult()
    {
        resultShown = true;
        if (resultCard == null) return;

        // The card already shows the score — hide the head-locked SCORE pill so it can't sit on
        // top of the card (it renders over everything, and after placing the dish the player is
        // looking down, which puts the eye-level card exactly where the pill is).
        foreach (Transform ch in transform) ch.gameObject.SetActive(false);
        if (resultTitle) resultTitle.text = $"{rm.RecipeName.ToUpper()} COMPLETE!";
        if (resultBody)
            resultBody.text = $"Score: <color=#FFD45A>{rm.Score}</color>     Rating: <color=#FFD45A>{new string('*', Mathf.Max(1, rm.Stars))}</color>\n" +
                              $"<size=80%>Mga mali: {rm.ErrorCount}</size>";

        var cam = Camera.main;
        if (cam != null)
        {
            Vector3 fwd = cam.transform.forward; fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            fwd.Normalize();
            // S6 - follow the gaze PITCH (clamped): after setting the dish down the player looks ~35° down,
            // and an eye-level card sat 36° above the view centre (title + score cut off at the top).
            // C6 (Niel, 2026-11-23): lift the card resultLiftDeg ABOVE the gaze so the dish that was just
            // set down (at the view centre) stays visible under the card.
            float pitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(cam.transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg
                                      - resultLiftDeg, resultMinPitch, resultMaxPitch);   // + = looking down
            Vector3 dir = Quaternion.AngleAxis(pitch, Vector3.Cross(Vector3.up, fwd)) * fwd;
            resultCard.transform.SetPositionAndRotation(cam.transform.position + dir * 1.3f,
                                                        Quaternion.LookRotation(dir, Vector3.up));
            var c = resultCard.GetComponent<Canvas>();
            if (c != null) c.worldCamera = cam;
        }
        resultCard.SetActive(true);
    }

    /// <summary>BACK TO MENU button (GazeButton.onGaze).</summary>
    public void BackToMenu()
    {
        if (loading) return;
        loading = true;
        SceneManager.LoadScene(menuScene);
    }
}
