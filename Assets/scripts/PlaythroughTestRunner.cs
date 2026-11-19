using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// EDITOR-ONLY automated playthrough test (menu: Tools → Monster Chef → Playthrough Test).
/// Plays a whole recipe in Play mode through the REAL game code: it walks/aims the player at each
/// item and fires simulated GRAB / ACTION presses (GrabSystem.SimulateGrabPress/ActionPress), so the
/// grab cone, board drop, chop, pour, stir toggle, sink, gas knob and serve-to-hand all run for real.
/// The steps are read from RecipeManager (Cut/Add/Measure/Stir/Cook/Serve), so the same runner works
/// for every dish once its scene has the stations.
///
/// Runs several SCENARIOS (scene reloaded between them), each with an expected score/stars/errors:
///   1. "Tamang laro"        — wash hands, stay at the stove, turn the gas off  → 100 / 3* / 0 errors
///   2. "Nakalimutan lahat"  — no wash, walk away while simmering, gas left on  →  75 / 1* / 3 errors
/// Results: TestReports/PlaythroughTest/result.json (machine-readable, for the nightly loop) + screenshots;
/// the editor side (PlaythroughTest.cs) turns them into report.html. Test runs never log scores
/// (RecipeManager.SuppressResultLogging). Started via PlayerPrefs "PlaythroughTest.Run".
/// </summary>
[DefaultExecutionOrder(32000)]   // LateUpdate aim runs after every gameplay script
public class PlaythroughTestRunner : MonoBehaviour
{
#if UNITY_EDITOR
    public const string RunKey = "PlaythroughTest.Run", DoneKey = "PlaythroughTest.Done";
    public const string Dir = "TestReports/PlaythroughTest";   // NOT Temp/ — Unity wipes Temp when it quits

    [Serializable] public class ScenarioResult
    {
        public string name;
        public bool pass;
        public int expectedScore, expectedStars, expectedErrors;
        public int score, stars, errors;
        public bool completed;
        public string failReason = "";
        public float seconds;
        public List<string> warnings = new List<string>();
        public List<string> timeline = new List<string>();
    }
    [Serializable] public class Result
    {
        public string recipe, scene, finishedAt;
        public bool pass;
        public List<ScenarioResult> scenarios = new List<ScenarioResult>();
    }

    struct Scenario
    {
        public string name; public bool wash, stayAtStove, gasOff;
        public int score, stars, errors;
    }

    static readonly Scenario[] Scenarios =
    {
        new Scenario { name = "Tamang laro (hugas, bantay sa kalan, patay gas)", wash = true,  stayAtStove = true,  gasOff = true,  score = 100, stars = 3, errors = 0 },
        new Scenario { name = "Nakalimutan lahat (walang hugas, iniwan ang luto, bukas ang gas)", wash = false, stayAtStove = false, gasOff = false, score = 75, stars = 1, errors = 3 },
    };

    const float ScenarioTimeout = 240f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoStart()
    {
        if (PlayerPrefs.GetInt(RunKey, 0) != 1) return;
        PlayerPrefs.SetInt(RunKey, 0); PlayerPrefs.Save();
        var go = new GameObject("[PlaythroughTest]");
        DontDestroyOnLoad(go);
        go.AddComponent<PlaythroughTestRunner>();
    }

    // refs (re-bound per scenario)
    RecipeManager rm; GrabSystem grab; CuttingStation cut; SafetyMonitor safety;
    Transform rig, player; Camera cam; Transform pot;
    ScenarioResult cur; string fail; float t0; int shotIndex;
    readonly List<string> labels = new List<string>();

