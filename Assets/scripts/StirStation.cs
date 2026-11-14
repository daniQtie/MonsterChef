using UnityEngine;

/// <summary>
/// Stir orchestrator. Active only during a Stir step. TOGGLE mechanic:
///   • 1st click of the action button = START stirring (hand + ladle loop, progress accumulates)
///   • 2nd click                     = STOP stirring
///   • Auto-completes when accumulated stir time ≥ RecipeStep.duration seconds
///
/// The player doesn't have to hold the button. They flip stirring on/off with clicks.
/// </summary>
public class StirStation : MonoBehaviour
{
    [Header("Refs (wired by BuildCookingStations.cs)")]
    public TextMesh guideLabel;

    RecipeManager rm;
    GrabSystem grab;
    LadleStirrer ladle;

    bool  stirring;
    float progress;
    bool  prevActionHeld;
    bool  armed;

    void Awake()
    {
        rm    = FindFirstObjectByType<RecipeManager>();
        grab  = FindFirstObjectByType<GrabSystem>();
        ladle = FindFirstObjectByType<LadleStirrer>();
    }

    bool IsStirStep => rm != null && rm.CurrentStepType == RecipeManager.StepType.Stir;

    /// <summary>Test helper (editor / MCP): start or stop stirring as if the action button was clicked.</summary>
    public void DebugSetStirring(bool on) { stirring = on; }

    void Update()
    {
        bool stir = IsStirStep;

        // Rearm on step entry/exit.
        if (stir != armed)
        {
            armed = stir;
            progress = 0f;
            stirring = false;
            prevActionHeld = grab != null && grab.IsActionHeld();   // ignore already-held button carry-over
        }

        if (!stir)
        {
            if (grab != null && grab.Hand != null) grab.Hand.PlayStir(false);
            if (ladle != null) ladle.SetStirring(false);
            UpdateGuide(0f, 0f);
            return;
        }

        float need         = Mathf.Max(0.5f, rm.CurrentDuration);
        bool  nearPot      = grab != null && grab.PlayerNearPot();
        bool  hasSpoon     = grab != null && grab.HoldingSpoon;
        bool  actionHeld   = grab != null && grab.IsActionHeld();
        bool  actionDown   = actionHeld && !prevActionHeld;         // edge — button just pressed
        prevActionHeld     = actionHeld;

        // Releasing the spoon mid-stir stops the stirring.
        if (stirring && !hasSpoon) stirring = false;

        // Click toggles the stirring state — must be HOLDING THE SPOON near the pot.
        if (actionDown && hasSpoon && (nearPot || stirring))
            stirring = !stirring;

        // Drive the hand + ladle loop only while actually stirring.
        if (grab != null && grab.Hand != null) grab.Hand.PlayStir(stirring);
        if (ladle != null)                     ladle.SetStirring(stirring);

        // Accumulate progress while stirring.
        if (stirring)
        {
            progress += Time.deltaTime;
            if (progress >= need)
            {
                progress = need;
                stirring = false;
                if (grab != null && grab.Hand != null) grab.Hand.PlayStir(false);
                if (ladle != null) ladle.SetStirring(false);
                rm.CompleteCurrentStep(0, "[OK] Stirred!");
            }
        }

        UpdateGuide(progress, need);
    }

    void UpdateGuide(float p, float n)
    {
        if (guideLabel == null) return;
        if (!IsStirStep) { guideLabel.text = ""; return; }
        if (grab != null && !grab.HoldingSpoon)
            guideLabel.text = "Kunin ang SANDOK (grab button)";
        else if (grab == null || !grab.PlayerNearPot())
            guideLabel.text = "Lapit sa POT";
        else if (stirring)
            guideLabel.text = $"STIRRING... CLICK to stop\n{p:F1} / {n:F1}s";
        else
            guideLabel.text = $"CLICK to START stirring\n{p:F1} / {n:F1}s";
    }
}
