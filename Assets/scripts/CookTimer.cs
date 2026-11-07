using UnityEngine;

/// <summary>
/// Cook (simmer) auto-timer. Starts when a Cook step becomes current; counts down
/// over RecipeStep.duration seconds, then advances the step automatically.
/// Compressed: 15s in real time can represent "20 simmering minutes" in the recipe.
/// </summary>
public class CookTimer : MonoBehaviour
{
    [Header("Refs (wired by BuildCookingStations.cs)")]
    public TextMesh guideLabel;

    RecipeManager rm;
    float elapsed;
    bool armed;

    void Awake() { rm = FindFirstObjectByType<RecipeManager>(); }

    bool IsCookStep => rm != null && rm.CurrentStepType == RecipeManager.StepType.Cook;

    void Update()
    {
        bool cook = IsCookStep;
        if (cook != armed) { armed = cook; elapsed = 0f; }
        if (!cook) { if (guideLabel != null) guideLabel.text = ""; return; }

        float need = Mathf.Max(1f, rm.CurrentDuration);
        elapsed += Time.deltaTime;
        if (elapsed >= need)
        {
            elapsed = need;
            rm.CompleteCurrentStep(0, "[OK] Simmered!");
            return;
        }
        if (guideLabel != null)
            guideLabel.text = $"SIMMERING…\n{Mathf.CeilToInt(need - elapsed)}s left";
    }
}
