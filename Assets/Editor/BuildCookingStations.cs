using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Wires the interactive cooking stations into a cooking scene.
/// Phase 1 = Cutting: a board "slot" where ingredients land, a slice/guide label,
/// and the KitchenKnife made grabbable (KnifeGrabbable).
/// Idempotent: rebuilds the "CuttingStation" object from scratch each run.
/// Menu: Tools -> Monster Chef -> Build Cooking Stations (current scene)
/// </summary>
public static class BuildCookingStations
{
    [MenuItem("Tools/Monster Chef/Build Cooking Stations (current scene)")]
    public static void Apply()
    {
        var board = GameObject.Find("CuttingBoard_low_J") ?? GameObject.Find("CuttingBoard");
        if (board == null)
        {
            Debug.LogError("[BuildCookingStations] No cutting board found (CuttingBoard_low_J).");
            return;
        }

        // Make the knife grabbable.
        var knife = GameObject.Find("KitchenKnife");
        if (knife == null)
            Debug.LogWarning("[BuildCookingStations] KitchenKnife not found — knife grab will be unavailable.");
        else if (knife.GetComponent<KnifeGrabbable>() == null)
            knife.AddComponent<KnifeGrabbable>();

        // World-space top-centre of the board.
        Bounds b = GetWorldBounds(board);
        Vector3 top = new Vector3(b.center.x, b.max.y, b.center.z);

        // Idempotent: remove a previous station.
        var existing = GameObject.Find("CuttingStation");
        if (existing != null) Object.DestroyImmediate(existing);

        // Station root = the gaze target while chopping.
        var stationGO = new GameObject("CuttingStation");
        stationGO.transform.position = top + Vector3.up * 0.05f;
        var cs = stationGO.AddComponent<CuttingStation>();

        // Board slot — where ingredients fly to and cubes spawn.
        var slot = new GameObject("BoardSlot");
        slot.transform.SetParent(stationGO.transform, true);
        slot.transform.position = top + Vector3.up * 0.04f;

        // Guide / slice-counter label (billboarded).
        var labelGO = new GameObject("SliceCounter");
        labelGO.transform.SetParent(stationGO.transform, true);
        labelGO.transform.position = top + Vector3.up * 0.32f;
        var tm = labelGO.AddComponent<TextMesh>();
        tm.text = "";
        tm.fontSize = 48;
        tm.characterSize = 0.02f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = Color.white;
        tm.fontStyle = FontStyle.Bold;
        labelGO.AddComponent<FaceCamera>();

        cs.boardSlot = slot.transform;
        cs.counterLabel = tm;

        // ── Stir + Cook stations (anchored above the pot) ──────────────────
        var pot = GameObject.Find("CookingPot_Active");
        if (pot != null)
        {
            // Stir station + guide label
            var existingStir = GameObject.Find("StirStation");
            if (existingStir != null) Object.DestroyImmediate(existingStir);
            var stirGO = new GameObject("StirStation");
            stirGO.transform.position = pot.transform.position + Vector3.up * 0.35f;
            var stir = stirGO.AddComponent<StirStation>();
            stir.guideLabel = MakeWorldLabel(stirGO.transform, "", offsetY: 0f);

            // Cook timer + guide label
            var existingCook = GameObject.Find("CookTimer");
            if (existingCook != null) Object.DestroyImmediate(existingCook);
            var cookGO = new GameObject("CookTimer");
            cookGO.transform.position = pot.transform.position + Vector3.up * 0.55f;
            var cook = cookGO.AddComponent<CookTimer>();
            cook.guideLabel = MakeWorldLabel(cookGO.transform, "", offsetY: 0f);
        }
        else Debug.LogWarning("[BuildCookingStations] CookingPot_Active not found — Stir/Cook stations skipped.");

        EditorUtility.SetDirty(stationGO);
        if (knife != null) EditorUtility.SetDirty(knife);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        Debug.Log($"[BuildCookingStations] CuttingStation + BoardSlot at {top}. Knife grabbable={(knife != null)}. Stir + Cook stations placed near pot. Scene saved.");
    }

    static TextMesh MakeWorldLabel(Transform parent, string text, float offsetY = 0f)
    {
        var go = new GameObject("Label");
        go.transform.SetParent(parent, true);
        go.transform.localPosition = new Vector3(0, offsetY, 0);
        var tm = go.AddComponent<TextMesh>();
        tm.text = text;
        tm.fontSize = 48;
        tm.characterSize = 0.02f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = Color.white;
        tm.fontStyle = FontStyle.Bold;
        go.AddComponent<FaceCamera>();
        return tm;
    }

    static Bounds GetWorldBounds(GameObject go)
    {
        var rends = go.GetComponentsInChildren<Renderer>();
        if (rends.Length == 0) return new Bounds(go.transform.position, Vector3.one * 0.3f);
        Bounds bb = rends[0].bounds;
        for (int i = 1; i < rends.Length; i++) bb.Encapsulate(rends[i].bounds);
        return bb;
    }
}
