using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// EDITOR-ONLY "Hand Pose Report" runner (menu: Tools → Monster Chef → Hand Pose Report).
/// In Play mode (AdoboScene) it walks through every hand situation — idle, looking up, holding
/// each ingredient/tool, chopping the chicken (0/3/6), chopping garlic, stirring, serving — and
/// saves one screenshot per situation to Temp/HandPose/NN_label.png, then stops Play. The editor
/// side (HandPoseReport.cs) turns them into one contact sheet + an HTML page.
/// Started by the editor through PlayerPrefs "HandPoseReport.Run" (survives the domain reload).
/// </summary>
public class HandPoseReportRunner : MonoBehaviour
{
#if UNITY_EDITOR
    public const string RunKey = "HandPoseReport.Run", DoneKey = "HandPoseReport.Done";
    public const string Dir = "TestReports/HandPose";   // NOT Temp/ — Unity wipes Temp when it quits

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoStart()
    {
        if (PlayerPrefs.GetInt(RunKey, 0) != 1) return;
        PlayerPrefs.SetInt(RunKey, 0); PlayerPrefs.Save();
        new GameObject("[HandPoseReport]").AddComponent<HandPoseReportRunner>();
    }

    readonly List<string> labels = new List<string>();
    GrabSystem grab; RecipeManager rm; CuttingStation cut; Transform rig; Transform player;
    int shotIndex;

    IEnumerator Start()
    {
        yield return new WaitForSeconds(1.5f);   // let everything initialise
        grab = FindFirstObjectByType<GrabSystem>();
        rm = FindFirstObjectByType<RecipeManager>();
        cut = FindFirstObjectByType<CuttingStation>();
        rig = FindFirstObjectByType<HeadTracking>()?.transform;
        player = FindFirstObjectByType<HoldToWalk>()?.transform;
        Cursor.lockState = CursorLockMode.None;
        var brief = FindFirstObjectByType<SafetyBriefing>(); if (brief) brief.Dismiss();

        // ── free hands ──
        Stand(new Vector3(0.3f, 0f, 1.0f), 180f);
        yield return Look(25f, 1.0f); yield return Shot("Walang hawak");
        yield return Look(-70f, 1.0f); yield return Shot("Tumingala (look up)");

        // ── holding items ──
        string sceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        bool sinigang = sceneName.Contains("Sinigang");
        bool curry = sceneName.Contains("Curry");
        bool kaldereta = sceneName.Contains("Kaldereta");
        string[] heldItems = sinigang
            ? new[] { "Onion", "Tomato", "Radish", "Water", "Pork", "Kangkong", "SinigangMix", "Patis" }
            : kaldereta
            ? new[] { "Beef", "Onion", "Potato", "Carrot", "TomatoSauce", "Water", "LiverSpread", "BellPepper", "Garlic" }
            : curry
            ? new[] { "Onion", "Potato", "Carrot", "Patis", "CurryPowder", "CoconutMilk", "BellPepper", "Chicken", "Garlic" }
            : new[] { "SoySauce", "Vinegar", "Garlic", "BayLeaves", "Chicken", "Pan" };
        var cutItems = sinigang ? new[] { "Onion", "Tomato", "Radish" }
                     : kaldereta ? new[] { "Beef", "Garlic", "Onion", "Potato", "Carrot" }
                     : curry ? new[] { "Chicken", "Garlic", "Onion", "Potato", "Carrot" }
                     : new[] { "Garlic", "Chicken" };
        foreach (var n in heldItems)
        {
            var ing = FindIng(n, System.Array.IndexOf(cutItems, n) >= 0);
            if (ing == null) continue;
            grab.ForceGrab(ing);
            yield return Look(30f, 0.9f);
            yield return Shot("Hawak: " + n);
            grab.ForceRelease();
            yield return new WaitForSeconds(0.5f);
        }

        // ── chopping the chicken ──
        var knife = FindFirstObjectByType<KnifeGrabbable>();
        if ((sinigang || curry || kaldereta) && rm != null && cut != null && knife != null && rm.CurrentStepType == RecipeManager.StepType.Cut)
        {
            // ── Sinigang / Curry: every Cut step ──
            grab.ForceGrabKnife(knife);
            for (int guard = 0; guard < 8 && rm.CurrentStepType == RecipeManager.StepType.Cut; guard++)
            {
                string n = rm.CurrentRequiredIngredient;
                var item = FindIng(n, true);
                if (item && !cut.HasPlaced) cut.OnIngredientPlaced(item);
                yield return new WaitForSeconds(1.3f); yield return Shot("Hiwa " + n + ": chop 0");
                for (int i = 0; i < 2; i++) { cut.DoChop(); yield return new WaitForSeconds(1.3f); }
                yield return Shot("Hiwa " + n + ": chop 2");
                for (int i = 0; i < 12 && rm.CurrentRequiredIngredient == n && rm.CurrentStepType == RecipeManager.StepType.Cut; i++)
                { cut.DoChop(); yield return new WaitForSeconds(0.3f); }
                yield return new WaitForSeconds(0.8f);
            }
            grab.ForceRelease();
            yield return new WaitForSeconds(0.6f);
        }
        else if (rm != null && cut != null && knife != null && rm.CurrentStepType == RecipeManager.StepType.Cut)
        {
            var chicken = FindIng("Chicken", true);
            if (chicken && !cut.HasPlaced) cut.OnIngredientPlaced(chicken);
            grab.ForceGrabKnife(knife);
            yield return new WaitForSeconds(1.3f); yield return Shot("Hiwa manok: chop 0");
            for (int i = 0; i < 3; i++) { cut.DoChop(); yield return new WaitForSeconds(1.3f); }
            yield return Shot("Hiwa manok: chop 3");
            for (int i = 0; i < 3; i++) { cut.DoChop(); yield return new WaitForSeconds(1.3f); }
            yield return Shot("Hiwa manok: chop 6");
            for (int i = 0; i < 12 && rm.CurrentRequiredIngredient == "Chicken" && rm.CurrentStepType == RecipeManager.StepType.Cut; i++)
            { cut.DoChop(); yield return new WaitForSeconds(0.3f); }
            yield return new WaitForSeconds(0.8f);

            // ── chopping garlic ──
            if (rm.CurrentStepType == RecipeManager.StepType.Cut && rm.CurrentRequiredIngredient == "Garlic")
            {
                var garlic = FindIng("Garlic", true);
                if (garlic && !cut.HasPlaced) cut.OnIngredientPlaced(garlic);
                yield return new WaitForSeconds(1.3f); yield return Shot("Hiwa bawang: chop 0");
                for (int i = 0; i < 2; i++) { cut.DoChop(); yield return new WaitForSeconds(1.3f); }
                yield return Shot("Hiwa bawang: chop 2");
            }
            grab.ForceRelease();
            yield return new WaitForSeconds(0.6f);
        }

        // ── stirring ──
        if (rm != null)
        {
            for (int g = 0; g < 40 && rm.CurrentStepType != RecipeManager.StepType.Stir && !rm.IsServeStep; g++) rm.CompleteCurrentStep(0, "[report]");
            var pot = GameObject.Find("CookingPot_Active");
            if (pot && player) { var p = pot.transform.position + new Vector3(0f, 0f, -0.5f); p.y = player.position.y; player.position = p; }
            var spoon = FindFirstObjectByType<SpoonGrabbable>();
            var stir = FindFirstObjectByType<StirStation>();
            if (spoon != null && rm.CurrentStepType == RecipeManager.StepType.Stir)
            {
                grab.ForceGrabSpoon(spoon);
                yield return new WaitForSeconds(1.2f); yield return Shot("Hawak sandok (bago maghalo)");
                if (stir) stir.DebugSetStirring(true);
                yield return new WaitForSeconds(0.9f); yield return Shot("Naghahalo");
                yield return new WaitForSeconds(0.6f); yield return Shot("Naghahalo (iba pang frame)");
                grab.ForceRelease();
                yield return new WaitForSeconds(0.6f);
            }

            // ── serving ──
            for (int g = 0; g < 40 && !rm.IsServeStep; g++) rm.CompleteCurrentStep(0, "[report]");
            yield return new WaitForSeconds(1.5f);
            if (AdoboServeToHand.HeldDish != null)
            {
                Stand(new Vector3(0.3f, 0f, 1.0f), 180f);
                yield return Look(25f, 1.0f); yield return Shot(sinigang ? "Lutong sinigang sa kamay" : curry ? "Lutong curry sa kamay" : kaldereta ? "Lutong kaldereta sa kamay" : "Lutong adobo sa kamay");
            }
        }

        System.IO.File.WriteAllLines(System.IO.Path.Combine(Dir, "labels.txt"), labels);
        PlayerPrefs.SetInt(DoneKey, 1); PlayerPrefs.Save();
        Debug.Log($"[HandPoseReport] {labels.Count} shots saved to {Dir}");
        UnityEditor.EditorApplication.isPlaying = false;
    }

