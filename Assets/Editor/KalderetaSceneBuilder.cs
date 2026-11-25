#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>
/// K3 — builds KalderetaScene from the (compact, themed) AdoboScene kitchen, like BuildCurryScene /
/// BuildSinigangScene. Recipe approved by Niel 2026-11-23 (RecipeManager.KalderetaSteps, 17 steps):
/// cut beef ×6 / garlic ×6 / onion / potato / carrot ×4 → saute garlic, onion, beef → tomato sauce → water →
/// simmer → potato → carrot → liver spread → bell pepper → stir → serve on a PLATE. Cooked in the KALDERO.
///   • Chicken / SoySauce / Vinegar / BayLeaves are removed; the garlic (same mince as Adobo) is kept.
///     Beef takes the whole-chicken spot, Tomato Sauce the soy spot, the Water pitcher the vinegar spot,
///     Onion / Potato / Carrot / Liver Spread / Bell Pepper a row on the east table (Curry layout).
///   • Beef / Onion / Potato / Carrot get planar knife slices (BuildSinigangScene.AddPlanarSlices).
///   • Frying pan → kaldero on the front-left burner (same as BuildSinigangScene §4).
///   • Pot contents → red-orange kaldereta sauce, beef cubes, potato, carrot, bell pepper.
///   • Serve-to-hand: plated adobo → KalderetaProps.KalderetaPlate().
/// Idempotent: KalderetaScene is re-created from AdoboScene every run (manual edits are lost).
/// Menu: Tools → Monster Chef → Kaldereta → Build Kaldereta Scene (K3).
/// </summary>
public static class BuildKalderetaScene
{
    const string SRC = "Assets/Scenes/AdoboScene.unity";
    const string DST = "Assets/Scenes/KalderetaScene.unity";
    static readonly string[] Removed = { "Chicken", "SoySauce", "Vinegar", "BayLeaves" };

    [MenuItem("Tools/Monster Chef/Kaldereta/Build Kaldereta Scene (K3)")]
    public static void BuildMenu()
    {
        if (!EditorUtility.DisplayDialog("Build Kaldereta Scene",
            "Gagawin ulit ang KalderetaScene.unity mula sa AdoboScene (mabubura ang lumang KalderetaScene at manual edits). Ituloy?",
            "Build", "Cancel")) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Build();
    }

    public static void Build()
    {
        KalderetaProps.SavePrefabs();
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(DST) != null) AssetDatabase.DeleteAsset(DST);
        if (!AssetDatabase.CopyAsset(SRC, DST)) throw new System.Exception("Hindi ma-copy ang AdoboScene");
        var scene = EditorSceneManager.OpenScene(DST, OpenSceneMode.Single);

