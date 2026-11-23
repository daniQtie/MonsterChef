#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>
/// C3 — builds CurryScene from the (compact, themed) AdoboScene kitchen, like BuildSinigangScene does.
/// Recipe approved by Niel 2026-11-19 (RecipeManager.CurrySteps, 17 steps): cut chicken / garlic / onion /
/// potato / carrot → saute garlic, onion, chicken → patis → curry powder → gata → potato → carrot → simmer →
/// bell pepper → stir → serve on a PLATE. Cooked in the Adobo PAN (Niel's Q3), so the pan, stir POV,
/// pot marker and the chicken + garlic (same cuts as Adobo) are kept as they are.
///   • SoySauce / Vinegar / BayLeaves are removed; Patis takes the soy spot, Curry Powder the vinegar spot,
///     and Onion / Potato / Carrot / Gata / Bell Pepper go on the freed bay-leaf spots (spread out).
///   • Onion / Potato / Carrot get planar knife slices (like Sinigang onion/tomato/radish).
///   • Pan contents → curry sauce + chicken, potato, carrot, bell pepper bits.
///   • Serve-to-hand: plated adobo → CurryProps.CurryPlate().
/// Idempotent: CurryScene is re-created from AdoboScene every run (manual edits are lost).
/// Menu: Tools → Monster Chef → Curry → Build Curry Scene (C3).
/// </summary>
public static class BuildCurryScene
{
    const string SRC = "Assets/Scenes/AdoboScene.unity";
    const string DST = "Assets/Scenes/CurryScene.unity";
    static readonly string[] Removed = { "SoySauce", "Vinegar", "BayLeaves" };

    [MenuItem("Tools/Monster Chef/Curry/Build Curry Scene (C3)")]
    public static void BuildMenu()
    {
        if (!EditorUtility.DisplayDialog("Build Curry Scene",
            "Gagawin ulit ang CurryScene.unity mula sa AdoboScene (mabubura ang lumang CurryScene at manual edits). Ituloy?",
            "Build", "Cancel")) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Build();
    }

    public static void Build()
    {
        CurryProps.SavePrefabs();
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(DST) != null) AssetDatabase.DeleteAsset(DST);
        if (!AssetDatabase.CopyAsset(SRC, DST)) throw new System.Exception("Hindi ma-copy ang AdoboScene");
        var scene = EditorSceneManager.OpenScene(DST, OpenSceneMode.Single);

