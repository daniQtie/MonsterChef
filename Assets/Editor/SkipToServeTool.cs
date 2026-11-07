using UnityEditor;
using UnityEngine;

/// <summary>
/// One-click dev helper: enters Play mode and fast-forwards the Adobo recipe straight to
/// the FINISH — past the Stir + Cook (simmer) "waiting" — so the plated adobo appears in
/// the player's hand immediately (AdoboServeToHand). Drops the player facing a table so
/// you can test setting the dish down right away.
///
/// Menu: Tools -> Monster Chef -> Skip To Serve / Finish (play)   [shortcut: Ctrl+Alt+F]
///
/// Works whether or not you're already in Play mode (survives the domain reload via
/// SessionState), matching SkipToStirTool / SkipToCutTool.
/// </summary>
[InitializeOnLoad]
public static class SkipToServeTool
{
    const string PENDING = "MC_SkipToServe_Pending";

    static SkipToServeTool()
    {
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    [MenuItem("Tools/Monster Chef/Skip To Serve - Finish (play) %&f")]
    public static void SkipToServe()
    {
        if (EditorApplication.isPlaying) { DoSkip(); return; }
        SessionState.SetBool(PENDING, true);
        PlayerPrefs.SetString("Recipe", "Adobo");
        PlayerPrefs.Save();
        EditorApplication.isPlaying = true;
    }

    static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(PENDING, false))
        {
            SessionState.SetBool(PENDING, false);
            EditorApplication.update += WaitThenSkip;
        }
    }

    static double waitStart;
    static bool waiting;
    static void WaitThenSkip()
    {
        if (!waiting) { waiting = true; waitStart = EditorApplication.timeSinceStartup; }

        var rm = Object.FindFirstObjectByType<RecipeManager>();
        bool ready = rm != null && rm.StepCount > 0;
        bool timeout = EditorApplication.timeSinceStartup - waitStart > 3.0;

        if (ready || timeout || !EditorApplication.isPlaying)
        {
            EditorApplication.update -= WaitThenSkip;
            waiting = false;
            if (ready) DoSkip();
            else Debug.LogWarning("[SkipToServe] RecipeManager not ready — run the menu again in play.");
        }
    }

    static void DoSkip()
    {
        var rm = Object.FindFirstObjectByType<RecipeManager>();
        if (rm == null || rm.StepCount == 0) { Debug.LogWarning("[SkipToServe] no RecipeManager"); return; }

        // Advance through every step (Cut/Add/Measure/Stir/Cook) until we hit the Serve step,
        // which is what makes AdoboServeToHand put the dish in the hand.
        int guard = 0;
        while (!rm.IsServeStep && guard < 40)
        {
            rm.CompleteCurrentStep(0, "[skip]");
            guard++;
        }

        // Face a table so a surface sits in the reticle → the player can look + GRAB to set
        // the dish down right away. Prefer a sauce/veggie table, else the stove counter.
        var walk = Object.FindFirstObjectByType<HoldToWalk>();
        var table = GameObject.Find("SauceTable") ?? GameObject.Find("VeggieTable")
                    ?? GameObject.Find("StoveCounter");
        if (walk != null && table != null)
        {
            Vector3 tp = table.transform.position;
            Vector3 stand = tp + (walk.transform.position - tp).normalized * 1.1f;
            stand.y = walk.transform.position.y;
            walk.transform.position = stand;
            walk.transform.LookAt(new Vector3(tp.x, walk.transform.position.y, tp.z));
        }

        Debug.Log($"[SkipToServe] At Serve step — the adobo should now be in your hand. " +
                  $"Look at the table and press the GRAB button to set it down.");
    }
}
