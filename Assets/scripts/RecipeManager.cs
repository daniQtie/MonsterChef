using UnityEngine;
using TMPro;
using System.Collections;

public class RecipeManager : MonoBehaviour
{
    [Header("UI References")]
    public TextMeshProUGUI instructionText;
    public TextMeshProUGUI stepCounterText;
    public TextMeshProUGUI recipeTitleText;
    public TextMeshProUGUI feedbackText;     // NEW — shows ✓/✗ feedback
    public TextMeshProUGUI scoreText;        // NEW — score display
    public GameObject nextStepButton;
    public GameObject completionPanel;

    // ── Recipe Step Definition ───────────────────────────────
    public enum StepType
    {
        Add,      // grab ingredient -> drop in pot (the original mechanic)
        Cut,      // slice an ingredient at the cutting board N times
        Measure,  // pour N tablespoons of an ingredient
        Stir,     // click once to start, click again to stop; auto-completes after `duration` s
        Cook      // wait out a (compressed) simmer timer of `duration` seconds
    }

    [System.Serializable]
    public class RecipeStep
    {
        public string instruction;
        public string requiredIngredient;  // empty = no ingredient needed (info step)
        public StepType type = StepType.Add;
        public int requiredQuantity = 0;    // Measure: tbsp; Cut: slices
        public float duration = 0f;         // Stir/Cook: seconds (compressed)
    }

    // ── All Recipes ──────────────────────────────────────────
    static readonly RecipeStep[] AdoboSteps = {
        new() { instruction = "Cut the Chicken: carry it to the board, hold the knife, press CHOP x9.", type = StepType.Cut, requiredIngredient = "Chicken", requiredQuantity = 9 },
        new() { instruction = "Cut the Garlic: carry it to the board, hold the knife, press CHOP x6.",  type = StepType.Cut, requiredIngredient = "Garlic",  requiredQuantity = 6 },
        new() { instruction = "Place the Chicken in the pot.",            requiredIngredient = "Chicken" },
        new() { instruction = "Hold the SoySauce over the pot. Pour 2 tbsp (press CHOP/POUR).", type = StepType.Measure, requiredIngredient = "SoySauce", requiredQuantity = 2 },
        new() { instruction = "Hold the Vinegar over the pot. Pour 1 tbsp.",                    type = StepType.Measure, requiredIngredient = "Vinegar",  requiredQuantity = 1 },
        new() { instruction = "Add the crushed Garlic.",                  requiredIngredient = "Garlic" },
        new() { instruction = "Add Bay Leaves for aroma.",                requiredIngredient = "BayLeaves" },
        new() { instruction = "Stir the pot — CLICK to start, CLICK again to stop.",   type = StepType.Stir, duration = 3f },
        new() { instruction = "Simmer 20 min (compressed). Wait...",      type = StepType.Cook, duration = 15f },
        new() { instruction = "Adobo is done. Serve hot!",                requiredIngredient = "" }
    };

    // Sinigang na Baboy — approved by Niel 2026-11-15 (see NIGHTLY_PROGRESS.md).
    static readonly RecipeStep[] SinigangSteps = {
        new() { instruction = "Cut the Onion: carry it to the board, hold the knife, press CHOP x4.",  type = StepType.Cut, requiredIngredient = "Onion",  requiredQuantity = 4 },
        new() { instruction = "Cut the Tomato: carry it to the board, hold the knife, press CHOP x4.", type = StepType.Cut, requiredIngredient = "Tomato", requiredQuantity = 4 },
        new() { instruction = "Cut the Radish (labanos): press CHOP x6.",                              type = StepType.Cut, requiredIngredient = "Radish", requiredQuantity = 6 },
        new() { instruction = "Pour the Water into the pot.",             requiredIngredient = "Water" },
        new() { instruction = "Add the Pork to the pot.",                 requiredIngredient = "Pork" },
        new() { instruction = "Add the sliced Onion.",                    requiredIngredient = "Onion" },
        new() { instruction = "Add the sliced Tomato.",                   requiredIngredient = "Tomato" },
        new() { instruction = "Boil until the pork is tender (compressed). Wait...", type = StepType.Cook, duration = 12f },
        new() { instruction = "Add the Sinigang Mix for the sour broth.", requiredIngredient = "SinigangMix" },
        new() { instruction = "Add the sliced Radish.",                   requiredIngredient = "Radish" },
        new() { instruction = "Add the Kangkong.",                        requiredIngredient = "Kangkong" },
        new() { instruction = "Hold the Patis over the pot. Pour 1 tbsp.", type = StepType.Measure, requiredIngredient = "Patis", requiredQuantity = 1 },
        new() { instruction = "Stir the pot — CLICK to start, CLICK again to stop.", type = StepType.Stir, duration = 3f },
        new() { instruction = "Sinigang is done. Serve hot!",             requiredIngredient = "" }
    };

