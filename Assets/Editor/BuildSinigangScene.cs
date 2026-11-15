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
        Put(BuildAdoboPrepScene.Model("Assets/Models/Daikonleavs.fbx", 0.30f), "Radish", First("Chicken"), true, true);
        Put(SinigangProps.Patis(), "Patis", First("SoySauce"), false, false);
        Put(SinigangProps.WaterPitcher(), "Water", First("Vinegar"), true, false);
        // the rest on the freed garlic / bay-leaf spots, spread out
        Put(BuildAdoboPrepScene.Model("Assets/Models/Meat Raw.glb", 0.14f), "Pork", Farthest(), true, false);
        Put(SinigangProps.Kangkong(), "Kangkong", Farthest(), true, false);
        Put(BuildAdoboPrepScene.Sachet(), "SinigangMix", Farthest(), true, false);
        Put(SinigangProps.Onion(), "Onion", Farthest(), true, true);
        Put(SinigangProps.Tomato(), "Tomato", Farthest(), true, true);

        // ── 4. Frying pan → cooking pot (kaldero) ──
        var pan = BuildAdoboPrepScene.Root("Pan");
        if (pan == null) throw new System.Exception("Walang 'Pan' sa AdoboScene");
        var panVis = pan.transform.Find("Cube.003");
        Bounds pb = BuildAdoboPrepScene.WorldBounds(panVis ? panVis.gameObject : pan);
        if (panVis) Object.DestroyImmediate(panVis.gameObject);
        foreach (var c in pan.GetComponents<Component>())
            if (c is IngredientInteractable || c is Collider) Object.DestroyImmediate(c);
        var pot = BuildAdoboPrepScene.Model("Assets/Models/CookingPot.fbx", 0.30f);
        if (pot == null) throw new System.Exception("Walang CookingPot.fbx");
        pot.name = "Kaldero";
        PlaceAt(pot, new Vector3(pb.center.x, pb.min.y, pb.center.z));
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
        if (stirPov) stirPov.transform.position += shift;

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
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        EnsureInBuildSettings(DST);
        AssetDatabase.SaveAssets();
        Debug.Log($"[BuildSinigangScene] DONE → {DST}  (radish/patis/water/pork/kangkong/sinigang-mix/onion/tomato placed, pan → pot)");
    }

    /// Seat the bounds-bottom-centre of `go` on a world point.
    static void PlaceAt(GameObject go, Vector3 worldBottom)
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

    static void EnsureInBuildSettings(string path)
    {
        var list = EditorBuildSettings.scenes.ToList();
        if (list.Any(s => s.path == path)) return;
        list.Add(new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = list.ToArray();
    }
}
#endif
