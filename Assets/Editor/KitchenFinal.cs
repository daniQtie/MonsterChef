#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Collections.Generic;

/// <summary>
/// Final clean kitchen build. Stylized minimalism — no unreliable 3D models for furniture.
/// Built like Job Simulator: recognizable by shape + color, not detail.
/// </summary>
public static class KitchenFinal
{
    // ── Room ──
    const float W = 6f, D = 7f, H = 2.8f;
    const float EYE_HEIGHT = 1.6f;

    // ── Colors ──
    static readonly Color C_FLOOR    = new Color(0.30f, 0.24f, 0.18f);
    static readonly Color C_WALL     = new Color(0.78f, 0.72f, 0.62f);
    static readonly Color C_CEILING  = new Color(0.93f, 0.92f, 0.88f);
    static readonly Color C_COUNTER  = new Color(0.55f, 0.40f, 0.28f);  // wood brown
    static readonly Color C_STOVE    = new Color(0.18f, 0.18f, 0.20f);  // dark gray
    static readonly Color C_FRIDGE   = new Color(0.85f, 0.85f, 0.88f);  // off-white
    static readonly Color C_DOOR     = new Color(0.40f, 0.25f, 0.15f);  // dark wood
    static readonly Color C_BOARD    = new Color(0.18f, 0.35f, 0.20f);  // chalkboard green

    // Ingredient categories
    enum Cat { Protein, Veggie, Sauce, Spice, Cookware }
    static readonly Dictionary<string, Cat> IngCat = new()
    {
        { "Chicken", Cat.Protein }, { "Pork", Cat.Protein }, { "Beef", Cat.Protein }, { "Egg", Cat.Protein },
        { "Garlic", Cat.Veggie }, { "Tomato", Cat.Veggie }, { "Onion", Cat.Veggie },
        { "Potato", Cat.Veggie }, { "Carrot", Cat.Veggie }, { "BellPepper", Cat.Veggie },
        { "Radish", Cat.Veggie }, { "Kangkong", Cat.Veggie }, { "BayLeaves", Cat.Veggie },
        { "SoySauce", Cat.Sauce }, { "Vinegar", Cat.Sauce },
        { "TomatoSauce", Cat.Sauce }, { "LiverSpread", Cat.Sauce }, { "CoconutMilk", Cat.Sauce },
        { "SinigangMix", Cat.Spice }, { "CurryPowder", Cat.Spice },
        { "Pan", Cat.Cookware },
    };

    static readonly Dictionary<Cat, Color> CatColor = new()
    {
        { Cat.Protein,  new Color(0.85f, 0.30f, 0.25f) },
        { Cat.Veggie,   new Color(0.35f, 0.75f, 0.35f) },
        { Cat.Sauce,    new Color(0.80f, 0.50f, 0.20f) },
        { Cat.Spice,    new Color(0.95f, 0.82f, 0.22f) },
        { Cat.Cookware, new Color(0.55f, 0.55f, 0.62f) },
    };