    IEnumerator Start()
    {
        RecipeManager.SuppressResultLogging = true;
        var result = new Result { scene = SceneManager.GetActiveScene().name };
        string sceneName = result.scene;

        for (int i = 0; i < Scenarios.Length; i++)
        {
            if (i > 0) { SceneManager.LoadScene(sceneName); yield return null; yield return null; }
            yield return RunScenario(Scenarios[i]);
            result.scenarios.Add(cur);
            if (string.IsNullOrEmpty(result.recipe) && rm != null) result.recipe = rm.RecipeName;
        }

        result.pass = result.scenarios.TrueForAll(s => s.pass);
        result.finishedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        System.IO.File.WriteAllText(System.IO.Path.Combine(Dir, "result.json"), JsonUtility.ToJson(result, true));
        System.IO.File.WriteAllLines(System.IO.Path.Combine(Dir, "labels.txt"), labels);
        Debug.Log($"[PlaythroughTest] {(result.pass ? "PASS" : "FAIL")} — {result.recipe}: " +
                  string.Join(" | ", result.scenarios.ConvertAll(s => $"{(s.pass ? "PASS" : "FAIL")} {s.score}/{s.stars}*/{s.errors}err")));
        RecipeManager.SuppressResultLogging = false;
        PlayerPrefs.SetInt(DoneKey, 1); PlayerPrefs.Save();
        UnityEditor.EditorApplication.isPlaying = false;
    }

    // ───────────────────────── one scenario ─────────────────────────

    IEnumerator RunScenario(Scenario sc)
    {
        cur = new ScenarioResult { name = sc.name, expectedScore = sc.score, expectedStars = sc.stars, expectedErrors = sc.errors };
        fail = null; aiming = false;
        yield return new WaitForSeconds(1.5f);   // let the scene initialise
        t0 = Time.time;

        rm = FindFirstObjectByType<RecipeManager>();
        grab = FindFirstObjectByType<GrabSystem>();
        cut = FindFirstObjectByType<CuttingStation>();
        safety = SafetyMonitor.Instance;
        rig = FindFirstObjectByType<HeadTracking>()?.transform;
        player = FindFirstObjectByType<HoldToWalk>()?.transform;
        cam = grab != null ? grab.headCamera : Camera.main;
        pot = grab != null && grab.potTransform != null ? grab.potTransform : GameObject.Find("CookingPot_Active")?.transform;
        Cursor.lockState = CursorLockMode.None;   // LaptopControls stops mouse-looking
        var brief = FindFirstObjectByType<SafetyBriefing>(); if (brief) brief.Dismiss();

        if (rm == null || grab == null || player == null || rig == null || cam == null)
        { Finish(sc, "Kulang ang scene: RecipeManager/GrabSystem/HoldToWalk/HeadTracking/camera"); yield break; }
        if (pot == null) { Finish(sc, "Walang CookingPot_Active (pot marker)"); yield break; }

        Log("Simula");
        yield return Shot(sc, "Simula");

        if (sc.wash) yield return Wash();

        int guard = 0;
        while (fail == null && !rm.IsComplete && guard++ < 60)
        {
            if (Time.time - t0 > ScenarioTimeout) { fail = $"Lumampas sa {ScenarioTimeout:F0}s"; break; }
            int idx = rm.CurrentStepIndex;
            var type = rm.CurrentStepType;
            string req = rm.CurrentRequiredIngredient;
            Log($"Step {idx + 1}/{rm.StepCount}: {(rm.IsServeStep ? "Serve" : type.ToString())} {req}");

            if (rm.IsServeStep) yield return Serve(sc);
            else switch (type)
            {
                case RecipeManager.StepType.Cut:     yield return Cut(req); break;
                case RecipeManager.StepType.Add:     yield return Add(req); break;
                case RecipeManager.StepType.Measure: yield return Measure(req, rm.CurrentRequiredQuantity); break;
                case RecipeManager.StepType.Stir:    yield return Stir(); break;
                case RecipeManager.StepType.Cook:    yield return Cook(sc); break;
            }
            if (fail != null) break;
            if (!rm.IsComplete && rm.CurrentStepIndex == idx)
            { fail = $"Step {idx + 1} ({type} {req}) hindi umusad"; break; }
            yield return Shot(sc, $"Tapos: step {idx + 1} {(rm.IsServeStep && rm.IsComplete ? "Serve" : type.ToString())} {req}");
        }
        if (fail == null && !rm.IsComplete) fail = "Hindi natapos ang recipe";
        if (fail == null) yield return CheckResultCard();
        if (fail == null && safety != null)
            foreach (var p in safety.PopupLog)
                if (Array.IndexOf(ForbiddenPopups, p) >= 0) { fail = $"Maling pop-up lumabas: \"{p}\""; break; }
        if (safety != null) Log("Mga pop-up: " + string.Join(" > ", safety.PopupLog));
        Finish(sc, fail);
    }

