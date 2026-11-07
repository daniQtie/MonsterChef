using UnityEditor;
using UnityEngine;

/// <summary>
/// One-click dev helper: enters Play mode, fast-forwards the Adobo recipe to the Cut
/// step (chicken), and drops the player right next to the cutting board.
///
/// Menu: Tools -> Monster Chef -> Skip To Cut (play)   [shortcut: Ctrl+Alt+C]
/// </summary>
[InitializeOnLoad]
public static class SkipToCutTool
{
    const string PENDING = "MC_SkipToCut_Pending";

    static SkipToCutTool()
    {
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    [MenuItem("Tools/Monster Chef/Skip To Cut (play) %&c")]
    public static void SkipToCut()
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

    static double waitStart; static bool waiting;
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
        }
    }

    static void DoSkip()
    {
        var rm = Object.FindFirstObjectByType<RecipeManager>();
        if (rm == null || rm.StepCount == 0) return;

        // First Cut step is index 0 (chicken) — no skipping needed if we just started.
        // But if we're mid-recipe, do NOT rewind; only advance past non-Cut steps.
        int guard = 0;
        while (rm.CurrentStepType != RecipeManager.StepType.Cut && guard < 40)
        {
            rm.CompleteCurrentStep(0, "[skip]");
            guard++;
        }

        var walk = Object.FindFirstObjectByType<HoldToWalk>();
        var board = GameObject.Find("CuttingBoard_low_J");
        if (walk != null && board != null)
        {
            var r = board.GetComponentInChildren<Renderer>(true);
            Vector3 bc = r != null ? r.bounds.center : board.transform.position;
            Vector3 p = bc + new Vector3(0f, 0f, -0.5f);
            p.y = walk.transform.position.y;
            walk.transform.position = p;
            walk.transform.LookAt(new Vector3(bc.x, walk.transform.position.y, bc.z));
        }
        Debug.Log($"[SkipToCut] Now at {rm.CurrentStepType} step, near the cutting board. Grab the knife + CHOP.");
    }
}