    [MenuItem("Tools/Monster Chef/Kitchen FINAL (current scene)")]
    public static void Build()
    {
        string sceneName = EditorSceneManager.GetActiveScene().name;
        string recipe = sceneName.Replace("Scene", "").Trim();

        // ── 0. Cleanup old kitchen stuff ──
        DestroyAll("Floor", "Ceiling", "Wall_N", "Wall_S", "Wall_E", "Wall_W",
                   "KitchenTable", "KitchenEnvironment", "Ingredients",
                   "RoomRoot", "FurnitureRoot", "StationTables", "Walls",
                   "Stove", "Fridge", "CookingPot_Active", "StoveCounter",
                   "EntranceDoor", "RecipeBoard",
                   "AmbientLight", "CeilingLight", "CeilingLight_0", "CeilingLight_1", "CeilingLight_2",
                   "checkered_tile_floor", "Plane", "Main Camera");

        // ── 1. Bootstrap recipe (ensures correct recipe loads) ──
        EnsureRecipeBootstrap(recipe);

        // ── 2. Build room ──
        var room = new GameObject("RoomRoot");

        // Floor
        var floor = MakeBox(room.transform, "Floor",
            new Vector3(0, -0.05f, 0), new Vector3(W, 0.1f, D), C_FLOOR);
        floor.tag = "Walkable";

        // Ceiling
        MakeBox(room.transform, "Ceiling",
            new Vector3(0, H, 0), new Vector3(W, 0.1f, D), C_CEILING);

        // Walls
        MakeBox(room.transform, "Wall_N",
            new Vector3(0, H/2, D/2), new Vector3(W, H, 0.1f), C_WALL);
        MakeBox(room.transform, "Wall_S",
            new Vector3(0, H/2, -D/2), new Vector3(W, H, 0.1f), C_WALL);
        MakeBox(room.transform, "Wall_E",
            new Vector3(W/2, H/2, 0), new Vector3(0.1f, H, D), C_WALL);
        MakeBox(room.transform, "Wall_W",
            new Vector3(-W/2, H/2, 0), new Vector3(0.1f, H, D), C_WALL);

        // ── 3. Lighting (subtle, balanced) ──
        var amb = new GameObject("AmbientLight");
        amb.transform.SetParent(room.transform);
        var ambL = amb.AddComponent<Light>();
        ambL.type = LightType.Directional;
        ambL.intensity = 0.6f;
        ambL.color = new Color(1f, 0.95f, 0.88f);
        amb.transform.rotation = Quaternion.Euler(55, -30, 0);

        // 2 soft ceiling point lights
        for (int i = 0; i < 2; i++)
        {
            float z = i == 0 ? 1.5f : -1.5f;
            var lightGO = new GameObject($"CeilingLight_{i}");
            lightGO.transform.SetParent(room.transform);
            lightGO.transform.position = new Vector3(0, H - 0.2f, z);
            var pl = lightGO.AddComponent<Light>();
            pl.type = LightType.Point;
            pl.intensity = 0.7f;
            pl.range = 5f;
            pl.color = new Color(1f, 0.92f, 0.75f);

            // Simple flat lamp visual
            var lamp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lamp.name = "Lamp";
            lamp.transform.SetParent(lightGO.transform);
            lamp.transform.localPosition = Vector3.zero;
            lamp.transform.localScale = new Vector3(0.8f, 0.06f, 0.25f);
            ApplyColor(lamp, new Color(1f, 0.95f, 0.85f));
            Object.DestroyImmediate(lamp.GetComponent<Collider>());
        }

        // ── 4. Furniture (primitive-based, predictable) ──
        var furn = new GameObject("FurnitureRoot");

        // ── 4a. Back wall: Stove counter with stove on top + pot ──
        // Counter base
        MakeBox(furn.transform, "StoveCounter",
            new Vector3(0, 0.5f, D/2 - 0.45f),
            new Vector3(2.8f, 1.0f, 0.8f), C_COUNTER);

        // Stove model (small, tries to load)
        var stove = TryLoad("Assets/Models/GasStove1.fbx", "Stove",
            new Vector3(0, 1.0f, D/2 - 0.45f), Quaternion.identity, 0.6f);

        // Pot model
        var pot = TryLoad("Assets/Models/CookingPot.fbx", "CookingPot_Active",
            new Vector3(0, 1.25f, D/2 - 0.45f), Quaternion.identity, 0.3f);

        // Chalkboard / recipe sign above stove
        MakeBox(furn.transform, "RecipeBoard",
            new Vector3(-1.8f, 1.9f, D/2 - 0.1f),
            new Vector3(1.5f, 0.8f, 0.08f), C_BOARD);
        MakeSign(furn.transform, "BoardLabel",
            new Vector3(-1.8f, 1.9f, D/2 - 0.16f),
            $"TODAY: {recipe.ToUpper()}", 50, Color.white, false);

        // ── 4b. Left wall: Fridge ──
        MakeBox(furn.transform, "Fridge",
            new Vector3(-W/2 + 0.45f, 0.9f, 1.5f),
            new Vector3(0.8f, 1.8f, 0.7f), C_FRIDGE);
        // Fridge handle
        MakeBox(furn.transform, "FridgeHandle",
            new Vector3(-W/2 + 0.85f, 1.1f, 1.5f),
            new Vector3(0.05f, 0.4f, 0.05f), new Color(0.5f, 0.5f, 0.55f));
        MakeSign(furn.transform, "FridgeLabel",
            new Vector3(-W/2 + 0.45f, 2.05f, 1.5f), "FRIDGE", 40, new Color(0.4f, 0.7f, 1f), true);

        // ── 4c. Right wall: 3 station tables ──
        BuildStationTable(furn.transform, "SauceTable",
            new Vector3(W/2 - 0.45f, 0.4f,  1.5f), "SAUCES",   new Color(0.8f, 0.5f, 0.2f));
        BuildStationTable(furn.transform, "VeggieTable",
            new Vector3(W/2 - 0.45f, 0.4f,  0f),    "VEGGIES",  new Color(0.35f, 0.75f, 0.35f));
        BuildStationTable(furn.transform, "SpiceTable",
            new Vector3(W/2 - 0.45f, 0.4f, -1.5f),  "SPICES",   new Color(0.95f, 0.82f, 0.22f));

        // ── 4d. Counter on left wall (for Pan/cookware) ──
        MakeBox(furn.transform, "CookwareCounter",
            new Vector3(-W/2 + 0.45f, 0.4f, -1f),
            new Vector3(0.8f, 0.8f, 1.5f), C_COUNTER);
        MakeSign(furn.transform, "CookwareLabel",
            new Vector3(-W/2 + 0.45f, 1.0f, -1f), "COOKWARE", 36, new Color(0.7f, 0.7f, 0.75f), true);

        // ── 4e. Entrance door ──
        MakeBox(furn.transform, "EntranceDoor",
            new Vector3(0, 1.0f, -D/2 + 0.05f),
            new Vector3(1.2f, 2.0f, 0.1f), C_DOOR);
        // Door handle
        MakeBox(furn.transform, "DoorHandle",
            new Vector3(0.5f, 1.0f, -D/2 + 0.0f),
            new Vector3(0.06f, 0.06f, 0.06f), new Color(0.7f, 0.6f, 0.3f));

        // ── 5. Spawn ingredients on respective stations ──
        var ingredientsRoot = new GameObject("Ingredients");
        string[] ingredients = GetIngredients(recipe);

        var byCat = new Dictionary<Cat, List<string>>();
        foreach (var i in ingredients)
        {
            var c = IngCat.TryGetValue(i, out var v) ? v : Cat.Veggie;
            if (!byCat.TryGetValue(c, out var list)) byCat[c] = list = new List<string>();
            list.Add(i);
        }

        foreach (var kv in byCat)
        {
            Vector3 tableTop = kv.Key switch {
                Cat.Protein  => new Vector3(-W/2 + 0.7f, 1.6f, 1.5f),   // top of fridge
                Cat.Sauce    => new Vector3( W/2 - 0.45f, 0.95f,  1.5f),
                Cat.Veggie   => new Vector3( W/2 - 0.45f, 0.95f,  0f),
                Cat.Spice    => new Vector3( W/2 - 0.45f, 0.95f, -1.5f),
                Cat.Cookware => new Vector3(-W/2 + 0.45f, 0.95f, -1f),
                _ => Vector3.zero
            };

            int count = kv.Value.Count;
            for (int i = 0; i < count; i++)
            {
                Vector3 offset = (kv.Key == Cat.Cookware || kv.Key == Cat.Protein)
                    ? new Vector3(0, 0, (i - (count-1)*0.5f) * 0.22f)
                    : new Vector3(0, 0, (i - (count-1)*0.5f) * 0.20f);
                Vector3 pos = tableTop + offset;
                SpawnIngredient(ingredientsRoot.transform, kv.Value[i], pos, CatColor[kv.Key]);
            }
        }

        // ── 6. Move player to safe spawn ──
        var fpc = GameObject.Find("First Person Controller Minimal") ?? GameObject.Find("VRPlayer");
        if (fpc != null)
        {
            fpc.transform.position = new Vector3(0, 0.05f, -D/2 + 1f);
            fpc.transform.rotation = Quaternion.identity; // faces +Z (stove)
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());

        Debug.Log($"[KitchenFinal] {recipe} built clean");
        EditorUtility.DisplayDialog("Kitchen Final",
            $"{recipe} ready.\n• 6x7m room\n• Stove + RecipeBoard (back)\n• Fridge (left)\n• Sauce/Veggie/Spice tables (right)\n• Cookware (left front)\n• Player at entrance facing stove", "OK");
    }

