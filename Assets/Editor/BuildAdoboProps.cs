using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Places + wires the two new Adobo props in AdoboScene:
///   1. A steel ladle (ladle.fbx) that stirs the pot during the Stir step (LadleStirrer).
///   2. The finished plated-adobo dish (adobo_plated.fbx) that, at the Serve step, appears
///      IN THE PLAYER'S HAND and can be set down on a table (AdoboServeToHand).
///
/// Idempotent: removes "StirLadleRig" and "AdoboServeManager" then rebuilds. Auto-fits
/// both source FBX (which come in at arbitrary scales) to sensible in-game sizes.
///
/// Menu: Tools -> Monster Chef -> Build Adobo Props (ladle + finished dish)
/// </summary>
public static class BuildAdoboProps
{
    const string LADLE_FBX = "Assets/Models/ladle.fbx";
    const string ADOBO_FBX = "Assets/Models/adobo_plated.fbx";
    const string SCENE     = "Assets/Scenes/AdoboScene.unity";
    const string LADLE_MAT = "Assets/Models/AdoboTex/LadleSteel_Mat.mat";
    const string ADOBO_MAT = "Assets/Models/AdoboTex/AdoboPlated_Mat.mat";

    const float LADLE_SIZE = 0.18f;   // target longest dimension, meters
    const float ADOBO_SIZE = 0.22f;   // fits on a dinner plate
    // The plated-adobo FBX imports standing on edge; lay it flat.
    static readonly Vector3 ADOBO_EULER = new Vector3(-90f, 0f, 0f);

    [MenuItem("Tools/Monster Chef/Build Adobo Props (ladle + finished dish)")]
    public static void Build()
    {
        var ladleSrc = AssetDatabase.LoadAssetAtPath<GameObject>(LADLE_FBX);
        var adoboSrc = AssetDatabase.LoadAssetAtPath<GameObject>(ADOBO_FBX);
        if (ladleSrc == null) { Debug.LogError($"[BuildAdoboProps] missing {LADLE_FBX}"); return; }
        if (adoboSrc == null) { Debug.LogError($"[BuildAdoboProps] missing {ADOBO_FBX}"); return; }

        EditorSceneManager.OpenScene(SCENE, OpenSceneMode.Single);

        // ── Anchors ───────────────────────────────────────────────────────────
        var pot = GameObject.Find("CookingPot_Active");
        if (pot == null) { Debug.LogError("[BuildAdoboProps] CookingPot_Active not found"); return; }

        var plate = GameObject.Find("deep_porcelain_plate") ?? GameObject.Find("plate");
        if (plate == null) { Debug.LogError("[BuildAdoboProps] no serving plate (deep_porcelain_plate / plate) found"); return; }

        // ── 1. Stir ladle ─────────────────────────────────────────────────────
        var oldRig = GameObject.Find("StirLadleRig");
        if (oldRig != null) Object.DestroyImmediate(oldRig);

        var rig = new GameObject("StirLadleRig");
        var stirrer = rig.AddComponent<LadleStirrer>();
        var ladle = InstantiateFitted(ladleSrc, rig.transform, LADLE_SIZE, "Ladle");
        var ladleMat = AssetDatabase.LoadAssetAtPath<Material>(LADLE_MAT);
        if (ladleMat != null)
            foreach (var r in ladle.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = ladleMat;
        ladle.transform.position = pot.transform.position;   // runtime overrides this
        stirrer.ladle = ladle.transform;

        // Stir over the VISIBLE cooking vessel ("Pan"), not the (empty-burner) drop marker.
        var pan = GameObject.Find("Pan");
        var stirCenter = new GameObject("StirCenter");
        stirCenter.transform.SetParent(rig.transform, true);
        if (pan != null)
        {
            var pr = pan.GetComponentInChildren<Renderer>();
            stirCenter.transform.position = pr != null
                ? new Vector3(pr.bounds.center.x, pr.bounds.max.y, pr.bounds.center.z)
                : pan.transform.position;
        }
        else stirCenter.transform.position = pot.transform.position;
        stirrer.potAnchor = stirCenter.transform;
        ladle.SetActive(false);

        // ── 2. Finished plated adobo on the serving plate ─────────────────────
        var oldMgr = GameObject.Find("AdoboServeManager");
        if (oldMgr != null) Object.DestroyImmediate(oldMgr);

        var mgr = new GameObject("AdoboServeManager");
        var serve = mgr.AddComponent<AdoboServeToHand>();
        var dish = InstantiateFitted(adoboSrc, mgr.transform, ADOBO_SIZE, "PlatedAdobo");

        // The source FBX stands on edge — lay it flat, and use the textured material.
        dish.transform.localEulerAngles = ADOBO_EULER;
        var adoboMat = AssetDatabase.LoadAssetAtPath<Material>(ADOBO_MAT);
        if (adoboMat != null)
            foreach (var r in dish.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = adoboMat;

        // Initial (hidden) rest position on the plate — the dish gets reparented to the hand
        // at the Serve step, so this is only its inactive home.
        var plateR = plate.GetComponentInChildren<Renderer>();
        Vector3 plateTop = plateR != null
            ? new Vector3(plateR.bounds.center.x, plateR.bounds.max.y, plateR.bounds.center.z)
            : plate.transform.position;
        var dishB = CombinedBounds(dish);
        float pivotToBottom = dish.transform.position.y - dishB.min.y;
        dish.transform.position = new Vector3(plateTop.x, plateTop.y + pivotToBottom, plateTop.z);

        serve.platedAdobo = dish;
        serve.hand = Object.FindFirstObjectByType<HandController>();
        serve.grab = Object.FindFirstObjectByType<GrabSystem>();
        var leftEye = GameObject.Find("LeftEye");
        if (leftEye != null) serve.headCamera = leftEye.GetComponent<Camera>();
        dish.SetActive(false);

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        Debug.Log($"[BuildAdoboProps] Done. Ladle at pot {pot.transform.position}; dish on plate '{plate.name}' top {plateTop}.");
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    static GameObject InstantiateFitted(GameObject src, Transform parent, float targetSize, string name)
    {
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(src);
        PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        inst.name = name;
        inst.transform.SetParent(parent, false);
        inst.transform.localPosition = Vector3.zero;
        inst.transform.localRotation = Quaternion.identity;
        inst.transform.localScale = Vector3.one;

        var b = CombinedBounds(inst);
        float biggest = Mathf.Max(b.size.x, b.size.y, b.size.z);
        if (biggest > 1e-5f)
            inst.transform.localScale = Vector3.one * (targetSize / biggest);

        // Strip colliders — these are decorative props.
        foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        return inst;
    }

    static Bounds CombinedBounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one * 0.01f);
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }
}
