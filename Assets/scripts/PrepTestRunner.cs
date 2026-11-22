using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// EDITOR-ONLY automated test of a "Preparing the Dish" level (AdoboPrepScene / SinigangPrepScene).
/// Plays the level through the REAL game code: stands in front of each container door / item, aims the
/// head at it and fires simulated GRAB presses (GrabSystem.SimulateGrabPress), so door toggling, the grab
/// cone, PrepLevelManager.PlayerAtTable / TryPlace and the GOOD JOB panel all run for real.
/// Checks:
///   - every DISTRACTOR sampled (one per container) → "MALI" message, NOT kept on the table, flies home
///   - every REQUIRED item → grabbed (the one looked at) and kept on the table
///   - all required placed → GOOD JOB panel shown, checklist "N/N"
///   - NEXT LEVEL → the cooking scene loads
/// Output: TestReports/PrepTest/result.json + NN.png + labels.txt. Started via PlayerPrefs "PrepTest.Run".
/// </summary>
[DefaultExecutionOrder(32000)]
public class PrepTestRunner : MonoBehaviour
{
#if UNITY_EDITOR
    public const string RunKey = "PrepTest.Run", DoneKey = "PrepTest.Done";
    public const string Dir = "TestReports/PrepTest";

    [Serializable] public class Result
    {
        public string scene, dish, nextScene, finishedAt;
        public bool pass;
        public int requiredTotal, placed, distractorsTried, distractorsRejected;
        public bool goodJobShown, nextSceneLoaded;
        public string failReason = "";
        public List<string> failures = new List<string>();
        public List<string> timeline = new List<string>();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoStart()
    {
        if (PlayerPrefs.GetInt(RunKey, 0) != 1) return;
        PlayerPrefs.SetInt(RunKey, 0); PlayerPrefs.Save();
        var go = new GameObject("[PrepTest]");
        DontDestroyOnLoad(go);
        go.AddComponent<PrepTestRunner>();
    }

    PrepLevelManager mgr; GrabSystem grab; Transform rig, player; Camera cam;
    Result res; float t0; int shot;
    readonly List<string> labels = new List<string>();

    IEnumerator Start()
    {
        res = new Result { scene = SceneManager.GetActiveScene().name };
        yield return new WaitForSeconds(1.5f);
        t0 = Time.time;
        mgr = PrepLevelManager.Active;
        grab = FindFirstObjectByType<GrabSystem>();
        rig = FindFirstObjectByType<HeadTracking>()?.transform;
        player = FindFirstObjectByType<HoldToWalk>()?.transform;
        cam = grab != null ? grab.headCamera : Camera.main;
        Cursor.lockState = CursorLockMode.None;
        if (mgr == null || grab == null || rig == null || player == null || cam == null)
            Fail("Kulang ang scene: PrepLevelManager/GrabSystem/HeadTracking/HoldToWalk/camera");
        else
        {
            res.dish = mgr.dishName; res.nextScene = mgr.nextScene;
            var brief = FindFirstObjectByType<SafetyBriefing>();
            if (brief) { yield return Shot("Safety briefing"); brief.Dismiss(); }
            yield return new WaitForSeconds(0.5f);
            yield return Shot("Simula");
            yield return Body();
        }

        res.pass = res.failures.Count == 0;
        res.failReason = string.Join(" | ", res.failures);
        res.finishedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        System.IO.Directory.CreateDirectory(Dir);
        System.IO.File.WriteAllText(System.IO.Path.Combine(Dir, "result.json"), JsonUtility.ToJson(res, true));
        System.IO.File.WriteAllLines(System.IO.Path.Combine(Dir, "labels.txt"), labels);
        Debug.Log($"[PrepTest] {(res.pass ? "PASS" : "FAIL")} — {res.dish}: placed {res.placed}/{res.requiredTotal}, " +
                  $"distractors rejected {res.distractorsRejected}/{res.distractorsTried}, goodJob={res.goodJobShown}, next={res.nextSceneLoaded} {res.failReason}");
        PlayerPrefs.SetInt(DoneKey, 1); PlayerPrefs.Save();
        UnityEditor.EditorApplication.isPlaying = false;
    }

    IEnumerator Body()
    {
        var all = new Dictionary<string, IngredientInteractable>();
        foreach (var ii in FindObjectsByType<IngredientInteractable>(FindObjectsSortMode.None))
            if (!all.ContainsKey(ii.ingredientName)) all[ii.ingredientName] = ii;

        // every item in the manager list must exist in the scene
        foreach (var it in mgr.items)
            if (!all.ContainsKey(it.ingredientName)) Fail($"Nasa listahan pero wala sa scene: {it.ingredientName}");
        res.requiredTotal = mgr.items.FindAll(i => i.required).Count;

        // ── distractors: one per container (ref / cabinet / shelf / open top) ──
        var seenParents = new HashSet<Transform>();
        foreach (var it in mgr.items)
        {
            if (it.required || !all.TryGetValue(it.ingredientName, out var ing) || ing == null) continue;
            var key = ing.transform.parent;
            if (seenParents.Contains(key) || seenParents.Count >= 3) continue;
            seenParents.Add(key);
            res.distractorsTried++;
            Vector3 home = ing.transform.position;
            yield return GrabOne(ing);
            if (grab.HeldIngredientName != it.ingredientName) continue;
            yield return ReleaseAtTable();
            string fb = mgr.hudFeedback != null ? mgr.hudFeedback.text : "";
            yield return Shot($"Distractor {it.ingredientName} sa mesa (dapat MALI)");
            yield return new WaitForSeconds(1.2f);
            bool ok = !mgr.IsPlaced(ing) && fb.Contains("MALI") && Vector3.Distance(ing.transform.position, home) < 0.08f;
            if (ok) res.distractorsRejected++;
            else Fail($"Distractor {it.ingredientName}: placed={mgr.IsPlaced(ing)} feedback='{Strip(fb)}' layo sa home={Vector3.Distance(ing.transform.position, home):F2}m");
            Log($"Distractor {it.ingredientName} → {(ok ? "MALI, bumalik" : "MALI ANG RESULTA")}");
        }

        // ── required items ──
        int n = 0;
        foreach (var it in mgr.items)
        {
            if (!it.required || !all.TryGetValue(it.ingredientName, out var ing) || ing == null) continue;
            yield return GrabOne(ing);
            if (grab.HeldIngredientName != it.ingredientName) continue;
            // let the hand finish blending into its grip first (the shot 2 frames after GRAB caught the
            // plate mid-swing → looked upside-down, C7 QA 2026-11-20; steady pose is palm-up + level)
            if (n % 4 == 0) { yield return new WaitForSeconds(0.6f); yield return Shot($"Hawak: {it.ingredientName}"); }
            yield return ReleaseAtTable();
            yield return new WaitForSeconds(0.5f);
            if (mgr.IsPlaced(ing)) { res.placed++; Log($"TAMA: {it.ingredientName} nasa mesa"); }
            else Fail($"{it.ingredientName}: hindi tinanggap sa mesa (feedback='{Strip(mgr.hudFeedback ? mgr.hudFeedback.text : "")}')");
            n++;
        }

        // ── completion ──
        if (mgr.completePanel != null)
            for (float t = 0f; t < 4f && !mgr.completePanel.activeInHierarchy; t += Time.deltaTime) yield return null;
        res.goodJobShown = mgr.completePanel != null && mgr.completePanel.activeInHierarchy;
        // look at the table first (all items), then at the GOOD JOB panel
        if (mgr.tableZone) { yield return GoFace(mgr.tableZone.position, 1.6f); yield return Shot("Lahat nasa mesa"); }
        if (res.goodJobShown)
        {
            Aim(mgr.completePanel.transform.position);
            yield return new WaitForSeconds(0.3f);
            yield return Shot("GOOD JOB panel");
            // Close-up at the real spawn distance (1.5 m, facing it) — the shot above is from 1.6 m behind the
            // table, which makes the text look smaller than in the headset (C7 QA readability check).
            var pt = mgr.completePanel.transform;
            yield return GoFace(pt.position, 1.5f, -pt.forward);
            yield return new WaitForSeconds(0.2f);
            yield return Shot("GOOD JOB panel (malapit, 1.5 m)");
        }
        else Fail("Hindi lumabas ang GOOD JOB panel");
        string cl = mgr.checklistText != null ? mgr.checklistText.text : "";
        if (!cl.Contains($"{res.requiredTotal}/{res.requiredTotal}")) Fail($"Checklist hindi {res.requiredTotal}/{res.requiredTotal}");
        if (mgr.tableZone) { Aim(mgr.checklistText ? mgr.checklistText.transform.position : mgr.tableZone.position); yield return new WaitForSeconds(0.2f); yield return Shot("Checklist board"); }

        // ── next level ──
        if (res.failures.Count == 0)
        {
            string want = mgr.nextScene;
            aiming = false;
            mgr.GoNextLevel();
            for (float t = 0f; t < 15f && SceneManager.GetActiveScene().name != want; t += Time.unscaledDeltaTime) yield return null;
            res.nextSceneLoaded = SceneManager.GetActiveScene().name == want;
            if (!res.nextSceneLoaded) Fail($"NEXT LEVEL: hindi na-load ang {want}");
            else { yield return new WaitForSeconds(1.5f); yield return Shot($"NEXT LEVEL → {want}"); }
        }
    }

    // ───────── helpers ─────────

    IEnumerator GrabOne(IngredientInteractable ing)
    {
        if (grab.IsHoldingAnything) { GrabSystem.SimulateGrabPress(); yield return new WaitForSeconds(0.4f); }
        // closed ref/cabinet → open it the real way (look at the door, GRAB)
        var door = ing.GetComponentInParent<PrepContainerDoor>();
        if (door != null && !door.IsOpenEnough)
        {
            yield return GoFace(door.GazeTransform.position, 1.1f, FrontOf(door.transform));
            GrabSystem.SimulateGrabPress();
            for (float t = 0f; t < 1.5f && !door.IsOpenEnough; t += Time.deltaTime) yield return null;
            if (!door.IsOpenEnough) { Fail($"Hindi nabuksan ang {door.displayName} (GRAB habang nakatingin sa pinto)"); yield break; }
            yield return new WaitForSeconds(0.5f);
            yield return Shot($"Bukas ang {door.displayName}");
        }
        // approach from the FRONT of the ref / cabinet / shelf it sits in (like a player would)
        yield return GoFace(((IGazeInteractable)ing).GazeTransform.position, 0.75f, FrontOf(ing.transform));
        GrabSystem.SimulateGrabPress();
        yield return null; yield return null;
        if (grab.HeldIngredientName != ing.ingredientName)
            Fail($"GRAB habang nakaharap sa {ing.ingredientName} → nakuha: {grab.HeldIngredientName ?? "wala"}");
    }

    IEnumerator ReleaseAtTable()
    {
        Vector3 c = mgr.tableZone.position;
        Vector3 aimAt = c + mgr.tableZone.right * -0.1f;
        // stand on the room side of the table
        player.position = new Vector3(c.x - 1.0f, player.position.y, c.z);
        for (float t = 0f; t < 0.4f; t += Time.deltaTime) { Aim(aimAt); yield return null; }
        if (!mgr.PlayerAtTable(cam)) Fail("PlayerAtTable = false habang nakatingin sa mesa");
        GrabSystem.SimulateGrabPress();
        yield return null; yield return null;
    }

    /// Front direction (world, horizontal) of the Prep_Fridge / Prep_Cabinet / Prep_Shelf an object is in
    /// (their fronts face local -Z). Zero when not in one.
    static Vector3 FrontOf(Transform t)
    {
        for (; t != null; t = t.parent)
            if (t.name == "Prep_Fridge" || t.name == "Prep_Cabinet" || t.name == "Prep_Shelf")
            { Vector3 f = -t.forward; f.y = 0f; return f.normalized; }
        return Vector3.zero;
    }

    IEnumerator GoFace(Vector3 target, float dist, Vector3 from = default)
    {
        Vector3 dir = from.sqrMagnitude > 0.5f ? from : player.position - target; dir.y = 0f;
        if (dir.sqrMagnitude < 1e-4f) dir = Vector3.back;
        Vector3 stand = target + dir.normalized * dist;
        player.position = new Vector3(stand.x, player.position.y, stand.z);
        for (float t = 0f; t < 0.35f; t += Time.deltaTime) { Aim(target); yield return null; }
        Aim(target);
    }

    bool aiming; Vector3 aimTarget;
    void LateUpdate() { if (aiming && cam != null && player != null && rig != null) ApplyAim(aimTarget); }
    void Aim(Vector3 target) { aimTarget = target; aiming = true; ApplyAim(target); }
    void ApplyAim(Vector3 target)
    {
        Vector3 to = target - cam.transform.position;
        float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
        float pitch = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
        player.rotation = Quaternion.Euler(0f, yaw, 0f);
        rig.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    static string Strip(string s) => System.Text.RegularExpressions.Regex.Replace(s ?? "", "<.*?>", "").Replace("\n", " ");

    void Fail(string why) { res.failures.Add(why); Log("FAIL: " + why); }

    void Log(string msg)
    {
        string line = $"{Time.time - t0,6:F1}s  {msg}";
        res.timeline.Add(line);
        Debug.Log("[PrepTest] " + line);
    }

    IEnumerator Shot(string label)
    {
        yield return null;
        System.IO.Directory.CreateDirectory(Dir);
        ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Dir, $"{shot:00}.png"));
        labels.Add($"{shot:00}|{res.dish} prep — {label}");
        shot++;
        yield return null; yield return null;
    }
#endif
}