    // Beef Kaldereta (Pinoy style) — approved by Niel 2026-11-23 (see NIGHTLY_PROGRESS.md):
    // cooked in the KALDERO, water from the pitcher, no measure step, served on a PLATE.
    static readonly RecipeStep[] KalderetaSteps = {
        new() { instruction = "Cut the Beef: carry it to the board, hold the knife, press CHOP x6.",    type = StepType.Cut, requiredIngredient = "Beef",   requiredQuantity = 6 },
        new() { instruction = "Cut the Garlic: carry it to the board, hold the knife, press CHOP x6.",  type = StepType.Cut, requiredIngredient = "Garlic", requiredQuantity = 6 },
        new() { instruction = "Cut the Onion: carry it to the board, hold the knife, press CHOP x4.",   type = StepType.Cut, requiredIngredient = "Onion",  requiredQuantity = 4 },
        new() { instruction = "Cut the Potato: carry it to the board, hold the knife, press CHOP x4.",  type = StepType.Cut, requiredIngredient = "Potato", requiredQuantity = 4 },
        new() { instruction = "Cut the Carrot: carry it to the board, hold the knife, press CHOP x4.",  type = StepType.Cut, requiredIngredient = "Carrot", requiredQuantity = 4 },
        new() { instruction = "Saute: add the minced Garlic to the pot.", requiredIngredient = "Garlic" },
        new() { instruction = "Add the sliced Onion.",                    requiredIngredient = "Onion" },
        new() { instruction = "Add the Beef cubes.",                      requiredIngredient = "Beef" },
        new() { instruction = "Pour in the Tomato Sauce.",                requiredIngredient = "TomatoSauce" },
        new() { instruction = "Pour the Water into the pot.",             requiredIngredient = "Water" },
        new() { instruction = "Simmer until the beef is tender (compressed). Wait...", type = StepType.Cook, duration = 12f },
        new() { instruction = "Add the diced Potato.",                    requiredIngredient = "Potato" },
        new() { instruction = "Add the diced Carrot.",                    requiredIngredient = "Carrot" },
        new() { instruction = "Stir in the Liver Spread.",                requiredIngredient = "LiverSpread" },
        new() { instruction = "Add the Bell Pepper.",                     requiredIngredient = "BellPepper" },
        new() { instruction = "Stir the pot — CLICK to start, CLICK again to stop.", type = StepType.Stir, duration = 3f },
        new() { instruction = "Kaldereta is done. Serve hot!",            requiredIngredient = "" }
    };

