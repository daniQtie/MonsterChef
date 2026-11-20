#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>
/// S3 — builds SinigangScene from the (compact, themed) AdoboScene kitchen:
/// same room, rig, two arms, Cardboard lens, WebRTC, safety (sink / gas knob / pop-ups), score HUD,
/// cutting / stir / cook stations. Then:
///   • every Adobo ingredient is removed and each Sinigang ingredient is put on one of the FREED spots
///     (those spots are known to be reachable + grabbable — the Adobo playthrough test passes on them);
///   • the frying pan on the stove becomes a cooking POT (kaldero) — stir centre, pot-contents visual,
///     drop marker (CookingPot_Active) and stir POV follow it; the pot is a fixture, not a grabbable;
///   • the pot contents are recoloured to sinigang (light sour broth, pork, kangkong leaves);
///   • SceneRecipeBootstrap → "Sinigang" (RecipeManager.SinigangSteps).
/// Idempotent: SinigangScene is re-created from AdoboScene every run (manual edits are lost).
/// Menu: Tools → Monster Chef → Sinigang → Build Sinigang Scene.
/// CLI:  Unity.exe -projectPath . -executeMethod BuildSinigangScene.RunFromCommandLine  (exit 0 = built)
/// </summary>
public static class BuildSinigangScene
{
    const string SRC = "Assets/Scenes/AdoboScene.unity";
    const string DST = "Assets/Scenes/SinigangScene.unity";
    static readonly string[] AdoboIngredients = { "Chicken", "Garlic", "SoySauce", "Vinegar", "BayLeaves" };

    [MenuItem("Tools/Monster Chef/Sinigang/Build Sinigang Scene (S3)")]
    public static void BuildMenu()
    {
        if (!EditorUtility.DisplayDialog("Build Sinigang Scene",
            "Gagawin ulit ang SinigangScene.unity mula sa AdoboScene (mabubura ang manual edits sa SinigangScene). Ituloy?",
            "Build", "Cancel")) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Build();
    }

    public static void RunFromCommandLine()
    {
        int code = 0;
        try { Build(); }
        catch (System.Exception e) { Debug.LogError("[BuildSinigangScene] FAILED: " + e); code = 1; }
        EditorApplication.Exit(code);
    }

    public static void Build()
    {
        SinigangProps.SavePrefabs();   // S2: placeholder prefabs for preview / later swap
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(DST) != null) AssetDatabase.DeleteAsset(DST);
        if (!AssetDatabase.CopyAsset(SRC, DST)) throw new System.Exception("Hindi ma-copy ang AdoboScene");
        var scene = EditorSceneManager.OpenScene(DST, OpenSceneMode.Single);

        // ── 1. Recipe ──
        int boots = 0;
        foreach (var b in Object.FindObjectsByType<SceneRecipeBootstrap>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        { b.recipeName = "Sinigang"; EditorUtility.SetDirty(b); boots++; }
        if (boots == 0) throw new System.Exception("Walang SceneRecipeBootstrap sa kinopyang scene");

        // ── 2. Free the Adobo ingredient spots (bounds bottom-centre), remove the Adobo items ──
        var spots = new Dictionary<string, List<Vector3>>();
        var doomed = new List<GameObject>();
        foreach (var ii in Object.FindObjectsByType<IngredientInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!AdoboIngredients.Contains(ii.ingredientName)) continue;
            var bw = BuildAdoboPrepScene.WorldBounds(ii.gameObject);
            Vector3 spot = new Vector3(ii.transform.position.x, bw.min.y, ii.transform.position.z);
            if (!spots.TryGetValue(ii.ingredientName, out var list)) spots[ii.ingredientName] = list = new List<Vector3>();
            // the whole (sliced) chicken / garlic first — those are the "real" spots
            if (ii.GetComponent<SlicedIngredient>() != null) list.Insert(0, spot); else list.Add(spot);
            doomed.Add(ii.gameObject);
        }
        foreach (var g in doomed) if (g) Object.DestroyImmediate(g);
        Vector3 First(string n) => spots.TryGetValue(n, out var l) && l.Count > 0 ? l[0] : throw new System.Exception("Walang spot ng " + n);

