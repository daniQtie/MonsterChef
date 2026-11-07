using UnityEngine;

/// <summary>
/// Drives a ladle that stirs the pot during the Stir step. It does NOT change the stir
/// mechanic — the player still HOLDs the action button near the pot (see StirStation);
/// this component just visualises that input by orbiting the ladle around the pot center
/// (dipped into the pot) while stirring, and hiding it otherwise.
///
/// Placed + wired by Assets/Editor/BuildAdoboProps.cs.
/// </summary>
public class LadleStirrer : MonoBehaviour
{
    [Header("Refs (wired by BuildAdoboProps.cs)")]
    [Tooltip("The ladle model transform (child). Hidden until the player stirs.")]
    public Transform ladle;
    [Tooltip("Pot center anchor (CookingPot_Active).")]
    public Transform potAnchor;

    [Header("Stir motion")]
    public float orbitRadius = 0.06f;     // how wide the ladle circles, meters
    public float orbitSpeed  = 300f;      // degrees / second
    public float dipDepth    = 0.015f;    // how far the bowl sits below the rim
    public float bob         = 0.012f;    // vertical wobble while stirring
    [Tooltip("Extra tilt of the ladle so the bowl points down into the pot.")]
    public Vector3 ladleTilt = new Vector3(35f, 0f, 0f);

    RecipeManager rm;
    GrabSystem grab;
    float angle;

    void Awake()
    {
        rm = FindFirstObjectByType<RecipeManager>();
        grab = FindFirstObjectByType<GrabSystem>();
        if (ladle != null) ladle.gameObject.SetActive(false);
    }

    bool stirringNow;

    /// <summary>Toggle-driven: StirStation calls this with `active` set each frame.</summary>
    public void SetStirring(bool active) => stirringNow = active;

    /// <summary>[Legacy] one-shot stir — kept for callers that still use it.</summary>
    public void TriggerOneStir() => stirringNow = true;

    void Update()
    {
        if (ladle == null || potAnchor == null) return;

        bool stirStep = rm != null && rm.CurrentStepType == RecipeManager.StepType.Stir;

        // Auto-hide when not in stir step or not currently stirring.
        if (!stirStep || !stirringNow)
        {
            if (ladle.gameObject.activeSelf) ladle.gameObject.SetActive(false);
            return;
        }

        if (!ladle.gameObject.activeSelf) ladle.gameObject.SetActive(true);

        // Continuous orbit while stirring.
        angle += orbitSpeed * Time.deltaTime;
        float r = angle * Mathf.Deg2Rad;

        Vector3 center = potAnchor.position - Vector3.up * dipDepth;
        Vector3 pos = center + new Vector3(Mathf.Cos(r), 0f, Mathf.Sin(r)) * orbitRadius;
        pos.y += Mathf.Sin(r * 2f) * bob;
        ladle.position = pos;

        // Keep the bowl pointing inward/down while the handle sweeps around the rim.
        ladle.rotation = Quaternion.Euler(0f, -angle, 0f) * Quaternion.Euler(ladleTilt);
    }
}
