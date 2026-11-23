#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using TMPro;

/// <summary>
/// Builds AdoboPrepScene — Adobo LEVEL 1 "Preparing the Dish" (NC II mise en place).
/// Copies AdoboScene (same kitchen, player rig, arms, lens view, WebRTC), strips all the
/// cooking stations, then adds:
///   - a procedural REF with an opening door (chicken, garlic, onion + distractors inside)
///   - a base CABINET with two doors (pan, plate, sandok, knife)
///   - a wall SHELF (soy sauce, vinegar, bay leaves + distractors)
///   - a PREP AREA on the east table (10 slots) + checklist board on the wall
///   - head HUD (progress + feedback) and a GOOD JOB panel with a NEXT LEVEL gaze button
/// Idempotent: re-running overwrites AdoboPrepScene.unity from AdoboScene again.
/// </summary>
public static class BuildAdoboPrepScene
{
    const string SRC = "Assets/Scenes/AdoboScene.unity";
    const string DST = "Assets/Scenes/AdoboPrepScene.unity";
    const string MAT_DIR = "Assets/Materials/Prep";

    static readonly Color Gold = new Color(1f, 0.83f, 0.35f);
    static readonly Color Cream = new Color(0.96f, 0.91f, 0.83f);

    [MenuItem("Tools/Monster Chef/Build Adobo Prep Scene (Level 1)")]
    public static void BuildMenu()
    {
        if (!EditorUtility.DisplayDialog("Build Adobo Prep Scene",
            "Gagawin ulit ang AdoboPrepScene.unity mula sa AdoboScene (mabubura ang manual edits sa prep scene). Ituloy?",
            "Build", "Cancel")) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Build();
    }

