#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>
/// S6 — UI readability parity: compares every UI style property of a cooking scene against AdoboScene
/// (the reference that was tuned for the VR lens): canvases (render mode, size, scale, head-locked placement),
/// every TextMeshPro text (size, autosize range, bold, font, material, colour, box size), every Image material
/// on head-locked HUDs, and the readability fields of IngredientHoverLabel / ScoreHUD / SafetyMonitor.
/// Text CONTENT is not compared (recipe-specific). It also checks the hard rules from CLAUDE.md in BOTH scenes:
/// head-locked canvases ≥ 1.5 m (AddSafetySystem.HUD_DIST) and their texts/images on an overlay material.
/// Menu: Tools → Monster Chef → Sinigang → UI Parity Check (vs AdoboScene)
/// Automation: UIParityCheck.Run("Assets/Scenes/SinigangScene.unity") → TestReports/UIParity/result.json
/// CLI: -executeMethod UIParityCheck.RunFromCommandLine  (exit 0 = no differences)
/// </summary>
public static class UIParityCheck
{
    const string REF = "Assets/Scenes/AdoboScene.unity";
    const string OUT_DIR = "TestReports/UIParity";

    [MenuItem("Tools/Monster Chef/Sinigang/UI Parity Check (vs AdoboScene)")]
    public static void Menu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        bool ok = Run("Assets/Scenes/SinigangScene.unity");
        EditorUtility.DisplayDialog("UI Parity Check", ok ? "PASS — walang pagkakaiba sa AdoboScene." :
            "FAIL — tingnan ang " + OUT_DIR + "/report.txt", "OK");
    }

    [MenuItem("Tools/Monster Chef/Curry/UI Parity Check (vs AdoboScene)")]
    public static void MenuCurry()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        bool ok = Run("Assets/Scenes/CurryScene.unity");
        EditorUtility.DisplayDialog("UI Parity Check (Curry)", ok ? "PASS — walang pagkakaiba sa AdoboScene." :
            "FAIL — tingnan ang " + OUT_DIR + "/report.txt", "OK");
    }

    [MenuItem("Tools/Monster Chef/Kaldereta/UI Parity Check (vs AdoboScene)")]
    public static void MenuKaldereta()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        bool ok = Run("Assets/Scenes/KalderetaScene.unity");
        EditorUtility.DisplayDialog("UI Parity Check (Kaldereta)", ok ? "PASS — walang pagkakaiba sa AdoboScene." :
            "FAIL — tingnan ang " + OUT_DIR + "/report.txt", "OK");
    }

    public static void RunFromCommandLine()
    {
        bool ok = false;
        try { ok = Run("Assets/Scenes/SinigangScene.unity"); }
        catch (System.Exception e) { Debug.LogError("[UIParityCheck] " + e); }
        EditorApplication.Exit(ok ? 0 : 1);
    }

    /// Returns true when the scene's UI matches AdoboScene and both pass the hard rules.
    public static bool Run(string scenePath)
    {
        string prev = EditorSceneManager.GetActiveScene().path;
        var refProps = Collect(REF, out var refRules);
        var dstProps = Collect(scenePath, out var dstRules);

        var diffs = new List<string>();
        foreach (var kv in refProps)
        {
            if (!dstProps.TryGetValue(kv.Key, out var v)) diffs.Add($"MISSING  {kv.Key}  (Adobo = {kv.Value})");
            else if (v != kv.Value) diffs.Add($"DIFF     {kv.Key}  Adobo = {kv.Value}  |  {Short(scenePath)} = {v}");
        }
        foreach (var kv in dstProps)
            if (!refProps.ContainsKey(kv.Key)) diffs.Add($"EXTRA    {kv.Key}  ({Short(scenePath)} = {kv.Value})");
        var rules = refRules.Select(r => "RULE  AdoboScene: " + r).Concat(dstRules.Select(r => $"RULE  {Short(scenePath)}: " + r)).ToList();

        bool pass = diffs.Count == 0 && rules.Count == 0;
        System.IO.Directory.CreateDirectory(OUT_DIR);
        var sb = new StringBuilder();
        sb.AppendLine($"UI parity {Short(scenePath)} vs AdoboScene — {(pass ? "PASS" : "FAIL")}");
        sb.AppendLine($"compared properties: {refProps.Count} (Adobo) / {dstProps.Count} ({Short(scenePath)})");
        foreach (var d in diffs) sb.AppendLine(d);
        foreach (var r in rules) sb.AppendLine(r);
        System.IO.File.WriteAllText(OUT_DIR + "/report.txt", sb.ToString());
        string Esc(string s) => s.Replace("\\", "\\\\").Replace("\"", "\\\"");
        var json = new StringBuilder();
        json.Append("{\"pass\":").Append(pass ? "true" : "false")
            .Append(",\"scene\":\"").Append(Esc(scenePath)).Append("\"")
            .Append(",\"compared\":").Append(refProps.Count)
            .Append(",\"differences\":").Append(diffs.Count)
            .Append(",\"ruleViolations\":").Append(rules.Count)
            .Append(",\"time\":\"").Append(System.DateTime.Now.ToString("s")).Append("\"")
            .Append(",\"details\":[").Append(string.Join(",", diffs.Concat(rules).Select(d => "\"" + Esc(d) + "\""))).Append("]}");
        System.IO.File.WriteAllText(OUT_DIR + "/result.json", json.ToString());
        Debug.Log($"[UIParityCheck] {(pass ? "PASS" : "FAIL")} {Short(scenePath)}: {refProps.Count} props, {diffs.Count} diff(s), {rules.Count} rule violation(s) → {OUT_DIR}/report.txt");

        if (!string.IsNullOrEmpty(prev)) EditorSceneManager.OpenScene(prev, OpenSceneMode.Single);
        return pass;
    }

    static string Short(string p) => System.IO.Path.GetFileNameWithoutExtension(p);

    static string Path(Transform t)
    {
        var s = t.name;
        while (t.parent != null) { t = t.parent; s = t.name + "/" + s; }
        return s;
    }

    static string F(float f) => f.ToString("0.#####");
    static string V(Vector3 v) => $"({F(v.x)},{F(v.y)},{F(v.z)})";
    static string V(Vector2 v) => $"({F(v.x)},{F(v.y)})";
    static string C(Color c) => "#" + ColorUtility.ToHtmlStringRGBA(c);

    static bool HeadLocked(Canvas c)
    {
        if (c.renderMode != RenderMode.WorldSpace) return false;
        var rig = c.transform.parent;
        return rig != null && rig.name == "CameraRig";
    }

    static Dictionary<string, string> Collect(string scenePath, out List<string> rules)
    {
        EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        var d = new Dictionary<string, string>();
        rules = new List<string>();

        foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!c.isRootCanvas) continue;
            string p = Path(c.transform);
            var rt = c.GetComponent<RectTransform>();
            d[p + " [Canvas]"] = $"mode={c.renderMode} size={V(rt.sizeDelta)} scale={V(c.transform.lossyScale)}";
            bool hl = HeadLocked(c);
            if (hl)
            {
                d[p + " [HeadLocked]"] = $"localPos={V(c.transform.localPosition)} localRot={V(c.transform.localEulerAngles)}";
                float dist = c.transform.localPosition.magnitude;
                if (dist < AddSafetySystem.HUD_DIST - 0.01f) rules.Add($"{p}: head-locked HUD at {F(dist)} m < {AddSafetySystem.HUD_DIST} m");
            }
            foreach (var t in c.GetComponentsInChildren<TMP_Text>(true))
            {
                string tp = Path(t.transform);
                string mat = t.fontSharedMaterial ? t.fontSharedMaterial.name : "-";
                d[tp + " [TMP]"] = $"size={F(t.fontSize)} auto={t.enableAutoSizing}:{F(t.fontSizeMin)}-{F(t.fontSizeMax)} style={t.fontStyle} " +
                                   $"font={(t.font ? t.font.name : "-")} mat={mat} color={C(t.color)} box={V(t.rectTransform.sizeDelta)} wrap={t.textWrappingMode}";
                if (hl && mat.IndexOf("Overlay", System.StringComparison.OrdinalIgnoreCase) < 0)
                    rules.Add($"{tp}: head-locked text not on an Overlay material ({mat})");
            }
            foreach (var img in c.GetComponentsInChildren<Image>(true))
            {
                string mat = img.material ? img.material.name : "-";
                d[Path(img.transform) + " [Image]"] = $"mat={mat} color={C(img.color)} size={V(img.rectTransform.sizeDelta)}";
                // (the gaze reticle is exempt: Reticle.cs moves it ONTO the surface it hits, 5 cm in front,
                //  so walls never hide it — it is not a floating HUD card)
                if (hl && c.name != "ReticleCanvas" && img.material != null && img.material.name != "UI_Overlay")
                    rules.Add($"{Path(img.transform)}: head-locked image not on UI_Overlay ({mat})");
            }
        }

        AddFields<IngredientHoverLabel>(d, null);
        AddFields<ScoreHUD>(d, null);
        AddFields<SafetyMonitor>(d, n => n.ToLower().Contains("popup"));
        return d;
    }

    /// Primitive serialized fields (float/int/bool/Color/Vector) of every instance of T.
    static void AddFields<T>(Dictionary<string, string> d, System.Func<string, bool> filter) where T : Component
    {
        foreach (var comp in Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            foreach (var f in typeof(T).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (!f.IsPublic && f.GetCustomAttribute<SerializeField>() == null) continue;
                if (filter != null && !filter(f.Name)) continue;
                object v = f.GetValue(comp);
                string s = v switch
                {
                    float x => F(x), int x => x.ToString(), bool x => x.ToString(),
                    Color x => C(x), Vector3 x => V(x), Vector2 x => V(x), _ => null
                };
                if (s != null) d[$"{typeof(T).Name}.{f.Name} @ {Path(comp.transform)}"] = s;
            }
        }
    }
}
#endif