    [MenuItem("Tools/Monster Chef/Kitchen FINAL (ALL scenes)")]
    public static void BuildAll()
    {
        string[] scenes = {
            "Assets/Scenes/AdoboScene.unity",
            "Assets/Scenes/SinigangScene.unity",
            "Assets/Scenes/KalderetaScene.unity",
            "Assets/Scenes/CurryScene.unity",
        };
        foreach (var p in scenes)
        {
            EditorSceneManager.OpenScene(p, OpenSceneMode.Single);
            Build();
        }
        EditorUtility.DisplayDialog("All Built", "4 cooking scenes — final kitchen design.", "OK");
    }

    // ── Helpers ──────────────────────────────────

    static void EnsureRecipeBootstrap(string recipe)
    {
        var existing = GameObject.Find("RecipeBootstrap");
        if (existing != null) Object.DestroyImmediate(existing);
        var go = new GameObject("RecipeBootstrap");
        var b = go.AddComponent<SceneRecipeBootstrap>();
        b.recipeName = recipe;
    }

    static GameObject MakeBox(Transform parent, string name, Vector3 pos, Vector3 size, Color color)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent);
        go.transform.position = pos;
        go.transform.localScale = size;
        ApplyColor(go, color);
        return go;
    }

    static void BuildStationTable(Transform parent, string name, Vector3 basePos, string label, Color labelColor)
    {
        // Table base — wood
        MakeBox(parent, name, basePos, new Vector3(0.7f, 0.8f, 1.0f), C_COUNTER);
        // Label sign on wall behind the table
        MakeSign(parent, $"{name}_Sign",
            basePos + new Vector3(0.2f, 0.9f, 0), label, 36, labelColor, true);
    }

    static void MakeSign(Transform parent, string name, Vector3 pos, string text,
                         int fontSize, Color color, bool billboard)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent);
        go.transform.position = pos;
        var tm = go.AddComponent<TextMesh>();
        tm.text = text;
        tm.fontSize = fontSize;
        tm.characterSize = 0.015f;  // TINY — keeps text small
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = color;
        tm.fontStyle = FontStyle.Bold;
        if (billboard) go.AddComponent<FaceCamera>();
    }

    static GameObject TryLoad(string path, string name, Vector3 pos, Quaternion rot, float scale)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null) { Debug.LogWarning($"Missing: {path}"); return null; }
        var go = Object.Instantiate(prefab);
        go.name = name;
        go.transform.position = pos;
        go.transform.rotation = rot;
        go.transform.localScale = Vector3.one * scale;
        return go;
    }

    static void SpawnIngredient(Transform parent, string ingName, Vector3 pos, Color color)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = ingName;
        go.transform.SetParent(parent);
        go.transform.position = pos;
        go.transform.localScale = Vector3.one * 0.13f;
        ApplyColor(go, color);

        var ing = go.AddComponent<IngredientInteractable>();
        ing.ingredientName = ingName;

        // Small clean label
        var labelGO = new GameObject("Label");
        labelGO.transform.SetParent(go.transform);
        labelGO.transform.localPosition = new Vector3(0, 0.9f, 0); // local-space, 0.9 in 0.13 scale = ~0.12 world
        var tm = labelGO.AddComponent<TextMesh>();
        tm.text = ingName;
        tm.fontSize = 32;
        tm.characterSize = 0.1f;   // small in WORLD due to parent scale (0.13)
        tm.anchor = TextAnchor.MiddleCenter;
        tm.color = Color.white;
        tm.fontStyle = FontStyle.Bold;
        labelGO.AddComponent<FaceCamera>();
    }

    static void ApplyColor(GameObject go, Color color)
    {
        var rend = go.GetComponent<Renderer>();
        if (rend == null) return;
        var mat = new Material(Shader.Find("Standard"));
        mat.color = color;
        rend.sharedMaterial = mat;
    }

    static string[] GetIngredients(string recipe) => recipe switch {
        "Sinigang"  => new[] { "Pork", "Tomato", "Onion", "SinigangMix", "Radish", "Kangkong" },
        "Kaldereta" => new[] { "Beef", "TomatoSauce", "Potato", "Carrot", "LiverSpread", "BellPepper" },
        "Curry"     => new[] { "Chicken", "Garlic", "CurryPowder", "CoconutMilk", "Potato", "Carrot" },
        _           => new[] { "Chicken", "SoySauce", "Vinegar", "Garlic", "BayLeaves", "Pan" }
    };

    static void DestroyAll(params string[] names)
    {
        foreach (var n in names)
        {
            int safety = 50;
            while (safety-- > 0)
            {
                var go = GameObject.Find(n);
                if (go == null) break;
                Object.DestroyImmediate(go);
            }
        }
    }
}
#endif
