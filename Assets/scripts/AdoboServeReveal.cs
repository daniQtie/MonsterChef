using UnityEngine;
using System.Collections;

/// <summary>
/// Reveals the finished plated-adobo model on the serving plate once the player reaches
/// the final "Serve" step (RecipeManager.IsServeStep). The model starts hidden and pops
/// in with a small ease-out scale so it reads as "the dish is served".
///
/// Placed + wired by Assets/Editor/BuildAdoboProps.cs.
/// </summary>
public class AdoboServeReveal : MonoBehaviour
{
    [Header("Refs (wired by BuildAdoboProps.cs)")]
    [Tooltip("The finished plated-adobo model. Hidden until the Serve step.")]
    public GameObject platedAdobo;

    [Header("Pop-in")]
    public float popTime = 0.55f;
    public float startScaleFactor = 0.25f;

    RecipeManager rm;
    bool revealed;

    void Awake()
    {
        rm = FindFirstObjectByType<RecipeManager>();
        if (platedAdobo != null) platedAdobo.SetActive(false);
    }

    void Update()
    {
        if (revealed || rm == null || platedAdobo == null) return;
        // Only for Adobo, and only on the final Serve step.
        if (rm.RecipeName == "Adobo" && rm.IsServeStep)
        {
            revealed = true;
            platedAdobo.SetActive(true);
            StartCoroutine(PopIn());
        }
    }

    IEnumerator PopIn()
    {
        Vector3 target = platedAdobo.transform.localScale;
        Vector3 from = target * startScaleFactor;
        float t = 0f;
        platedAdobo.transform.localScale = from;
        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(0.05f, popTime);
            float e = 1f - (1f - t) * (1f - t);   // ease-out
            platedAdobo.transform.localScale = Vector3.Lerp(from, target, e);
            yield return null;
        }
        platedAdobo.transform.localScale = target;
    }
}
