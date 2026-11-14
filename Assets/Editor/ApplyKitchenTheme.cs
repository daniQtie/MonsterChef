#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using TMPro;

/// <summary>
/// Bright, warm "realistic kitchen" theme for AdoboScene (+ the prep scene, which is
/// rebuilt from it). CC0 textures from Poly Haven in Assets/Textures/Kitchen:
/// laminate wood floor, beige plaster walls, kitchen_wood cabinets, marble countertop,
/// white tile backsplash. Adds upper cabinets, a range hood, a daylight window, brighter
/// warm lighting, and swaps the wall step-board for a head-locked SCORE pill (ScoreHUD)
/// + world RESULT card. Idempotent: removes previous Theme_* / Score_* objects first.
/// </summary>
public static class ApplyKitchenTheme
{
    const string ADOBO = "Assets/Scenes/AdoboScene.unity";
    const string TEX = "Assets/Textures/Kitchen/";
    const string MAT_DIR = "Assets/Materials/Kitchen";

    static readonly Color Gold = new Color(1f, 0.83f, 0.35f);
    static readonly Color Cream = new Color(0.96f, 0.91f, 0.83f);

    [MenuItem("Tools/Monster Chef/Apply Kitchen Theme (Adobo prep + cooking)")]
    public static void Menu()
    {
        if (!EditorUtility.DisplayDialog("Apply Kitchen Theme",
            "Papalitan ang itsura ng kusina sa AdoboScene (textures, cabinets, ilaw, Score sa taas) at gagawin ulit ang AdoboPrepScene. Ituloy?",
            "Ituloy", "Cancel")) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Apply();
        if (CompactAdoboKitchen.TemplateExists) Apply(CompactAdoboKitchen.TEMPLATE);   // large kitchen used by the prep scene
        BuildAdoboPrepScene.Build();
    }

