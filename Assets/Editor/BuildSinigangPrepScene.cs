#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using TMPro;

/// <summary>
/// S7 — builds SinigangPrepScene, Sinigang LEVEL 1 "Preparing the Dish" (NC II mise en place).
/// Starts from the BUILT AdoboPrepScene (same kitchen, ref/cabinet/shelf, HUD, checklist board,
/// safety briefing, GOOD JOB panel — run "Build Adobo Prep Scene" first if that changed) and swaps
/// the items so that the 12 REQUIRED items are exactly what SinigangScene uses:
///   Pork, Onion, Tomato, Radish, Kangkong, SinigangMix, Patis, Water, Pot (kaldero), Sandok, Bowl (mangkok), Knife.
/// Everything Adobo-only (Chicken, Garlic, SoySauce, Vinegar, BayLeaves, Pan, Plate) becomes a DISTRACTOR,
/// next to the Curry/Kaldereta ones already in the prep kitchen.
/// Idempotent: re-running overwrites the scene file's CONTENT but keeps its GUID (Build Settings stay valid).
/// Menu: Tools → Monster Chef → Sinigang → Build Sinigang Prep Scene (Level 1).
/// </summary>
public static class BuildSinigangPrepScene
{
    const string SRC = "Assets/Scenes/AdoboPrepScene.unity";
    public const string DST = "Assets/Scenes/SinigangPrepScene.unity";
    const string COOK = "Assets/Scenes/SinigangScene.unity";

    [MenuItem("Tools/Monster Chef/Sinigang/Build Sinigang Prep Scene (Level 1)")]
    public static void BuildMenu()
    {
        if (!EditorUtility.DisplayDialog("Build Sinigang Prep Scene",
            "Gagawin ulit ang SinigangPrepScene.unity mula sa AdoboPrepScene (mabubura ang manual edits). Ituloy?",
            "Build", "Cancel")) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Build();
    }

