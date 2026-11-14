#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>
/// Tools → Monster Chef → Playthrough Test (Adobo)
/// One click: opens the cooking scene, enters Play, and PlaythroughTestRunner plays the whole recipe
/// through the real game code in several scenarios (correct run / everything forgotten), checking the
/// score, stars and error count. Writes TestReports/PlaythroughTest/result.json (for automation / the nightly
/// loop) and report.html in TestReports/PlaythroughTest/ (PASS/FAIL, timeline, screenshots — opened in the browser unless "quiet").
/// </summary>
[InitializeOnLoad]
public static class PlaythroughTest
{
    const string QuietKey = "PlaythroughTest.Quiet";

    static PlaythroughTest()
    {
        EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.EnteredEditMode) EditorApplication.delayCall += PollDone; };
        EditorApplication.update += PollDone;   // fallback across domain reloads
        EditorApplication.update += Watchdog;
        EditorApplication.update += StartPending;
    }

    [MenuItem("Tools/Monster Chef/Playthrough Test (Adobo)")]
    public static void RunAdobo() => Run("Assets/Scenes/AdoboScene.unity", false);

    [MenuItem("Tools/Monster Chef/Playthrough Test (Adobo, quiet - para sa automation)")]
    public static void RunAdoboQuiet() => Run("Assets/Scenes/AdoboScene.unity", true);

    const string ExitKey = "PlaythroughTest.ExitWhenDone";

    /// <summary>
    /// Command line (nightly loop):  Unity.exe -projectPath &lt;proj&gt; -executeMethod PlaythroughTest.RunFromCommandLine [-testScene Assets/Scenes/X.unity]
    /// Opens the scene, runs the test quietly, writes the report, then QUITS Unity with exit code
    /// 0 = PASS, 2 = FAIL (so a script can check the result without reading anything).
    /// </summary>
    public static void RunFromCommandLine()
    {
        string scene = "Assets/Scenes/AdoboScene.unity";
        var args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-testScene") scene = args[i + 1];
        PlayerPrefs.SetInt(ExitKey, 1); PlayerPrefs.Save();
        // Watchdog: an unattended run must NEVER hang (nobody is there to close Unity).
        // Wall-clock deadline (UTC ticks) in SessionState: survives the Play-mode domain reload.
        SessionState.SetString(DeadlineKey, System.DateTime.UtcNow.AddSeconds(WatchdogSeconds).Ticks.ToString());
        // The start request lives in SessionState, NOT in a delayCall: when scripts changed since the
        // last launch, Unity recompiles right after -executeMethod and the domain reload wipes any
        // delayCall → the test never started and Unity sat idle until the watchdog.
        SessionState.SetString(PendingKey, scene);
    }

    const string PendingKey = "PlaythroughTest.PendingScene";

    /// Starts a pending command-line run once the editor is idle (no compile / import / play).
    static void StartPending()
    {
        string scene = SessionState.GetString(PendingKey, "");
        if (scene.Length == 0) return;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
        SessionState.EraseString(PendingKey);
        try { Run(scene, true); }
        catch (System.Exception e) { Quit(3, "Hindi nakapagsimula ang test: " + e.Message); }
    }

    const string DeadlineKey = "PlaythroughTest.Deadline";
    const float WatchdogSeconds = 600f;   // 10 min: load + compile + both scenarios take ~3-4 min

    /// Exit codes for the command line: 0 PASS, 2 FAIL, 3 could not start, 4 watchdog timeout.
    static void Quit(int code, string why)
    {
        if (!string.IsNullOrEmpty(why)) Debug.LogError("[PlaythroughTest] " + why);
        SessionState.EraseString(DeadlineKey);
        SessionState.EraseString(PendingKey);
        PlayerPrefs.SetInt(ExitKey, 0); PlayerPrefs.Save();
        EditorApplication.Exit(code);
    }

    static void Watchdog()
    {
        if (!long.TryParse(SessionState.GetString(DeadlineKey, ""), out long deadline) || deadline <= 0) return;
        if (System.DateTime.UtcNow.Ticks > deadline)
            Quit(4, $"Watchdog: hindi natapos ang test sa loob ng {WatchdogSeconds / 60f:F0} minuto");
    }

    /// Clear old output file by file; a locked file/folder is skipped instead of aborting the run.
    static void CleanOutputDir()
    {
        string dir = PlaythroughTestRunner.Dir;
        Directory.CreateDirectory(dir);
        foreach (var f in Directory.GetFiles(dir))
        {
            try { File.Delete(f); }
            catch (System.Exception e) { Debug.LogWarning($"[PlaythroughTest] Hindi mabura ang {f}: {e.Message}"); }
        }
    }

    /// <summary>Entry point for any cooking scene (nightly loop / future dishes).</summary>
    public static void Run(string scenePath, bool quiet)
    {
        if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; Debug.Log("[PlaythroughTest] Stopped Play — run the menu again."); return; }
        if (!quiet && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        CleanOutputDir();
        EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        PlayerPrefs.SetInt(PlaythroughTestRunner.RunKey, 1);
        PlayerPrefs.SetInt(PlaythroughTestRunner.DoneKey, 0);
        PlayerPrefs.SetInt(QuietKey, quiet ? 1 : 0);
        PlayerPrefs.Save();
        Debug.Log($"[PlaythroughTest] Starting {Path.GetFileNameWithoutExtension(scenePath)} …");
        EditorApplication.isPlaying = true;
    }

    static void PollDone()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
        if (PlayerPrefs.GetInt(PlaythroughTestRunner.DoneKey, 0) != 1) return;
        PlayerPrefs.SetInt(PlaythroughTestRunner.DoneKey, 0); PlayerPrefs.Save();
        BuildReport(PlayerPrefs.GetInt(QuietKey, 0) != 1);

        if (PlayerPrefs.GetInt(ExitKey, 0) == 1)
        {
            bool pass = false;
            string json = Path.Combine(PlaythroughTestRunner.Dir, "result.json");
            if (File.Exists(json)) pass = JsonUtility.FromJson<PlaythroughTestRunner.Result>(File.ReadAllText(json)).pass;
            Quit(pass ? 0 : 2, null);
        }
    }

    [MenuItem("Tools/Monster Chef/Playthrough Test (rebuild report only)")]
    public static void RebuildReport() => BuildReport(true);

    public static string BuildReport(bool open)
    {
        string dir = PlaythroughTestRunner.Dir;
        string json = Path.Combine(dir, "result.json");
        if (!File.Exists(json)) { Debug.LogWarning("[PlaythroughTest] walang result.json — patakbuhin muna ang test."); return null; }
        var r = JsonUtility.FromJson<PlaythroughTestRunner.Result>(File.ReadAllText(json));

        var shots = new List<(string file, string label)>();
        string labelsFile = Path.Combine(dir, "labels.txt");
        if (File.Exists(labelsFile))
            foreach (var line in File.ReadAllLines(labelsFile))
            {
                int bar = line.IndexOf('|'); if (bar < 0) continue;
                string f = line.Substring(0, bar) + ".png";
                if (File.Exists(Path.Combine(dir, f))) shots.Add((f, line.Substring(bar + 1)));
            }

        string Enc(string s) => System.Net.WebUtility.HtmlEncode(s ?? "");
        var h = new StringBuilder();
        h.Append("<!doctype html><meta charset='utf-8'><title>Playthrough Test</title><style>" +
                 "body{background:#1e1e1e;color:#eee;font-family:sans-serif;margin:16px;max-width:1400px}" +
                 ".pass{color:#7ddc7d}.fail{color:#ff6b5e}h1 span{font-size:.7em}" +
                 ".card{background:#2a2a2a;border-radius:8px;padding:12px 16px;margin:12px 0}" +
                 "pre{white-space:pre-wrap;font-size:13px;color:#ccc}" +
                 ".g{display:grid;grid-template-columns:repeat(auto-fill,minmax(320px,1fr));gap:10px}" +
                 "figure{margin:0;background:#2a2a2a;border-radius:8px;overflow:hidden}img{width:100%;display:block}" +
                 "figcaption{padding:6px 10px;font-size:14px}</style>");
        h.Append($"<h1>{Enc(r.recipe)} Playthrough Test — <span class='{(r.pass ? "pass" : "fail")}'>{(r.pass ? "PASS" : "FAIL")}</span></h1>");
        h.Append($"<p>{Enc(r.scene)} · {Enc(r.finishedAt)}</p>");
        foreach (var s in r.scenarios)
        {
            h.Append($"<div class='card'><h3 class='{(s.pass ? "pass" : "fail")}'>{(s.pass ? "PASS" : "FAIL")} — {Enc(s.name)}</h3>");
            h.Append($"<p>Score <b>{s.score}</b> (dapat {s.expectedScore}) · Stars <b>{s.stars}</b> (dapat {s.expectedStars}) · Errors <b>{s.errors}</b> (dapat {s.expectedErrors}) · {s.seconds:F0}s</p>");
            if (!string.IsNullOrEmpty(s.failReason)) h.Append($"<p class='fail'>Dahilan: {Enc(s.failReason)}</p>");
            foreach (var w in s.warnings) h.Append($"<p>! {Enc(w)}</p>");
            h.Append($"<pre>{Enc(string.Join("\n", s.timeline))}</pre></div>");
        }
        h.Append("<div class='g'>");
        foreach (var s in shots) h.Append($"<figure><img src='{s.file}'><figcaption>{Enc(s.label)}</figcaption></figure>");
        h.Append("</div>");

        string html = Path.GetFullPath(Path.Combine(dir, "report.html"));
        File.WriteAllText(html, h.ToString());
        Debug.Log($"[PlaythroughTest] {(r.pass ? "PASS" : "FAIL")} → {html}");
        if (open) Application.OpenURL("file:///" + html.Replace('\\', '/'));
        return html;
    }
}
#endif