    public static void Apply(string scenePath = ADOBO)
    {
        ImportTextures();
        if (!AssetDatabase.IsValidFolder(MAT_DIR)) AssetDatabase.CreateFolder("Assets/Materials", "Kitchen");

        var mFloor   = TexMat("K_Floor",      "laminate_floor_02", new Vector2(3f, 3.5f), 0.45f);
        var mWallNS  = TexMat("K_Wall_NS",    "beige_wall_001",    new Vector2(3f, 1.4f), 0.10f);
        var mWallEW  = TexMat("K_Wall_EW",    "beige_wall_001",    new Vector2(3.5f, 1.4f), 0.10f);
        var mCounter = TexMat("K_CounterWood","kitchen_wood",      new Vector2(1.6f, 0.6f), 0.35f);
        var mTable   = TexMat("K_TableWood",  "kitchen_wood",      new Vector2(3.6f, 0.4f), 0.35f);   // long side face: U spans z (7.2 m)
        var mUpper   = TexMat("K_UpperCab",   "kitchen_wood",      new Vector2(1.4f, 0.4f), 0.35f);
        var mMarble  = TexMat("K_Marble",     "marble_01",         new Vector2(1.6f, 0.5f), 0.75f);
        var mTiles   = TexMat("K_Backsplash", "long_white_tiles",  new Vector2(4f, 0.65f), 0.70f);
        var mCeiling = PlainMat("K_Ceiling",  new Color(0.95f, 0.93f, 0.89f), 0f, 0.1f);
        var mSteel   = PlainMat("K_HoodSteel",new Color(0.78f, 0.79f, 0.80f), 0.85f, 0.72f);
        var mDark    = PlainMat("K_Gap",      new Color(0.12f, 0.08f, 0.05f), 0f, 0.2f);
        var mKnob    = PlainMat("K_Knob",     new Color(0.30f, 0.31f, 0.33f), 0.85f, 0.70f);
        var mFrame   = PlainMat("K_WindowFrame", new Color(0.96f, 0.96f, 0.94f), 0f, 0.5f);
        var mSky     = PlainMat("K_WindowSky",   new Color(0.80f, 0.90f, 1.00f), 0f, 0.9f);
        mSky.EnableKeyword("_EMISSION");
        mSky.SetColor("_EmissionColor", new Color(0.85f, 0.93f, 1.0f) * 1.3f);
        mSky.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        var mLampGlow = PlainMat("K_LampGlow", new Color(1f, 0.97f, 0.9f), 0f, 0.5f);
        mLampGlow.EnableKeyword("_EMISSION");
        mLampGlow.SetColor("_EmissionColor", new Color(1f, 0.92f, 0.78f) * 1.6f);

        // Shared prep/safety materials get the textures too (sink, prep cabinet, shelf, countertops).
        Retexture("Assets/Materials/Prep/CabinetWood.mat", "kitchen_wood", new Vector2(1f, 1f));
        Retexture("Assets/Materials/Prep/CabinetWoodDk.mat", "kitchen_wood", new Vector2(1f, 1f), new Color(0.62f, 0.55f, 0.50f));
        Retexture("Assets/Materials/Prep/Countertop.mat", "marble_01", new Vector2(1f, 0.6f));

        var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        foreach (var r in scene.GetRootGameObjects())
            if (r.name.StartsWith("Theme_") || r.name == "Score_ResultCard") Object.DestroyImmediate(r);

        // ── Room surfaces ──
        SetMat("RoomRoot/Floor", mFloor);
        SetMat("RoomRoot/Ceiling", mCeiling);
        SetMat("RoomRoot/Wall_N", mWallNS);
        SetMat("RoomRoot/Wall_S", mWallNS);
        SetMat("RoomRoot/Wall_E", mWallEW);
        SetMat("RoomRoot/Wall_W", mWallEW);
        SetMat("RoomRoot/CeilingLight_0/Lamp", mLampGlow);
        SetMat("RoomRoot/CeilingLight_1/Lamp", mLampGlow);
        SetMat("FurnitureRoot/StoveCounter", mCounter);
        SetMat("FurnitureRoot/VeggieTable", mTable);

        var theme = new GameObject("Theme_Kitchen").transform;

        // Marble top on the stove counter (top surface stays at y = 1.00).
        Box("CounterTop", theme, new Vector3(-0.78f, 0.99f, 2.61f), new Vector3(2.84f, 0.022f, 0.84f), mMarble, false);
        // Marble top on the long table (top at 0.80 → slab 0.80..0.81, items sit at ~0.81).
        Box("TableTop", theme, new Vector3(2.55f, 0.803f, -0.14f), new Vector3(1.48f, 0.014f, 7.26f), mMarble, false);

        // White tile backsplash behind counter + stove.
        Box("Backsplash", theme, new Vector3(-0.185f, 1.31f, 3.443f), new Vector3(3.99f, 0.62f, 0.012f), mTiles, false);

        // Upper cabinets (north wall, above the counter, left of the stove).
        const float cx0 = -2.15f, cx1 = 0.55f, cy0 = 1.68f, cy1 = 2.38f, cz0 = 3.10f, cz1 = 3.45f;
        Box("UpperCabinets", theme, new Vector3((cx0 + cx1) / 2, (cy0 + cy1) / 2, (cz0 + cz1) / 2),
            new Vector3(cx1 - cx0, cy1 - cy0, cz1 - cz0), mUpper, true);
        int doors = 4;
        float dw = (cx1 - cx0) / doors;
        for (int i = 1; i < doors; i++)
            Box("DoorGap", theme, new Vector3(cx0 + dw * i, (cy0 + cy1) / 2, cz0 - 0.002f), new Vector3(0.008f, cy1 - cy0 - 0.04f, 0.004f), mDark, false);
        for (int i = 0; i < doors; i++)
        {
            float kx = cx0 + dw * i + (i % 2 == 0 ? dw - 0.06f : 0.06f);
            Box("Knob", theme, new Vector3(kx, cy0 + 0.10f, cz0 - 0.015f), new Vector3(0.02f, 0.09f, 0.02f), mKnob, false);
        }

        // Range hood above the stove.
        Box("Hood", theme, new Vector3(1.22f, 2.02f, 3.20f), new Vector3(1.05f, 0.16f, 0.50f), mSteel, false);
        Box("HoodChimney", theme, new Vector3(1.22f, 2.45f, 3.30f), new Vector3(0.36f, 0.70f, 0.30f), mSteel, false);

        // Daylight window on the west wall (left of the player at the start).
        var win = new GameObject("Window").transform; win.SetParent(theme, false);
        Box("Sky", win, new Vector3(-2.945f, 1.70f, -2.10f), new Vector3(0.01f, 0.90f, 1.00f), mSky, false);
        Box("FrameTop", win, new Vector3(-2.93f, 2.17f, -2.10f), new Vector3(0.05f, 0.05f, 1.10f), mFrame, false);
        Box("FrameBottom", win, new Vector3(-2.92f, 1.23f, -2.10f), new Vector3(0.08f, 0.05f, 1.14f), mFrame, false);
        Box("FrameL", win, new Vector3(-2.93f, 1.70f, -2.63f), new Vector3(0.05f, 0.94f, 0.05f), mFrame, false);
        Box("FrameR", win, new Vector3(-2.93f, 1.70f, -1.57f), new Vector3(0.05f, 0.94f, 0.05f), mFrame, false);
        Box("FrameMid", win, new Vector3(-2.93f, 1.70f, -2.10f), new Vector3(0.04f, 0.90f, 0.03f), mFrame, false);

        // ── Lighting: bright + warm ──
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.66f, 0.62f, 0.56f);
        RenderSettings.ambientEquatorColor = new Color(0.52f, 0.47f, 0.41f);
        RenderSettings.ambientGroundColor = new Color(0.34f, 0.30f, 0.25f);
        foreach (var n in new[] { "RoomRoot/CeilingLight_0", "RoomRoot/CeilingLight_1" })
        {
            var l = GameObject.Find(n)?.GetComponent<Light>();
            if (l) { l.intensity = 1.35f; l.range = 6.5f; l.color = new Color(1f, 0.90f, 0.76f); }
        }
        var sun = GameObject.Find("RoomRoot/AmbientLight")?.GetComponent<Light>();
        if (sun) { sun.intensity = 0.75f; sun.color = new Color(1f, 0.94f, 0.84f); }