        // ── 3. Sinigang ingredients ──
        var used = new List<Vector3>();
        var pool = new List<Vector3>();
        foreach (var n in new[] { "Garlic", "BayLeaves" }) if (spots.TryGetValue(n, out var l)) pool.AddRange(l);
        Vector3 Farthest()
        {   // free spot farthest from everything already used (keeps items apart)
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
            PlaceAt(item, at);
            used.Add(at);
            return item;
        }

        // fixed swaps (same role): whole chicken → radish (cut, big), soy → patis (pour), vinegar → water
        var radish = Put(RadishVisual(0.40f), "Radish", First("Chicken"), true, true);
        Put(SinigangProps.Patis(), "Patis", First("SoySauce"), false, false);
        var water = Put(SinigangProps.WaterPitcher(), "Water", First("Vinegar"), true, false);
        SetupPitcherHandle(water);   // S5 - held by its handle, not wrapped like a bottle
        // the rest on the freed garlic / bay-leaf spots, spread out
        Put(BuildAdoboPrepScene.Model("Assets/Models/Meat Raw.glb", 0.14f), "Pork", Farthest(), true, false);
        Put(SinigangProps.Kangkong(), "Kangkong", Farthest(), true, false);   // (Wrap grip tried 2026-11-17: bunch slid to the wrist, fingers open -> worse; keep Auto/Tray)
        Put(BuildAdoboPrepScene.Sachet(), "SinigangMix", Farthest(), true, false);
        var onion = Put(SinigangProps.Onion(), "Onion", Farthest(), true, true);
        var tomato = Put(SinigangProps.Tomato(), "Tomato", Farthest(), true, true);

        // S5 - real knife slices (planar cut + solid cap, like the Adobo chicken/garlic) instead of the
        // legacy x0.88 shrink. One piece per required chop (recipe: onion 4, tomato 4, radish 6).
        AddPlanarSlices(onion, "Bulb", 4, new Color(0.93f, 0.86f, 0.92f), "OnionInside");
        AddPlanarSlices(tomato, "Body", 4, new Color(0.88f, 0.22f, 0.16f), "TomatoInside");
        AddPlanarSlices(radish, "Body", 6, new Color(0.97f, 0.96f, 0.92f), "RadishInside");

        // S5 - the white knife was invisible on the white board: wood-coloured board (this scene only).
        var board = GameObject.Find("CuttingBoard_low_J");
        if (board) foreach (var r in board.GetComponentsInChildren<Renderer>()) r.sharedMaterial = Mat("BoardWood", new Color(0.66f, 0.46f, 0.27f), 0.25f);
        // S5/S6 - the diegetic "CHOP 0/4" text filled the close-up chop view and hit the SCORE pill.
        var cs = Object.FindFirstObjectByType<CuttingStation>();
        if (cs != null && cs.counterLabel != null)
        {
            cs.counterLabel.characterSize = 0.0065f;
            cs.counterLabel.transform.position += new Vector3(0f, -0.21f, 0.10f);   // just above the far edge of the board, clear of the SCORE pill
            EditorUtility.SetDirty(cs.counterLabel);
            // S6 - readable from the standing spot too (was a few px tall: "Bring the Onion to the board")
            if (!cs.counterLabel.GetComponent<ReadableWorldText>()) cs.counterLabel.gameObject.AddComponent<ReadableWorldText>();
        }