    void Finish(Scenario sc, string why)
    {
        cur.seconds = Time.time - t0;
        if (rm != null) { cur.score = rm.Score; cur.stars = rm.Stars; cur.errors = rm.ErrorCount; cur.completed = rm.IsComplete; }
        var miss = new List<string>();
        if (!string.IsNullOrEmpty(why)) miss.Add(why);
        if (cur.completed)
        {
            if (cur.score != sc.score)   miss.Add($"score {cur.score} (dapat {sc.score})");
            if (cur.stars != sc.stars)   miss.Add($"stars {cur.stars} (dapat {sc.stars})");
            if (cur.errors != sc.errors) miss.Add($"errors {cur.errors} (dapat {sc.errors})");
        }
        cur.failReason = string.Join("; ", miss);
        cur.pass = cur.completed && miss.Count == 0;
        Log(cur.pass ? "PASS" : "FAIL: " + cur.failReason);
    }

    // ───────────────────────── step actions ─────────────────────────

    IEnumerator Wash()
    {
        var sink = SafetyStation.All.Find(s => s != null && s.kind == SafetyStation.Kind.Sink);
        if (sink == null || safety == null) { cur.warnings.Add("Walang lababo / SafetyMonitor — hindi naghugas"); yield break; }
        yield return GoFace(sink.GazeTransform.position, 1.0f);
        GrabSystem.SimulateActionPress();
        yield return WaitUntil(() => safety.HandsWashed, 12f, "paghuhugas ng kamay");
        if (fail == null) Log("Naghugas ng kamay");
    }

    IEnumerator Cut(string req)
    {
        int idx = rm.CurrentStepIndex;
        var item = FindIng(req, wantSliced: true, preferDiced: false);
        yield return GrabItem(item, req); if (fail != null) yield break;

        yield return GoFace(cut.BoardSlot.position, 0.9f);
        GrabSystem.SimulateGrabPress();
        yield return WaitUntil(() => cut.HasPlaced, 2f, $"ilagay ang {req} sa board"); if (fail != null) yield break;

        var knife = FindFirstObjectByType<KnifeGrabbable>();
        if (knife == null) { fail = "Walang kutsilyo (KnifeGrabbable)"; yield break; }
        yield return GoFace(knife.transform.position, 0.7f);
        GrabSystem.SimulateGrabPress();
        yield return WaitUntil(() => grab.HoldingKnife, 2f, "kunin ang kutsilyo (grab cone)"); if (fail != null) yield break;
        var camLock = FindFirstObjectByType<StirCameraLock>();
        if (camLock != null)   // close-up waits for the safety pop-up to disappear (pop-up never covers the board)
        {
            yield return Shot(null, "Pop-up muna bago ang chop close-up");
            yield return WaitUntil(() => camLock.ChopReady, 15f, "mawala ang safety pop-up bago mag-close-up"); if (fail != null) yield break;
        }
        yield return new WaitForSeconds(0.5f);   // chop POV blend

        int need = Mathf.Max(1, rm.CurrentRequiredQuantity);
        for (int i = 0; i < need + 4 && rm.CurrentStepIndex == idx; i++)
        {
            GrabSystem.SimulateActionPress();
            yield return new WaitForSeconds(0.45f);
            if (i == need / 2) yield return Shot(null, $"Naghihiwa ng {req}");
        }
        yield return WaitUntil(() => rm.CurrentStepIndex != idx, 3f, $"matapos ang paghiwa ng {req}");
        if (grab.HoldingKnife) { GrabSystem.SimulateGrabPress(); yield return new WaitForSeconds(0.4f); }
    }