        // ── HUD: hide the step board, add the Score pill + result card ──
        var gameUI = GameObject.Find("GameUI");
        if (gameUI) gameUI.SetActive(false);   // hidden (not deleted) until the tutorial replaces it
        var player = GameObject.Find("First Person Controller Minimal");
        var rig = player.transform.Find("CameraRig");
        var safetyHud = rig.Find("Safety_HUD");
        var safetyCanvas = safetyHud ? safetyHud.GetComponent<Canvas>() : null;
        if (safetyCanvas) AddSafetySystem.PlaceHud(safetyCanvas, 0.10f, -8f);
        RebuildScoreHud(rig);

        EditorSceneManager.MarkSceneDirty(scene);
        if (GameObject.Find(CompactAdoboKitchen.MARKER) != null) CompactAdoboKitchen.ApplyLayout();   // keep compact geometry
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[Theme] AdoboScene kitchen theme applied.");
    }

    // ───────────────────────── HUD ─────────────────────────

    /// <summary>Removes the old Score_HUD + Score_ResultCard and builds them again (idempotent).</summary>
    internal static void RebuildScoreHud(Transform rig)
    {
        var oldHud = rig.Find("Score_HUD"); if (oldHud) Object.DestroyImmediate(oldHud.gameObject);
        foreach (var r in rig.gameObject.scene.GetRootGameObjects())
            if (r.name == "Score_ResultCard") Object.DestroyImmediate(r);
        BuildScoreHud(rig);
    }

    // Sized for small phones through Cardboard lenses: big bold score (≈3.4 cm glyphs at 0.62 m),
    // opaque pill for contrast, kept near the view centre (the lens edges are blurry).
    static void BuildScoreHud(Transform rig)
    {
        var overlay = BuildAdoboPrepScene.OverlayFontMaterial();
        var c = BuildAdoboPrepScene.WorldCanvas("Score_HUD", rig, new Vector2(480, 200), AddSafetySystem.HUD_SCALE);
        c.sortingOrder = 56;
        var pill = new GameObject("Pill", typeof(RectTransform)).GetComponent<RectTransform>();
        pill.SetParent(c.transform, false);
        BuildAdoboPrepScene.At(pill, 0, 40, 440, 100);
        var border = BuildAdoboPrepScene.Img("Border", pill, Gold, true, 0.12f);
        BuildAdoboPrepScene.Stretch(border.rectTransform, 0, 0, 0, 0);
        var bg = BuildAdoboPrepScene.Img("BG", pill, new Color(0.08f, 0.05f, 0.03f, 0.95f), true, 0.12f);
        BuildAdoboPrepScene.Stretch(bg.rectTransform, 5, 5, 5, 5);
        var t = BuildAdoboPrepScene.Txt("Score", pill, "SCORE  100", 58, Color.white, TextAlignmentOptions.Center, overlay);
        t.fontStyle = FontStyles.Bold;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        BuildAdoboPrepScene.Stretch(t.rectTransform, 0, 0, 0, 0);
        var delta = BuildAdoboPrepScene.Txt("Delta", c.transform, "", 50, new Color(1f, 0.35f, 0.3f), TextAlignmentOptions.Center, overlay);
        delta.fontStyle = FontStyles.Bold;
        BuildAdoboPrepScene.At(delta.rectTransform, 0, -48, 400, 64);

        AddSafetySystem.PlaceHud(c, 0.25f, -18f);   // 1.5 m away, same apparent size, drawn on top

        var hud = c.gameObject.AddComponent<ScoreHUD>();
        hud.scoreText = t;
        hud.deltaText = delta;
        hud.pillBorder = border;

        // Result card (world-space, positioned in front of the player at completion).
        var rc = BuildAdoboPrepScene.WorldCanvas("Score_ResultCard", null, new Vector2(900, 560), 0.0009f);
        rc.sortingOrder = 60;
        rc.gameObject.AddComponent<GraphicRaycaster>();
        var rb = BuildAdoboPrepScene.Img("Border", rc.transform, Gold);
        BuildAdoboPrepScene.Stretch(rb.rectTransform, 0, 0, 0, 0);
        var rbg = BuildAdoboPrepScene.Img("BG", rc.transform, new Color(0.12f, 0.08f, 0.05f, 0.95f));
        BuildAdoboPrepScene.Stretch(rbg.rectTransform, 7, 7, 7, 7);
        var title = BuildAdoboPrepScene.Txt("Title", rc.transform, "ADOBO COMPLETE!", 72, Gold, TextAlignmentOptions.Center, overlay);
        title.fontStyle = FontStyles.Bold;
        BuildAdoboPrepScene.At(title.rectTransform, 0, 185, 860, 100);
        var body = BuildAdoboPrepScene.Txt("Body", rc.transform, "", 44, Cream, TextAlignmentOptions.Center, overlay);
        BuildAdoboPrepScene.At(body.rectTransform, 0, 50, 860, 150);

        var btn = BuildAdoboPrepScene.Img("MenuButton", rc.transform, Gold, true, 0.35f);
        btn.raycastTarget = true;
        BuildAdoboPrepScene.At(btn.rectTransform, 0, -130, 600, 100);
        var fill = BuildAdoboPrepScene.Img("Fill", btn.transform, new Color(1f, 1f, 1f, 0.45f), false);
        BuildAdoboPrepScene.Stretch(fill.rectTransform, 0, 0, 0, 0);
        fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Horizontal; fill.fillAmount = 0f;
        var lbl = BuildAdoboPrepScene.Txt("Label", btn.transform, "BACK TO MENU >>", 42, new Color(0.15f, 0.08f, 0.03f), TextAlignmentOptions.Center, overlay);
        lbl.fontStyle = FontStyles.Bold;
        lbl.textWrappingMode = TextWrappingModes.NoWrap;
        BuildAdoboPrepScene.Stretch(lbl.rectTransform, 10, 0, 10, 0);
        BuildAdoboPrepScene.At(BuildAdoboPrepScene.Txt("Hint", rc.transform, "Tumingin sa button nang 2 segundo, o pindutin ang B", 26,
            new Color(0.85f, 0.78f, 0.68f), TextAlignmentOptions.Center, overlay).rectTransform, 0, -225, 860, 40);
        var gb = btn.gameObject.AddComponent<GazeButton>();
        gb.gazeTime = 2f; gb.fillImage = fill; gb.buttonImage = btn;
        gb.normalColor = Gold; gb.hoverColor = new Color(1f, 0.93f, 0.6f);
        gb.onGaze = new UnityEngine.Events.UnityEvent();
        UnityEventTools.AddPersistentListener(gb.onGaze, hud.BackToMenu);
        rc.gameObject.SetActive(false);

        hud.resultCard = rc.gameObject;
        hud.resultTitle = title;
        hud.resultBody = body;
    }

    // ───────────────────────── helpers ─────────────────────────

    static void ImportTextures()
    {
        AssetDatabase.Refresh();
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Textures/Kitchen" }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            var imp = (TextureImporter)AssetImporter.GetAtPath(p);
            bool normal = p.Contains("_nor_gl");
            bool changed = false;
            if (normal && imp.textureType != TextureImporterType.NormalMap) { imp.textureType = TextureImporterType.NormalMap; changed = true; }
            if (imp.maxTextureSize != 1024) { imp.maxTextureSize = 1024; changed = true; }
            if (imp.wrapMode != TextureWrapMode.Repeat) { imp.wrapMode = TextureWrapMode.Repeat; changed = true; }
            var android = imp.GetPlatformTextureSettings("Android");
            if (!android.overridden || android.format != TextureImporterFormat.ASTC_6x6)
            {
                android.overridden = true; android.maxTextureSize = 1024; android.format = TextureImporterFormat.ASTC_6x6;
                imp.SetPlatformTextureSettings(android); changed = true;
            }
            if (changed) imp.SaveAndReimport();
        }
    }

    static Texture2D Tex(string name, string map) => AssetDatabase.LoadAssetAtPath<Texture2D>(TEX + name + "_" + map + "_1k.jpg");

    static Material TexMat(string matName, string tex, Vector2 tiling, float smooth)
    {
        var m = PlainMat(matName, Color.white, 0f, smooth);
        m.mainTexture = Tex(tex, "diff");
        m.mainTextureScale = tiling;
        var n = Tex(tex, "nor_gl");
        if (n) { m.SetTexture("_BumpMap", n); m.SetTextureScale("_BumpMap", tiling); m.SetFloat("_BumpScale", 1f); m.EnableKeyword("_NORMALMAP"); }
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material PlainMat(string name, Color c, float metallic, float smooth)
    {
        string path = MAT_DIR + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Standard")); AssetDatabase.CreateAsset(m, path); }
        m.color = c;
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Glossiness", smooth);
        EditorUtility.SetDirty(m);
        return m;
    }

    static void Retexture(string path, string tex, Vector2 tiling, Color? tint = null)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) return;
        m.color = tint ?? Color.white;
        m.mainTexture = Tex(tex, "diff");
        m.mainTextureScale = tiling;
        var n = Tex(tex, "nor_gl");
        if (n) { m.SetTexture("_BumpMap", n); m.SetTextureScale("_BumpMap", tiling); m.EnableKeyword("_NORMALMAP"); }
        EditorUtility.SetDirty(m);
    }

    static void SetMat(string path, Material m)
    {
        var go = GameObject.Find(path);
        if (go == null) { Debug.LogWarning("[Theme] not found: " + path); return; }
        var r = go.GetComponent<Renderer>();
        if (r) r.sharedMaterial = m;
    }

    static GameObject Box(string n, Transform p, Vector3 worldPos, Vector3 size, Material m, bool collider)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = n;
        g.transform.SetParent(p, false);
        g.transform.position = worldPos;
        g.transform.localScale = size;
        g.GetComponent<Renderer>().sharedMaterial = m;
        if (!collider) Object.DestroyImmediate(g.GetComponent<Collider>());
        return g;
    }
}
#endif