        // ── 4. Frying pan → cooking pot (kaldero) ──
        var pan = BuildAdoboPrepScene.Root("Pan");
        if (pan == null) throw new System.Exception("Walang 'Pan' sa AdoboScene");
        var panVis = pan.transform.Find("Cube.003");
        Bounds pb = BuildAdoboPrepScene.WorldBounds(panVis ? panVis.gameObject : pan);
        if (panVis) Object.DestroyImmediate(panVis.gameObject);
        foreach (var c in pan.GetComponents<Component>())
            if (c is IngredientInteractable || c is Collider) Object.DestroyImmediate(c);
        // NOTE: Models/CookingPot.fbx is the Adobo frying pan (same "Cube.003" mesh) — use the procedural kaldero.
        var pot = SinigangProps.Kaldero();
        pot.name = "Kaldero";
        // On the FRONT-LEFT burner (the pan's bounds centre includes its long handle, so a pot there hung off
        // the left edge of the stove). Burner grid ~30% / 70% of the GasStove1 footprint.
        Vector3 potAt = new Vector3(pb.center.x, pb.min.y, pb.center.z);
        var stove = GameObject.Find("GasStove1");
        var stoveR = stove ? stove.GetComponent<Renderer>() : null;
        if (stoveR != null)
        {
            Bounds sb = stoveR.bounds;
            potAt = new Vector3(sb.min.x + sb.size.x * 0.30f, pb.min.y, sb.min.z + sb.size.z * 0.28f);
        }
        PlaceAt(pot, potAt);
        pot.transform.SetParent(pan.transform, true);
        pot.transform.SetAsFirstSibling();   // AddAdoboInPot sizes itself from the Pan's FIRST child renderer
        var potBounds = BuildAdoboPrepScene.WorldBounds(pot);
        var potCol = pot.AddComponent<BoxCollider>();
        potCol.center = pot.transform.InverseTransformPoint(potBounds.center);
        Vector3 ls = pot.transform.lossyScale;
        potCol.size = new Vector3(potBounds.size.x / ls.x, potBounds.size.y / ls.y, potBounds.size.z / ls.z);
        pot.AddComponent<HoverNameTag>().displayName = "Kaldero";
        pan.name = "Pan";   // keep the name: AddAdoboInPot / BuildAdoboProps look it up

        Vector3 potTop = new Vector3(potBounds.center.x, potBounds.max.y, potBounds.center.z);
        Vector3 shift = new Vector3(potTop.x - pb.center.x, 0f, potTop.z - pb.center.z);

        var drop = BuildAdoboPrepScene.Root("CookingPot_Active");
        if (drop) drop.transform.position = potTop;
        var stirCenter = GameObject.Find("StirCenter");
        if (stirCenter) stirCenter.transform.position = potTop;
        var stirPov = BuildAdoboPrepScene.Root("StirPovAnchor");
        // + extra: the stir hand sits ~0.25 m right / 0.08 m nearer than the anchor-relative pan point, so
        // move the stir camera left/forward until the sandok lands INSIDE the kaldero (measured on the report shots).
        if (stirPov) stirPov.transform.position += shift + new Vector3(-0.25f, 0f, 0.08f);

