#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using TMPro;

/// <summary>
/// K7 — builds KalderetaPrepScene, Kaldereta LEVEL 1 "Preparing the Dish", the same way as BuildCurryPrepScene /
/// BuildSinigangPrepScene: starts from the BUILT AdoboPrepScene and only changes what is REQUIRED.
/// Required (13) = exactly what KalderetaScene uses (recipe approved by Niel 2026-11-23):
///   Beef, Garlic, Onion, Potato, Carrot, TomatoSauce, Water, LiverSpread, BellPepper, Pot (kaldero), Sandok, Plate, Knife.
/// The Adobo prep kitchen already holds all of them except the kaldero + water pitcher → both are added at the
/// Sinigang-prep spots (cabinet top right, wall shelf row 2). Adobo / Curry / Sinigang items become DISTRACTORS
/// (the frying Pan too: Kaldereta is cooked in the kaldero).
/// NOTE: the K-milestone said "12/12" (from the first proposal, before Water was added to the recipe) → 13 here.
/// Idempotent: overwrites the scene CONTENT but keeps its GUID. Class name BuildKalderetaPrepScene.
/// Menu: Tools → Monster Chef → Kaldereta → Build Kaldereta Prep Scene (Level 1).
/// </summary>
public static class BuildKalderetaPrepScene
{
    const string SRC = "Assets/Scenes/AdoboPrepScene.unity";
    public const string DST = "Assets/Scenes/KalderetaPrepScene.unity";
    const string COOK = "Assets/Scenes/KalderetaScene.unity";

    [MenuItem("Tools/Monster Chef/Kaldereta/Build Kaldereta Prep Scene (Level 1)")]
    public static void BuildMenu()
    {
        if (!EditorUtility.DisplayDialog("Build Kaldereta Prep Scene",
            "Gagawin ulit ang KalderetaPrepScene.unity mula sa AdoboPrepScene (mabubura ang manual edits). Ituloy?",
            "Build", "Cancel")) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Build();
    }