    public static void Build()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(DST) != null) AssetDatabase.DeleteAsset(DST);
        // Prep keeps the LARGE walk-around kitchen: copy the template when AdoboScene is compact.
        AssetDatabase.CopyAsset(CompactAdoboKitchen.TemplateExists ? CompactAdoboKitchen.TEMPLATE : SRC, DST);
        var scene = EditorSceneManager.OpenScene(DST, OpenSceneMode.Single);
        if (!AssetDatabase.IsValidFolder(MAT_DIR)) AssetDatabase.CreateFolder("Assets/Materials", "Prep");

        // ── 1. Strip cooking-level objects ──
        string[] killRoots = {
            "GameManager", "GameUI", "SettingsManagerGO", "RecipeBootstrap", "CuttingStation",
            "StirStation", "CookTimer", "ChickenPileSpot", "ChopCloseUp", "ChopZone", "StirLadleRig",
            "AdoboServeManager", "StirPovAnchor", "ChopPovAnchor", "CookingPot_Active", "plate",
            "deep_porcelain_plate (1)", "Salt and Pepper", "fridge_export", "UtensilHolder",
        };
        foreach (var r in scene.GetRootGameObjects())
            if (killRoots.Contains(r.name) || r.name.StartsWith("Safety_") || r.name == "SafetyMonitor" || r.name == "Score_ResultCard")
                Object.DestroyImmediate(r);   // cooking-level safety (sink, gas knob, monitor) not used in prep

        ApplyPrepLayout();

        // Stove is not used in the prep level — no fire burning while preparing.
        var flameGO = GameObject.Find("StoveFlame");
        if (flameGO) flameGO.SetActive(false);

        var player = GameObject.Find("First Person Controller Minimal");
        var oldSafetyHud = player.transform.Find("CameraRig/Safety_HUD");
        if (oldSafetyHud) Object.DestroyImmediate(oldSafetyHud.gameObject);
        var oldScoreHud = player.transform.Find("CameraRig/Score_HUD");   // prep level has no score
        if (oldScoreHud) Object.DestroyImmediate(oldScoreHud.gameObject);
        foreach (var n in new[] { "RecipeManager", "StirCameraLock" })
            foreach (var c in player.GetComponents<MonoBehaviour>())
                if (c != null && c.GetType().Name == n) Object.DestroyImmediate(c);

        // Keep one of each ingredient as the visual source; delete the rest.
        GameObject chicken = Root("Chicken"), soy = Root("SoySauce");
        GameObject garlic = null, bay = null, vinegar = null;
        var ingRoot = GameObject.Find("Ingredients");
        if (ingRoot)
        {
            var g = ingRoot.transform.Find("Garlic"); if (g) { garlic = g.gameObject; garlic.transform.SetParent(null, true); }
            var b = ingRoot.transform.Find("BayLeaves"); if (b) { bay = b.gameObject; bay.transform.SetParent(null, true); }
            var v = ingRoot.transform.Find("Vinegar"); if (v) { vinegar = v.gameObject; vinegar.transform.SetParent(null, true); }
            Object.DestroyImmediate(ingRoot);
        }
        foreach (var r in scene.GetRootGameObjects())
            if (r.name.StartsWith("Garlic (")) Object.DestroyImmediate(r);

        GameObject panVis = null;
        var panSrc = Root("Pan");
        if (panSrc)
        {
            var cube = panSrc.transform.Find("Cube.003");
            if (cube) { panVis = cube.gameObject; panVis.transform.SetParent(null, true); }
            Object.DestroyImmediate(panSrc);
        }
        GameObject plate = Root("deep_porcelain_plate"), knife = Root("KitchenKnife"), spoon = Root("KitchenSpoon");

        // ── 2. Materials ──
        var mWhite   = Mat("FridgeWhite",   new Color(0.93f, 0.94f, 0.95f), 0.10f, 0.78f);
        var mShelfGl = Mat("FridgeShelf",   new Color(0.80f, 0.86f, 0.88f), 0.00f, 0.92f);
        var mSteel   = Mat("HandleSteel",   new Color(0.30f, 0.31f, 0.33f), 0.85f, 0.70f);
        var mWood    = Mat("CabinetWood",   new Color(0.43f, 0.27f, 0.15f), 0.00f, 0.38f);
        var mWoodDk  = Mat("CabinetWoodDk", new Color(0.30f, 0.18f, 0.10f), 0.00f, 0.30f);
        var mCounter = Mat("Countertop",    new Color(0.32f, 0.33f, 0.34f), 0.05f, 0.65f);
        var mCloth   = Mat("PrepCloth",     new Color(0.94f, 0.89f, 0.78f), 0.00f, 0.15f);
        var mClothBd = Mat("PrepClothBand", new Color(0.72f, 0.20f, 0.16f), 0.00f, 0.15f);
        var mOnion   = Mat("Onion",         new Color(0.58f, 0.26f, 0.30f), 0.00f, 0.55f);
        var mOnionTp = Mat("OnionTip",      new Color(0.70f, 0.58f, 0.40f), 0.00f, 0.20f);
        var mPotato  = Mat("Potato",        new Color(0.66f, 0.50f, 0.31f), 0.00f, 0.25f);
        var mCarrot  = Mat("Carrot",        new Color(0.95f, 0.45f, 0.10f), 0.00f, 0.40f);
        var mLeaf    = Mat("CarrotLeaf",    new Color(0.27f, 0.56f, 0.18f), 0.00f, 0.30f);
        var mCan     = Mat("GataCan",       new Color(0.93f, 0.93f, 0.90f), 0.60f, 0.70f);
        var mCanBand = Mat("GataBand",      new Color(0.12f, 0.36f, 0.68f), 0.10f, 0.50f);

        // ── 3. REF (north-west corner, front faces -Z / into the room) ──
        var fridge = new GameObject("Prep_Fridge");
        fridge.transform.position = new Vector3(-2.58f, 0f, 2.595f);
        const float FW = 0.78f, FD = 0.73f, FH = 1.95f;
        float hw = FW / 2f, hd = FD / 2f;
        Box("Back",   fridge.transform, new Vector3(0, FH / 2, hd - 0.02f), new Vector3(FW, FH, 0.04f), mWhite);
        Box("SideL",  fridge.transform, new Vector3(-hw + 0.02f, FH / 2, 0), new Vector3(0.04f, FH, FD), mWhite);
        Box("SideR",  fridge.transform, new Vector3(hw - 0.02f, FH / 2, 0), new Vector3(0.04f, FH, FD), mWhite);
        Box("Bottom", fridge.transform, new Vector3(0, 0.05f, 0), new Vector3(FW, 0.10f, FD), mWhite);
        Box("Top",    fridge.transform, new Vector3(0, FH - 0.02f, 0), new Vector3(FW, 0.04f, FD), mWhite);
        Box("FreezerFloor", fridge.transform, new Vector3(0, 1.40f, 0), new Vector3(FW - 0.06f, 0.04f, FD - 0.05f), mWhite);
        Box("Shelf1", fridge.transform, new Vector3(0, 0.50f, 0.02f), new Vector3(FW - 0.08f, 0.02f, FD - 0.12f), mShelfGl);
        Box("Shelf2", fridge.transform, new Vector3(0, 0.92f, 0.02f), new Vector3(FW - 0.08f, 0.02f, FD - 0.12f), mShelfGl);
        // fixed freezer door + its handle
        Box("FreezerDoor", fridge.transform, new Vector3(0, 1.675f, -hd - 0.025f), new Vector3(FW, 0.50f, 0.05f), mWhite);
        Box("FreezerHandle", fridge.transform, new Vector3(-hw + 0.07f, 1.55f, -hd - 0.075f), new Vector3(0.025f, 0.18f, 0.025f), mSteel);
        // main door, hinged on the right-front edge
        var fHinge = new GameObject("DoorHinge").transform;
        fHinge.SetParent(fridge.transform, false);
        fHinge.localPosition = new Vector3(hw, 0f, -hd);
        Box("Door", fHinge, new Vector3(-hw, 0.76f, -0.025f), new Vector3(FW, 1.29f, 0.05f), mWhite);
        var fHandle = Box("Handle", fHinge, new Vector3(-FW + 0.07f, 1.05f, -0.075f), new Vector3(0.025f, 0.40f, 0.025f), mSteel, false);
        var fLight = MakeLight(fridge.transform, new Vector3(0, 1.25f, 0), 1.4f, 1.1f, new Color(0.88f, 0.94f, 1f));
        var fDoor = fridge.AddComponent<PrepContainerDoor>();
        fDoor.displayName = "Ref";
        fDoor.hinges = new[] { fHinge };
        fDoor.openAngles = new[] { -88f };
        fDoor.gazePoint = fHandle.transform;
        fDoor.interiorLight = fLight;
        fDoor.crouchWhenOpen = true;   // same as the cabinet, but a smaller drop (top shelf is at chest height)
        fDoor.crouchAmount = 0.30f;
        var fIn = new GameObject("Contents").transform; fIn.SetParent(fridge.transform, false);

        // ── 4. CABINET (west wall, front faces +X) ──
        var cab = new GameObject("Prep_Cabinet");
        cab.transform.SetPositionAndRotation(new Vector3(-2.67f, 0f, CAB_Z), Quaternion.Euler(0, -90f, 0));
        const float CW = 1.2f, CD = 0.56f, CH = 0.88f;
        float chw = CW / 2f, chd = CD / 2f;
        Box("Back",   cab.transform, new Vector3(0, CH / 2, chd - 0.02f), new Vector3(CW, CH, 0.04f), mWood);
        Box("SideL",  cab.transform, new Vector3(-chw + 0.02f, CH / 2, 0), new Vector3(0.04f, CH, CD), mWood);
        Box("SideR",  cab.transform, new Vector3(chw - 0.02f, CH / 2, 0), new Vector3(0.04f, CH, CD), mWood);
        Box("Plinth", cab.transform, new Vector3(0, 0.06f, 0), new Vector3(CW, 0.12f, CD), mWoodDk);
        Box("Shelf",  cab.transform, new Vector3(0, 0.47f, 0.01f), new Vector3(CW - 0.08f, 0.025f, CD - 0.06f), mWood);
        Box("Countertop", cab.transform, new Vector3(0, CH + 0.025f, -0.02f), new Vector3(CW + 0.06f, 0.05f, CD + 0.06f), mCounter);
        var hL = new GameObject("HingeL").transform; hL.SetParent(cab.transform, false); hL.localPosition = new Vector3(-chw, 0, -chd);
        var hR = new GameObject("HingeR").transform; hR.SetParent(cab.transform, false); hR.localPosition = new Vector3(chw, 0, -chd);
        Box("DoorL", hL, new Vector3(chw / 2, 0.50f, -0.015f), new Vector3(chw - 0.005f, 0.74f, 0.03f), mWood);
        Box("DoorR", hR, new Vector3(-chw / 2, 0.50f, -0.015f), new Vector3(chw - 0.005f, 0.74f, 0.03f), mWood);
        var knobL = Box("KnobL", hL, new Vector3(chw - 0.06f, 0.62f, -0.045f), new Vector3(0.025f, 0.10f, 0.025f), mSteel, false);
        Box("KnobR", hR, new Vector3(-chw + 0.06f, 0.62f, -0.045f), new Vector3(0.025f, 0.10f, 0.025f), mSteel, false);
        var cLight = MakeLight(cab.transform, new Vector3(0, 0.70f, 0), 1.0f, 0.6f, new Color(1f, 0.93f, 0.82f));
        var cDoor = cab.AddComponent<PrepContainerDoor>();
        cDoor.displayName = "Cabinet";
        cDoor.hinges = new[] { hL, hR };
        cDoor.openAngles = new[] { 100f, -100f };
        cDoor.gazePoint = knobL.transform;
        cDoor.interiorLight = cLight;
        cDoor.crouchWhenOpen = true;   // low cabinet: camera crouches to see inside
        cDoor.crouchAmount = 0.45f;
        var cIn = new GameObject("Contents").transform; cIn.SetParent(cab.transform, false);

        // ── 5. Wall SHELF above the cabinet ──
        var shelf = new GameObject("Prep_Shelf");
        shelf.transform.SetPositionAndRotation(new Vector3(-2.80f, 0f, CAB_Z), Quaternion.Euler(0, -90f, 0));
        Box("Board1", shelf.transform, new Vector3(0, 1.20f, 0), new Vector3(1.2f, 0.03f, 0.30f), mWood);
        Box("Board2", shelf.transform, new Vector3(0, 1.68f, 0), new Vector3(1.2f, 0.03f, 0.30f), mWood);
        foreach (float x in new[] { -0.55f, 0.55f })
        {
            Box("Bracket", shelf.transform, new Vector3(x, 1.12f, 0.06f), new Vector3(0.03f, 0.14f, 0.18f), mWoodDk, false);
            Box("Bracket", shelf.transform, new Vector3(x, 1.60f, 0.06f), new Vector3(0.03f, 0.14f, 0.18f), mWoodDk, false);
        }

        // ── 6. Items ──
        // Required = exactly what AdoboScene uses (Chicken, Garlic, SoySauce, Vinegar, BayLeaves
        // + Pan, Sandok, Plate, Knife). Everything else is a DISTRACTOR from the other recipes
        // (Sinigang / Kaldereta / Curry) so the student has real choices. Real 3D models where the
        // project has one (Vegetable Pack, pork_chop, beef steak, Egg, Salt and Pepper, TomatoCan),
        // simple procedural ones otherwise.
        //
        // Fridge (local: front = -z). Tops: floor 0.10 / shelf1 0.51 / shelf2 0.93
        Place(MakeItem(chicken, "Chicken", true), fridge.transform, new Vector3(-0.14f, 0.931f, 0.02f), fIn);
        Place(MakeItem(Model("Assets/Models/pork_chop.glb", 0.17f), "Pork", true), fridge.transform, new Vector3(0.19f, 0.931f, -0.06f), fIn);
        var egg = MakeItem(Model("Assets/Models/Egg.fbx", 0.055f), "Egg", true);
        Place(egg, fridge.transform, new Vector3(0.20f, 0.931f, 0.10f), fIn);
        var garlicItem = MakeItem(garlic, "Garlic", true);
        Place(garlicItem, fridge.transform, new Vector3(-0.27f, 0.511f, -0.06f), fIn);
        var onionItem = MakeItem(Onion(mOnion, mOnionTp), "Onion", true);
        Place(onionItem, fridge.transform, new Vector3(-0.13f, 0.511f, -0.06f), fIn);
        // Piles ("umpok-umpok") behind the grabbable one — decoration only (no collider /
        // IngredientInteractable), so taking the front piece looks like taking one from the heap.
        Pile(garlicItem, fridge.transform, new[] { new Vector3(-0.29f, 0.511f, 0.04f), new Vector3(-0.22f, 0.511f, 0.10f), new Vector3(-0.30f, 0.511f, 0.15f) });
        Pile(onionItem, fridge.transform, new[] { new Vector3(-0.11f, 0.511f, 0.04f), new Vector3(-0.17f, 0.511f, 0.11f), new Vector3(-0.09f, 0.511f, 0.15f) });
        Pile(egg, fridge.transform, new[] { new Vector3(0.26f, 0.931f, 0.10f), new Vector3(0.14f, 0.931f, 0.16f), new Vector3(0.20f, 0.931f, 0.17f),
                                            new Vector3(0.26f, 0.931f, 0.17f), new Vector3(0.14f, 0.931f, 0.10f) });
        Place(MakeItem(VegPack("Red Bell Pepper", 0.09f), "BellPepper", true), fridge.transform, new Vector3(0.01f, 0.511f, 0f), fIn);
        Place(MakeItem(VegPack("Red Pepper", 0.08f), "Chili", true), fridge.transform, new Vector3(0.14f, 0.511f, -0.05f), fIn);
        Place(MakeItem(VegPack("Carrot", 0.15f) ?? Carrot(mCarrot, mLeaf), "Carrot", true), fridge.transform, new Vector3(0.26f, 0.511f, 0.04f), fIn);
        Place(MakeItem(VegPack("Cabbage", 0.17f), "Cabbage", true), fridge.transform, new Vector3(-0.15f, 0.101f, 0f), fIn);
        Place(MakeItem(Model("Assets/Models/beef steak.glb", 0.17f), "Beef", true), fridge.transform, new Vector3(0.16f, 0.101f, 0f), fIn);

        // Cabinet (local x = width, front = -z). Floor top 0.12, shelf top 0.483, countertop 0.93
        var panItem = MakeItem(panVis, "Pan", true);
        if (panItem) panItem.transform.rotation = Quaternion.Euler(0, 90f, 0) * panItem.transform.rotation;
        Place(panItem, cab.transform, new Vector3(0f, 0.121f, 0f), cIn);
        if (panItem) BakeHandleGrips.Bake(panItem.GetComponent<IngredientInteractable>());   // held by the handle
        Place(MakeItem(Gata(mCan, mCanBand), "CoconutMilk", true), cab.transform, new Vector3(-0.44f, 0.121f, 0f), cIn);
        Place(MakeItem(LiverSpread(mCan), "LiverSpread", true), cab.transform, new Vector3(0.44f, 0.121f, 0f), cIn);
        Place(MakeItem(plate, "Plate", true), cab.transform, new Vector3(-0.28f, 0.484f, 0f), cIn);
        // The scene knife model is ~0.61 m long — real chef's knife size (0.34 m), same as the
        // AdoboScene knife (KnifeGrabbable.sizeMultiplier).
        if (knife != null)
        {
            var kb = WorldBounds(knife);
            float klen = Mathf.Max(kb.size.x, Mathf.Max(kb.size.y, kb.size.z));
            if (klen > 0.4f) knife.transform.localScale *= 0.34f / klen;
        }
        var knifeItem = MakeItem(knife, "Knife", false);
        SetPose(knifeItem, new Vector3(-0.006f, 0.072f, 0.217f), new Vector3(321.978f, 120.096f, 155.6f));
        Place(knifeItem, cab.transform, new Vector3(0.25f, 0.484f, -0.08f), cIn);
        var spoonItem = MakeItem(spoon, "Sandok", false);
        SetPose(spoonItem, new Vector3(-0.036f, 0.046f, 0.162f), new Vector3(302.09f, 180f, 171.52f));
        Place(spoonItem, cab.transform, new Vector3(0.25f, 0.484f, 0.10f), cIn);
        // On top of the cabinet (open, no door) — veggies + seasoning
        Place(MakeItem(VegPack("Potato", 0.09f) ?? Potato(mPotato), "Potato", true), cab.transform, new Vector3(-0.40f, 0.931f, -0.05f), cab.transform);
        Place(MakeItem(VegPack("Pumpkin", 0.15f), "Squash", true), cab.transform, new Vector3(-0.12f, 0.931f, 0f), cab.transform);
        Place(MakeItem(Model("Assets/Models/Salt and Pepper.glb", 0.12f), "SaltPepper", true), cab.transform, new Vector3(0.35f, 0.931f, 0f), cab.transform);

        // Shelf (open — no door). Board tops 1.215 / 1.695
        Place(MakeItem(soy, "SoySauce", true), shelf.transform, new Vector3(-0.45f, 1.216f, 0f), shelf.transform);
        Place(MakeItem(vinegar, "Vinegar", true), shelf.transform, new Vector3(-0.27f, 1.216f, 0f), shelf.transform);
        Place(MakeItem(TomatoCan(), "TomatoSauce", true), shelf.transform, new Vector3(-0.05f, 1.216f, 0f), shelf.transform);
        Place(MakeItem(SpiceJar(new Color(0.93f, 0.68f, 0.12f), "CurryPowder"), "CurryPowder", true), shelf.transform, new Vector3(0.16f, 1.216f, 0f), shelf.transform);
        Place(MakeItem(Sachet(), "SinigangMix", true), shelf.transform, new Vector3(0.40f, 1.216f, 0f), shelf.transform);
        Place(MakeItem(bay, "BayLeaves", true), shelf.transform, new Vector3(-0.25f, 1.696f, 0f), shelf.transform);

        // ── 7. Prep area on the east table ──
        var prep = new GameObject("Prep_TableZone");
        prep.transform.position = new Vector3(2.55f, 0.82f, PREP_ZONE_Z);
        Box("Cloth", prep.transform, new Vector3(0, -0.002f, 0), new Vector3(0.85f, 0.006f, 2.75f), mCloth, false);
        Box("BandN", prep.transform, new Vector3(0, -0.001f, 1.30f), new Vector3(0.85f, 0.007f, 0.06f), mClothBd, false);
        Box("BandS", prep.transform, new Vector3(0, -0.001f, -1.30f), new Vector3(0.85f, 0.007f, 0.06f), mClothBd, false);
        var slots = new List<Transform>();
        float[] xs = { -0.19f, 0.19f };   // near column (x=2.36) first
        float[] zs = { -1.04f, -0.52f, 0f, 0.52f, 1.04f };
        int si = 0;
        foreach (float x in xs) foreach (float z in zs)
        {
            var s = new GameObject("Slot" + (si++)).transform;
            s.SetParent(prep.transform, false);
            s.localPosition = new Vector3(x, 0f, z);
            slots.Add(s);
        }

        // ── 8. UI ──
        var overlayMat = OverlayFontMaterial();
        var checklist = BuildChecklistBoard();
        var rig = player.transform.Find("CameraRig");
        TextMeshProUGUI hudTitle, hudFeedback;
        BuildHud(rig, overlayMat, out hudTitle, out hudFeedback);
        var eye = rig ? rig.GetComponentsInChildren<Camera>(true).FirstOrDefault(c => c.name == "LeftEye") : null;

        // ── 9. Manager ──
        var mgrGO = new GameObject("PrepLevelManager");
        var mgr = mgrGO.AddComponent<PrepLevelManager>();
        mgr.items = new List<PrepLevelManager.PrepItem> {
            // Required — only what AdoboScene uses
            Item("Chicken", "Manok (Chicken)"), Item("Garlic", "Bawang (Garlic)"),
            Item("SoySauce", "Toyo (Soy Sauce)"), Item("Vinegar", "Suka (Vinegar)"),
            Item("BayLeaves", "Dahon ng Laurel (Bay Leaves)"), Item("Pan", "Kawali (Pan)"),
            Item("Sandok", "Sandok (Ladle)"), Item("Plate", "Plato (Plate)"), Item("Knife", "Kutsilyo (Knife)"),
            // Distractors (Sinigang / Kaldereta / Curry / other)
            Item("Onion", "Sibuyas (Onion)", false), Item("Potato", "Patatas (Potato)", false),
            Item("Carrot", "Carrot", false), Item("CoconutMilk", "Gata (Coconut Milk)", false),
            Item("TomatoSauce", "Tomato Sauce", false), Item("Pork", "Baboy (Pork)", false),
            Item("Beef", "Baka (Beef)", false), Item("BellPepper", "Bell Pepper", false),
            Item("Chili", "Sili (Chili)", false), Item("Cabbage", "Repolyo (Cabbage)", false),
            Item("Egg", "Itlog (Egg)", false), Item("Squash", "Kalabasa (Squash)", false),
            Item("SaltPepper", "Asin at Paminta", false), Item("CurryPowder", "Curry Powder", false),
            Item("LiverSpread", "Liver Spread", false), Item("SinigangMix", "Sinigang Mix", false),
        };
        mgr.tableZone = prep.transform;
        mgr.zoneSize = new Vector2(0.85f, 2.75f);
        mgr.slots = slots.ToArray();
        mgr.checklistText = checklist;
        mgr.hudTitle = hudTitle;
        mgr.hudFeedback = hudFeedback;
        mgr.defaultHint = "Kunin sa <b>REF</b>, <b>CABINET</b> at <b>SHELF</b>, ilagay sa <b>MESA</b>.\n" +
                          "Tingnan ang pinto + pindutin ang <b>B</b> para buksan.";
        mgr.completePanel = BuildCompletePanel(mgr, eye, overlayMat);
        mgr.nextScene = "AdoboScene";

        // Safety briefing shown before the level starts.
        AddSafetySystem.BuildBriefing(overlayMat);

        // ── 10. Build settings: put the prep scene right before AdoboScene ──
        var list = EditorBuildSettings.scenes.ToList();
        list.RemoveAll(s => s.path == DST);
        int ai = list.FindIndex(s => s.path == SRC);
        list.Insert(ai < 0 ? list.Count : ai, new EditorBuildSettingsScene(DST, true));
        EditorBuildSettings.scenes = list.ToArray();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[Prep] AdoboPrepScene built. Eye near clip = " + (eye ? eye.nearClipPlane.ToString("F3") : "?"));
    }

    // ───────────────────────── layout ─────────────────────────

    // Medium-compact prep kitchen (user: "sobrang daming paglalakad"): room x −3..3, z −1.5..3.5
    // (6×5 m instead of the template's 6×7 m). The fridge (NW), cabinet + shelf (W), stove
    // (N) and prep table (E) all sit within ~2.5–3.5 m of the start point (0, 0.3).
    const float PREP_SOUTH_Z = -1.5f, PREP_NORTH_Z = 3.5f;
    const float CAB_Z = -0.55f;      // cabinet + wall shelf centre (was −0.85)
    const float PREP_ZONE_Z = 0.55f; // prep cloth / checklist centre on the east table (was 0)

    static void ApplyPrepLayout()
    {
        float depth = PREP_NORTH_Z - PREP_SOUTH_Z, midZ = (PREP_NORTH_Z + PREP_SOUTH_Z) / 2f;
        PlaceT("RoomRoot/Floor",   new Vector3(0f, -0.05f, midZ), new Vector3(6f, 0.1f, depth));
        PlaceT("RoomRoot/Ceiling", new Vector3(0f, 2.80f, midZ),  new Vector3(6f, 0.1f, depth));
        PlaceT("RoomRoot/Wall_S",  new Vector3(0f, 1.40f, PREP_SOUTH_Z), new Vector3(6f, 2.8f, 0.1f));
        PlaceT("RoomRoot/Wall_E",  new Vector3(3f, 1.40f, midZ),  new Vector3(0.1f, 2.8f, depth));
        PlaceT("RoomRoot/Wall_W",  new Vector3(-3f, 1.40f, midZ), new Vector3(0.1f, 2.8f, depth));
        MoveT("Door_Double", new Vector3(0.02f, -0.01f, PREP_SOUTH_Z + 0.08f));
        MoveT("FurnitureRoot/DoorHandle", new Vector3(0.5f, 1.0f, PREP_SOUTH_Z));
        MoveT("RoomRoot/CeilingLight_0", new Vector3(-0.8f, 2.60f, 2.0f));
        MoveT("RoomRoot/CeilingLight_1", new Vector3(0.6f, 2.60f, 0.0f));
        MoveT("4 Bulb Grey Light - LRG Tubes", new Vector3(0.56f, 2.50f, -0.25f));

        // Long east table: shorter (south end at the new wall).
        float t0 = PREP_SOUTH_Z + 0.05f, t1 = 3.43f;
        PlaceT("FurnitureRoot/VeggieTable", new Vector3(2.55f, 0.40f, (t0 + t1) / 2f), new Vector3(1.46f, 0.80f, t1 - t0));
        var top = GameObject.Find("Theme_Kitchen/TableTop");
        if (top) { top.transform.position = new Vector3(2.55f, 0.803f, (t0 + t1) / 2f); top.transform.localScale = new Vector3(1.48f, 0.014f, t1 - t0 + 0.02f); }

        // Window (west wall) between the fridge and the cabinet; its children were built around z = −2.1.
        var win = GameObject.Find("Theme_Kitchen/Window");
        if (win) win.transform.position = new Vector3(0f, 0f, 1.25f + 2.1f);

        // Anything else left in the removed south strip goes.
        foreach (var r in EditorSceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (r.name == "First Person Controller Minimal" || r.name == "Door_Double" || r.name.StartsWith("4 Bulb")) continue;
            var rends = r.GetComponentsInChildren<Renderer>(true);
            if (rends.Length == 0) continue;
            Bounds b = rends[0].bounds; foreach (var x in rends) b.Encapsulate(x.bounds);
            if (b.max.z < PREP_SOUTH_Z) { Debug.Log("[Prep] removed (outside compact room): " + r.name); Object.DestroyImmediate(r); }
        }

        // Player starts in the middle, facing the stove (north).
        var player = GameObject.Find("First Person Controller Minimal");
        if (player) player.transform.SetPositionAndRotation(new Vector3(0f, player.transform.position.y, 0.3f), Quaternion.identity);
    }

    static void PlaceT(string path, Vector3 pos, Vector3 scale)
    {
        var g = GameObject.Find(path);
        if (g == null) { Debug.LogWarning("[Prep] not found: " + path); return; }
        g.transform.position = pos; g.transform.localScale = scale;
    }

    static void MoveT(string path, Vector3 pos)
    {
        var g = GameObject.Find(path);
        if (g == null) { Debug.LogWarning("[Prep] not found: " + path); return; }
        g.transform.position = pos;
    }

    // ───────────────────────── items ─────────────────────────

    static PrepLevelManager.PrepItem Item(string n, string label, bool req = true) =>
        new PrepLevelManager.PrepItem { ingredientName = n, label = label, required = req };

    internal static GameObject Root(string name)
    {
        foreach (var r in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            if (r.name == name) return r;
        return null;
    }

    /// Strip gameplay components, optionally re-pivot at the bounds centre, add a fitted
    /// BoxCollider + a fresh IngredientInteractable.
    internal static GameObject MakeItem(GameObject visual, string ingName, bool repivot)
    {
        if (visual == null) { Debug.LogWarning("[Prep] missing source for " + ingName); return null; }
        var chunks = visual.transform.Find("_SlicedChunks");
        if (chunks) Object.DestroyImmediate(chunks.gameObject);
        for (int pass = 0; pass < 3; pass++)
            foreach (var mb in visual.GetComponentsInChildren<MonoBehaviour>(true))
                if (mb != null) Object.DestroyImmediate(mb);
        foreach (var c in visual.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        foreach (var r in visual.GetComponentsInChildren<Renderer>(true)) r.enabled = true;

        GameObject root;
        if (repivot)
        {
            var b = WorldBounds(visual);
            root = new GameObject("Prep_" + ingName);
            root.transform.position = b.center;
            visual.transform.SetParent(root.transform, true);
        }
        else { root = visual; root.name = "Prep_" + ingName; }

        var box = root.AddComponent<BoxCollider>();
        var mf = root.GetComponent<MeshFilter>();
        if (!repivot && mf && mf.sharedMesh) { box.center = mf.sharedMesh.bounds.center; box.size = mf.sharedMesh.bounds.size; }
        else
        {
            var b = WorldBounds(root);
            box.center = root.transform.InverseTransformPoint(b.center);
            Vector3 s = root.transform.lossyScale;
            box.size = new Vector3(b.size.x / Mathf.Max(1e-4f, Mathf.Abs(s.x)), b.size.y / Mathf.Max(1e-4f, Mathf.Abs(s.y)), b.size.z / Mathf.Max(1e-4f, Mathf.Abs(s.z)));
        }

        var ii = root.AddComponent<IngredientInteractable>();
        ii.ingredientName = ingName;
        ii.consumeOnUse = false;
        ii.dicedReturnsHome = false;
        return root;
    }

    /// Decorative copies of an item (no collider / IngredientInteractable) at frame-local
    /// bottom-centre points, random yaw — makes a heap ("umpok") around the grabbable one.
    static void Pile(GameObject item, Transform frame, Vector3[] points)
    {
        if (!item) return;
        var rng = new System.Random(item.name.GetHashCode());
        int i = 0;
        foreach (var p in points)
        {
            var c = Object.Instantiate(item, item.transform.parent);
            c.name = item.name.Replace("Prep_", "Pile_") + "_" + (i++);
            foreach (var mb in c.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(mb);
            foreach (var col in c.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(col);
            c.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f) * item.transform.rotation;
            float s = 0.9f + (float)rng.NextDouble() * 0.2f;   // slight size variation
            c.transform.localScale = item.transform.localScale * s;
            Place(c, frame, p, item.transform.parent);
        }
    }

    static void SetPose(GameObject item, Vector3 pos, Vector3 euler)
    {
        if (!item) return;
        var ii = item.GetComponent<IngredientInteractable>();
        ii.useCustomHeldPose = true; ii.heldLocalPos = pos; ii.heldLocalEuler = euler;
    }

    /// Seat the item's bounds-bottom-centre at a point given in `frame` local space.
    internal static void Place(GameObject item, Transform frame, Vector3 localBottomCentre, Transform parent)
    {
        if (!item) return;
        Vector3 target = frame.TransformPoint(localBottomCentre);
        var b = WorldBounds(item);
        Vector3 bottom = new Vector3(b.center.x, b.min.y, b.center.z);
        item.transform.position += target - bottom;
        item.transform.SetParent(parent, true);
    }

    internal static Bounds WorldBounds(GameObject go)
    {
        bool has = false; Bounds b = new Bounds(go.transform.position, Vector3.zero);
        foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
        {
            if (!mf.sharedMesh) continue;
            var mb = mf.sharedMesh.bounds; var m = mf.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                var p = m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                if (!has) { b = new Bounds(p, Vector3.zero); has = true; } else b.Encapsulate(p);
            }
        }
        foreach (var sr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        { if (!has) { b = sr.bounds; has = true; } else b.Encapsulate(sr.bounds); }
        return b;
    }

    internal static void FitHeight(GameObject go, float h)
    {
        var b = WorldBounds(go);
        if (b.size.y > 1e-5f) go.transform.localScale *= h / b.size.y;
    }

    internal static GameObject Part(PrimitiveType t, string name, Transform parent, Vector3 lp, Vector3 ls, Vector3 le, Material m)
    {
        var g = GameObject.CreatePrimitive(t);
        g.name = name;
        Object.DestroyImmediate(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.localPosition = lp; g.transform.localScale = ls; g.transform.localEulerAngles = le;
        g.GetComponent<Renderer>().sharedMaterial = m;
        return g;
    }

    internal static GameObject Onion(Material body, Material tip)
    {
        var g = new GameObject("OnionVis");
        Part(PrimitiveType.Sphere, "Bulb", g.transform, Vector3.zero, new Vector3(0.085f, 0.075f, 0.085f), Vector3.zero, body);
        Part(PrimitiveType.Cylinder, "Tip", g.transform, new Vector3(0, 0.042f, 0), new Vector3(0.012f, 0.012f, 0.012f), Vector3.zero, tip);
        Part(PrimitiveType.Sphere, "Root", g.transform, new Vector3(0, -0.036f, 0), new Vector3(0.025f, 0.008f, 0.025f), Vector3.zero, tip);
        return g;
    }

    internal static GameObject Potato(Material m)
    {
        var g = new GameObject("PotatoVis");
        Part(PrimitiveType.Sphere, "Body", g.transform, Vector3.zero, new Vector3(0.10f, 0.065f, 0.075f), new Vector3(0, 25f, 0), m);
        return g;
    }

    internal static GameObject Carrot(Material body, Material leaf)
    {
        var g = new GameObject("CarrotVis");
        Part(PrimitiveType.Capsule, "Body", g.transform, Vector3.zero, new Vector3(0.035f, 0.085f, 0.035f), new Vector3(0, 0, 90f), body);
        for (int i = 0; i < 3; i++)
            Part(PrimitiveType.Cube, "Leaf", g.transform, new Vector3(-0.10f, 0.005f, (i - 1) * 0.008f),
                 new Vector3(0.06f, 0.004f, 0.012f), new Vector3(0, (i - 1) * 20f, 10f), leaf);
        return g;
    }

    internal static GameObject Gata(Material can, Material band)
    {
        var g = new GameObject("GataVis");
        Part(PrimitiveType.Cylinder, "Can", g.transform, Vector3.zero, new Vector3(0.075f, 0.05f, 0.075f), Vector3.zero, can);
        Part(PrimitiveType.Cylinder, "Label", g.transform, Vector3.zero, new Vector3(0.077f, 0.028f, 0.077f), Vector3.zero, band);
        return g;
    }

    static GameObject TomatoCan()
    {
        var src = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/TomatoCan_Closed.fbx");
        if (!src) return null;
        var g = (GameObject)PrefabUtility.InstantiatePrefab(src);
        PrefabUtility.UnpackPrefabInstance(g, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        g.name = "TomatoCanVis";
        FitHeight(g, 0.11f);
        return g;
    }

    /// Instantiate a model file (fbx/glb) and scale it so its largest side = maxSize (m).
    internal static GameObject Model(string path, float maxSize)
    {
        var src = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (!src) { Debug.LogWarning("[Prep] model not found: " + path); return null; }
        var g = (GameObject)PrefabUtility.InstantiatePrefab(src);
        PrefabUtility.UnpackPrefabInstance(g, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        g.name = System.IO.Path.GetFileNameWithoutExtension(path) + "Vis";
        FitMax(g, maxSize);
        return g;
    }

    /// One item out of "Vegetable Pack.fbx" (Carrot, Potato, Red Bell Pepper, Red Pepper, Cabbage, Pumpkin…).
    internal static GameObject VegPack(string child, float maxSize)
    {
        var src = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Vegetable Pack.fbx");
        if (!src) return null;
        var pack = (GameObject)PrefabUtility.InstantiatePrefab(src);
        PrefabUtility.UnpackPrefabInstance(pack, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        Transform found = null;
        foreach (var t in pack.GetComponentsInChildren<Transform>(true)) if (t.name == child) { found = t; break; }
        if (found == null) { Debug.LogWarning("[Prep] Vegetable Pack has no " + child); Object.DestroyImmediate(pack); return null; }
        found.SetParent(null, true);
        Object.DestroyImmediate(pack);
        var g = new GameObject(child.Replace(" ", "") + "Vis");
        g.transform.position = WorldBounds(found.gameObject).center;
        found.SetParent(g.transform, true);
        FitMax(g, maxSize);
        // The FBX's embedded materials import untextured (render white) — build a textured
        // Standard material from the pack's own textures folder.
        var vm = VegMaterial(child.Replace(" ", "_"));
        if (vm != null) foreach (var r in g.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = vm;
        return g;
    }

    const string VEG_TEX = "Assets/game-ready-fruit-vegetable-asset-pack/textures/";

    static Material VegMaterial(string texName)
    {
        var alb = AssetDatabase.LoadAssetAtPath<Texture2D>(VEG_TEX + texName + "_Albedo.jpg");
        if (alb == null) { Debug.LogWarning("[Prep] no albedo for " + texName); return null; }
        string norPath = VEG_TEX + texName + "_Normal.jpg";
        var imp = AssetImporter.GetAtPath(norPath) as TextureImporter;
        if (imp != null && imp.textureType != TextureImporterType.NormalMap)
        { imp.textureType = TextureImporterType.NormalMap; imp.SaveAndReimport(); }
        var nor = AssetDatabase.LoadAssetAtPath<Texture2D>(norPath);
        var m = Mat("Veg_" + texName, Color.white, 0f, 0.35f);
        m.color = Color.white;
        m.mainTexture = alb;
        if (nor != null) { m.SetTexture("_BumpMap", nor); m.EnableKeyword("_NORMALMAP"); }
        EditorUtility.SetDirty(m);
        return m;
    }

    internal static void FitMax(GameObject go, float size)
    {
        var b = WorldBounds(go);
        float m = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
        if (m > 1e-6f) go.transform.localScale *= size / m;
    }

    static GameObject LiverSpread(Material can)
    {
        var g = new GameObject("LiverSpreadVis");
        var lbl = Mat("LiverSpreadLabel", new Color(0.85f, 0.15f, 0.12f), 0.05f, 0.45f);
        Part(PrimitiveType.Cylinder, "Can", g.transform, Vector3.zero, new Vector3(0.075f, 0.022f, 0.075f), Vector3.zero, can);
        Part(PrimitiveType.Cylinder, "Label", g.transform, Vector3.zero, new Vector3(0.077f, 0.014f, 0.077f), Vector3.zero, lbl);
        return g;
    }

    internal static GameObject SpiceJar(Color powder, string name)
    {
        var g = new GameObject(name + "Vis");
        var glass = Mat("SpiceJarGlass", new Color(0.92f, 0.95f, 0.96f), 0.0f, 0.9f);
        var fill = Mat(name + "Fill", powder, 0.0f, 0.15f);
        var lid = Mat("SpiceJarLid", new Color(0.12f, 0.36f, 0.20f), 0.1f, 0.5f);
        Part(PrimitiveType.Cylinder, "Powder", g.transform, Vector3.zero, new Vector3(0.050f, 0.040f, 0.050f), Vector3.zero, fill);
        Part(PrimitiveType.Cylinder, "Jar", g.transform, new Vector3(0, 0.005f, 0), new Vector3(0.054f, 0.046f, 0.054f), Vector3.zero, glass);
        Part(PrimitiveType.Cylinder, "Lid", g.transform, new Vector3(0, 0.054f, 0), new Vector3(0.058f, 0.010f, 0.058f), Vector3.zero, lid);
        return g;
    }

    internal static GameObject Sachet()
    {
        var g = new GameObject("SinigangMixVis");
        var pack = Mat("SinigangMixPack", new Color(0.95f, 0.78f, 0.15f), 0.2f, 0.6f);
        var band = Mat("SinigangMixBand", new Color(0.15f, 0.55f, 0.20f), 0.1f, 0.5f);
        Part(PrimitiveType.Cube, "Pack", g.transform, Vector3.zero, new Vector3(0.09f, 0.12f, 0.015f), Vector3.zero, pack);
        Part(PrimitiveType.Cube, "Band", g.transform, new Vector3(0, 0.01f, 0), new Vector3(0.092f, 0.035f, 0.017f), Vector3.zero, band);
        return g;
    }

    // ───────────────────────── geometry helpers ─────────────────────────

    internal static GameObject Box(string name, Transform parent, Vector3 lp, Vector3 size, Material m, bool collider = true)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name;
        g.transform.SetParent(parent, false);
        g.transform.localPosition = lp;
        g.transform.localScale = size;
        g.GetComponent<Renderer>().sharedMaterial = m;
        if (!collider) Object.DestroyImmediate(g.GetComponent<Collider>());
        return g;
    }

    internal static Light MakeLight(Transform parent, Vector3 lp, float range, float intensity, Color c)
    {
        var g = new GameObject("InteriorLight");
        g.transform.SetParent(parent, false);
        g.transform.localPosition = lp;
        var l = g.AddComponent<Light>();
        l.type = LightType.Point; l.range = range; l.intensity = intensity; l.color = c;
        l.shadows = LightShadows.None;
        l.enabled = false;
        return l;
    }

    internal static Material Mat(string name, Color c, float metallic, float smooth)
    {
        string path = MAT_DIR + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Standard")); AssetDatabase.CreateAsset(m, path); }
        if (m.mainTexture == null) m.color = c;   // textured (kitchen theme) materials keep white tint
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Glossiness", smooth);
        EditorUtility.SetDirty(m);
        return m;
    }

    // ───────────────────────── UI ─────────────────────────

    internal static Material OverlayFontMaterial()
    {
        var font = TMP_Settings.defaultFontAsset;
        var sh = Shader.Find("TextMeshPro/Distance Field Overlay");
        if (font == null || sh == null) return null;
        string path = MAT_DIR + "/TMP_LiberationOverlay.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(font.material); AssetDatabase.CreateAsset(m, path); }
        m.CopyPropertiesFromMaterial(font.material);
        m.shader = sh;
        EditorUtility.SetDirty(m);
        return m;
    }

    internal static Sprite Round => AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

    internal static Canvas WorldCanvas(string name, Transform parent, Vector2 size, float scale)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var c = go.AddComponent<Canvas>();
        c.renderMode = RenderMode.WorldSpace;
        var rt = (RectTransform)go.transform;
        rt.sizeDelta = size;
        rt.localScale = Vector3.one * scale;
        go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 10f;
        return c;
    }

    internal static Image Img(string name, Transform parent, Color col, bool round = true, float ppu = 0.3f)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.color = col;
        if (round) { img.sprite = Round; img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = ppu; }
        img.raycastTarget = false;
        return img;
    }

    internal static TextMeshProUGUI Txt(string name, Transform parent, string text, float size, Color col,
                               TextAlignmentOptions align, Material mat = null)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        t.text = text; t.fontSize = size; t.color = col; t.alignment = align;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.raycastTarget = false;
        t.richText = true;
        if (mat != null) t.fontSharedMaterial = mat;
        return t;
    }

    internal static void Stretch(RectTransform rt, float l, float b, float r, float t)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(l, b); rt.offsetMax = new Vector2(-r, -t);
    }

    internal static void At(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(x, y); rt.sizeDelta = new Vector2(w, h);
    }

    /// Recipe-card style checklist on the east wall, above the prep table.
    static TextMeshProUGUI BuildChecklistBoard()
    {
        // 1.4× bigger than before (readable from the middle of the room through the lens).
        var c = WorldCanvas("Prep_ChecklistBoard", null, new Vector2(780, 940), 0.0014f);
        c.transform.SetPositionAndRotation(new Vector3(2.93f, 1.70f, PREP_ZONE_Z), Quaternion.Euler(0, 90f, 0));
        var bg = Img("BG", c.transform, new Color(0.17f, 0.11f, 0.07f, 0.95f));
        Stretch(bg.rectTransform, 0, 0, 0, 0);
        var ol = bg.gameObject.AddComponent<Outline>(); ol.effectColor = Gold; ol.effectDistance = new Vector2(4, -4);
        var head = Txt("Header", c.transform, "LEVEL 1: PREPARING THE DISH", 40, Gold, TextAlignmentOptions.Center);
        head.fontStyle = FontStyles.Bold;
        At(head.rectTransform, 0, 410, 720, 60);
        var line = Img("Line", c.transform, new Color(Gold.r, Gold.g, Gold.b, 0.7f), false);
        At(line.rectTransform, 0, 372, 680, 4);
        var list = Txt("Checklist", c.transform, "", 42, Cream, TextAlignmentOptions.TopLeft);
        list.fontStyle = FontStyles.Bold;
        list.lineSpacing = 6f;
        At(list.rectTransform, 0, -10, 680, 740);
        var foot = Txt("Footer", c.transform, "Ilagay ang lahat sa MESANG ITO", 30, new Color(1f, 0.9f, 0.7f, 0.85f), TextAlignmentOptions.Center);
        At(foot.rectTransform, 0, -425, 720, 50);
        return list;
    }

    /// Head-locked HUD: progress line + feedback text (overlay font so walls never hide it).
    static void BuildHud(Transform rig, Material overlay, out TextMeshProUGUI title, out TextMeshProUGUI feedback)
    {
        // Same readability recipe as the AdoboScene Safety pop-up: big BOLD text, opaque card,
        // 1.5 m away (AddSafetySystem.PlaceHud), top of the view so it no longer covers the hands.
        var c = WorldCanvas("Prep_HUD", rig, new Vector2(780, 270), AddSafetySystem.HUD_SCALE);
        c.sortingOrder = 50;
        var border = Img("Border", c.transform, new Color(1f, 0.83f, 0.35f, 0.9f));
        Stretch(border.rectTransform, 0, 0, 0, 0);
        var bg = Img("BG", c.transform, new Color(0.08f, 0.05f, 0.03f, 0.95f));
        Stretch(bg.rectTransform, 6, 6, 6, 6);
        title = Txt("Title", c.transform, "IHANDA ANG KAILANGAN SA ADOBO", 50, Gold, TextAlignmentOptions.Center, overlay);
        title.fontStyle = FontStyles.Bold;
        title.textWrappingMode = TextWrappingModes.NoWrap;
        title.enableAutoSizing = true; title.fontSizeMin = 30; title.fontSizeMax = 50;
        At(title.rectTransform, 0, 92, 740, 62);
        feedback = Txt("Feedback", c.transform, "", 42, Color.white, TextAlignmentOptions.Center, overlay);
        feedback.fontStyle = FontStyles.Bold;
        feedback.lineSpacing = -8f;
        feedback.enableAutoSizing = true; feedback.fontSizeMin = 30; feedback.fontSizeMax = 42;
        At(feedback.rectTransform, 0, -28, 740, 170);
        AddSafetySystem.PlaceHud(c, 0.17f, -14f);
    }

    /// GOOD JOB panel with a NEXT LEVEL gaze button at the bottom (positioned at runtime).
    static GameObject BuildCompletePanel(PrepLevelManager mgr, Camera eye, Material overlay)
    {
        var c = WorldCanvas("Prep_CompletePanel", null, new Vector2(1000, 660), 0.0012f);   // was 0.0009
        c.worldCamera = eye;
        c.sortingOrder = 60;
        c.gameObject.AddComponent<GraphicRaycaster>();
        var bg = Img("BG", c.transform, new Color(0.12f, 0.08f, 0.05f, 0.94f));
        Stretch(bg.rectTransform, 0, 0, 0, 0);
        var ol = bg.gameObject.AddComponent<Outline>(); ol.effectColor = Gold; ol.effectDistance = new Vector2(5, -5);

        var gj = Txt("GoodJob", c.transform, "GOOD JOB!", 120, Gold, TextAlignmentOptions.Center, overlay);
        gj.fontStyle = FontStyles.Bold;
        At(gj.rectTransform, 0, 225, 940, 140);
        var msg = Txt("Msg", c.transform, "Nakahanda na ang lahat ng kailangan para sa Adobo.\nHanda ka nang magluto!", 46, Color.white,
               TextAlignmentOptions.Center, overlay);
        msg.fontStyle = FontStyles.Bold;
        // C7 QA (2026-11-23): the small lines were hard to read → bigger, autosize so longer dish names still fit
        msg.enableAutoSizing = true; msg.fontSizeMin = 36; msg.fontSizeMax = 44;
        At(msg.rectTransform, 0, 75, 980, 170);   // 3 lines at 44 (long dish names wrap)
        var prog = Txt("Progress", c.transform, "<color=#8BE08B>Level 1 [OK]</color>  >>  Level 2: Pagluluto ng Adobo",
               34, new Color(0.9f, 0.84f, 0.74f), TextAlignmentOptions.Center, overlay);
        prog.fontStyle = FontStyles.Bold;
        prog.textWrappingMode = TextWrappingModes.NoWrap;
        prog.enableAutoSizing = true; prog.fontSizeMin = 28; prog.fontSizeMax = 40;
        At(prog.rectTransform, 0, -40, 960, 50);

        // NEXT LEVEL button
        var btnImg = Img("NextLevelButton", c.transform, Gold, true, 0.35f);
        btnImg.raycastTarget = true;
        At(btnImg.rectTransform, 0, -155, 760, 120);
        var fill = Img("Fill", btnImg.transform, new Color(1f, 1f, 1f, 0.45f), false);
        Stretch(fill.rectTransform, 0, 0, 0, 0);
        fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Horizontal; fill.fillAmount = 0f;
        var lbl = Txt("Label", btnImg.transform, "NEXT LEVEL: MAGLUTO NA! >>", 40, new Color(0.15f, 0.08f, 0.03f), TextAlignmentOptions.Center, overlay);
        lbl.fontStyle = FontStyles.Bold;
        lbl.textWrappingMode = TextWrappingModes.NoWrap;
        Stretch(lbl.rectTransform, 10, 0, 10, 0);
        var gb = btnImg.gameObject.AddComponent<GazeButton>();
        gb.gazeTime = 2f;
        gb.fillImage = fill;
        gb.buttonImage = btnImg;
        gb.normalColor = Gold;
        gb.hoverColor = new Color(1f, 0.93f, 0.6f);
        gb.onGaze = new UnityEngine.Events.UnityEvent();
        UnityEventTools.AddPersistentListener(gb.onGaze, mgr.GoNextLevel);

        var hint = Txt("Hint", c.transform, "Tumingin sa button nang 2 segundo, o pindutin ang B", 32,
               new Color(0.85f, 0.78f, 0.68f), TextAlignmentOptions.Center, overlay);
        hint.fontStyle = FontStyles.Bold;
        hint.enableAutoSizing = true; hint.fontSizeMin = 26; hint.fontSizeMax = 32;
        At(hint.rectTransform, 0, -270, 960, 50);
        // The panel spawns 1.5 m in front of the player, often INSIDE the checklist wall when standing at the
        // prep table → the BG/button got hidden and only the overlay text floated over the board. Overlay images too.
        var uiOverlay = AddSafetySystem.UIOverlayMaterial();
        foreach (var img in c.GetComponentsInChildren<Image>(true)) img.material = uiOverlay;
        c.gameObject.SetActive(false);
        return c.gameObject;
    }
}
#endif