        // S5/S6 - the stir guide ("CLICK to START stirring") was huge, tilted and ran off the screen: small,
        // just behind the pot and turned to face the stir camera.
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
            // S6 - "Kunin ang SANDOK" was unreadable from across the kitchen: grow with distance
            if (!gl.GetComponent<ReadableWorldText>()) gl.gameObject.AddComponent<ReadableWorldText>();
        }

        // ── 5. Pot contents → sinigang colours ──
        var oldInPot = GameObject.Find("AdoboInPot");
        if (oldInPot) Object.DestroyImmediate(oldInPot);   // else its renderers would size the new one
        AddAdoboInPot.Build();
        var inPot = GameObject.Find("AdoboInPot");
        if (inPot)
        {
            inPot.name = "SinigangInPot";
            var broth = Mat("SinigangBroth", new Color(0.72f, 0.55f, 0.28f), 0.92f);
            var pork = Mat("PorkCooked", new Color(0.86f, 0.74f, 0.64f), 0.35f);
            var leaf = Mat("KangkongLeaf", new Color(0.16f, 0.45f, 0.14f), 0.35f);
            foreach (var r in inPot.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name == "SauceSurface") r.sharedMaterial = broth;
                else if (r.name.StartsWith("ChickenChunk")) r.sharedMaterial = pork;
                else if (r.name.StartsWith("BayLeaf")) r.sharedMaterial = leaf;
            }
            SinigangPotDressing(inPot, pork, leaf);
        }

        // S5 - onion/tomato are ~8 cm: lean more top-down + a bit left, and cut with the front of the
        // blade, so the knife hand doesn't hide the food (Adobo keeps its tuned values).
        foreach (var scl in Object.FindObjectsByType<StirCameraLock>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        { scl.smallChopBack = 0.28f; scl.smallChopUp = 0.55f; scl.smallChopSide = 0.10f; EditorUtility.SetDirty(scl); }
        foreach (var fpa in Object.FindObjectsByType<FirstPersonArms>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        { fpa.knifeCutTowardTip = 0.10f; fpa.smallHoldGap = 0.85f; fpa.smallHoldBack = 0.25f; EditorUtility.SetDirty(fpa); }

        // S5 - the auto-orbiting steel ladle (LadleStirrer visual) stirred the pot by itself next to the sandok
        // in the player's hand (Niel rejected self-stirring before) -> hide its renderers in this scene.
        var ladleRig = GameObject.Find("StirLadleRig");
        if (ladleRig) foreach (var r in ladleRig.GetComponentsInChildren<Renderer>(true)) { r.enabled = false; EditorUtility.SetDirty(r); }

        // ── 6. Serve-to-hand: plated adobo → sinigang bowl ──
        var serve = Object.FindFirstObjectByType<AdoboServeToHand>(FindObjectsInactive.Include);
        if (serve == null) throw new System.Exception("Walang AdoboServeToHand sa kinopyang scene");
        GameObject plate = null;
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t.name.StartsWith("deep_porcelain_plate")) { plate = t.gameObject; break; }
        var bowl = SinigangProps.SinigangBowl(plate);
        bowl.name = "SinigangBowl_Served";
        if (serve.platedAdobo != null)
        {
            bowl.transform.position = serve.platedAdobo.transform.position;
            bowl.transform.SetParent(serve.platedAdobo.transform.parent, true);
            Object.DestroyImmediate(serve.platedAdobo);
        }
        foreach (var c in bowl.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        bowl.SetActive(false);
        serve.platedAdobo = bowl;
        serve.serveRecipe = "Sinigang";
        // the procedural mangkok is built upright (identity) — set it down the same way
        serve.placedWorldEuler = bowl.transform.eulerAngles;
        EditorUtility.SetDirty(serve);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        EnsureInBuildSettings(DST);
        AssetDatabase.SaveAssets();
        Debug.Log($"[BuildSinigangScene] DONE → {DST}  (radish/patis/water/pork/kangkong/sinigang-mix/onion/tomato placed, pan → pot)");
    }

    /// S5 - the 11 cm pitcher was wrapped like a bottle (fingers went through it): hold it by its HANDLE,
    /// like the pan (FirstPersonArms Handle grip keeps it level, handle through the fist). Shared with the prep scene.
    internal static void SetupPitcherHandle(GameObject water)
    {
        var wHandle = water.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Handle");
        if (wHandle != null)
        {
            var wi = water.GetComponent<IngredientInteractable>();
            var wt = water.transform;
            Vector3 jugCentre = wHandle.parent.position;   // WaterPitcherVis root = jug axis
            wi.hasHandle = true;
            wi.handlePoint = Quaternion.Inverse(wt.rotation) * (wHandle.position - wt.position);
            Vector3 outW = wHandle.position - jugCentre; outW.y = 0f;
            wi.handleAxis = (Quaternion.Inverse(wt.rotation) * outW).normalized;   // body -> handle end
            wi.handGrip = IngredientInteractable.HandGrip.Handle;
            wi.handleVertical = true;   // thumb-up fist around the vertical bar (was the pan's horizontal knife fist)
            EditorUtility.SetDirty(wi);
        }
    }

    const string GEN_DIR = "Assets/Models/Generated/Sinigang";

    /// Daikonleavs.fbx = ONE mesh: sub-mesh 0 = leaves (200k tris, no textures -> imported white),
    /// sub-mesh 1 = radish body (1.3k tris). Split into two CPU-readable mesh assets so the body can be
    /// planar-cut on its own and the leaves are light (live stream) and green.
    internal static GameObject RadishVisual(float maxSize)
    {
        var src = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Daikonleavs.fbx");
        var mf = src ? src.GetComponentInChildren<MeshFilter>(true) : null;
        if (mf == null || mf.sharedMesh == null || mf.sharedMesh.subMeshCount < 2) throw new System.Exception("Daikonleavs.fbx: inaasahang 2 sub-mesh");
        if (!AssetDatabase.IsValidFolder("Assets/Models/Generated")) AssetDatabase.CreateFolder("Assets/Models", "Generated");
        if (!AssetDatabase.IsValidFolder(GEN_DIR)) AssetDatabase.CreateFolder("Assets/Models/Generated", "Sinigang");
        Mesh body = SubMeshAsset(mf.sharedMesh, 1, $"{GEN_DIR}/Radish_Body.asset", 0);
        Mesh leaves = SubMeshAsset(mf.sharedMesh, 0, $"{GEN_DIR}/Radish_Leaves.asset", 6000);

        var g = new GameObject("RadishVis");
        var b = new GameObject("Body"); b.transform.SetParent(g.transform, false);
        b.AddComponent<MeshFilter>().sharedMesh = body;
        b.AddComponent<MeshRenderer>().sharedMaterial = Mat("RadishBody", new Color(0.96f, 0.95f, 0.90f), 0.45f);
        var l = new GameObject("Leaves"); l.transform.SetParent(g.transform, false);
        l.AddComponent<MeshFilter>().sharedMesh = leaves;
        l.AddComponent<MeshRenderer>().sharedMaterial = Mat("RadishLeaf", new Color(0.24f, 0.52f, 0.18f), 0.30f);
        g.transform.localRotation = mf.transform.rotation;
        BuildAdoboPrepScene.FitMax(g, maxSize);
        return g;
    }

    static Mesh SubMeshAsset(Mesh src, int sub, string path, int simplifyTo)
    {
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null) return existing;
        var v = src.vertices; var n = src.normals; var uv = src.uv;
        var tri = src.GetTriangles(sub);
        var map = new Dictionary<int, int>();
        var nv = new List<Vector3>(); var nn = new List<Vector3>(); var nuv = new List<Vector2>();
        var nt = new int[tri.Length];
        for (int i = 0; i < tri.Length; i++)
        {
            if (!map.TryGetValue(tri[i], out int k))
            {
                k = nv.Count; map[tri[i]] = k;
                nv.Add(v[tri[i]]);
                if (n.Length == v.Length) nn.Add(n[tri[i]]);
                if (uv.Length == v.Length) nuv.Add(uv[tri[i]]);
            }
            nt[i] = k;
        }
        var m = new Mesh { indexFormat = nv.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
        m.SetVertices(nv); if (nn.Count == nv.Count) m.SetNormals(nn); if (nuv.Count == nv.Count) m.SetUVs(0, nuv);
        m.SetTriangles(nt, 0);
        if (nn.Count != nv.Count) m.RecalculateNormals();
        m.RecalculateBounds();
        if (simplifyTo > 0 && nt.Length / 3 > simplifyTo)
        {
            var lp = OptimizeHeavyMeshes.Simplify(m, simplifyTo);
            Object.DestroyImmediate(m);
            m = lp;
        }
        m.name = System.IO.Path.GetFileNameWithoutExtension(path);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    /// Planar knife slices on a primitive/split ingredient: `wholePart` (child renderer name) is cut by
    /// the ChickenCrossSection shader; every other renderer is hidden on the first chop; one solid piece
    /// per chop appears on the cut slab, then all pieces pile up at the item's home spot when diced.
    internal static void AddPlanarSlices(GameObject item, string wholePart, int pieces, Color interior, string pieceMat)
    {
        Renderer whole = null;
        var others = new List<Renderer>();
        foreach (var r in item.GetComponentsInChildren<Renderer>(true))
            if (whole == null && (wholePart == null || r.name == wholePart)) whole = r; else others.Add(r);   // null = first renderer (Vegetable Pack items)
        if (whole == null) throw new System.Exception($"{item.name}: walang '{wholePart}' na renderer");
        var shader = Shader.Find("MonsterChef/ChickenCrossSection");
        if (shader == null) throw new System.Exception("Walang MonsterChef/ChickenCrossSection shader");

        var old = item.transform.Find("_SlicedChunks"); if (old) Object.DestroyImmediate(old.gameObject);
        var holder = new GameObject("_SlicedChunks"); holder.transform.SetParent(item.transform, false);
        Bounds wb = whole.bounds;
        float longest = Mathf.Max(wb.size.x, wb.size.z);
        Vector3 ps = new Vector3(longest / pieces * 1.1f, wb.size.y * 0.75f, Mathf.Min(wb.size.x, wb.size.z) * 0.8f);
        var mat = Mat(pieceMat, interior, 0.45f);

        // pile spot = the item's home position, seated on the table
        var spot = new GameObject(item.name + "_PileSpot");
        spot.transform.position = new Vector3(wb.center.x, BuildAdoboPrepScene.WorldBounds(item).min.y + ps.y * 0.5f, wb.center.z);
        spot.transform.SetParent(item.transform.parent, true);

        var si = item.GetComponent<SlicedIngredient>();
        if (si == null) si = item.AddComponent<SlicedIngredient>();
        si.mode = SlicedIngredient.Mode.Chunks;
        si.wholeRenderer = whole;
        si.crossSectionShader = shader;
        si.interiorColor = interior;
        si.keepChunksInPlace = true;
        si.pieceTarget = spot.transform;
        si.hideOnFirstCut = others;
        si.chunks.Clear(); si.pieceOffsets.Clear();
        int cols = Mathf.CeilToInt(Mathf.Sqrt(pieces));
        for (int i = 0; i < pieces; i++)
        {
            var p = BuildAdoboPrepScene.Part(PrimitiveType.Sphere, "Slice" + i, holder.transform, Vector3.zero, Vector3.one, Vector3.zero, mat);
            p.transform.position = wb.center;
            p.transform.rotation = Quaternion.identity;
            Vector3 ls = holder.transform.lossyScale;
            p.transform.localScale = new Vector3(ps.x / ls.x, ps.y / ls.y, ps.z / ls.z);
            si.chunks.Add(p.transform);
            int c = i % cols, row = i / cols;
            si.pieceOffsets.Add(new Vector3((c - (cols - 1) * 0.5f) * ps.x * 1.3f, 0f, (row - 0.5f) * ps.z * 1.2f));
        }
        EditorUtility.SetDirty(si);
    }

    /// Seat the bounds-bottom-centre of `go` on a world point.
    internal static void PlaceAt(GameObject go, Vector3 worldBottom)
    {
        var b = BuildAdoboPrepScene.WorldBounds(go);
        go.transform.position += worldBottom - new Vector3(b.center.x, b.min.y, b.center.z);
    }

    static Material Mat(string name, Color c, float smooth)
    {
        if (!AssetDatabase.IsValidFolder(SinigangProps.MAT_DIR)) AssetDatabase.CreateFolder("Assets/Materials", "Sinigang");
        string path = $"{SinigangProps.MAT_DIR}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Standard")); AssetDatabase.CreateAsset(m, path); }
        m.color = c; m.SetFloat("_Glossiness", smooth); m.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(m);
        return m;
    }

    internal static void EnsureInBuildSettings(string path)
    {
        var list = EditorBuildSettings.scenes.ToList();
        if (list.Any(s => s.path == path)) return;
        list.Add(new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = list.ToArray();
    }

    /// <summary>S6 - the adobo pot dressing read as "eggs in broth" (pale ellipsoids). Sinigang look: pinkish
    /// pork CUBES, tomato wedges, white radish rounds and kangkong leaves floating in the sour broth.</summary>
    static void SinigangPotDressing(GameObject inPot, Material pork, Material leaf)
    {
        foreach (Transform ch in inPot.transform)
            if (ch.name.StartsWith("Sinigang_")) { Object.DestroyImmediate(ch.gameObject); }
        Transform surf = null;
        foreach (var r in inPot.GetComponentsInChildren<Renderer>(true)) if (r.name == "SauceSurface") surf = r.transform;
        if (surf == null) return;
        var sb = surf.GetComponent<Renderer>().bounds;
        Vector3 c = sb.center; float y = sb.max.y; float R = Mathf.Min(sb.extents.x, sb.extents.z);

        var cubeMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        var porkMat = Mat("PorkCooked", new Color(0.78f, 0.55f, 0.45f), 0.30f);
        int pi = 0;
        foreach (var r in inPot.GetComponentsInChildren<Renderer>(true))
        {
            if (!r.name.StartsWith("ChickenChunk")) continue;
            r.GetComponent<MeshFilter>().sharedMesh = cubeMesh;      // cubes, not eggs
            r.transform.localScale = new Vector3(0.034f, 0.024f, 0.030f) * (pi % 2 == 0 ? 1f : 0.85f);
            r.transform.rotation = Quaternion.Euler(Random.Range(-15f, 15f), 37f * pi, Random.Range(-15f, 15f));
            r.sharedMaterial = porkMat;
            pi++;
        }

        var tomato = Mat("SinigangTomato", new Color(0.80f, 0.16f, 0.10f), 0.55f);
        var radish = Mat("SinigangRadish", new Color(0.93f, 0.92f, 0.86f), 0.45f);
        GameObject Bit(string n, PrimitiveType t, Material m, float ang, float rad, Vector3 scale, Vector3 euler)
        {
            var g = GameObject.CreatePrimitive(t);
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.name = "Sinigang_" + n;
            g.transform.SetParent(inPot.transform, true);
            g.transform.position = new Vector3(c.x + Mathf.Cos(ang) * R * rad, y + 0.002f, c.z + Mathf.Sin(ang) * R * rad);
            g.transform.rotation = Quaternion.Euler(euler);
            g.transform.localScale = scale;
            g.GetComponent<Renderer>().sharedMaterial = m;
            return g;
        }
        for (int i = 0; i < 3; i++)   // tomato wedges
            Bit("Tomato" + i, PrimitiveType.Sphere, tomato, 0.9f + i * 2.1f, 0.55f, new Vector3(0.030f, 0.014f, 0.018f), new Vector3(0, 70f * i, 0));
        for (int i = 0; i < 3; i++)   // radish rounds
            Bit("Radish" + i, PrimitiveType.Cylinder, radish, 2.0f + i * 2.1f, 0.45f, new Vector3(0.030f, 0.003f, 0.030f), new Vector3(8f, 0, -6f));
        for (int i = 0; i < 4; i++)   // kangkong leaves
            Bit("Kangkong" + i, PrimitiveType.Cube, leaf, 0.2f + i * 1.6f, 0.70f, new Vector3(0.055f, 0.002f, 0.016f), new Vector3(0, 40f * i + 15f, 0));
    }
}
#endif
