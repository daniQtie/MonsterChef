using UnityEditor;
using UnityEngine;

/// <summary>
/// One-click dev helper: enters Play mode, fast-forwards the Adobo recipe to the Stir
/// step, and drops the player right next to the pot — so stir/spoon iteration doesn't
/// need a full play-through each time.
///
/// Menu: Tools -> Monster Chef -> Skip To Stir (play)   [shortcut: Ctrl+Alt+S]
///
/// Works whether or not you're already in Play mode. If not playing, it enters play,
/// waits for RecipeManager to initialise (survives the domain reload via SessionState),
/// then skips.
/// </summary>
[InitializeOnLoad]
public static class SkipToStirTool
{
    const string PENDING = "MC_SkipToStir_Pending";

    static SkipToStirTool()
    {
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    [MenuItem("Tools/Monster Chef/Skip To Stir (play) %&s")]
    public static void SkipToStir()
    {
        if (EditorApplication.isPlaying)
        {
            DoSkip();
            return;
        }
        // Enter play, then finish the skip once RecipeManager exists (after the reload).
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

    // Poll a few frames until RecipeManager.Start has populated the steps, then skip.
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
            else Debug.LogWarning("[SkipToStir] RecipeManager not ready — try running the menu again in play.");
        }
    }

    static void DoSkip()
    {
        var rm = Object.FindFirstObjectByType<RecipeManager>();
        if (rm == null || rm.StepCount == 0) { Debug.LogWarning("[SkipToStir] no RecipeManager"); return; }

        int guard = 0;
        while (rm.CurrentStepType != RecipeManager.StepType.Stir && guard < 40)
        {
            rm.CompleteCurrentStep(0, "[skip]");
            guard++;
        }

        var walk = Object.FindFirstObjectByType<HoldToWalk>();
        var pot = GameObject.Find("CookingPot_Active");
        if (walk != null && pot != null)
        {
            Vector3 p = pot.transform.position + new Vector3(0f, 0f, -0.5f);
            p.y = walk.transform.position.y;
            walk.transform.position = p;
            walk.transform.LookAt(new Vector3(pot.transform.position.x, walk.transform.position.y, pot.transform.position.z));
        }

        Debug.Log($"[SkipToStir] Now at {rm.CurrentStepType} step, near the pot. Grab the spoon + CLICK F to stir.");
    }
}