    public static void Build()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(SRC) == null) throw new System.Exception("Walang AdoboPrepScene — i-build muna ito");
        // Copy the scene CONTENT (not AssetDatabase.CopyAsset) so SinigangPrepScene keeps its GUID across rebuilds.
        System.IO.File.Copy(SRC, DST, true);
        AssetDatabase.ImportAsset(DST, ImportAssetOptions.ForceUpdate);
        var scene = EditorSceneManager.OpenScene(DST, OpenSceneMode.Single);

        var fridge = BuildAdoboPrepScene.Root("Prep_Fridge");
        var cab = BuildAdoboPrepScene.Root("Prep_Cabinet");
        var shelf = BuildAdoboPrepScene.Root("Prep_Shelf");
        if (!fridge || !cab || !shelf) throw new System.Exception("Kulang ang Prep_Fridge / Prep_Cabinet / Prep_Shelf sa AdoboPrepScene");
        Transform fIn = fridge.transform.Find("Contents"), cIn = cab.transform.Find("Contents");

        var byName = new Dictionary<string, IngredientInteractable>();
        foreach (var ii in Object.FindObjectsByType<IngredientInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            byName[ii.ingredientName] = ii;
        void Kill(string n)
        {
            if (!byName.TryGetValue(n, out var ii) || ii == null) return;
            // its decorative pile too (Pile_<name>_k)
            foreach (var t in ii.transform.parent ? ii.transform.parent.Cast<Transform>().ToList() : new List<Transform>())
                if (t.name.StartsWith("Pile_" + n + "_")) Object.DestroyImmediate(t.gameObject);
            Object.DestroyImmediate(ii.gameObject);
            byName.Remove(n);
        }
        void Move(string n, Transform frame, Vector3 localBottom, Transform parent)
        {
            if (byName.TryGetValue(n, out var ii) && ii) BuildAdoboPrepScene.Place(ii.gameObject, frame, localBottom, parent);
        }
        GameObject Add(GameObject vis, string n, Transform frame, Vector3 localBottom, Transform parent)
        {
            var item = BuildAdoboPrepScene.MakeItem(vis, n, true);
            if (item == null) throw new System.Exception("Hindi magawa ang " + n);
            BuildAdoboPrepScene.Place(item, frame, localBottom, parent);
            return item;
        }

        // ── 1. Free spots (distractors that leave) ──
        // BellPepper → Tomato, Cabbage → Radish, Squash → Kangkong, the Adobo pork chop → SinigangScene's pork.
        foreach (var n in new[] { "BellPepper", "Cabbage", "Squash", "Pork" }) Kill(n);
        // Cabinet floor right corner → the bowl; liver spread + salt&pepper go up to the wall shelf.
        Move("LiverSpread", shelf.transform, new Vector3(-0.05f, 1.696f, 0f), shelf.transform);
        Move("SaltPepper", shelf.transform, new Vector3(0.12f, 1.696f, 0f), shelf.transform);

        // ── 2. Sinigang items (same visuals as SinigangScene) ──
        // Fridge (local: front = -z). Shelf tops: floor 0.101 / shelf1 0.511 / shelf2 0.931
        Add(SinigangProps.Tomato(), "Tomato", fridge.transform, new Vector3(0.01f, 0.511f, -0.02f), fIn);
        // Radish on shelf 1 (NOT the floor: looking down at the floor, the shelf-1 items sit right on the gaze
        // line and the grab picked the chili — prep test 2026-11-18). Lies front-to-back; chili + carrot go down.
        Move("Chili", fridge.transform, new Vector3(-0.17f, 0.101f, -0.02f), fIn);
        Move("Carrot", fridge.transform, new Vector3(-0.02f, 0.101f, 0.02f), fIn);
        var radishVis = BuildSinigangScene.RadishVisual(0.28f);
        radishVis.transform.rotation = Quaternion.Euler(0f, 90f, 0f) * radishVis.transform.rotation;
        Add(radishVis, "Radish", fridge.transform, new Vector3(0.20f, 0.511f, 0f), fIn);
        Add(BuildAdoboPrepScene.Model("Assets/Models/Meat Raw.glb", 0.14f), "Pork", fridge.transform, new Vector3(0.19f, 0.931f, -0.06f), fIn);
        // Cabinet top (open, no door) — local x = width (±0.63), top 0.931
        Add(SinigangProps.Kangkong(), "Kangkong", cab.transform, new Vector3(-0.17f, 0.931f, 0f), cab.transform);
        var pot = Add(SinigangProps.Kaldero(), "Pot", cab.transform, new Vector3(0.32f, 0.931f, 0f), cab.transform);
        // Cabinet floor (behind the doors), right of the frying pan
        Add(EmptyBowl(), "Bowl", cab.transform, new Vector3(0.46f, 0.121f, 0f), cIn);
        // Wall shelf: patis next to the soy sauce / vinegar (look-alike bottles), water up top
        Add(SinigangProps.Patis(), "Patis", shelf.transform, new Vector3(0.28f, 1.216f, 0f), shelf.transform);
        var water = Add(SinigangProps.WaterPitcher(), "Water", shelf.transform, new Vector3(0.40f, 1.696f, 0f), shelf.transform);
        BuildSinigangScene.SetupPitcherHandle(water);

        // ── 3. Manager: required list = exactly what SinigangScene uses ──
        var mgr = Object.FindFirstObjectByType<PrepLevelManager>();
        if (mgr == null) throw new System.Exception("Walang PrepLevelManager");
        mgr.items = new List<PrepLevelManager.PrepItem> {
            Item("Pork", "Baboy (Pork)"), Item("Onion", "Sibuyas (Onion)"), Item("Tomato", "Kamatis (Tomato)"),
            Item("Radish", "Labanos (Radish)"), Item("Kangkong", "Kangkong"), Item("SinigangMix", "Sinigang Mix"),
            Item("Patis", "Patis (Fish Sauce)"), Item("Water", "Tubig (Water)"), Item("Pot", "Kaldero (Pot)"),
            Item("Sandok", "Sandok (Ladle)"), Item("Bowl", "Mangkok (Bowl)"), Item("Knife", "Kutsilyo (Knife)"),
            // Distractors (Adobo / Curry / Kaldereta / other)
            Item("Chicken", "Manok (Chicken)", false), Item("Garlic", "Bawang (Garlic)", false),
            Item("SoySauce", "Toyo (Soy Sauce)", false), Item("Vinegar", "Suka (Vinegar)", false),
            Item("BayLeaves", "Dahon ng Laurel (Bay Leaves)", false), Item("Pan", "Kawali (Pan)", false),
            Item("Plate", "Plato (Plate)", false), Item("Potato", "Patatas (Potato)", false),
            Item("Carrot", "Carrot", false), Item("CoconutMilk", "Gata (Coconut Milk)", false),
            Item("TomatoSauce", "Tomato Sauce", false), Item("Beef", "Baka (Beef)", false),
            Item("Chili", "Sili (Chili)", false), Item("Egg", "Itlog (Egg)", false),
            Item("SaltPepper", "Asin at Paminta", false), Item("CurryPowder", "Curry Powder", false),
            Item("LiverSpread", "Liver Spread", false),
        };
        mgr.dishName = "Sinigang";
        mgr.nextScene = "SinigangScene";
        // 12 slots on the cloth (Adobo prep had 10: 2 columns × 5) → 2 × 6
        var zone = mgr.tableZone;
        foreach (var s in mgr.slots) if (s) Object.DestroyImmediate(s.gameObject);
        var slots = new List<Transform>();
        float[] zs = { -1.10f, -0.66f, -0.22f, 0.22f, 0.66f, 1.10f };
        int si = 0;
        foreach (float x in new[] { -0.19f, 0.19f }) foreach (float z in zs)
        {
            var s = new GameObject("Slot" + (si++)).transform;
            s.SetParent(zone, false); s.localPosition = new Vector3(x, 0f, z);
            slots.Add(s);
        }
        mgr.slots = slots.ToArray();
        EditorUtility.SetDirty(mgr);

        // ── 4. Texts ──
        if (mgr.hudTitle) mgr.hudTitle.text = "IHANDA ANG KAILANGAN SA SINIGANG";
        if (mgr.checklistText)
        {   // 12 items (Adobo: 9) → TWO columns on a wider board, same 42 bold text as Adobo (no shrinking)
            var clist = mgr.checklistText;
            var board = clist.transform.parent as RectTransform;
            board.sizeDelta = new Vector2(1300, 940);
            foreach (Transform ch in board)
            {
                var r = ch as RectTransform; if (r == null || ch.name == "BG") continue;
                if (ch.name == "Header" || ch.name == "Footer") r.sizeDelta = new Vector2(1240, r.sizeDelta.y);
                else if (ch.name == "Line") r.sizeDelta = new Vector2(1200, r.sizeDelta.y);
            }
            var old2 = board.Find("Checklist2"); if (old2) Object.DestroyImmediate(old2.gameObject);
            clist.enableAutoSizing = false; clist.fontSize = 42; clist.lineSpacing = 6f;
            clist.textWrappingMode = TextWrappingModes.NoWrap;   // header may run over column 2's empty first line
            var lr = clist.rectTransform;
            lr.anchoredPosition = new Vector2(-300, lr.anchoredPosition.y); lr.sizeDelta = new Vector2(600, lr.sizeDelta.y);
            var col2 = Object.Instantiate(clist.gameObject, board).GetComponent<TextMeshProUGUI>();
            col2.name = "Checklist2"; col2.text = "";
            col2.rectTransform.anchoredPosition = new Vector2(330, lr.anchoredPosition.y);
            col2.rectTransform.sizeDelta = new Vector2(560, lr.sizeDelta.y);
            mgr.checklistText2 = col2;
            EditorUtility.SetDirty(clist); EditorUtility.SetDirty(col2);
        }
        if (mgr.completePanel)
            foreach (var t in mgr.completePanel.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                if (t.name == "Msg") t.text = "Nakahanda na ang lahat ng kailangan para sa Sinigang.\nHanda ka nang magluto!";
                else if (t.name == "Progress") t.text = "<color=#8BE08B>Level 1: Preparing the Dish [OK]</color>   >>   Level 2: Pagluluto ng Sinigang";
                else continue;
                EditorUtility.SetDirty(t);
            }

        // ── 5. Build settings: right before SinigangScene ──
        var list = EditorBuildSettings.scenes.ToList();
        list.RemoveAll(s => s.path == DST);
        int ci = list.FindIndex(s => s.path == COOK);
        list.Insert(ci < 0 ? list.Count : ci, new EditorBuildSettingsScene(DST, true));
        EditorBuildSettings.scenes = list.ToArray();

        // ── 6. Sanity: overlapping item bounds (placement bugs) ──
        var all = Object.FindObjectsByType<IngredientInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int a = 0; a < all.Length; a++)
            for (int b = a + 1; b < all.Length; b++)
            {
                var ba = BuildAdoboPrepScene.WorldBounds(all[a].gameObject); var bb = BuildAdoboPrepScene.WorldBounds(all[b].gameObject);
                ba.Expand(-0.01f); bb.Expand(-0.01f);
                if (ba.Intersects(bb)) Debug.LogWarning($"[SinigangPrep] overlap: {all[a].ingredientName} <-> {all[b].ingredientName}");
            }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"[SinigangPrep] DONE → {DST}  ({all.Length} items, {mgr.items.Count(i => i.required)} required)");
    }

    static PrepLevelManager.PrepItem Item(string n, string label, bool req = true) =>
        new PrepLevelManager.PrepItem { ingredientName = n, label = label, required = req };

    /// The SinigangScene serving bowl without the broth/pork/veg inside (empty mangkok for the prep table).
    static GameObject EmptyBowl()
    {
        var g = SinigangProps.SinigangBowl(null);
        foreach (Transform t in g.transform.Cast<Transform>().ToList())
            if (t.name != "Bowl" && t.name != "RimBand") Object.DestroyImmediate(t.gameObject);
        g.name = "MangkokVis";
        return g;
    }
}
#endif