    // Chicken Curry (Pinoy style) — approved by Niel 2026-11-19 (see NIGHTLY_PROGRESS.md):
    // onion kept, garlic is cut (mince like Adobo), cooked in the PAN, bell pepper kept, served on a PLATE.
    static readonly RecipeStep[] CurrySteps = {
        new() { instruction = "Cut the Chicken: carry it to the board, hold the knife, press CHOP x9.", type = StepType.Cut, requiredIngredient = "Chicken", requiredQuantity = 9 },
        new() { instruction = "Cut the Garlic: carry it to the board, hold the knife, press CHOP x6.",  type = StepType.Cut, requiredIngredient = "Garlic",  requiredQuantity = 6 },
        new() { instruction = "Cut the Onion: carry it to the board, hold the knife, press CHOP x4.",   type = StepType.Cut, requiredIngredient = "Onion",   requiredQuantity = 4 },
        new() { instruction = "Cut the Potato: carry it to the board, hold the knife, press CHOP x4.",  type = StepType.Cut, requiredIngredient = "Potato",  requiredQuantity = 4 },
        new() { instruction = "Cut the Carrot: carry it to the board, hold the knife, press CHOP x4.",  type = StepType.Cut, requiredIngredient = "Carrot",  requiredQuantity = 4 },
        new() { instruction = "Saute: add the minced Garlic to the pan.", requiredIngredient = "Garlic" },
        new() { instruction = "Add the sliced Onion.",                    requiredIngredient = "Onion" },
        new() { instruction = "Add the Chicken pieces.",                  requiredIngredient = "Chicken" },
        new() { instruction = "Hold the Patis over the pan. Pour 1 tbsp.", type = StepType.Measure, requiredIngredient = "Patis", requiredQuantity = 1 },
        new() { instruction = "Sprinkle in the Curry Powder.",            requiredIngredient = "CurryPowder" },
        new() { instruction = "Pour in the Coconut Milk (gata).",         requiredIngredient = "CoconutMilk" },
        new() { instruction = "Add the diced Potato.",                    requiredIngredient = "Potato" },
        new() { instruction = "Add the diced Carrot.",                    requiredIngredient = "Carrot" },
        new() { instruction = "Simmer until the chicken is tender (compressed). Wait...", type = StepType.Cook, duration = 12f },
        new() { instruction = "Add the Bell Pepper.",                     requiredIngredient = "BellPepper" },
        new() { instruction = "Stir the pan — CLICK to start, CLICK again to stop.", type = StepType.Stir, duration = 3f },
        new() { instruction = "Curry is done. Serve hot!",                requiredIngredient = "" }
    };

    // ── Runtime State ────────────────────────────────────────
    RecipeStep[] currentSteps;
    int currentStep = 0;
    int score = 100;
    int errorCount = 0;

    // Read-only views for the head-locked ScoreHUD / result card.
    public int  Score      => score;
    public int  ErrorCount => errorCount;
    public bool IsComplete { get; private set; }
    public int  Stars      { get; private set; }
    string recipeName;
    float startTime;

    /// <summary>Set by the editor-only PlaythroughTestRunner so automated test runs never write
    /// fake results to Firestore / the CSV / PlayerPrefs. Always false in real play.</summary>
    public static bool SuppressResultLogging;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => SuppressResultLogging = false;

    int measureCount = 0;  // Measure step: how many tbsp poured so far
    public int MeasureCount => measureCount;

    bool HasStep => currentSteps != null && currentStep < currentSteps.Length;

    public string CurrentRequiredIngredient => HasStep ? currentSteps[currentStep].requiredIngredient : "";
    public StepType CurrentStepType        => HasStep ? currentSteps[currentStep].type : StepType.Add;
    public int   CurrentRequiredQuantity   => HasStep ? currentSteps[currentStep].requiredQuantity : 0;
    public float CurrentDuration           => HasStep ? currentSteps[currentStep].duration : 0f;

    // ── Progress info (for props like the finished-dish reveal) ───────────────
    public int  CurrentStepIndex => currentStep;
    public int  StepCount        => currentSteps != null ? currentSteps.Length : 0;
    /// <summary>True once the player reaches the final "Serve" step.</summary>
    public bool IsServeStep      => currentSteps != null && currentStep >= currentSteps.Length - 1;
    public string RecipeName     => recipeName;

