#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// "Higanteng kusina" background ng MainMenu: ang player ay parang maliit.
/// Naka-sulat ang lahat sa TOTOONG sukat ng kusina (metro), tapos pinalaki ang buong root ng GIANT beses.
/// Idempotent: binubura at nire-rebuild ang root "MenuGiantKitchen". Hindi ginagalaw ang menu UI, buttons, o player.
/// </summary>
public static class BuildMainMenuKitchen
{
    const string ScenePath = "Assets/Scenes/MainMenu.unity";
    const string RootName = "MenuGiantKitchen";
    const string MatDir = "Assets/Materials/MainMenu";
    const float GIANT = 5f;                       // 1 m ng totoong kusina = 5 m sa game
    const float FLOOR_Y = -5.2f;                  // taas ng lumang sahig ("Plane")
    static readonly Vector2 PlayerXZ = new Vector2(0f, -2.58f);

    // kwarto (totoong sukat, naka-sentro sa player)
    const float HALF_W = 2.9f, NORTH = 2.8f, SOUTH = -2.2f, HEIGHT = 2.9f;

    static Transform root;

    [MenuItem("Tools/Monster Chef/Build Main Menu Giant Kitchen")]
    public static void Build()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath);
        System.IO.Directory.CreateDirectory(MatDir);
        AssetDatabase.Refresh();

        foreach (var go in scene.GetRootGameObjects())
        {
            if (go.name == RootName) Object.DestroyImmediate(go);
            // lumang puting sahig at mga cube na pader: itago lang (naiiwan ang collider)
            else if (go.name == "Plane" || go.name == "Cube" || go.name.StartsWith("Cube ("))
            {
                var r = go.GetComponent<MeshRenderer>();
                if (r != null) r.enabled = false;
            }
        }

        root = new GameObject(RootName).transform;

        var floor = Tex("Floor", "K_Floor", new Vector2(5, 4), new Color(0.92f, 0.86f, 0.78f));
        var wall = Tex("Wall", "K_Wall_NS", new Vector2(4, 2), new Color(1f, 0.93f, 0.80f));
        var tile = Tex("Tile", "K_Backsplash", new Vector2(5, 1.2f), Color.white);
        var wood = Tex("Wood", "K_CounterWood", new Vector2(1, 1), new Color(0.80f, 0.55f, 0.34f));
        var woodDk = Tex("WoodDark", "K_CounterWood", new Vector2(1, 2), new Color(0.50f, 0.30f, 0.17f));
        var marble = Tex("Marble", "K_Marble", new Vector2(2, 1), Color.white);
        var ceil = Flat("Ceiling", new Color(0.93f, 0.89f, 0.82f), 0f, 0.1f);
        var white = Flat("FridgeWhite", new Color(0.88f, 0.91f, 0.93f), 0.15f, 0.65f);
        var steel = Flat("Steel", new Color(0.62f, 0.64f, 0.66f), 0.85f, 0.65f);
        var black = Flat("Black", new Color(0.06f, 0.06f, 0.07f), 0.3f, 0.6f);
        var gap = Flat("Gap", new Color(0.16f, 0.10f, 0.06f), 0f, 0.1f);
        var sky = Glow("WindowSky", new Color(0.62f, 0.82f, 1f));
        var lamp = Glow("LampGlow", new Color(1f, 0.90f, 0.62f));
        var oven = Glow("OvenGlow", new Color(0.55f, 0.26f, 0.06f));
        var red = Flat("Red", new Color(0.70f, 0.12f, 0.08f), 0.2f, 0.6f);
        var green = Flat("Green", new Color(0.16f, 0.45f, 0.20f), 0.1f, 0.5f);
        var yellow = Flat("Yellow", new Color(0.95f, 0.70f, 0.12f), 0.1f, 0.5f);

        // ---------------- kwarto ----------------
        float midZ = (NORTH + SOUTH) / 2f, depth = NORTH - SOUTH;
        Box("Floor", 0, -0.06f, midZ, HALF_W * 2, 0.1f, depth, floor, true);
        Box("Ceiling", 0, HEIGHT + 0.05f, midZ, HALF_W * 2, 0.1f, depth, ceil);
        Box("Wall_N", 0, HEIGHT / 2, NORTH + 0.05f, HALF_W * 2, HEIGHT, 0.1f, wall, true);
        Box("Wall_S", 0, HEIGHT / 2, SOUTH - 0.05f, HALF_W * 2, HEIGHT, 0.1f, wall, true);
        Box("Wall_E", HALF_W + 0.05f, HEIGHT / 2, midZ, 0.1f, HEIGHT, depth, wall, true);
        Box("Wall_W", -HALF_W - 0.05f, HEIGHT / 2, midZ, 0.1f, HEIGHT, depth, wall, true);
        Box("Backsplash", -0.15f, 1.19f, NORTH - 0.01f, 2.9f, 0.62f, 0.02f, tile);

        float front = NORTH - 0.62f;                       // harap ng mga cabinet

        // ---------------- MALAKING REF (kaliwa) ----------------
        float fx = -2.15f, ff = NORTH - 0.72f;
        Box("Fridge", fx, 0.98f, NORTH - 0.36f, 0.95f, 1.96f, 0.70f, white, true);
        Box("FridgeLine", fx, 1.30f, ff, 0.95f, 0.018f, 0.012f, gap);
        Box("FridgeHandleTop", fx + 0.34f, 1.60f, ff - 0.05f, 0.045f, 0.42f, 0.05f, steel);
        Box("FridgeHandleBottom", fx + 0.34f, 0.90f, ff - 0.05f, 0.045f, 0.62f, 0.05f, steel);
        Box("FridgeNote", fx - 0.14f, 1.62f, ff - 0.004f, 0.22f, 0.26f, 0.006f, yellow);
        Box("FridgeMagnet", fx - 0.14f, 1.73f, ff - 0.012f, 0.05f, 0.05f, 0.012f, red);
        Box("FridgeMagnet2", fx - 0.24f, 1.14f, ff - 0.008f, 0.07f, 0.07f, 0.012f, green);

        // ---------------- cabinet + counter ----------------
        Cabinets("Base_L", -1.60f, -0.50f, front, 2, woodDk, wood, gap, steel);
        Cabinets("Base_R", 0.50f, 1.35f, front, 2, woodDk, wood, gap, steel);
        Box("Top_L", -1.05f, 0.92f, NORTH - 0.33f, 1.12f, 0.05f, 0.68f, marble);
        Box("Top_R", 0.925f, 0.92f, NORTH - 0.33f, 0.87f, 0.05f, 0.68f, marble);

        // ---------------- MALAKING STOVE (gitna) ----------------
        Box("Stove", 0, 0.45f, NORTH - 0.32f, 0.98f, 0.90f, 0.64f, steel, true);
        Box("StoveTop", 0, 0.915f, NORTH - 0.33f, 1.00f, 0.035f, 0.68f, black);
        Box("OvenDoor", 0, 0.40f, front - 0.012f, 0.82f, 0.52f, 0.024f, black);
        Box("OvenWindow", 0, 0.38f, front - 0.028f, 0.60f, 0.26f, 0.008f, oven);
        Box("OvenHandle", 0, 0.60f, front - 0.07f, 0.66f, 0.035f, 0.035f, steel);
        for (int i = 0; i < 5; i++)
            Cyl("Knob" + i, -0.36f + i * 0.18f, 0.79f, front - 0.03f, 0.075f, 0.025f, black, new Vector3(90, 0, 0));
        foreach (float bx in new[] { -0.27f, 0.27f })
            foreach (float bz in new[] { NORTH - 0.48f, NORTH - 0.18f })
                Cyl("Burner", bx, 0.945f, bz, 0.24f, 0.012f, gap, Vector3.zero);

        // kaldero + kawali
        Cyl("Pot", -0.27f, 1.09f, NORTH - 0.35f, 0.34f, 0.13f, red, Vector3.zero);
        Cyl("PotLid", -0.27f, 1.235f, NORTH - 0.35f, 0.36f, 0.015f, steel, Vector3.zero);
        Cyl("PotLidKnob", -0.27f, 1.27f, NORTH - 0.35f, 0.07f, 0.022f, black, Vector3.zero);
        Box("PotHandle_L", -0.47f, 1.17f, NORTH - 0.35f, 0.08f, 0.035f, 0.07f, black);
        Box("PotHandle_R", -0.07f, 1.17f, NORTH - 0.35f, 0.08f, 0.035f, 0.07f, black);
        Cyl("Pan", 0.27f, 0.985f, NORTH - 0.42f, 0.34f, 0.025f, black, Vector3.zero);
        Box("PanHandle", 0.46f, 0.99f, NORTH - 0.56f, 0.30f, 0.025f, 0.05f, black, false, new Vector3(0, 38, 0));

        // hood
        Box("Hood", 0, 1.74f, NORTH - 0.28f, 1.08f, 0.16f, 0.54f, steel);
        Box("HoodChimney", 0, 2.36f, NORTH - 0.18f, 0.40f, 1.08f, 0.32f, steel);

        // upper cabinets
        UpperCabinet("Upper_L", -1.60f, -0.62f, 2, wood, gap, steel);
        UpperCabinet("Upper_R", 0.62f, 1.35f, 2, wood, gap, steel);

        // gamit sa counter
        Cyl("JarA", -1.42f, 1.07f, NORTH - 0.18f, 0.17f, 0.125f, yellow, Vector3.zero);
        Cyl("JarA_Lid", -1.42f, 1.21f, NORTH - 0.18f, 0.18f, 0.015f, woodDk, Vector3.zero);
        Cyl("JarB", -1.20f, 1.04f, NORTH - 0.18f, 0.14f, 0.095f, green, Vector3.zero);
        Cyl("JarB_Lid", -1.20f, 1.15f, NORTH - 0.18f, 0.15f, 0.014f, woodDk, Vector3.zero);
        Cyl("Bottle", -0.68f, 1.11f, NORTH - 0.20f, 0.10f, 0.165f, black, Vector3.zero);
        Cyl("BottleNeck", -0.68f, 1.31f, NORTH - 0.20f, 0.04f, 0.04f, red, Vector3.zero);
        Box("ChoppingBoard", 0.95f, 0.962f, front + 0.27f, 0.48f, 0.035f, 0.30f, wood);
        Ball("Tomato", 0.82f, 1.045f, front + 0.27f, 0.14f, 0.13f, 0.14f, red);
        Ball("Calamansi", 0.99f, 1.025f, front + 0.20f, 0.09f, 0.09f, 0.09f, green);
        Ball("Onion", 1.10f, 1.04f, front + 0.34f, 0.12f, 0.12f, 0.12f, yellow);
        Cyl("UtensilCup", 1.22f, 1.04f, NORTH - 0.16f, 0.14f, 0.095f, white, Vector3.zero);
        for (int i = -1; i <= 1; i++)
        {
            Cyl("Utensil" + i, 1.22f + i * 0.035f, 1.23f, NORTH - 0.16f, 0.022f, 0.13f, wood, new Vector3(0, 0, -i * 13));
            Ball("UtensilHead" + i, 1.22f + i * 0.070f, 1.37f, NORTH - 0.16f, 0.07f, 0.10f, 0.025f, wood);
        }

        // ---------------- MALAKING PINTO (kanan) ----------------
        float dx = 2.18f;
        Box("DoorFrame", dx, 1.17f, NORTH - 0.025f, 1.18f, 2.34f, 0.05f, woodDk);
        Box("Door", dx, 1.13f, NORTH - 0.06f, 1.00f, 2.22f, 0.05f, wood, true);
        foreach (float py in new[] { 0.55f, 1.62f })
        {
            Box("DoorPanelEdge", dx, py, NORTH - 0.090f, 0.72f, py > 1f ? 0.86f : 0.74f, 0.012f, gap);
            Box("DoorPanel", dx, py, NORTH - 0.100f, 0.66f, py > 1f ? 0.80f : 0.68f, 0.014f, wood);
        }
        Ball("DoorKnob", dx - 0.38f, 1.06f, NORTH - 0.16f, 0.11f, 0.11f, 0.11f, yellow);

        // ---------------- bintana (kaliwang pader) + mesa at upuan ----------------
        float wx = -HALF_W + 0.02f;
        Box("WindowFrame", wx, 1.65f, 0.9f, 0.04f, 1.12f, 1.42f, white);
        Box("WindowSky", wx + 0.025f, 1.65f, 0.9f, 0.01f, 1.00f, 1.30f, sky);
        Box("WindowBar_V", wx + 0.04f, 1.65f, 0.9f, 0.015f, 1.00f, 0.05f, white);
        Box("WindowBar_H", wx + 0.04f, 1.65f, 0.9f, 0.015f, 0.05f, 1.30f, white);

        Table(2.15f, 0.85f, wood, woodDk);
        Chair(1.50f, 0.85f, 90f, woodDk, red);
        Ball("TablePumpkin", 2.15f, 0.89f, 0.85f, 0.26f, 0.20f, 0.26f, yellow);
        Chair(-2.25f, 0.55f, -70f, woodDk, green);

        // wall clock sa itaas ng ref
        Cyl("ClockRim", -2.15f, 2.40f, NORTH - 0.03f, 0.46f, 0.020f, black, new Vector3(90, 0, 0));
        Cyl("ClockFace", -2.15f, 2.40f, NORTH - 0.055f, 0.40f, 0.008f, white, new Vector3(90, 0, 0));
        Box("ClockHandH", -2.11f, 2.40f, NORTH - 0.07f, 0.10f, 0.022f, 0.006f, black);
        Box("ClockHandM", -2.15f, 2.47f, NORTH - 0.07f, 0.016f, 0.15f, 0.006f, black);


        // ---------------- ilaw ----------------
        foreach (float lx in new[] { -1.1f, 1.1f })
        {
            Cyl("LampCord", lx, 2.72f, 1.25f, 0.02f, 0.18f, black, Vector3.zero);
            Cyl("LampShade", lx, 2.52f, 1.25f, 0.46f, 0.055f, red, Vector3.zero);
            Cyl("LampGlow", lx, 2.455f, 1.25f, 0.36f, 0.012f, lamp, Vector3.zero);
            var lg = new GameObject("LampLight");
            lg.transform.SetParent(root, false);
            lg.transform.localPosition = new Vector3(lx, 2.20f, 1.25f);
            var l = lg.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.86f, 0.65f);
            l.range = 18f;                    // world units (hindi sumasama sa scale)
            l.intensity = 1.1f;
            l.shadows = LightShadows.None;
        }

        FitMenuPanel(scene);

        // sukat at puwesto ng buong kusina
        root.position = new Vector3(PlayerXZ.x, FLOOR_Y, PlayerXZ.y);
        root.localScale = Vector3.one * GIANT;

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.95f, 0.90f, 0.82f);
        RenderSettings.ambientEquatorColor = new Color(0.85f, 0.77f, 0.66f);
        RenderSettings.ambientGroundColor = new Color(0.55f, 0.46f, 0.38f);
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (l.type == LightType.Directional)
            {
                l.color = new Color(1f, 0.95f, 0.86f);
                l.intensity = 0.55f;
                l.shadows = LightShadows.None;
                l.transform.rotation = Quaternion.Euler(38f, -25f, 0f);
            }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[BuildMainMenuKitchen] tapos: " + root.childCount + " na piraso.");
    }

    // Pinaiikli ang maitim na BG ng menu (title -> mga button lang) para makita ang stove at counter sa ilalim.
    static void FitMenuPanel(UnityEngine.SceneManagement.Scene scene)
    {
        foreach (var go in scene.GetRootGameObjects())
        {
            if (go.name != "MainMenuUI") continue;
            var bg = go.transform.Find("BG") as RectTransform;
            if (bg == null) return;
            bg.anchoredPosition = new Vector2(0f, 105f);
            bg.sizeDelta = new Vector2(900f, 480f);
            var g = bg.GetComponent<UnityEngine.UI.Graphic>();
            if (g != null) g.color = new Color(0.08f, 0.04f, 0.02f, 0.68f);
            EditorUtility.SetDirty(bg);
        }
    }

    // ------------------------------------------------------------------------------------------ piraso

    static void Cabinets(string name, float x0, float x1, float front, int doors, Material body, Material door, Material gap, Material steel)
    {
        float w = x1 - x0, cx = (x0 + x1) / 2f;
        Box(name, cx, 0.445f, NORTH - 0.30f, w, 0.89f, 0.60f, body, true);
        float dw = w / doors;
        for (int i = 0; i < doors; i++)
        {
            float x = x0 + dw * (i + 0.5f);
            Box(name + "_Drawer", x, 0.76f, front - 0.025f, dw - 0.06f, 0.17f, 0.02f, door);
            Box(name + "_DrawerPull", x, 0.76f, front - 0.055f, 0.17f, 0.025f, 0.025f, steel);
            Box(name + "_Door", x, 0.36f, front - 0.025f, dw - 0.06f, 0.56f, 0.02f, door);
            Box(name + "_DoorPull", x + (i % 2 == 0 ? 1 : -1) * (dw * 0.5f - 0.11f), 0.47f, front - 0.055f, 0.025f, 0.17f, 0.025f, steel);
        }
    }

    static void UpperCabinet(string name, float x0, float x1, int doors, Material wood, Material gap, Material steel)
    {
        float w = x1 - x0, cx = (x0 + x1) / 2f, front = NORTH - 0.36f;
        Box(name, cx, 1.92f, NORTH - 0.18f, w, 0.72f, 0.36f, wood);
        float dw = w / doors;
        for (int i = 1; i < doors; i++)
            Box(name + "_Gap", x0 + dw * i, 1.92f, front - 0.004f, 0.016f, 0.68f, 0.008f, gap);
        for (int i = 0; i < doors; i++)
            Box(name + "_Pull", x0 + dw * (i + 0.5f) + (i % 2 == 0 ? 1 : -1) * (dw * 0.5f - 0.07f), 1.68f, front - 0.025f, 0.025f, 0.12f, 0.025f, steel);
    }

    static void Table(float x, float z, Material top, Material leg)
    {
        Box("TableTop", x, 0.76f, z, 0.90f, 0.06f, 0.90f, top, true);
        foreach (float sx in new[] { -0.37f, 0.37f })
            foreach (float sz in new[] { -0.37f, 0.37f })
                Box("TableLeg", x + sx, 0.365f, z + sz, 0.075f, 0.73f, 0.075f, leg, true);
    }

    static void Chair(float x, float z, float yaw, Material wood, Material seat)
    {
        var q = Quaternion.Euler(0, yaw, 0);
        System.Action<string, Vector3, Vector3, Material> part = (n, off, size, m) =>
        {
            var p = q * off;
            Box(n, x + p.x, p.y, z + p.z, size.x, size.y, size.z, m, true, new Vector3(0, yaw, 0));
        };
        part("ChairSeat", new Vector3(0, 0.47f, 0), new Vector3(0.44f, 0.06f, 0.44f), seat);
        foreach (float sx in new[] { -0.18f, 0.18f })
        {
            foreach (float sz in new[] { -0.18f, 0.18f })
                part("ChairLeg", new Vector3(sx, 0.22f, sz), new Vector3(0.05f, 0.44f, 0.05f), wood);
            part("ChairPost", new Vector3(sx, 0.76f, -0.19f), new Vector3(0.05f, 0.56f, 0.05f), wood);
        }
        part("ChairBackA", new Vector3(0, 0.98f, -0.19f), new Vector3(0.44f, 0.13f, 0.035f), wood);
        part("ChairBackB", new Vector3(0, 0.76f, -0.19f), new Vector3(0.38f, 0.07f, 0.03f), wood);
    }

    static GameObject Make(PrimitiveType type, string name, Vector3 pos, Vector3 scale, Vector3 euler, Material m, bool collider)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(root, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(euler);
        go.transform.localScale = scale;
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
        if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
        go.isStatic = true;
        return go;
    }

    static void Box(string name, float x, float y, float z, float sx, float sy, float sz, Material m, bool collider = false, Vector3 euler = default(Vector3))
        => Make(PrimitiveType.Cube, name, new Vector3(x, y, z), new Vector3(sx, sy, sz), euler, m, collider);

    // diameter + KALAHATING taas (ang cylinder primitive ay 2 units ang taas)
    static void Cyl(string name, float x, float y, float z, float diameter, float halfHeight, Material m, Vector3 euler)
        => Make(PrimitiveType.Cylinder, name, new Vector3(x, y, z), new Vector3(diameter, halfHeight, diameter), euler, m, false);

    static void Ball(string name, float x, float y, float z, float sx, float sy, float sz, Material m)
        => Make(PrimitiveType.Sphere, name, new Vector3(x, y, z), new Vector3(sx, sy, sz), Vector3.zero, m, false);

    // ------------------------------------------------------------------------------------------ materials (assets, para hindi ma-strip sa Android)

    static Material Asset(string name)
    {
        string path = MatDir + "/Menu_" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Standard"));
            AssetDatabase.CreateAsset(m, path);
        }
        return m;
    }

    static Material Flat(string name, Color c, float metallic, float smooth)
    {
        var m = Asset(name);
        m.color = c;
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Glossiness", smooth);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material Glow(string name, Color c)
    {
        var m = Flat(name, c, 0f, 0.2f);
        m.EnableKeyword("_EMISSION");
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        m.SetColor("_EmissionColor", c * 0.75f);
        return m;
    }

    // kinokopya ang texture ng kitchen theme material, may sariling tiling para sa higanteng sukat
    static Material Tex(string name, string sourceKitchenMat, Vector2 tiling, Color tint)
    {
        var m = Asset(name);
        var src = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Kitchen/" + sourceKitchenMat + ".mat");
        if (src != null) m.CopyPropertiesFromMaterial(src);
        else Debug.LogWarning("[BuildMainMenuKitchen] walang " + sourceKitchenMat);
        m.mainTextureScale = tiling;
        m.color = tint;
        EditorUtility.SetDirty(m);
        return m;
    }
}
#endif