    IEnumerator Add(string req)
    {
        if (string.IsNullOrEmpty(req)) { rm.NextStep(); yield return null; yield break; }   // info step
        int idx = rm.CurrentStepIndex;
        var item = FindIng(req, wantSliced: false, preferDiced: true);
        yield return GrabItem(item, req); if (fail != null) yield break;
        yield return GoFace(pot.position, 1.0f);
        GrabSystem.SimulateGrabPress();
        yield return WaitUntil(() => rm.CurrentStepIndex != idx, 2f, $"ilagay ang {req} sa kaldero");
    }

    IEnumerator Measure(string req, int qty)
    {
        int idx = rm.CurrentStepIndex;
        var item = FindIng(req, wantSliced: false, preferDiced: false);
        yield return GrabItem(item, req); if (fail != null) yield break;
        yield return GoFace(pot.position, 1.0f);
        for (int i = 0; i < Mathf.Max(1, qty) + 2 && rm.CurrentStepIndex == idx; i++)
        {
            GrabSystem.SimulateActionPress();
            yield return new WaitForSeconds(0.6f);
        }
        yield return WaitUntil(() => rm.CurrentStepIndex != idx, 2f, $"magbuhos ng {req}");
        if (grab.IsHoldingAnything) { GrabSystem.SimulateGrabPress(); yield return new WaitForSeconds(0.3f); }
    }

    IEnumerator Stir()
    {
        int idx = rm.CurrentStepIndex;
        var spoon = FindFirstObjectByType<SpoonGrabbable>();
        if (spoon == null) { fail = "Walang sandok (SpoonGrabbable)"; yield break; }
        yield return GoFace(spoon.transform.position, 0.7f);
        GrabSystem.SimulateGrabPress();
        yield return WaitUntil(() => grab.HoldingSpoon, 2f, "kunin ang sandok (grab cone)"); if (fail != null) yield break;
        yield return new WaitForSeconds(0.6f);   // stir POV blend
        if (!grab.PlayerNearPot()) yield return GoFace(pot.position, 1.0f);
        GrabSystem.SimulateActionPress();         // CLICK = start stirring
        yield return new WaitForSeconds(0.8f);
        yield return Shot(null, "Naghahalo");
        yield return WaitUntil(() => rm.CurrentStepIndex != idx, rm.CurrentDuration + 6f, "matapos ang paghalo");
        if (grab.HoldingSpoon) { GrabSystem.SimulateGrabPress(); yield return new WaitForSeconds(0.4f); }
    }

    IEnumerator Cook(Scenario sc)
    {
        int idx = rm.CurrentStepIndex;
        float dur = rm.CurrentDuration;
        if (sc.stayAtStove) yield return GoFace(pot.position, 1.0f);
        else
        {
            // Walk away from the stove (> leaveDistance) for the whole simmer.
            Vector3 away = player.position - pot.position; away.y = 0f;
            if (away.sqrMagnitude < 1e-4f) away = Vector3.back;
            Vector3 p = pot.position + away.normalized * 4.0f;
            player.position = new Vector3(p.x, player.position.y, p.z);
            Log("Iniwan ang kalan habang nagluluto");
        }
        yield return WaitUntil(() => rm.CurrentStepIndex != idx || rm.IsServeStep, dur + 6f, "matapos ang pagluluto");
    }

