#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>
/// Tools → Monster Chef → Hand Pose Report
/// One click: opens AdoboScene, plays through every hand situation (HandPoseReportRunner),
/// then builds ONE contact sheet (Temp/HandPose/HandPoseReport.png) + an HTML page with a
/// label under each shot (Temp/HandPose/report.html, opened in the browser). Use it after any
/// hand / grip / IK change to check everything at a glance.
/// </summary>
[InitializeOnLoad]
public static class HandPoseReport
{
    const string Scene = "Assets/Scenes/AdoboScene.unity";

    static HandPoseReport()
    {
        EditorApplication.playModeStateChanged += OnPlayMode;
        EditorApplication.update += PollDone;   // fallback: the play-mode event can be missed across reloads
        EditorApplication.update += CliTick;
    }

    // ── command line (nightly loop) ──
    const string CliPendingKey = "HandPoseReport.CliScene", CliDeadlineKey = "HandPoseReport.CliDeadline", CliExitKey = "HandPoseReport.CliExit";

    /// Unity.exe -projectPath X -executeMethod HandPoseReport.RunFromCommandLine [-testScene Assets/Scenes/X.unity]
    /// Exit codes: 0 = report made (>=1 screenshots), 2 = no screenshots, 3 = could not start, 4 = watchdog.
    public static void RunFromCommandLine()
    {
        string scene = Scene;
        var args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-testScene") scene = args[i + 1];
        SessionState.SetString(CliDeadlineKey, System.DateTime.UtcNow.AddSeconds(480).Ticks.ToString());
        SessionState.SetString(CliPendingKey, scene);
        SessionState.SetInt(CliExitKey, 1);
    }

    static void CliQuit(int code, string why)
    {
        if (!string.IsNullOrEmpty(why)) Debug.LogError("[HandPoseReport] " + why);
        SessionState.EraseString(CliDeadlineKey); SessionState.EraseString(CliPendingKey); SessionState.SetInt(CliExitKey, 0);
        EditorApplication.Exit(code);
    }

    static void CliTick()
    {
        if (SessionState.GetInt(CliExitKey, 0) != 1) return;
        if (long.TryParse(SessionState.GetString(CliDeadlineKey, ""), out long dl) && dl > 0 && System.DateTime.UtcNow.Ticks > dl)
        { CliQuit(4, "Watchdog: hindi natapos ang Hand Pose Report"); return; }
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
        string scene = SessionState.GetString(CliPendingKey, "");
        if (scene.Length > 0)
        {
            SessionState.EraseString(CliPendingKey);
            try { StartRun(scene); } catch (System.Exception e) { CliQuit(3, "Hindi nakapagsimula: " + e.Message); }
            return;
        }
        if (PlayerPrefs.GetInt(HandPoseReportRunner.DoneKey, 0) == 1)
        {
            PlayerPrefs.SetInt(HandPoseReportRunner.DoneKey, 0); PlayerPrefs.Save();
            BuildSheet(false);
            int n = Directory.GetFiles(HandPoseReportRunner.Dir, "*.png").Length;
            CliQuit(n > 1 ? 0 : 2, n > 1 ? null : "Walang screenshots");
        }
    }

    static void StartRun(string scene)
    {
        Directory.CreateDirectory(HandPoseReportRunner.Dir);
        foreach (var f in Directory.GetFiles(HandPoseReportRunner.Dir))
            try { File.Delete(f); } catch { }
        EditorSceneManager.OpenScene(scene, OpenSceneMode.Single);
        PlayerPrefs.SetInt(HandPoseReportRunner.RunKey, 1);
        PlayerPrefs.SetInt(HandPoseReportRunner.DoneKey, 0);
        PlayerPrefs.Save();
        EditorApplication.isPlaying = true;
    }