        // ── 1. Recipe ──
        int boots = 0;
        foreach (var b in Object.FindObjectsByType<SceneRecipeBootstrap>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        { b.recipeName = "Curry"; EditorUtility.SetDirty(b); boots++; }
        if (boots == 0) throw new System.Exception("Walang SceneRecipeBootstrap sa kinopyang scene");

        // ── 2. Free the soy / vinegar / bay-leaf spots ──
        var spots = new Dictionary<string, List<Vector3>>();
        var doomed = new List<GameObject>();
        var keptSpots = new List<Vector3>();
        foreach (var ii in Object.FindObjectsByType<IngredientInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var bw = BuildAdoboPrepScene.WorldBounds(ii.gameObject);
            Vector3 spot = new Vector3(ii.transform.position.x, bw.min.y, ii.transform.position.z);
            if (!Removed.Contains(ii.ingredientName)) { keptSpots.Add(spot); continue; }
            if (!spots.TryGetValue(ii.ingredientName, out var list)) spots[ii.ingredientName] = list = new List<Vector3>();
            list.Add(spot);
            doomed.Add(ii.gameObject);
        }
        foreach (var g in doomed) if (g) Object.DestroyImmediate(g);
        Vector3 First(string n) => spots.TryGetValue(n, out var l) && l.Count > 0 ? l[0] : throw new System.Exception("Walang spot ng " + n);

        // ── 3. Curry ingredients ──
        var used = new List<Vector3>(keptSpots);   // keep away from the chicken / garlic / pan too
        var pool = spots.TryGetValue("BayLeaves", out var bl) ? new List<Vector3>(bl) : new List<Vector3>();
        if (pool.Count < 5) throw new System.Exception("Kulang ang bay-leaf spots: " + pool.Count);
        Vector3 Farthest()
        {
            Vector3 best = pool[0]; float bestD = -1f;
            foreach (var p in pool)
            {
                float d = used.Count == 0 ? 0f : used.Min(u => Vector3.Distance(u, p));
                if (d > bestD) { bestD = d; best = p; }
            }
            pool.Remove(best);
            return best;
        }
        GameObject Put(GameObject vis, string ing, Vector3 at, bool consume, bool dicedHome)
        {
            var item = BuildAdoboPrepScene.MakeItem(vis, ing, true);
            if (item == null) throw new System.Exception("Hindi magawa ang " + ing);
            item.name = ing;
            var ii = item.GetComponent<IngredientInteractable>();
            ii.consumeOnUse = consume;
            ii.dicedReturnsHome = dicedHome;   // cut pieces go back to the item's spot → board stays free
            BuildSinigangScene.PlaceAt(item, at);
            used.Add(at);
            return item;
        }

        Put(CurryProps.Patis(), "Patis", First("SoySauce"), false, false);           // pour (Measure), like soy
        Put(CurryProps.CurryPowder(), "CurryPowder", First("Vinegar"), true, false);
        // The 7 bay-leaf spots sit on ONE plate (~15 cm apart) → carrot / bell pepper ended up 14 cm apart and the
        // grab cone took the wrong one (PlaythroughTest C3 run 1). Use a row along the player-side edge of the
        // east table instead (clear of the two plates at x ≥ 2.27), 0.40 m apart, + one spot past the curry powder.
        var tableTop = GameObject.Find("TableTop");
        var tr = tableTop ? tableTop.GetComponent<Renderer>() : null;
        Vector3[] row;
        if (tr != null)
        {
            Bounds tb = tr.bounds; float y = tb.max.y, x = tb.min.x + 0.24f;
            row = new[] { new Vector3(x, y, 1.05f), new Vector3(x, y, 1.45f), new Vector3(x, y, 1.85f),
                          new Vector3(x, y, 2.25f), new Vector3(tb.center.x - 0.05f, y, 2.80f) };
        }
        else row = new[] { Farthest(), Farthest(), Farthest(), Farthest(), Farthest() };
        var onion = Put(CurryProps.Onion(), "Onion", row[0], true, true);
        var potato = Put(CurryProps.Potato(), "Potato", row[1], true, true);
        var carrot = Put(CurryProps.Carrot(), "Carrot", row[2], true, true);
        // C5 - the Vegetable Pack carrot lies diagonally in its mesh, so Auto saw a "flat" AABB and laid it on an open
        // palm (Tray). It is a long round item → wrap the fingers around it.
        carrot.GetComponent<IngredientInteractable>().handGrip = IngredientInteractable.HandGrip.Wrap;
        Put(CurryProps.CoconutMilk(), "CoconutMilk", row[3], true, false);
        Put(CurryProps.BellPepper(), "BellPepper", row[4], true, false);

        // planar knife slices, one piece per required chop (recipe: onion 4, potato 4, carrot 4)
        BuildSinigangScene.AddPlanarSlices(onion, "Bulb", 4, new Color(0.93f, 0.86f, 0.92f), "OnionInside");
        BuildSinigangScene.AddPlanarSlices(potato, null, 4, new Color(0.96f, 0.90f, 0.62f), "PotatoInside");
        BuildSinigangScene.AddPlanarSlices(carrot, null, 4, new Color(0.98f, 0.55f, 0.15f), "CarrotInside");

        // Same readability fixes as BuildSinigangScene (S5/S6): wood board (white knife was invisible on the
        // white board), small diegetic CHOP counter just above the board, readable from far.
        var board = GameObject.Find("CuttingBoard_low_J");
        if (board) foreach (var r in board.GetComponentsInChildren<Renderer>()) r.sharedMaterial = Mat("BoardWood", new Color(0.66f, 0.46f, 0.27f), 0.25f);
        var cs = Object.FindFirstObjectByType<CuttingStation>();
        if (cs != null && cs.counterLabel != null)
        {
            cs.counterLabel.characterSize = 0.0065f;
            cs.counterLabel.transform.position += new Vector3(0f, -0.21f, 0.10f);
            EditorUtility.SetDirty(cs.counterLabel);
            if (!cs.counterLabel.GetComponent<ReadableWorldText>()) cs.counterLabel.gameObject.AddComponent<ReadableWorldText>();
        }
        // stir guide: small, behind the pan, facing the stir camera (was huge + tilted off-screen)
        var stirSt = Object.FindFirstObjectByType<StirStation>(FindObjectsInactive.Include);
        var stirPov = BuildAdoboPrepScene.Root("StirPovAnchor");
        var stirCenter = GameObject.Find("StirCenter");
        if (stirSt != null && stirSt.guideLabel != null && stirPov != null && stirCenter != null)
        {
            var gl = stirSt.guideLabel;
            Vector3 camP = stirPov.transform.position, potTop = stirCenter.transform.position;
            Vector3 away = potTop - camP; away.y = 0f; away.Normalize();
            gl.transform.position = potTop + away * 0.24f + Vector3.up * 0.20f;
            gl.transform.rotation = Quaternion.LookRotation(gl.transform.position - camP, Vector3.up);
            gl.fontSize = 48; gl.characterSize = 0.0055f;
            gl.anchor = TextAnchor.MiddleCenter; gl.alignment = TextAlignment.Center;
            EditorUtility.SetDirty(gl); EditorUtility.SetDirty(gl.transform);
            if (!gl.GetComponent<ReadableWorldText>()) gl.gameObject.AddComponent<ReadableWorldText>();
        }
        // small items (onion / potato / carrot): Sinigang's chop camera + knife-hand tuning so the hands don't hide the food
        foreach (var scl in Object.FindObjectsByType<StirCameraLock>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        { scl.smallChopBack = 0.28f; scl.smallChopUp = 0.55f; scl.smallChopSide = 0.10f; EditorUtility.SetDirty(scl); }
        foreach (var fpa in Object.FindObjectsByType<FirstPersonArms>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        { fpa.knifeCutTowardTip = 0.10f; fpa.smallHoldGap = 0.85f; fpa.smallHoldBack = 0.25f; EditorUtility.SetDirty(fpa); }

        // ── 3b. Minced garlic pushed aside (C6 QA, 2026-11-20) ──
        // Adobo cuts garlic LAST, so its mince pile may stay on the board. In Curry, onion / potato /
        // carrot are cut AFTER the garlic, and the ~110 white bits were scattered under them ("parang
        // basag na salamin"). Same pile + same layout, just moved onto the counter between the board
        // (right edge x≈-0.71) and the chicken pile (x≈-0.28). Counter top y=1.000 (board top ≈1.013).
        var garlicPile = new Vector3(-0.50f, 1.007f, 2.56f);
        foreach (var si in Object.FindObjectsByType<SlicedIngredient>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (si.name.StartsWith("Garlic"))
            {
                si.dicedGroupWorldPos = garlicPile;
                // Tighter heap (Adobo spreads it over the board: 0.58,0.53,1.04) — the loose spread on
                // the bare counter read as broken glass in the C6 QA review.
                si.dicedGroupScale = new Vector3(0.36f, 0.53f, 0.62f);
                EditorUtility.SetDirty(si);
            }

        // ── 4. Pan contents → curry ──
        var inPot = GameObject.Find("AdoboInPot");
        if (inPot) { inPot.name = "CurryInPot"; CurryPotDressing(inPot); }
        else Debug.LogWarning("[BuildCurryScene] walang AdoboInPot — walang laman ang kawali");

        // ── 5. Serve-to-hand: plated adobo → curry plate ──
        var serve = Object.FindFirstObjectByType<AdoboServeToHand>(FindObjectsInactive.Include);
        if (serve == null) throw new System.Exception("Walang AdoboServeToHand sa kinopyang scene");
        var dish = CurryProps.CurryPlate();
        dish.name = "CurryPlate_Served";
        if (serve.platedAdobo != null)
        {
            dish.transform.position = serve.platedAdobo.transform.position;
            dish.transform.SetParent(serve.platedAdobo.transform.parent, true);
            Object.DestroyImmediate(serve.platedAdobo);
        }
        foreach (var c in dish.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        dish.SetActive(false);
        serve.platedAdobo = dish;
        serve.serveRecipe = "Curry";
        serve.placedWorldEuler = dish.transform.eulerAngles;   // built upright
        EditorUtility.SetDirty(serve);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        BuildSinigangScene.EnsureInBuildSettings(DST);
        AssetDatabase.SaveAssets();
        Debug.Log($"[BuildCurryScene] DONE → {DST}");
    }

    static Material Mat(string name, Color c, float smooth)
    {
        if (!AssetDatabase.IsValidFolder(CurryProps.MAT_DIR)) AssetDatabase.CreateFolder("Assets/Materials", "Curry");
        string path = $"{CurryProps.MAT_DIR}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Standard")); AssetDatabase.CreateAsset(m, path); }
        m.color = c; m.SetFloat("_Glossiness", smooth); m.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(m);
        return m;
    }

    /// Thick yellow-orange curry sauce, golden chicken chunks, potato + carrot cubes, bell-pepper strips.
    static void CurryPotDressing(GameObject inPot)
    {
        var sauce = Mat("CurryPotSauce", new Color(0.90f, 0.56f, 0.10f), 0.85f);
        var chicken = Mat("CurryPotChicken", new Color(0.82f, 0.55f, 0.25f), 0.50f);
        var leaf = Mat("CurryPepperGreen", new Color(0.18f, 0.50f, 0.12f), 0.70f);
        Transform surf = null;
        foreach (var r in inPot.GetComponentsInChildren<Renderer>(true))
        {
            if (r.name == "SauceSurface") { r.sharedMaterial = sauce; surf = r.transform; }
            else if (r.name.StartsWith("ChickenChunk")) r.sharedMaterial = chicken;
            else if (r.name.StartsWith("BayLeaf")) r.sharedMaterial = leaf;   // → green bell-pepper bits
        }
        foreach (Transform ch in inPot.transform.Cast<Transform>().ToList())
            if (ch.name.StartsWith("Curry_")) Object.DestroyImmediate(ch.gameObject);
        if (surf == null) return;
        var sb = surf.GetComponent<Renderer>().bounds;
        Vector3 c = sb.center; float y = sb.max.y; float R = Mathf.Min(sb.extents.x, sb.extents.z);

        var potato = Mat("CurryPotato", new Color(0.97f, 0.83f, 0.42f), 0.35f);
        var carrot = Mat("CurryCarrot", new Color(0.95f, 0.42f, 0.08f), 0.45f);
        var red = Mat("CurryPepperRed", new Color(0.80f, 0.08f, 0.06f), 0.70f);
        void Bit(string n, Material m, float ang, float rad, Vector3 scale, Vector3 euler)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.name = "Curry_" + n;
            g.transform.SetParent(inPot.transform, true);
            g.transform.position = new Vector3(c.x + Mathf.Cos(ang) * R * rad, y + 0.003f, c.z + Mathf.Sin(ang) * R * rad);
            g.transform.rotation = Quaternion.Euler(euler);
            g.transform.localScale = scale;
            g.GetComponent<Renderer>().sharedMaterial = m;
        }
        for (int i = 0; i < 4; i++)
            Bit("Potato" + i, potato, 0.4f + i * 1.6f, 0.45f, new Vector3(0.020f, 0.016f, 0.020f), new Vector3(10f, 35f * i, -8f));
        for (int i = 0; i < 4; i++)
            Bit("Carrot" + i, carrot, 1.2f + i * 1.6f, 0.60f, new Vector3(0.014f, 0.012f, 0.014f), new Vector3(-12f, 50f * i, 6f));
        for (int i = 0; i < 3; i++)
            Bit("Pepper" + i, red, 2.0f + i * 2.1f, 0.35f, new Vector3(0.032f, 0.003f, 0.008f), new Vector3(0, 60f * i + 20f, 0));
    }
}
#endif
