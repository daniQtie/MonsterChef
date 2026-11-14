#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using TMPro;

/// <summary>
/// Kitchen-safety system for Adobo (NC II workplace safety & hygiene):
///   AdoboScene  — procedural SINK (wash hands, C), GAS KNOB on the stove (turn off, C),
///                 SafetyMonitor (penalties + reminders) and a head-locked Safety HUD.
///   AdoboPrepScene — "KALIGTASAN SA KUSINA" briefing panel (built by BuildAdoboPrepScene
///                 via <see cref="BuildBriefing"/>, so the prep scene is rebuilt here too).
/// Idempotent: removes the previous Safety_* objects first.
/// </summary>
public static class AddSafetySystem
{
    const string ADOBO = "Assets/Scenes/AdoboScene.unity";
    const string SAFETY_MAT_DIR = "Assets/Materials/Safety";

    static readonly Color Gold = new Color(1f, 0.83f, 0.35f);
    static readonly Color Cream = new Color(0.96f, 0.91f, 0.83f);

    [MenuItem("Tools/Monster Chef/Add Safety System (Adobo prep + cooking)")]
    public static void Menu()
    {
        if (!EditorUtility.DisplayDialog("Add Safety System",
            "Ilalagay ang lababo, gas knob at safety monitor sa AdoboScene, at gagawin ulit ang AdoboPrepScene (kasama ang Safety Briefing). Ituloy?",
            "Ituloy", "Cancel")) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        InstallCooking();
        BuildAdoboPrepScene.Build();   // copies AdoboScene, strips Safety_*, adds the briefing
    }

    // ───────────────────────── Safety HUD (pop-up card) ─────────────────────────

    /// <summary>
    /// Head-locked pop-up card, sized for small phones viewed through Cardboard lenses:
    /// large BOLD text (title 58 / body 44 px at HUD_SCALE ≈ 3.7 cm body glyphs at 0.62 m),
    /// a compact width (≈42° — the lens centre is sharpest, edges blur) and an opaque dark
    /// background for contrast. Wires popupRoot/Title/Text/Border into the monitor.
    /// </summary>
    internal const float HUD_SCALE = 0.00085f;   // was 0.0005 (too small on small phones in the VR box)
    // HUD depth. At 0.62 m the eyes had to converge ~5.8° (parallel stereo cameras, 63 mm IPD)
    // while the Cardboard lens focus is far away → the text doubled / looked blurry. At 1.5 m
    // it is ~2.4° (easy to fuse). Position + scale are multiplied by HUD_DIST / 0.62 so the
    // angular size (what the player sees) is unchanged. Overlay materials keep it on top.
    internal const float HUD_DIST = 1.5f;
    const float HUD_K = HUD_DIST / 0.62f;
    const string UI_OVERLAY_MAT = "Assets/Materials/Prep/UI_Overlay.mat";

    /// <summary>Places a head-locked HUD canvas as if it were at 0.62 m with height <paramref name="yAtNear"/>.</summary>
    internal static void PlaceHud(Canvas c, float yAtNear, float pitch)
    {
        c.transform.localPosition = new Vector3(0f, yAtNear * HUD_K, HUD_DIST);
        c.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
        c.transform.localScale = Vector3.one * (HUD_SCALE * HUD_K);
        var mat = UIOverlayMaterial();
        foreach (var img in c.GetComponentsInChildren<Image>(true)) img.material = mat;
    }