    static void PollDone()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
        if (SessionState.GetInt(CliExitKey, 0) == 1) return;   // CliTick owns the result in command-line mode
        if (PlayerPrefs.GetInt(HandPoseReportRunner.DoneKey, 0) != 1) return;
        PlayerPrefs.SetInt(HandPoseReportRunner.DoneKey, 0); PlayerPrefs.Save();
        BuildSheet(true);
    }

    [MenuItem("Tools/Monster Chef/Hand Pose Report")]
    public static void Run()
    {
        if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; Debug.Log("[HandPoseReport] Stopped Play — run the menu again."); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        StartRun(Scene);
    }

    static void OnPlayMode(PlayModeStateChange s)
    {
        if (s != PlayModeStateChange.EnteredEditMode) return;
        if (SessionState.GetInt(CliExitKey, 0) == 1) return;
        if (PlayerPrefs.GetInt(HandPoseReportRunner.DoneKey, 0) != 1) return;
        PlayerPrefs.SetInt(HandPoseReportRunner.DoneKey, 0); PlayerPrefs.Save();
        EditorApplication.delayCall += () => BuildSheet(true);
    }

    [MenuItem("Tools/Monster Chef/Hand Pose Report (Sinigang)")]
    public static void RunSinigang()
    {
        if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; return; }
        StartRun("Assets/Scenes/SinigangScene.unity");
    }

    [MenuItem("Tools/Monster Chef/Hand Pose Report (Curry)")]
    public static void RunCurry()
    {
        if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; return; }
        StartRun("Assets/Scenes/CurryScene.unity");
    }

    [MenuItem("Tools/Monster Chef/Hand Pose Report (Kaldereta)")]
    public static void RunKaldereta()
    {
        if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; return; }
        StartRun("Assets/Scenes/KalderetaScene.unity");
    }

    [MenuItem("Tools/Monster Chef/Hand Pose Report (rebuild sheet only)")]
    public static void RebuildSheet() => BuildSheet(true);

    public static string BuildSheet(bool open)
    {
        string dir = HandPoseReportRunner.Dir;
        string labelsFile = Path.Combine(dir, "labels.txt");
        if (!File.Exists(labelsFile)) { Debug.LogWarning("[HandPoseReport] no labels.txt — run the report first."); return null; }
        var entries = new List<(string file, string label)>();
        foreach (var line in File.ReadAllLines(labelsFile))
        {
            int bar = line.IndexOf('|'); if (bar < 0) continue;
            string f = Path.Combine(dir, line.Substring(0, bar) + ".png");
            if (File.Exists(f)) entries.Add((f, line.Substring(bar + 1)));
        }
        if (entries.Count == 0) return null;

        // Contact sheet: 4 columns, 480x300 cells, small gap.
        const int W = 480, H = 300, Cols = 4, Gap = 6;
        int rows = (entries.Count + Cols - 1) / Cols;
        int sw = Cols * W + (Cols + 1) * Gap, sh = rows * H + (rows + 1) * Gap;
        var sheet = new Texture2D(sw, sh, TextureFormat.RGB24, false);
        var bg = new Color32(30, 30, 30, 255);
        var fill = new Color32[sw * sh]; for (int i = 0; i < fill.Length; i++) fill[i] = bg;
        sheet.SetPixels32(fill);
        for (int i = 0; i < entries.Count; i++)
        {
            var src = new Texture2D(2, 2);
            src.LoadImage(File.ReadAllBytes(entries[i].file));
            int cx = Gap + (i % Cols) * (W + Gap);
            int cy = sh - (Gap + (i / Cols + 1) * (H + Gap)) + Gap;   // top row first
            var px = new Color[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                    px[y * W + x] = src.GetPixelBilinear((x + 0.5f) / W, (y + 0.5f) / H);
            sheet.SetPixels(cx, cy, W, H, px);
            Object.DestroyImmediate(src);
        }
        sheet.Apply();
        string png = Path.Combine(dir, "HandPoseReport.png");
        File.WriteAllBytes(png, sheet.EncodeToPNG());
        Object.DestroyImmediate(sheet);

        // HTML with captions (for reading)
        var html = new StringBuilder();
        html.Append("<!doctype html><meta charset='utf-8'><title>Hand Pose Report</title>");
        html.Append("<style>body{background:#1e1e1e;color:#eee;font-family:sans-serif;margin:16px}" +
                    ".g{display:grid;grid-template-columns:repeat(auto-fill,minmax(360px,1fr));gap:12px}" +
                    "figure{margin:0;background:#2a2a2a;border-radius:8px;overflow:hidden}" +
                    "img{width:100%;display:block}figcaption{padding:8px 10px;font-size:15px}</style>");
        html.Append($"<h2>Hand Pose Report — {System.DateTime.Now:yyyy-MM-dd HH:mm}</h2><div class='g'>");
        foreach (var e in entries)
            html.Append($"<figure><img src='{Path.GetFileName(e.file)}'><figcaption>{System.Net.WebUtility.HtmlEncode(e.label)}</figcaption></figure>");
        html.Append("</div>");
        string htmlPath = Path.Combine(dir, "report.html");
        File.WriteAllText(htmlPath, html.ToString());

        string full = Path.GetFullPath(htmlPath);
        Debug.Log($"[HandPoseReport] {entries.Count} shots → {Path.GetFullPath(png)} and {full}");
        if (open) Application.OpenURL("file:///" + full.Replace('\\', '/'));
        return full;
    }
}
#endif
