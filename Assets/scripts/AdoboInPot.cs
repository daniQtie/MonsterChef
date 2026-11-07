using UnityEngine;

/// <summary>
/// Runtime visibility gate for the "adobo cooking in the pot" visual. The whole
/// AdoboInPot GameObject (sauce disc + chicken chunks + steam) is created by
/// AddAdoboInPot.cs (editor script). This component just watches the recipe and
/// shows the contents while the player is on the Stir or Cook step, hides otherwise.
///
/// Also drives a gentle idle bob on the chicken chunks so the stew reads as alive.
/// </summary>
public class AdoboInPot : MonoBehaviour
{
    [Tooltip("Chunks that gently bob up and down so the pot reads as simmering.")]
    public Transform[] bobbingChunks;
    [Tooltip("How high each chunk bobs (meters).")]
    public float bobAmplitude = 0.004f;
    [Tooltip("Cycles per second.")]
    public float bobSpeed = 1.4f;
    [Tooltip("Steam particles — enabled only while visible.")]
    public ParticleSystem steam;

    [Header("Boiling bubbles")]
    [Tooltip("White cubes that rise from below the sauce and pop at the top — repeat.")]
    public Transform[] bubbles;
    [Tooltip("How far below the surface bubbles START (meters).")]
    public float bubbleStartDepth = 0.04f;
    [Tooltip("How far ABOVE the surface bubbles pop before resetting.")]
    public float bubblePopHeight = 0.012f;
    [Tooltip("Seconds one bubble takes to rise from start to pop.")]
    public float bubbleRiseTime = 1.4f;
    [Tooltip("Sideways wobble as the bubble rises (meters).")]
    public float bubbleWobble = 0.008f;

    RecipeManager rm;
    Vector3[] chunkRestLocal;
    Vector3[] bubbleRestLocal;
    Vector3[] bubbleRestScale;
    float[]   bubblePhase;
    float[]   bubbleWobbleSeed;

    void Awake()
    {
        rm = FindFirstObjectByType<RecipeManager>();
        chunkRestLocal = new Vector3[bobbingChunks != null ? bobbingChunks.Length : 0];
        for (int i = 0; i < chunkRestLocal.Length; i++)
            if (bobbingChunks[i] != null) chunkRestLocal[i] = bobbingChunks[i].localPosition;

        int bn = bubbles != null ? bubbles.Length : 0;
        bubbleRestLocal  = new Vector3[bn];
        bubbleRestScale  = new Vector3[bn];
        bubblePhase      = new float[bn];
        bubbleWobbleSeed = new float[bn];
        for (int i = 0; i < bn; i++)
        {
            if (bubbles[i] == null) continue;
            bubbleRestLocal[i] = bubbles[i].localPosition;
            bubbleRestScale[i] = bubbles[i].localScale;   // keep the tiny baked size!
            // Stagger the bubbles so they're never all at the same height.
            bubblePhase[i] = (i / (float)bn);
            bubbleWobbleSeed[i] = Random.Range(0f, Mathf.PI * 2f);
        }
    }

    void Update()
    {
        // Show while the pot is being stirred, cooked, or served (Add-to-pot steps too).
        bool show = rm != null && (
            rm.CurrentStepType == RecipeManager.StepType.Stir ||
            rm.CurrentStepType == RecipeManager.StepType.Cook ||
            rm.IsServeStep);
        for (int i = 0; i < transform.childCount; i++)
            transform.GetChild(i).gameObject.SetActive(show);
        if (steam != null && steam.gameObject.activeSelf != show)
            steam.gameObject.SetActive(show);
        if (!show) return;

        // Gentle bob for each chunk, offset per index so they're not in phase.
        float t = Time.time * bobSpeed;
        for (int i = 0; i < chunkRestLocal.Length; i++)
        {
            if (bobbingChunks[i] == null) continue;
            var lp = chunkRestLocal[i];
            lp.y += Mathf.Sin(t + i * 1.7f) * bobAmplitude;
            bobbingChunks[i].localPosition = lp;
        }

        // Boiling bubbles — each cube rises from below the surface, pops at the top,
        // then loops back to the bottom. Sideways wobble + gentle scale pulse.
        for (int i = 0; i < bubbleRestLocal.Length; i++)
        {
            if (bubbles[i] == null) continue;

            // 0 = start (deep), 1 = pop (above surface). Loops via Repeat.
            bubblePhase[i] += Time.deltaTime / Mathf.Max(0.1f, bubbleRiseTime);
            float u = Mathf.Repeat(bubblePhase[i], 1f);

            // Ease-out so it slows near the surface (like a rising bubble).
            float eased = 1f - (1f - u) * (1f - u);
            float y = -bubbleStartDepth + (bubbleStartDepth + bubblePopHeight) * eased;

            // Sideways wobble + drift-back to rest X/Z.
            float ph = bubbleWobbleSeed[i] + Time.time * 3.0f;
            float xJit = Mathf.Sin(ph) * bubbleWobble;
            float zJit = Mathf.Cos(ph * 0.9f) * bubbleWobble;

            Vector3 lp = bubbleRestLocal[i];
            lp.x += xJit;
            lp.y += y;
            lp.z += zJit;
            bubbles[i].localPosition = lp;

            // Shrink near the pop moment (fades away visually). Multiplies the REST
            // scale (the tiny baked cube size) — never an absolute world scale.
            float visualScale = u < 0.85f ? 1f : Mathf.Lerp(1f, 0f, (u - 0.85f) / 0.15f);
            bubbles[i].localScale = bubbleRestScale[i] * Mathf.Max(0.05f, visualScale);
        }
    }
}