    public static void Build()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(SRC) == null) throw new System.Exception("Walang AdoboPrepScene — i-build muna ito");
        bool existed = AssetDatabase.LoadAssetAtPath<SceneAsset>(DST) != null;
        System.IO.File.Copy(SRC, DST, true);   // copy CONTENT so the GUID survives rebuilds
        if (!existed) { var meta = DST + ".meta"; if (System.IO.File.Exists(meta)) System.IO.File.Delete(meta); }   // fresh GUID, not AdoboPrep's
        AssetDatabase.ImportAsset(DST, ImportAssetOptions.ForceUpdate);
        var scene = EditorSceneManager.OpenScene(DST, OpenSceneMode.Single);

        var cab = BuildAdoboPrepScene.Root("Prep_Cabinet");
        var shelf = BuildAdoboPrepScene.Root("Prep_Shelf");
        if (!cab || !shelf) throw new System.Exception("Kulang ang Prep_Cabinet / Prep_Shelf sa AdoboPrepScene");

        GameObject Add(GameObject vis, string n, Transform frame, Vector3 localBottom, Transform parent)
        {
            var item = BuildAdoboPrepScene.MakeItem(vis, n, true);
            if (item == null) throw new System.Exception("Hindi magawa ang " + n);
            BuildAdoboPrepScene.Place(item, frame, localBottom, parent);
            return item;
        }

        // ── 1. Kaldero + water pitcher (same visuals + spots as the Sinigang prep) ──
        // SaltPepper sits where the kaldero goes (cabinet top) → wall shelf row 2, like the Sinigang prep.
        foreach (var ii in Object.FindObjectsByType<IngredientInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (ii.ingredientName == "SaltPepper")
                BuildAdoboPrepScene.Place(ii.gameObject, shelf.transform, new Vector3(0.12f, 1.696f, 0f), shelf.transform);
        Add(SinigangProps.Kaldero(), "Pot", cab.transform, new Vector3(0.32f, 0.931f, 0f), cab.transform);
        var water = Add(KalderetaProps.WaterPitcher(), "Water", shelf.transform, new Vector3(0.40f, 1.696f, 0f), shelf.transform);
        BuildSinigangScene.SetupPitcherHandle(water);

        // Fridge: the Chili distractor sat right ABOVE the Beef (bottom shelf) → GRAB while looking down at the
        // Beef picked the Chili (PrepTest run18). Swap the two spots (Chili on the bottom, like the Sinigang prep).
        {
            IngredientInteractable beefI = null, chiliI = null;
            foreach (var ii in Object.FindObjectsByType<IngredientInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            { if (ii.ingredientName == "Beef") beefI = ii; else if (ii.ingredientName == "Chili") chiliI = ii; }
            if (beefI != null && chiliI != null)
            {
                var bb = BuildAdoboPrepScene.WorldBounds(beefI.gameObject); var cb = BuildAdoboPrepScene.WorldBounds(chiliI.gameObject);
                Vector3 beefBottom = new Vector3(bb.center.x, bb.min.y, bb.center.z), chiliBottom = new Vector3(cb.center.x, cb.min.y, cb.center.z);
                BuildSinigangScene.PlaceAt(beefI.gameObject, chiliBottom);
                BuildSinigangScene.PlaceAt(chiliI.gameObject, beefBottom);
            }
        }

        // ── 2. Manager ──
        var mgr = Object.FindFirstObjectByType<PrepLevelManager>();
        if (mgr == null) throw new System.Exception("Walang PrepLevelManager");
        mgr.items = new List<PrepLevelManager.PrepItem> {
            Item("Beef", "Baka (Beef)"), Item("Garlic", "Bawang (Garlic)"), Item("Onion", "Sibuyas (Onion)"),
            Item("Potato", "Patatas (Potato)"), Item("Carrot", "Carrot"), Item("TomatoSauce", "Tomato Sauce"),
            Item("Water", "Tubig (Water)"), Item("LiverSpread", "Liver Spread"), Item("BellPepper", "Bell Pepper"),
            Item("Pot", "Kaldero (Pot)"), Item("Sandok", "Sandok (Ladle)"), Item("Knife", "Kutsilyo (Knife)"),
            Item("Plate", "Plato (Plate)"),
            // Distractors (Adobo / Curry / Sinigang / other)
            Item("Chicken", "Manok (Chicken)", false), Item("SoySauce", "Toyo (Soy Sauce)", false),
            Item("Vinegar", "Suka (Vinegar)", false), Item("BayLeaves", "Dahon ng Laurel (Bay Leaves)", false),
            Item("Pan", "Kawali (Pan)", false), Item("SinigangMix", "Sinigang Mix", false),
            Item("Pork", "Baboy (Pork)", false), Item("CoconutMilk", "Gata (Coconut Milk)", false),
            Item("CurryPowder", "Curry Powder", false), Item("Chili", "Sili (Chili)", false),
            Item("Cabbage", "Repolyo (Cabbage)", false), Item("Squash", "Kalabasa (Squash)", false),
            Item("Egg", "Itlog (Egg)", false), Item("SaltPepper", "Asin at Paminta", false),
        };
        mgr.dishName = "Kaldereta";
        mgr.nextScene = "KalderetaScene";
        var zone = mgr.tableZone;   // 13 slots → 2 × 7 (Curry prep layout)
        foreach (var s in mgr.slots) if (s) Object.DestroyImmediate(s.gameObject);
        var slots = new List<Transform>();
        int si = 0;
        foreach (float x in new[] { -0.19f, 0.19f })
            for (int k = 0; k < 7; k++)
            {
                var s = new GameObject("Slot" + (si++)).transform;
                s.SetParent(zone, false); s.localPosition = new Vector3(x, 0f, -1.11f + k * 0.37f);
                slots.Add(s);
            }
        mgr.slots = slots.ToArray();
        EditorUtility.SetDirty(mgr);

        // ── 3. Texts (two-column checklist, 42 bold, no auto-shrink) ──
        if (mgr.hudTitle) mgr.hudTitle.text = "IHANDA ANG KAILANGAN SA KALDERETA";
        if (mgr.checklistText)
        {
            var clist = mgr.checklistText;
            var board = clist.transform.parent as RectTransform;
            board.sizeDelta = new Vector2(1300, 990);
            foreach (Transform ch in board)
            {
                var r = ch as RectTransform; if (r == null || ch.name == "BG") continue;
                if (ch.name == "Header" || ch.name == "Footer") r.sizeDelta = new Vector2(1240, r.sizeDelta.y);
                else if (ch.name == "Line") r.sizeDelta = new Vector2(1200, r.sizeDelta.y);
            }
            var old2 = board.Find("Checklist2"); if (old2) Object.DestroyImmediate(old2.gameObject);
            clist.enableAutoSizing = false; clist.fontSize = 42; clist.lineSpacing = 6f;
            clist.textWrappingMode = TextWrappingModes.NoWrap;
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
                if (t.name == "Msg") t.text = "Nakahanda na ang lahat ng kailangan para sa Kaldereta.\nHanda ka nang magluto!";
                else if (t.name == "Progress") t.text = "<color=#8BE08B>Level 1 [OK]</color>  >>  Level 2: Pagluluto ng Kaldereta";
                else continue;
                EditorUtility.SetDirty(t);
            }

        // ── 4. Build settings: right before KalderetaScene ──
        var list = EditorBuildSettings.scenes.ToList();
        list.RemoveAll(s => s.path == DST);
        int ci = list.FindIndex(s => s.path == COOK);
        list.Insert(ci < 0 ? list.Count : ci, new EditorBuildSettingsScene(DST, true));
        EditorBuildSettings.scenes = list.ToArray();

        // ── 5. Sanity: every listed item exists + overlapping item bounds ──
        var all = Object.FindObjectsByType<IngredientInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var names = new HashSet<string>(all.Select(a => a.ingredientName));
        foreach (var it in mgr.items) if (!names.Contains(it.ingredientName)) Debug.LogWarning("[KalderetaPrep] wala sa scene: " + it.ingredientName);
        for (int a = 0; a < all.Length; a++)
            for (int b = a + 1; b < all.Length; b++)
            {
                var ba = BuildAdoboPrepScene.WorldBounds(all[a].gameObject); var bb = BuildAdoboPrepScene.WorldBounds(all[b].gameObject);
                ba.Expand(-0.01f); bb.Expand(-0.01f);
                if (ba.Intersects(bb)) Debug.LogWarning($"[KalderetaPrep] overlap: {all[a].ingredientName} <-> {all[b].ingredientName}");
            }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"[KalderetaPrep] DONE → {DST}  ({all.Length} items, {mgr.items.Count(i => i.required)} required)");
    }

    static PrepLevelManager.PrepItem Item(string n, string label, bool req = true) =>
        new PrepLevelManager.PrepItem { ingredientName = n, label = label, required = req };
}
#endif