    IngredientInteractable FindIng(string n, bool wantSliced)
    {
        IngredientInteractable fallback = null;
        foreach (var ii in FindObjectsByType<IngredientInteractable>(FindObjectsSortMode.None))
        {
            if (ii.ingredientName != n || !ii.gameObject.activeInHierarchy) continue;
            if (!wantSliced || ii.GetComponent<SlicedIngredient>() != null) return ii;
            fallback = ii;
        }
        return fallback;
    }

    void Stand(Vector3 pos, float yaw)
    {
        if (player == null) return;
        player.SetPositionAndRotation(new Vector3(pos.x, player.position.y, pos.z), Quaternion.Euler(0f, yaw, 0f));
    }

    /// Hold a head pitch for a while (HeadTracking rewrites the rig rotation every Update).
    IEnumerator Look(float pitch, float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            if (rig) rig.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            yield return null;
        }
        if (rig) rig.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    IEnumerator Shot(string label)
    {
        var sm = SafetyMonitor.Instance;
        if (sm != null && sm.popupRoot != null) sm.popupRoot.SetActive(false);
        yield return null;
        string file = System.IO.Path.Combine(Dir, $"{shotIndex:00}.png");
        ScreenCapture.CaptureScreenshot(file);
        labels.Add($"{shotIndex:00}|{label}");
        shotIndex++;
        yield return null; yield return null;
    }
#endif
}