    IEnumerator Serve(Scenario sc)
    {
        // Turn the gas off first (the knob refuses until cooking is done — we are past it now).
        if (sc.gasOff && safety != null)
        {
            var knob = SafetyStation.All.Find(s => s != null && s.kind == SafetyStation.Kind.GasKnob);
            if (knob == null) cur.warnings.Add("Walang gas knob");
            else
            {
                yield return GoFace(knob.GazeTransform.position, 1.0f);
                GrabSystem.SimulateActionPress();
                yield return WaitUntil(() => !safety.GasOn, 3f, "patayin ang gas"); if (fail != null) yield break;
                Log("Pinatay ang gas");
            }
        }

        var serve = FindFirstObjectByType<AdoboServeToHand>();
        if (serve != null && rm.RecipeName == serve.serveRecipe)
        {
            yield return WaitUntil(() => AdoboServeToHand.HeldDish != null, 4f, "lumabas ang adobo sa kamay"); if (fail != null) yield break;
            yield return Shot(null, "Hawak ang lutong ulam");
            yield return GoFace(cut != null ? cut.BoardSlot.position : pot.position + Vector3.forward, 1.0f);   // look at a counter
            GrabSystem.SimulateGrabPress();
            yield return WaitUntil(() => rm.IsComplete, 4f, "ilapag ang ulam sa lamesa"); if (fail != null) yield break;
            yield return CheckPlacedDish(serve.platedAdobo);
        }
        else
        {
            rm.NextStep();   // dishes without a serve-to-hand prop: final info step
            yield return WaitUntil(() => rm.IsComplete, 2f, "tapusin ang recipe");
        }
    }

    /// The served dish must be visible, resting ON a surface (not floating / sunk / gone).
    IEnumerator CheckPlacedDish(GameObject dish)
    {
        yield return new WaitForSeconds(0.6f);   // pop-in animation
        if (dish == null || !dish.activeInHierarchy) { fail = "Nawala ang adobo pagkalapag (inactive)"; yield break; }
        var rends = dish.GetComponentsInChildren<Renderer>();
        if (rends.Length == 0) { fail = "Walang renderer ang inilapag na adobo"; yield break; }
        Bounds b = rends[0].bounds; foreach (var r in rends) b.Encapsulate(r.bounds);

        // What is under the dish?
        string under = "wala"; float gap = 99f;
        var hits = Physics.RaycastAll(b.center + Vector3.up * 0.05f, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (x, y) => x.distance.CompareTo(y.distance));
        foreach (var h in hits)
        {
            if (h.collider.transform.IsChildOf(dish.transform)) continue;
            under = h.collider.name; gap = b.min.y - h.point.y; break;
        }
        Vector3 vp = cam.WorldToViewportPoint(b.center);
        Log($"Adobo nakalapag sa {b.center.x:F2},{b.center.y:F2},{b.center.z:F2} · laki {b.size.x:F2}x{b.size.y:F2}x{b.size.z:F2} m · " +
            $"nasa ilalim: {under} (agwat {gap * 100f:F1} cm) · viewport {vp.x:F2},{vp.y:F2},{vp.z:F2}");
        if (under == "wala") fail = "Walang surface sa ilalim ng inilapag na adobo";
        else if (Mathf.Abs(gap) > 0.06f) fail = $"Hindi nakapatong ang adobo sa {under} (agwat {gap * 100f:F0} cm)";
        else if (vp.z <= 0f || vp.x < 0.05f || vp.x > 0.95f || vp.y < 0.05f || vp.y > 0.95f)
            cur.warnings.Add("Wala sa view ng player ang adobo pagkalapag (viewport " + vp.ToString("F2") + ")");

        // Look at it for the record.
        yield return GoFace(b.center, 0.8f);
        yield return Shot(null, "Inilapag na adobo (dapat kita)");
    }

