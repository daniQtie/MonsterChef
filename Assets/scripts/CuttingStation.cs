using UnityEngine;

/// <summary>
/// Cutting board orchestrator. The player brings the cut-target ingredient to the board
/// (releases it here via GrabSystem) and holds the knife. Pressing the CHOP button
/// (GrabSystem) calls DoChop(); after the required chops the piece becomes diced cubes,
/// which themselves become the grabbable ingredient for the later Add step.
/// </summary>
public class CuttingStation : MonoBehaviour
{
    [Header("Refs (wired by BuildCookingStations.cs)")]
    public Transform boardSlot;      // where the ingredient sits / cubes spawn
    public TextMesh counterLabel;    // world-space guide

    [Header("Dicing")]
    public int dicedCubes = 6;
    public float cubeSize = 0.04f;
    public float diceRadius = 0.05f;

    RecipeManager rm;
    HandController hand;
    GrabSystem grab;

    IngredientInteractable placed;
    int slices;
    bool wasCut;
    string lastIng;

    void Awake()
    {
        rm = FindFirstObjectByType<RecipeManager>();
        hand = FindFirstObjectByType<HandController>();
        grab = FindFirstObjectByType<GrabSystem>();
    }

    bool IsCutStep => rm != null && rm.CurrentStepType == RecipeManager.StepType.Cut
                      && !string.IsNullOrEmpty(rm.CurrentRequiredIngredient);
    bool KnifeHeld => grab != null && grab.HoldingKnife;

    public Transform BoardSlot => boardSlot != null ? boardSlot : transform;
    public bool HasPlaced => placed != null;
    /// <summary>The ingredient currently on the board (FirstPersonArms rests the left hand on it while chopping).</summary>
    public IngredientInteractable Placed => placed;

    /// <summary>Called by GrabSystem when the cut-target ingredient is released onto the board.</summary>
    public void OnIngredientPlaced(IngredientInteractable ing)
    {
        placed = ing;
        ing.placedOnBoard = true;
        ing.heldBySystem = false;
        ing.SetColliders(false);
        ing.transform.position = BoardSlot.position;
        // Reset rotation to the board's orientation. Without this the ingredient keeps
        // the "held pose" rotation it had in the hand, which then carries into the diced
        // pieces (wrong rotation on the board). With it upright, whatever rotation/scale
        // you author on _SlicedChunks in Edit mode is exactly what appears when diced.
        ing.transform.rotation = BoardSlot.rotation;
        slices = 0;
        UpdateGuide();
    }

    void Update()
    {
        bool cut = IsCutStep;
        string ing = cut ? rm.CurrentRequiredIngredient : null;
        if (cut != wasCut || ing != lastIng)
        {
            wasCut = cut;
            lastIng = ing;
            slices = 0;
            placed = null;
        }
        UpdateGuide();
    }

    void UpdateGuide()
    {
        if (counterLabel == null) return;
        if (!IsCutStep) { counterLabel.text = ""; return; }
        if (placed == null) counterLabel.text = $"Bring the {rm.CurrentRequiredIngredient}\nto the board";
        else if (!KnifeHeld) counterLabel.text = "Grab the KNIFE";
        else counterLabel.text = $"CHOP (chop button)  {slices}/{Mathf.Max(1, rm.CurrentRequiredQuantity)}";
    }

    /// <summary>One chop. Called by GrabSystem when the chop button is pressed while holding the knife.</summary>
    public void DoChop()
    {
        if (!IsCutStep || placed == null) return;
        SafetyMonitor.NotifyChop();   // −10 once if hands weren't washed first
        if (hand != null) hand.PlayChop();
        slices++;

        // If this ingredient has pre-cut chunks (chicken/garlic), reveal one wave;
        // otherwise fall back to the legacy "shrink the whole thing" feedback.
        var sliced = placed != null ? placed.GetComponent<SlicedIngredient>() : null;
        if (sliced != null) sliced.RevealNext();
        else if (placed != null) placed.transform.localScale *= 0.88f;

        UpdateGuide();
        if (slices >= Mathf.Max(1, rm.CurrentRequiredQuantity)) Dice();
    }

    void Dice()
    {
        string ingName = rm.CurrentRequiredIngredient;
        // Where do the diced pieces appear? Per-ingredient flag:
        //  - dicedReturnsHome ON:  at the ingredient's original spot (e.g. a serving plate
        //    placed there).  ←  Chicken
        //  - dicedReturnsHome OFF: stay on the cutting board.  ←  Garlic
        bool returnHome = placed != null && placed.dicedReturnsHome && placed.HomeCaptured;
        Vector3 center = returnHome ? placed.HomePos : BoardSlot.position;

        var sliced = placed != null ? placed.GetComponent<SlicedIngredient>() : null;
        var group = new GameObject($"Diced_{ingName}");
        group.transform.position = center;

        if (sliced != null)
        {
            // New path: use the real pre-cut chunks (chicken parts / garlic mince).
            sliced.DetachChunksTo(group.transform);
            if (placed != null) placed.gameObject.SetActive(false);
        }
        else
        {
            // Legacy path: spawn the cube primitives so untouched ingredients still work.
            Color col = ColorFor(ingName);
            if (placed != null) placed.gameObject.SetActive(false);
            for (int i = 0; i < dicedCubes; i++)
            {
                var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
                c.transform.SetParent(group.transform, true);
                float a = (i / (float)dicedCubes) * Mathf.PI * 2f;
                c.transform.position = center
                    + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * diceRadius
                    + Vector3.up * 0.01f;
                c.transform.localScale = Vector3.one * cubeSize;
                c.transform.rotation = Random.rotation;
                var r = c.GetComponent<Renderer>();
                if (r != null) { r.sharedMaterial = new Material(Shader.Find("Standard")); r.material.color = col; }
                var cc = c.GetComponent<Collider>();
                if (cc != null) Destroy(cc);
            }
        }

        var ii = group.AddComponent<IngredientInteractable>();
        ii.ingredientName = ingName;
        ii.consumeOnUse = true;

        placed = null;
        rm.CompleteCurrentStep(0, $"[OK] Diced {ingName}!");
    }

    static Color ColorFor(string n)
    {
        switch (n)
        {
            case "Chicken":  return new Color(0.95f, 0.78f, 0.72f);
            case "Garlic":   return new Color(0.96f, 0.95f, 0.86f);
            case "Pork":     return new Color(0.92f, 0.62f, 0.62f);
            case "Beef":     return new Color(0.62f, 0.30f, 0.28f);
            case "Onion":    return new Color(0.85f, 0.80f, 0.92f);
            case "Tomato":   return new Color(0.90f, 0.30f, 0.25f);
            case "Carrot":   return new Color(0.95f, 0.55f, 0.20f);
            case "Potato":   return new Color(0.85f, 0.75f, 0.55f);
            case "Radish":   return new Color(0.95f, 0.92f, 0.90f);
            default:         return new Color(0.82f, 0.80f, 0.70f);
        }
    }
}
