#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using TMPro;

/// <summary>
/// C7 — builds CurryPrepScene, Curry LEVEL 1 "Preparing the Dish" (NC II mise en place), the same way as
/// BuildSinigangPrepScene: starts from the BUILT AdoboPrepScene (same kitchen, ref/cabinet/shelf, HUD,
/// checklist board, safety briefing, GOOD JOB panel) and only changes what is REQUIRED.
/// Required (13) = exactly what CurryScene uses (recipe approved by Niel 2026-11-19):
///   Chicken, Garlic, Onion, Potato, Carrot, CurryPowder, CoconutMilk, BellPepper, Patis, Pan, Sandok, Knife, Plate.
/// The Adobo prep kitchen already holds all of them except Patis (same visuals as CurryScene: Vegetable Pack
/// potato/carrot/bell pepper, spice jar, gata can) → Patis is added on the wall shelf (same spot as the Sinigang
/// prep). SoySauce / Vinegar / BayLeaves (Adobo) + the Sinigang/Kaldereta items become DISTRACTORS.
/// Idempotent: re-running overwrites the scene file's CONTENT but keeps its GUID (Build Settings stay valid).
/// Menu: Tools → Monster Chef → Curry → Build Curry Prep Scene (Level 1).
/// </summary>
public static class BuildCurryPrepScene
{
    const string SRC = "Assets/Scenes/AdoboPrepScene.unity";
    public const string DST = "Assets/Scenes/CurryPrepScene.unity";
    const string COOK = "Assets/Scenes/CurryScene.unity";

    [MenuItem("Tools/Monster Chef/Curry/Build Curry Prep Scene (Level 1)")]
    public static void BuildMenu()
    {
        if (!EditorUtility.DisplayDialog("Build Curry Prep Scene",
            "Gagawin ulit ang CurryPrepScene.unity mula sa AdoboPrepScene (mabubura ang manual edits). Ituloy?",
            "Build", "Cancel")) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Build();
    }

    public static void Build()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(SRC) == null) throw new System.Exception("Walang AdoboPrepScene — i-build muna ito");
        System.IO.File.Copy(SRC, DST, true);   // copy CONTENT so the GUID survives rebuilds
        AssetDatabase.ImportAsset(DST, ImportAssetOptions.ForceUpdate);
        var scene = EditorSceneManager.OpenScene(DST, OpenSceneMode.Single);

        var shelf = BuildAdoboPrepScene.Root("Prep_Shelf");
        if (!shelf) throw new System.Exception("Walang Prep_Shelf sa AdoboPrepScene");

        // ── 1. Patis (the only Curry item the Adobo prep kitchen lacks) ──
        // Wall shelf row 1: SoySauce -0.45, Vinegar -0.27, TomatoSauce -0.05, CurryPowder 0.16, SinigangMix 0.40.
        // 0.28 is the free gap — same spot the Sinigang prep uses (its PrepTest grabbed it fine there).
        var patis = BuildAdoboPrepScene.MakeItem(CurryProps.Patis(), "Patis", true);
        if (patis == null) throw new System.Exception("Hindi magawa ang Patis");
        BuildAdoboPrepScene.Place(patis, shelf.transform, new Vector3(0.28f, 1.216f, 0f), shelf.transform);

        // ── 2. Manager: required list = exactly what CurryScene uses ──
        var mgr = Object.FindFirstObjectByType<PrepLevelManager>();
        if (mgr == null) throw new System.Exception("Walang PrepLevelManager");
        mgr.items = new List<PrepLevelManager.PrepItem> {
            Item("Chicken", "Manok (Chicken)"), Item("Garlic", "Bawang (Garlic)"), Item("Onion", "Sibuyas (Onion)"),
            Item("Potato", "Patatas (Potato)"), Item("Carrot", "Carrot"), Item("CurryPowder", "Curry Powder"),
            Item("CoconutMilk", "Gata (Coconut Milk)"), Item("BellPepper", "Bell Pepper"), Item("Patis", "Patis (Fish Sauce)"),
            Item("Pan", "Kawali (Pan)"), Item("Sandok", "Sandok (Ladle)"), Item("Knife", "Kutsilyo (Knife)"),
            Item("Plate", "Plato (Plate)"),
            // Distractors (Adobo / Sinigang / Kaldereta / other)
            Item("SoySauce", "Toyo (Soy Sauce)", false), Item("Vinegar", "Suka (Vinegar)", false),
            Item("BayLeaves", "Dahon ng Laurel (Bay Leaves)", false), Item("SinigangMix", "Sinigang Mix", false),
            Item("TomatoSauce", "Tomato Sauce", false), Item("Pork", "Baboy (Pork)", false),
            Item("Beef", "Baka (Beef)", false), Item("Chili", "Sili (Chili)", false),
            Item("Cabbage", "Repolyo (Cabbage)", false), Item("Squash", "Kalabasa (Squash)", false),
            Item("Egg", "Itlog (Egg)", false), Item("SaltPepper", "Asin at Paminta", false),
            Item("LiverSpread", "Liver Spread", false),
        };
        mgr.dishName = "Curry";
        mgr.nextScene = "CurryScene";
        // 13 slots on the cloth (Adobo prep: 2 × 5) → 2 × 7, same cloth length as the Sinigang prep (±1.11)
        var zone = mgr.tableZone;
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

        // ── 3. Texts (checklist: two columns like the Sinigang prep, 42 bold, no auto-shrink) ──
        if (mgr.hudTitle) mgr.hudTitle.text = "IHANDA ANG KAILANGAN SA CURRY";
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
                if (t.name == "Msg") t.text = "Nakahanda na ang lahat ng kailangan para sa Curry.\nHanda ka nang magluto!";
                else if (t.name == "Progress") t.text = "<color=#8BE08B>Level 1: Preparing the Dish [OK]</color>   >>   Level 2: Pagluluto ng Curry";
                else continue;
                EditorUtility.SetDirty(t);
            }

        // ── 4. Build settings: right before CurryScene ──
        var list = EditorBuildSettings.scenes.ToList();
        list.RemoveAll(s => s.path == DST);
        int ci = list.FindIndex(s => s.path == COOK);
        list.Insert(ci < 0 ? list.Count : ci, new EditorBuildSettingsScene(DST, true));
        EditorBuildSettings.scenes = list.ToArray();

        // ── 5. Sanity: every listed item exists + overlapping item bounds ──
        var all = Object.FindObjectsByType<IngredientInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var names = new HashSet<string>(all.Select(a => a.ingredientName));
        foreach (var it in mgr.items) if (!names.Contains(it.ingredientName)) Debug.LogWarning("[CurryPrep] wala sa scene: " + it.ingredientName);
        for (int a = 0; a < all.Length; a++)
            for (int b = a + 1; b < all.Length; b++)
            {
                var ba = BuildAdoboPrepScene.WorldBounds(all[a].gameObject); var bb = BuildAdoboPrepScene.WorldBounds(all[b].gameObject);
                ba.Expand(-0.01f); bb.Expand(-0.01f);
                if (ba.Intersects(bb)) Debug.LogWarning($"[CurryPrep] overlap: {all[a].ingredientName} <-> {all[b].ingredientName}");
            }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"[CurryPrep] DONE → {DST}  ({all.Length} items, {mgr.items.Count(i => i.required)} required)");
    }

    static PrepLevelManager.PrepItem Item(string n, string label, bool req = true) =>
        new PrepLevelManager.PrepItem { ingredientName = n, label = label, required = req };
}
#endif