    /// The result card must appear, and never at the same time as a safety pop-up.
    IEnumerator CheckResultCard()
    {
        var hud = FindFirstObjectByType<ScoreHUD>();
        if (hud == null || hud.resultCard == null) { cur.warnings.Add("Walang ScoreHUD result card"); yield break; }
        var pop = safety != null ? safety.popupRoot : null;
        bool overlapped = false;
        for (float t = 0f; t < 9f && !hud.ResultShown; t += Time.deltaTime) yield return null;
        for (float t = 0f; t < 1.5f; t += Time.deltaTime)
        {
            if (hud.resultCard.activeInHierarchy && pop != null && pop.activeInHierarchy) overlapped = true;
            yield return null;
        }
        if (!hud.ResultShown) { fail = "Hindi lumabas ang result card"; yield break; }
        if (overlapped) fail = "Nagpapatong ang result card at ang safety pop-up";
        foreach (Transform ch in hud.transform)
            if (ch.gameObject.activeInHierarchy) { fail = $"Nakikita pa ang SCORE pill ({ch.name}) habang nakalabas ang result card"; break; }
        // Aim at the centre of what is actually DRAWN (the card panel), not the canvas rect —
        // the canvas is bigger than the visible card, so its centre framed the card off-screen.
        Vector3 centre = hud.resultCard.transform.position;
        {
            bool has = false; var bb = new Bounds();
            var corners = new Vector3[4];
            foreach (var gr in hud.resultCard.GetComponentsInChildren<UnityEngine.UI.Graphic>())
            {
                if (!gr.isActiveAndEnabled || gr.color.a < 0.05f) continue;
                gr.rectTransform.GetWorldCorners(corners);
                foreach (var c in corners) { if (!has) { bb = new Bounds(c, Vector3.zero); has = true; } else bb.Encapsulate(c); }
            }
            if (has) centre = bb.center;
        }
        for (float t = 0f; t < 0.4f; t += Time.deltaTime) { Aim(centre); yield return null; }
        Aim(centre);
        // DEBUG (framing): who holds the camera after completion?
        {
            var chain = new System.Text.StringBuilder();
            for (var t = cam.transform; t != null; t = t.parent) chain.Append(t.name).Append(t == rig ? "[rig]" : "").Append(" < ");
            var brain = cam.transform.parent;
            Log($"DEBUG aim: chain {chain} · rig.local {rig.localEulerAngles} · player {player.eulerAngles} · cam.local {cam.transform.localEulerAngles} · " +
                $"cam.enabled {cam.enabled} · camW? · Camera.main {(Camera.main ? Camera.main.name : "null")} · err {Vector3.Angle(cam.transform.forward, centre - cam.transform.position):F1}°");
            foreach (var c in FindObjectsByType<Camera>(FindObjectsSortMode.None))
                if (c.enabled && c.gameObject.activeInHierarchy) Log($"DEBUG camera {c.name} depth {c.depth} rect {c.rect} target {(c.targetTexture ? c.targetTexture.name : "screen")} fwdErr {Vector3.Angle(c.transform.forward, centre - c.transform.position):F1}°");
        }
        yield return Shot(null, "Result card");
        Log($"Result card: anggulo mula sa gitna ng view {Vector3.Angle(cam.transform.forward, centre - cam.transform.position):F1}° (sinukat pagkatapos ng render)");
    }

    // Pop-ups that mean a button press reached the wrong station.
    static readonly string[] ForbiddenPopups = { "HINDI PA TAPOS ANG LUTO", "BITAWAN MUNA ANG HAWAK", "PATAY NA ANG GAS" };

    // ───────────────────────── helpers ─────────────────────────

    /// Real grab: stand in front of the item, look straight at it, press GRAB.
    IEnumerator GrabItem(IngredientInteractable item, string req)
    {
        if (item == null) { fail = $"Walang aktibong '{req}' sa scene"; yield break; }
        if (grab.IsHoldingAnything) { GrabSystem.SimulateGrabPress(); yield return new WaitForSeconds(0.4f); }
        yield return GoFace(((IGazeInteractable)item).GazeTransform.position, 0.75f);
        GrabSystem.SimulateGrabPress();
        yield return null; yield return null;
        if (grab.HeldIngredientName != req)
            fail = $"GRAB habang nakaharap sa {req} → nakuha: {(grab.HeldIngredientName ?? (grab.HoldingKnife ? "kutsilyo" : grab.HoldingSpoon ? "sandok" : "wala"))}";
    }