        // ── 1. Recipe ──
        int boots = 0;
        foreach (var b in Object.FindObjectsByType<SceneRecipeBootstrap>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        { b.recipeName = "Kaldereta"; EditorUtility.SetDirty(b); boots++; }
        if (boots == 0) throw new System.Exception("Walang SceneRecipeBootstrap sa kinopyang scene");

        // ── 2. Free the chicken / soy / vinegar / bay-leaf spots ──
        var spots = new Dictionary<string, List<Vector3>>();
        var doomed = new List<GameObject>();
        var keptSpots = new List<Vector3>();
        foreach (var ii in Object.FindObjectsByType<IngredientInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var bw = BuildAdoboPrepScene.WorldBounds(ii.gameObject);
            Vector3 spot = new Vector3(ii.transform.position.x, bw.min.y, ii.transform.position.z);
            if (!Removed.Contains(ii.ingredientName)) { keptSpots.Add(spot); continue; }
            if (!spots.TryGetValue(ii.ingredientName, out var list)) spots[ii.ingredientName] = list = new List<Vector3>();
            if (ii.GetComponent<SlicedIngredient>() != null) list.Insert(0, spot); else list.Add(spot);   // the whole chicken first
            doomed.Add(ii.gameObject);
        }
        foreach (var g in doomed) if (g) Object.DestroyImmediate(g);
        Vector3 First(string n) => spots.TryGetValue(n, out var l) && l.Count > 0 ? l[0] : throw new System.Exception("Walang spot ng " + n);

        // ── 3. Kaldereta ingredients ──
        GameObject Put(GameObject vis, string ing, Vector3 at, bool consume, bool dicedHome)
        {
            var item = BuildAdoboPrepScene.MakeItem(vis, ing, true);
            if (item == null) throw new System.Exception("Hindi magawa ang " + ing);
            item.name = ing;
            var ii = item.GetComponent<IngredientInteractable>();
            ii.consumeOnUse = consume;
            ii.dicedReturnsHome = dicedHome;   // cut pieces go back to the item's spot → board stays free
            BuildSinigangScene.PlaceAt(item, at);
            return item;
        }

        var beef = Put(KalderetaProps.Beef(), "Beef", First("Chicken"), true, true);
        Put(KalderetaProps.TomatoSauce(), "TomatoSauce", First("SoySauce"), true, false);
        var water = Put(KalderetaProps.WaterPitcher(), "Water", First("Vinegar"), true, false);
        BuildSinigangScene.SetupPitcherHandle(water);   // held by its handle (Sinigang S5)

        // Curry layout: one row along the player-side edge of the east table, 0.40 m apart (the bay-leaf spots
        // are on ONE plate, ~15 cm apart → the grab cone picked the wrong item there, Curry C3 run 1).
        var tableTop = GameObject.Find("TableTop");
        var tr = tableTop ? tableTop.GetComponent<Renderer>() : null;
        if (tr == null) throw new System.Exception("Walang TableTop sa AdoboScene");
        Bounds tb = tr.bounds; float ty = tb.max.y, tx = tb.min.x + 0.24f;
        var row = new[] { new Vector3(tx, ty, 1.05f), new Vector3(tx, ty, 1.45f), new Vector3(tx, ty, 1.85f),
                          new Vector3(tx, ty, 2.25f), new Vector3(tb.center.x - 0.05f, ty, 2.80f) };
        var onion = Put(KalderetaProps.Onion(), "Onion", row[0], true, true);
        var potato = Put(KalderetaProps.Potato(), "Potato", row[1], true, true);
        var carrot = Put(KalderetaProps.Carrot(), "Carrot", row[2], true, true);
        carrot.GetComponent<IngredientInteractable>().handGrip = IngredientInteractable.HandGrip.Wrap;   // Curry C5
        // Bell pepper is the LAST add before stir/serve: keep it on the south spot (z 2.25). At row[4] (z 2.80,
        // north of the kaldero) the player ended up behind the stove line and, after turning off the gas, was
        // put outside the north wall → the dish landed on nothing (PlaythroughTest K3 run 1, shot 29).
        Put(KalderetaProps.BellPepper(), "BellPepper", row[3], true, false);
        Put(KalderetaProps.LiverSpread(), "LiverSpread", row[4], true, false);

        // planar knife slices, one piece per required chop (recipe: beef 6, onion 4, potato 4, carrot 4)
        BuildSinigangScene.AddPlanarSlices(beef, null, 6, new Color(0.70f, 0.16f, 0.15f), "BeefInside");
        BeefSlabs(beef);
        BuildSinigangScene.AddPlanarSlices(onion, "Bulb", 4, new Color(0.93f, 0.86f, 0.92f), "OnionInside");
        BuildSinigangScene.AddPlanarSlices(potato, null, 4, new Color(0.96f, 0.90f, 0.62f), "PotatoInside");
        BuildSinigangScene.AddPlanarSlices(carrot, null, 4, new Color(0.98f, 0.55f, 0.15f), "CarrotInside");

        // Sinigang/Curry readability: wood board, small CHOP counter above the board's far edge
        var board = GameObject.Find("CuttingBoard_low_J");
        if (board) foreach (var r in board.GetComponentsInChildren<Renderer>()) r.sharedMaterial = KalderetaProps.M("BoardWood", new Color(0.66f, 0.46f, 0.27f), 0f, 0.25f);
        var cs = Object.FindFirstObjectByType<CuttingStation>();
        if (cs != null && cs.counterLabel != null)
        {
            cs.counterLabel.characterSize = 0.0065f;
            cs.counterLabel.transform.position += new Vector3(0f, -0.21f, 0.10f);
            EditorUtility.SetDirty(cs.counterLabel);
            if (!cs.counterLabel.GetComponent<ReadableWorldText>()) cs.counterLabel.gameObject.AddComponent<ReadableWorldText>();
        }

        // Curry C6: onion / potato / carrot are cut AFTER the garlic → push the minced heap off the board
        var garlicPile = new Vector3(-0.50f, 1.007f, 2.56f);
        foreach (var si in Object.FindObjectsByType<SlicedIngredient>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (si.name.StartsWith("Garlic"))
            {
                si.dicedGroupWorldPos = garlicPile;
                si.dicedGroupScale = new Vector3(0.36f, 0.53f, 0.62f);
                EditorUtility.SetDirty(si);
            }

        // ── 4. Frying pan → kaldero (same as BuildSinigangScene §4) ──
        var pan = BuildAdoboPrepScene.Root("Pan");
        if (pan == null) throw new System.Exception("Walang 'Pan' sa AdoboScene");
        var panVis = pan.transform.Find("Cube.003");
        Bounds pb = BuildAdoboPrepScene.WorldBounds(panVis ? panVis.gameObject : pan);
        if (panVis) Object.DestroyImmediate(panVis.gameObject);
        foreach (var c in pan.GetComponents<Component>())
            if (c is IngredientInteractable || c is Collider) Object.DestroyImmediate(c);
        var pot = SinigangProps.Kaldero();
        pot.name = "Kaldero";
        Vector3 potAt = new Vector3(pb.center.x, pb.min.y, pb.center.z);
        var stove = GameObject.Find("GasStove1");
        var stoveR = stove ? stove.GetComponent<Renderer>() : null;
        if (stoveR != null)
        {
            Bounds sb = stoveR.bounds;
            potAt = new Vector3(sb.min.x + sb.size.x * 0.30f, pb.min.y, sb.min.z + sb.size.z * 0.28f);
        }
        BuildSinigangScene.PlaceAt(pot, potAt);
        pot.transform.SetParent(pan.transform, true);
        pot.transform.SetAsFirstSibling();   // AddAdoboInPot sizes itself from the Pan's FIRST child renderer
        var potBounds = BuildAdoboPrepScene.WorldBounds(pot);
        var potCol = pot.AddComponent<BoxCollider>();
        potCol.center = pot.transform.InverseTransformPoint(potBounds.center);
        Vector3 lsc = pot.transform.lossyScale;
        potCol.size = new Vector3(potBounds.size.x / lsc.x, potBounds.size.y / lsc.y, potBounds.size.z / lsc.z);
        pot.AddComponent<HoverNameTag>().displayName = "Kaldero";
        pan.name = "Pan";

        Vector3 potTop = new Vector3(potBounds.center.x, potBounds.max.y, potBounds.center.z);
        Vector3 shift = new Vector3(potTop.x - pb.center.x, 0f, potTop.z - pb.center.z);
        var drop = BuildAdoboPrepScene.Root("CookingPot_Active");
        if (drop) drop.transform.position = potTop;
        var stirCenter = GameObject.Find("StirCenter");
        if (stirCenter) stirCenter.transform.position = potTop;
        var stirPov = BuildAdoboPrepScene.Root("StirPovAnchor");
        if (stirPov) stirPov.transform.position += shift + new Vector3(-0.25f, 0f, 0.08f);   // Sinigang-measured offset

        var stirSt = Object.FindFirstObjectByType<StirStation>(FindObjectsInactive.Include);
        if (stirSt != null && stirSt.guideLabel != null && stirPov != null)
        {
            var gl = stirSt.guideLabel;
            Vector3 camP = stirPov.transform.position;
            Vector3 away = potTop - camP; away.y = 0f; away.Normalize();
            gl.transform.position = potTop + away * 0.24f + Vector3.up * 0.20f;
            gl.transform.rotation = Quaternion.LookRotation(gl.transform.position - camP, Vector3.up);
            gl.fontSize = 48; gl.characterSize = 0.0055f;
            gl.anchor = TextAnchor.MiddleCenter; gl.alignment = TextAlignment.Center;
            EditorUtility.SetDirty(gl); EditorUtility.SetDirty(gl.transform);
            if (!gl.GetComponent<ReadableWorldText>()) gl.gameObject.AddComponent<ReadableWorldText>();
        }

        // ── 5. Pot contents → kaldereta ──
        var oldInPot = GameObject.Find("AdoboInPot");
        if (oldInPot) Object.DestroyImmediate(oldInPot);
        AddAdoboInPot.Build();
        var inPot = GameObject.Find("AdoboInPot");
        if (inPot) { inPot.name = "KalderetaInPot"; KalderetaPotDressing(inPot); }
        else Debug.LogWarning("[BuildKalderetaScene] walang AdoboInPot — walang laman ang kaldero");

        // small items: Sinigang/Curry chop camera + knife-hand tuning
        foreach (var scl in Object.FindObjectsByType<StirCameraLock>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        { scl.smallChopBack = 0.28f; scl.smallChopUp = 0.55f; scl.smallChopSide = 0.10f; EditorUtility.SetDirty(scl); }
        foreach (var fpa in Object.FindObjectsByType<FirstPersonArms>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        { fpa.knifeCutTowardTip = 0.10f; fpa.smallHoldGap = 0.85f; fpa.smallHoldBack = 0.25f; EditorUtility.SetDirty(fpa); }

        // no self-stirring steel ladle next to the sandok (Sinigang S5)
        var ladleRig = GameObject.Find("StirLadleRig");
        if (ladleRig) foreach (var r in ladleRig.GetComponentsInChildren<Renderer>(true)) { r.enabled = false; EditorUtility.SetDirty(r); }

        // ── 6. Serve-to-hand: plated adobo → kaldereta plate ──
        var serve = Object.FindFirstObjectByType<AdoboServeToHand>(FindObjectsInactive.Include);
        if (serve == null) throw new System.Exception("Walang AdoboServeToHand sa kinopyang scene");
        var dish = KalderetaProps.KalderetaPlate();
        dish.name = "KalderetaPlate_Served";
        if (serve.platedAdobo != null)
        {
            dish.transform.position = serve.platedAdobo.transform.position;
            dish.transform.SetParent(serve.platedAdobo.transform.parent, true);
            Object.DestroyImmediate(serve.platedAdobo);
        }
        foreach (var c in dish.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        dish.SetActive(false);
        serve.platedAdobo = dish;
        serve.serveRecipe = "Kaldereta";
        serve.placedWorldEuler = dish.transform.eulerAngles;   // built upright
        EditorUtility.SetDirty(serve);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        BuildSinigangScene.EnsureInBuildSettings(DST);
        AssetDatabase.SaveAssets();
        var bb = BuildAdoboPrepScene.WorldBounds(beef);
        Debug.Log($"[BuildKalderetaScene] DONE → {DST}  beef at {bb.center} size {bb.size}, pot top {potTop}");
    }

    /// Red-orange tomato sauce, dark-brown beef cubes, potato + carrot cubes, red/green bell-pepper strips.
    static void KalderetaPotDressing(GameObject inPot)
    {
        var sauce = KalderetaProps.M("KalderetaSauce", new Color(0.72f, 0.20f, 0.07f), 0f, 0.85f);
        var beef = KalderetaProps.M("KalderetaBeef", new Color(0.36f, 0.17f, 0.09f), 0f, 0.45f);
        var grn = KalderetaProps.M("KalderetaPepperGreen", new Color(0.18f, 0.50f, 0.12f), 0f, 0.70f);
        var cubeMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        Transform surf = null; int bi = 0;
        foreach (var r in inPot.GetComponentsInChildren<Renderer>(true))
        {
            if (r.name == "SauceSurface") { r.sharedMaterial = sauce; surf = r.transform; }
            else if (r.name.StartsWith("ChickenChunk"))
            {
                r.GetComponent<MeshFilter>().sharedMesh = cubeMesh;   // cubes, not eggs (Sinigang S6)
                r.transform.localScale = new Vector3(0.032f, 0.024f, 0.030f) * (bi % 2 == 0 ? 1f : 0.85f);
                r.transform.rotation = Quaternion.Euler(10f * ((bi % 3) - 1), 37f * bi, -8f * ((bi % 3) - 1));
                r.sharedMaterial = beef; bi++;
            }
            else if (r.name.StartsWith("BayLeaf")) r.sharedMaterial = grn;   // → green bell-pepper bits
        }
        foreach (Transform ch in inPot.transform.Cast<Transform>().ToList())
            if (ch.name.StartsWith("Kaldereta_")) Object.DestroyImmediate(ch.gameObject);
        if (surf == null) return;
        var sb = surf.GetComponent<Renderer>().bounds;
        Vector3 c = sb.center; float y = sb.max.y; float R = Mathf.Min(sb.extents.x, sb.extents.z);

        var potato = KalderetaProps.M("KalderetaPotato", new Color(0.95f, 0.76f, 0.38f), 0f, 0.40f);
        var carrot = KalderetaProps.M("KalderetaCarrot", new Color(0.95f, 0.42f, 0.08f), 0f, 0.45f);
        var red = KalderetaProps.M("KalderetaPepperRed", new Color(0.85f, 0.08f, 0.05f), 0f, 0.70f);
        void Bit(string n, Material m, float ang, float rad, Vector3 scale, Vector3 euler)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.name = "Kaldereta_" + n;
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

    /// K3 QA: the beef slices were smooth red spheres ("hotdog"). Make each one a flat, slightly irregular
    /// slab that uses the raw-beef material (same texture as the whole steak), so the cut pieces read as meat.
    static void BeefSlabs(GameObject beef)
    {
        var si = beef.GetComponent<SlicedIngredient>();
        if (si == null || si.wholeRenderer == null) return;
        var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        // plain raw-beef red (the steak texture's white fat stripes made the slabs read as bacon — QA run18)
        // Re-QA: plain red read as "red blocks" → use a small window from the MIDDLE of the steak texture
        // (the marbled red area of map_Kd, away from the fat rim / transparent bg) so each slab shows real meat grain.
        var meat = KalderetaProps.M("BeefCut", new Color(0.85f, 0.75f, 0.75f), 0f, 0.35f);
        var steakTex = si.wholeRenderer.sharedMaterial != null ? si.wholeRenderer.sharedMaterial.mainTexture : null;
        if (steakTex != null)
        {
            meat.mainTexture = steakTex;
            meat.mainTextureScale = new Vector2(0.20f, 0.20f);
            meat.mainTextureOffset = new Vector2(0.62f, 0.58f);   // marbled red area (upper right of map_Kd)
        }
        else meat.color = new Color(0.52f, 0.11f, 0.10f);
        EditorUtility.SetDirty(meat);
        for (int i = 0; i < si.chunks.Count; i++)
        {
            var t = si.chunks[i]; if (t == null) continue;
            var mf = t.GetComponent<MeshFilter>(); if (mf != null) mf.sharedMesh = cube;
            foreach (var c in t.GetComponents<Collider>()) Object.DestroyImmediate(c);
            var r = t.GetComponent<Renderer>(); if (r != null && meat != null) r.sharedMaterial = meat;
            Vector3 s = t.localScale;
            float k = 0.9f + 0.08f * (i % 3);                              // not all identical
            t.localScale = new Vector3(s.x * 0.85f * k, s.y * 0.45f, s.z * 0.9f / k);   // thin slab
            // the pile spot was seated for the full sphere height → drop the thinner slab onto the board
            float drop = (s.y - t.localScale.y) * 0.5f * t.parent.lossyScale.y;
            if (i < si.pieceOffsets.Count) si.pieceOffsets[i] += Vector3.down * drop;
            t.localRotation = Quaternion.Euler(0f, (i * 23f) % 30f - 15f, 0f);
        }
        EditorUtility.SetDirty(si);
    }
}
#endif