    /// <summary>
    /// Generic completion for Cut/Measure/Stir/Cook steps, reported by their station
    /// component. <paramref name="penalty"/> is points to deduct (0 = perfect technique);
    /// any penalty also counts as an error for the star rating.
    /// </summary>
    public void CompleteCurrentStep(int penalty, string okMessage)
    {
        if (penalty > 0)
        {
            score = Mathf.Max(0, score - penalty);
            errorCount++;
            ShowFeedback($"{okMessage}  (-{penalty})", new Color(1f, 0.6f, 0f)); // orange = imperfect
        }
        else
        {
            ShowFeedback(okMessage, Color.green);
        }
        UpdateUI();
        AdvanceStep();
    }

    void Start()
    {
        recipeName = PlayerPrefs.GetString("Recipe", "Adobo");
        currentSteps = recipeName switch
        {
            "Sinigang"  => SinigangSteps,
            "Kaldereta" => KalderetaSteps,
            "Curry"     => CurrySteps,
            _           => AdoboSteps
        };

        if (completionPanel) completionPanel.SetActive(false);
        if (nextStepButton)  nextStepButton.SetActive(true);
        if (feedbackText)    feedbackText.text = "";

        startTime = Time.time;
        UpdateUI();
    }

    // ── Called by GrabSystem when the player drops an ingredient in the pot ──────
    // Returns true only when it was a CORRECT add (so the caller consumes the ingredient).
    public bool TryAddIngredient(string ingredient)
    {
        string required = CurrentRequiredIngredient;

        // Non-Add steps (cut/measure/stir/cook): nothing should go into the pot yet.
        if (CurrentStepType != StepType.Add)
        {
            // Right ingredient, wrong action (e.g. dropping the chicken you should be CUTTING):
            // remind the player, but don't penalise — they have the correct item.
            if (!string.IsNullOrEmpty(required) && ingredient == required)
            {
                string action = CurrentStepType switch
                {
                    StepType.Cut     => "Cut it on the board first!",
                    StepType.Measure => "Pour it over the pot (press POUR), don't drop it!",
                    StepType.Stir    => "Stir the pot first!",
                    StepType.Cook    => "Let it cook first!",
                    _                => "Finish the current step first!"
                };
                ShowFeedback(action, Color.yellow);
                return false;
            }
            // A genuinely wrong ingredient dumped in the pot is a mistake -> deduct.
            score = Mathf.Max(0, score - 10);
            errorCount++;
            ShowFeedback("[X] Wrong! That doesn't go in yet  (-10)", Color.red);
            UpdateUI();
            return false;
        }

        if (string.IsNullOrEmpty(required))
        {
            ShowFeedback("Press Next to continue", Color.cyan);
            return false;
        }

        if (ingredient == required)
        {
            ShowFeedback($"[OK] Correct! Added {ingredient}", Color.green);
            AdvanceStep();
            return true;
        }

        score = Mathf.Max(0, score - 10);
        errorCount++;
        ShowFeedback($"[X] Wrong! Recipe needs {required}  (-10)", Color.red);
        UpdateUI();
        return false;
    }

    public void NextStep()
    {
        // Manual advance (for info steps or skip)
        if (string.IsNullOrEmpty(CurrentRequiredIngredient))
            AdvanceStep();
        else
            ShowFeedback("Add the required ingredient first!", Color.yellow);
    }

    void AdvanceStep()
    {
        if (currentStep >= currentSteps.Length - 1)
        {
            ShowCompletion();
            return;
        }
        currentStep++;
        measureCount = 0;     // reset for the next step
        UpdateUI();
    }