    /// <summary>ZTest-Always UI material (asset, so the shader ships in the Android build).</summary>
    internal static Material UIOverlayMaterial()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(UI_OVERLAY_MAT);
        if (m != null) return m;
        var sh = Shader.Find("MonsterChef/UI Overlay");
        if (sh == null) { Debug.LogError("[HUD] Shader 'MonsterChef/UI Overlay' not found (Assets/Shaders/UIOverlay.shader)."); return null; }
        m = new Material(sh) { name = "UI_Overlay" };
        AssetDatabase.CreateAsset(m, UI_OVERLAY_MAT);
        return m;
    }

    internal static void BuildSafetyHud(Transform rig, SafetyMonitor mon)
    {
        var old = rig.Find("Safety_HUD");
        if (old) Object.DestroyImmediate(old.gameObject);
        var overlay = BuildAdoboPrepScene.OverlayFontMaterial();
        var c = BuildAdoboPrepScene.WorldCanvas("Safety_HUD", rig, new Vector2(780, 300), HUD_SCALE);
        c.sortingOrder = 55;
        var popup = new GameObject("Popup", typeof(RectTransform));
        popup.transform.SetParent(c.transform, false);
        BuildAdoboPrepScene.Stretch((RectTransform)popup.transform, 0, 0, 0, 0);
        var border = BuildAdoboPrepScene.Img("Border", popup.transform, new Color(1f, 0.55f, 0.15f));
        BuildAdoboPrepScene.Stretch(border.rectTransform, 0, 0, 0, 0);
        var bg = BuildAdoboPrepScene.Img("BG", popup.transform, new Color(0.09f, 0.04f, 0.02f, 0.97f));
        BuildAdoboPrepScene.Stretch(bg.rectTransform, 9, 9, 9, 9);
        var title = BuildAdoboPrepScene.Txt("Title", popup.transform, "", 58, Gold, TextAlignmentOptions.Center, overlay);
        title.fontStyle = FontStyles.Bold;
        title.textWrappingMode = TextWrappingModes.NoWrap;
        title.enableAutoSizing = true; title.fontSizeMin = 28; title.fontSizeMax = 58;   // long titles shrink, never wrap
        BuildAdoboPrepScene.At(title.rectTransform, 0, 98, 730, 72);
        var body = BuildAdoboPrepScene.Txt("Body", popup.transform, "", 44, Color.white, TextAlignmentOptions.Center, overlay);
        body.fontStyle = FontStyles.Bold;
        body.lineSpacing = -8f;
        body.enableAutoSizing = true; body.fontSizeMin = 34; body.fontSizeMax = 44;
        BuildAdoboPrepScene.At(body.rectTransform, 0, -36, 730, 176);
        mon.popupRoot = popup;
        mon.popupTitle = title;
        mon.popupText = body;
        mon.popupBorder = border;
        mon.popupSeconds = 4f;   // user: 3–5 s max (6 s stayed too long)
        PlaceHud(c, 0.10f, -8f);  // card spans y ≈ −0.03–0.23 (at 0.62 m equivalent), under the Score pill
        popup.SetActive(false);
    }

    [MenuItem("Tools/Monster Chef/Rebuild Adobo HUD (bigger text)")]
    public static void RebuildHudMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene(ADOBO, OpenSceneMode.Single);
        var rig = GameObject.Find("First Person Controller Minimal").transform.Find("CameraRig");
        var mon = Object.FindFirstObjectByType<SafetyMonitor>();
        if (mon) BuildSafetyHud(rig, mon);
        ApplyKitchenTheme.RebuildScoreHud(rig);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[HUD] Adobo Safety pop-up + Score HUD rebuilt (bigger text).");
    }

    // ───────────────────────── AdoboScene ─────────────────────────

    public static void InstallCooking()
    {
        var scene = EditorSceneManager.OpenScene(ADOBO, OpenSceneMode.Single);
        if (!AssetDatabase.IsValidFolder("Assets/Materials/Prep")) AssetDatabase.CreateFolder("Assets/Materials", "Prep");
        if (!AssetDatabase.IsValidFolder(SAFETY_MAT_DIR)) AssetDatabase.CreateFolder("Assets/Materials", "Safety");

        foreach (var r in scene.GetRootGameObjects())
            if (r.name.StartsWith("Safety_") || r.name == "SafetyMonitor") Object.DestroyImmediate(r);
        var player = GameObject.Find("First Person Controller Minimal");
        var rig = player.transform.Find("CameraRig");
        var oldHud = rig.Find("Safety_HUD");
        if (oldHud) Object.DestroyImmediate(oldHud.gameObject);

        var mWood    = BuildAdoboPrepScene.Mat("CabinetWood",   new Color(0.43f, 0.27f, 0.15f), 0.00f, 0.38f);
        var mCounter = BuildAdoboPrepScene.Mat("Countertop",    new Color(0.32f, 0.33f, 0.34f), 0.05f, 0.65f);
        var mSteel   = BuildAdoboPrepScene.Mat("HandleSteel",   new Color(0.30f, 0.31f, 0.33f), 0.85f, 0.70f);
        var mBasin   = BuildAdoboPrepScene.Mat("SinkSteel",     new Color(0.72f, 0.74f, 0.76f), 0.90f, 0.80f);
        var mHole    = BuildAdoboPrepScene.Mat("SinkInside",    new Color(0.20f, 0.21f, 0.22f), 0.80f, 0.60f);
        var mKnob    = BuildAdoboPrepScene.Mat("KnobBlack",     new Color(0.06f, 0.06f, 0.06f), 0.10f, 0.55f);
        var mWhite   = BuildAdoboPrepScene.Mat("KnobMark",      new Color(0.95f, 0.95f, 0.95f), 0.00f, 0.40f);
        var mLamp    = BuildAdoboPrepScene.Mat("GasIndicator",  new Color(1.00f, 0.15f, 0.10f), 0.00f, 0.60f);

        // ── SINK (west wall, front faces +X) ──
        var sink = new GameObject("Safety_Sink");
        sink.transform.SetPositionAndRotation(new Vector3(-2.67f, 0f, 1.0f), Quaternion.Euler(0, -90f, 0));
        const float W = 0.8f, D = 0.56f, H = 0.88f;
        Box("Cabinet", sink.transform, new Vector3(0, H / 2, 0), new Vector3(W, H, D), mWood);
        Box("Top", sink.transform, new Vector3(0, H + 0.025f, -0.02f), new Vector3(W + 0.06f, 0.05f, D + 0.06f), mCounter);
        Box("BasinRim", sink.transform, new Vector3(0, H + 0.08f, -0.03f), new Vector3(0.50f, 0.06f, 0.38f), mBasin, false);
        Box("BasinInside", sink.transform, new Vector3(0, H + 0.112f, -0.03f), new Vector3(0.44f, 0.005f, 0.32f), mHole, false);
        Box("Riser", sink.transform, new Vector3(0, H + 0.20f, 0.20f), new Vector3(0.035f, 0.26f, 0.035f), mBasin, false);
        Box("Spout", sink.transform, new Vector3(0, H + 0.32f, 0.11f), new Vector3(0.03f, 0.03f, 0.20f), mBasin, false);
        Box("Handle", sink.transform, new Vector3(0.07f, H + 0.14f, 0.20f), new Vector3(0.07f, 0.02f, 0.02f), mSteel, false);
        var sinkGaze = new GameObject("GazePoint").transform;
        sinkGaze.SetParent(sink.transform, false);
        sinkGaze.localPosition = new Vector3(0, H + 0.15f, -0.03f);
        var water = MakeWater(sink.transform, new Vector3(0, H + 0.30f, 0.02f));
        var sinkSt = sink.AddComponent<SafetyStation>();
        sinkSt.kind = SafetyStation.Kind.Sink;
        sinkSt.displayName = "Lababo";
        sinkSt.actionHint = "(pindutin ang C para maghugas)";
        sinkSt.gazePoint = sinkGaze;

        // ── GAS KNOB on the stove front ──
        float knobX = 0.78f;
        var panMesh = GameObject.Find("Pan/Cube.003");
        if (panMesh) knobX = panMesh.GetComponent<Renderer>().bounds.center.x;
        var knob = new GameObject("Safety_GasKnob");
        knob.transform.position = new Vector3(knobX, 0.90f, 2.19f);
        Box("Plate", knob.transform, new Vector3(0, 0, 0.012f), new Vector3(0.18f, 0.10f, 0.012f), mSteel, false);
        var rot = new GameObject("Rotator").transform;
        rot.SetParent(knob.transform, false);
        var cyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        cyl.name = "Knob";
        Object.DestroyImmediate(cyl.GetComponent<Collider>());
        cyl.transform.SetParent(rot, false);
        cyl.transform.localEulerAngles = new Vector3(90f, 0, 0);
        cyl.transform.localScale = new Vector3(0.06f, 0.015f, 0.06f);
        cyl.GetComponent<Renderer>().sharedMaterial = mKnob;
        Box("Mark", rot, new Vector3(0, 0.016f, -0.016f), new Vector3(0.008f, 0.026f, 0.004f), mWhite, false);
        var lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        lamp.name = "Indicator";
        Object.DestroyImmediate(lamp.GetComponent<Collider>());
        lamp.transform.SetParent(knob.transform, false);
        lamp.transform.localPosition = new Vector3(0.06f, 0.03f, 0f);
        lamp.transform.localScale = Vector3.one * 0.018f;
        lamp.GetComponent<Renderer>().sharedMaterial = mLamp;
        var knobSt = knob.AddComponent<SafetyStation>();
        knobSt.kind = SafetyStation.Kind.GasKnob;
        knobSt.displayName = "Gas Knob";
        knobSt.actionHint = "(pindutin ang C para patayin)";
        knobSt.gazePoint = rot;

        // ── Monitor ──
        var mon = new GameObject("SafetyMonitor").AddComponent<SafetyMonitor>();
        BuildSafetyHud(rig, mon);
        var pot = GameObject.Find("CookingPot_Active");
        mon.stoveCenter = pot ? pot.transform : null;
        var flame = GameObject.Find("StoveFlame");
        mon.flame = flame;
        mon.knobRotator = rot;
        mon.knobIndicator = lamp.GetComponent<Renderer>();
        mon.sinkWater = water;
        mon.sinkBasin = sink.transform.Find("BasinInside").GetComponent<Renderer>();

        if (!flame) Debug.LogWarning("[Safety] StoveFlame not found — run 'Add Stove Flame' on AdoboScene.");
        EditorSceneManager.MarkSceneDirty(scene);
        if (GameObject.Find(CompactAdoboKitchen.MARKER) != null) CompactAdoboKitchen.ApplyLayout();   // sink beside the board
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[Safety] AdoboScene: sink, gas knob, monitor + HUD installed.");
    }

    static GameObject Box(string n, Transform p, Vector3 lp, Vector3 s, Material m, bool col = true) =>
        BuildAdoboPrepScene.Box(n, p, lp, s, m, col);

    static ParticleSystem MakeWater(Transform parent, Vector3 lp)
    {
        string path = SAFETY_MAT_DIR + "/WaterParticle.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Particles/Standard Unlit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.color = new Color(0.65f, 0.82f, 1f, 0.75f);
        EditorUtility.SetDirty(mat);

        var go = new GameObject("Water");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = lp;
        go.transform.localEulerAngles = new Vector3(90f, 0, 0);   // emit downward
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false; main.duration = 2.0f; main.playOnAwake = false;
        main.startLifetime = 0.3f; main.startSpeed = 0.5f; main.startSize = 0.012f;
        main.gravityModifier = 1f; main.maxParticles = 300;
        main.startColor = new Color(0.7f, 0.85f, 1f, 0.8f);
        var em = ps.emission; em.rateOverTime = 160f;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 4f; sh.radius = 0.008f;
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
        return ps;
    }

    // ───────────────────────── Prep scene briefing ─────────────────────────

    /// <summary>Builds the KALIGTASAN SA KUSINA panel in the currently open (prep) scene.</summary>
    public static void BuildBriefing(Material overlay)
    {
        var old = GameObject.Find("Safety_Briefing");
        if (old) Object.DestroyImmediate(old);

        var c = BuildAdoboPrepScene.WorldCanvas("Safety_Briefing", null, new Vector2(1150, 1000), 0.00145f);   // was 0.001 (too small in the VR box)
        c.sortingOrder = 70;
        c.gameObject.AddComponent<GraphicRaycaster>();
        var border = BuildAdoboPrepScene.Img("Border", c.transform, new Color(1f, 0.55f, 0.15f));
        BuildAdoboPrepScene.Stretch(border.rectTransform, 0, 0, 0, 0);
        var bg = BuildAdoboPrepScene.Img("BG", c.transform, new Color(0.12f, 0.07f, 0.04f, 0.96f));
        BuildAdoboPrepScene.Stretch(bg.rectTransform, 8, 8, 8, 8);

        var t = BuildAdoboPrepScene.Txt("Title", c.transform, "! KALIGTASAN SA KUSINA !", 62, new Color(1f, 0.6f, 0.2f), TextAlignmentOptions.Center, overlay);
        t.fontStyle = FontStyles.Bold;
        BuildAdoboPrepScene.At(t.rectTransform, 0, 430, 1080, 80);
        BuildAdoboPrepScene.At(BuildAdoboPrepScene.Txt("Sub", c.transform,
            "Paalala bago magluto  -  Workplace Safety and Hygiene (Cookery NC II)", 28,
            new Color(0.9f, 0.82f, 0.7f), TextAlignmentOptions.Center, overlay).rectTransform, 0, 375, 1080, 40);

        const string H = "<color=#FFB15A><b>", E = "</b></color>";
        string body =
            H + "GAS" + E + "   - Tiyaking walang singaw o amoy ng gas bago sindihan.\n" +
            "         - <b>PATAYIN ang gas</b> pagkatapos magluto.\n" +
            H + "APOY" + E + "  - Huwag iwan ang kalan habang nagluluto.\n" +
            "         - Ilayo ang basahan, papel at plastik sa apoy.\n" +
            "         - Kapag nagliyab ang mantika: takpan, <b>HUWAG buhusan ng tubig</b>.\n" +
            H + "KUTSILYO" + E + "  - Ihiwa palayo sa katawan, sa cutting board lang.\n" +
            "         - Huwag saluhin ang nahuhulog na kutsilyo.\n" +
            H + "KALINISAN" + E + "  - <b>Maghugas ng kamay</b> bago humawak ng pagkain.\n" +
            "         - Ihiwalay ang hilaw na manok sa lutong pagkain.\n" +
            H + "MAINIT NA GAMIT" + E + "  - Gumamit ng pot holder; ipihit papasok ang hawakan ng kawali.";
        var b = BuildAdoboPrepScene.Txt("Body", c.transform, body, 30, Color.white, TextAlignmentOptions.TopLeft, overlay);
        b.fontStyle = FontStyles.Bold;
        b.lineSpacing = 4f;
        b.enableAutoSizing = true; b.fontSizeMin = 28; b.fontSizeMax = 40;   // fill the body box (was fixed 30, half empty)
        BuildAdoboPrepScene.At(b.rectTransform, 0, 45, 1060, 580);   // ends above the Note (y −275) so autosize never overlaps it

        BuildAdoboPrepScene.At(BuildAdoboPrepScene.Txt("Note", c.transform,
            "Sa pagluluto: gamitin ang <b>C</b> sa <b>LABABO</b> (maghugas) at sa <b>GAS KNOB</b> (patayin).\n" +
            "<color=#FF7A6B>May bawas sa score kapag hindi sinunod!</color>", 28, Gold, TextAlignmentOptions.Center, overlay).rectTransform,
            0, -315, 1080, 80);

        var btn = BuildAdoboPrepScene.Img("ContinueButton", c.transform, Gold, true, 0.35f);
        btn.raycastTarget = true;
        BuildAdoboPrepScene.At(btn.rectTransform, 0, -405, 640, 90);
        var fill = BuildAdoboPrepScene.Img("Fill", btn.transform, new Color(1f, 1f, 1f, 0.45f), false);
        BuildAdoboPrepScene.Stretch(fill.rectTransform, 0, 0, 0, 0);
        fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Horizontal; fill.fillAmount = 0f;
        var lbl = BuildAdoboPrepScene.Txt("Label", btn.transform, "NAIINTINDIHAN KO >>", 40, new Color(0.15f, 0.08f, 0.03f), TextAlignmentOptions.Center, overlay);
        lbl.fontStyle = FontStyles.Bold;
        lbl.textWrappingMode = TextWrappingModes.NoWrap;
        BuildAdoboPrepScene.Stretch(lbl.rectTransform, 10, 0, 10, 0);

        var countdown = BuildAdoboPrepScene.Txt("Countdown", c.transform, "", 24, new Color(0.85f, 0.78f, 0.68f), TextAlignmentOptions.Center, overlay);
        BuildAdoboPrepScene.At(countdown.rectTransform, 0, -470, 1000, 36);

        var brief = c.gameObject.AddComponent<SafetyBriefing>();
        brief.continueButton = btn.gameObject;
        brief.countdownText = countdown;

        var gb = btn.gameObject.AddComponent<GazeButton>();
        gb.gazeTime = 2f;
        gb.fillImage = fill;
        gb.buttonImage = btn;
        gb.normalColor = Gold;
        gb.hoverColor = new Color(1f, 0.93f, 0.6f);
        gb.onGaze = new UnityEngine.Events.UnityEvent();
        UnityEventTools.AddPersistentListener(gb.onGaze, brief.Dismiss);

        // Start pose (re-placed in front of the player at runtime).
        c.transform.SetPositionAndRotation(new Vector3(0f, 1.55f, -1.05f), Quaternion.identity);
    }
}
#endif