    IngredientInteractable FindIng(string n, bool wantSliced, bool preferDiced)
    {
        IngredientInteractable best = null; int bestRank = -1;
        foreach (var ii in FindObjectsByType<IngredientInteractable>(FindObjectsSortMode.None))
        {
            if (ii.ingredientName != n || !ii.isActiveAndEnabled || ii.heldBySystem || ii.placedOnBoard) continue;
            int rank = 0;
            if (preferDiced && ii.name.StartsWith("Diced_")) rank += 2;
            if (wantSliced && ii.GetComponent<SlicedIngredient>() != null) rank += 2;
            if (!preferDiced && ii.name.StartsWith("Diced_")) rank -= 1;
            if (rank > bestRank) { bestRank = rank; best = ii; }
        }
        return best;
    }

    /// Teleport to `dist` m in front of the target (on the side the player is on) and aim the head at it.
    IEnumerator GoFace(Vector3 target, float dist)
    {
        Vector3 dir = player.position - target; dir.y = 0f;
        if (dir.sqrMagnitude < 1e-4f) dir = Vector3.back;
        Vector3 stand = target + dir.normalized * dist;
        player.position = new Vector3(stand.x, player.position.y, stand.z);
        for (float t = 0f; t < 0.35f; t += Time.deltaTime) { Aim(target); yield return null; }
        Aim(target);
    }

    // The aim is re-applied in LateUpdate with a very late execution order: something in the scene
    // re-wrote the rig/camera after the coroutine's Aim (the test logged 0° but the screenshot looked
    // elsewhere). Applying it last every frame makes the screenshot match what the test aims at.
    bool aiming; Vector3 aimTarget; string lastOverrideNote;

    void LateUpdate()
    {
        if (!aiming || cam == null || player == null || rig == null) return;
        // Tool POV locks / hand-washing own the camera — don't fight them.
        if (grab != null && (grab.HoldingKnife || grab.HoldingSpoon)) return;
        if (safety != null && safety.IsWashing) return;
        float err = Vector3.Angle(cam.transform.forward, aimTarget - cam.transform.position);
        if (err > 2f)
        {
            string note = $"Na-override ang aim ng {err:F0}° bago mag-render (inayos ng test)";
            if (note != lastOverrideNote) { lastOverrideNote = note; Debug.Log("[PlaythroughTest] " + note); }
        }
        ApplyAim(aimTarget);
    }

    void Aim(Vector3 target) { aimTarget = target; aiming = true; ApplyAim(target); }

    void ApplyAim(Vector3 target)
    {
        Vector3 to = target - cam.transform.position;
        float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
        float pitch = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
        player.rotation = Quaternion.Euler(0f, yaw, 0f);
        rig.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    IEnumerator WaitUntil(Func<bool> cond, float timeout, string what)
    {
        for (float t = 0f; t < timeout; t += Time.deltaTime)
        {
            if (cond()) yield break;
            yield return null;
        }
        if (!cond() && fail == null) fail = $"Timeout ({timeout:F0}s): {what}";
    }

    void Log(string msg)
    {
        string line = $"{Time.time - t0,6:F1}s  {msg}  [score {(rm != null ? rm.Score : 0)}]";
        cur?.timeline.Add(line);
        Debug.Log("[PlaythroughTest] " + line);
    }

    IEnumerator Shot(Scenario? sc, string label)
    {
        yield return null;
        string file = System.IO.Path.Combine(Dir, $"{shotIndex:00}.png");
        ScreenCapture.CaptureScreenshot(file);
        labels.Add($"{shotIndex:00}|{(cur != null ? cur.name.Split('(')[0].Trim() + " — " : "")}{label}");
        shotIndex++;
        yield return null; yield return null;
    }
#endif
}