    /// <summary>
    /// One tablespoon poured. Returns true if it counted (right ingredient + still under
    /// quota). When the required quantity is reached, the step advances automatically.
    /// </summary>
    public bool TryPour(string ingredient)
    {
        if (CurrentStepType != StepType.Measure)
        {
            ShowFeedback("Nothing to pour right now", Color.yellow);
            return false;
        }
        if (ingredient != CurrentRequiredIngredient)
        {
            score = Mathf.Max(0, score - 10);
            errorCount++;
            ShowFeedback($"[X] Wrong! Recipe needs {CurrentRequiredIngredient}", Color.red);
            UpdateUI();
            return false;
        }
        int need = Mathf.Max(1, CurrentRequiredQuantity);
        if (measureCount >= need) return false;

        measureCount++;
        ShowFeedback($"+1 tbsp ({measureCount}/{need})", Color.green);
        if (measureCount >= need) CompleteCurrentStep(0, $"[OK] {ingredient} measured!");
        else UpdateUI();
        return true;
    }

    /// <summary>Overwrite the on-screen instruction line (used by the serve-to-hand prompt).
    /// Persists until the next UpdateUI/step change.</summary>
    public void SetInstruction(string msg) { if (instructionText) instructionText.text = msg; }

    void UpdateUI()
    {
        if (recipeTitleText)  recipeTitleText.text = recipeName;
        if (instructionText)  instructionText.text = currentSteps[currentStep].instruction;
        if (stepCounterText)  stepCounterText.text = $"Step {currentStep + 1} / {currentSteps.Length}";
        if (scoreText)        scoreText.text = $"Score: {score}";
    }

    void ShowFeedback(string msg, Color c)
    {
        if (feedbackText == null) return;
        feedbackText.text = msg;
        feedbackText.color = c;
        StopAllCoroutines();
        StartCoroutine(ClearFeedback());
    }

    IEnumerator ClearFeedback()
    {
        yield return new WaitForSeconds(2.5f);
        if (feedbackText) feedbackText.text = "";
    }

    /// <summary>Safety rule broken (SafetyMonitor): deduct points + count as an error.</summary>
    public void ApplySafetyPenalty(int penalty, string reason)
    {
        if (penalty <= 0) return;
        score = Mathf.Max(0, score - penalty);
        errorCount++;
        ShowFeedback($"SAFETY: {reason}  (-{penalty})", new Color(1f, 0.45f, 0.2f));
        UpdateUI();
    }

    void ShowCompletion()
    {
        // Last safety check (e.g. gas left on) BEFORE the score/stars are computed + logged.
        if (SafetyMonitor.Instance != null) SafetyMonitor.Instance.OnBeforeCompletion(this);

        int stars = (errorCount == 0) ? 3 : (errorCount <= 2 ? 2 : 1);
        Stars = stars;
        IsComplete = true;
        string starStr = new string('*', stars);

        if (instructionText)
            instructionText.text = $"{recipeName} Complete!\nScore: {score}\nRating: {starStr}";

        if (stepCounterText)
            stepCounterText.text = $"Step {currentSteps.Length} / {currentSteps.Length}";

        if (nextStepButton)  nextStepButton.SetActive(false);
        if (completionPanel) completionPanel.SetActive(true);

        if (SuppressResultLogging) { Debug.Log($"[RecipeManager] Test run — result NOT logged ({recipeName} {score}, {stars}*)"); return; }

        // Save result for thesis data (local PlayerPrefs)
        PlayerPrefs.SetInt($"Score_{recipeName}", score);
        PlayerPrefs.SetInt($"Stars_{recipeName}", stars);
        PlayerPrefs.SetInt($"Errors_{recipeName}", errorCount);
        PlayerPrefs.SetInt($"Completed_{recipeName}", 1);
        PlayerPrefs.Save();

        // Auto-log to CSV file (local backup)
        float totalTime = Time.time - startTime;
        DataLogger.LogResult(
            StudentProfile.StudentName,
            StudentProfile.StudentSection,
            recipeName,
            score,
            errorCount,
            totalTime,
            stars
        );

        // Auto-log to Firestore (online)
        FirestoreScoreLogger.LogScore(recipeName, score, errorCount, totalTime, stars);
    }
}
