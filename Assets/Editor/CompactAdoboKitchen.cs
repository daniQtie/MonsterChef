#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>
/// Makes AdoboScene's kitchen smaller so cooking needs little walking, while the prep
/// level (AdoboPrepScene) keeps the large walk-around kitchen.
///
/// The prep builder used to copy AdoboScene; it now copies a snapshot of the LARGE
/// kitchen at <see cref="TEMPLATE"/> (created here once, before compacting).
///
/// Compact layout (room x −3..3, z −0.2..3.5 instead of −3.5..3.5):
///   - south wall / door moved to z = −0.2 (floor, ceiling, side walls shortened)
///   - long east table shortened to z −0.15..3.43; everything on it shifted +1.4 m in z
///     (towards the stove) — guarded by the Layout_Compact marker so it happens once
///   - sink + window above it at z = 1.4 (next to the cutting board)
///   - ceiling lights pulled into the smaller room; player starts at (0.3, 1.0) facing the counter
/// Absolute placements are re-applied every run, so ApplyKitchenTheme / AddSafetySystem call
/// <see cref="ApplyLayout"/> after rebuilding their objects.
/// </summary>
public static class CompactAdoboKitchen
{
    public const string ADOBO = "Assets/Scenes/AdoboScene.unity";
    public const string TEMPLATE = "Assets/Scenes/Templates/AdoboKitchen_Large.unity";
    public const string MARKER = "Layout_Compact";

    const float SOUTH_Z = -0.2f;     // new south wall centre
    const float NORTH_Z = 3.5f;      // unchanged
    const float SHIFT_Z = 1.4f;      // east-table items move towards the stove
    const float SINK_Z = 1.4f;

    [MenuItem("Tools/Monster Chef/Make AdoboScene Compact (less walking)")]
    public static void Menu()
    {
        if (!EditorUtility.DisplayDialog("Compact AdoboScene",
            "Paliliitin ang kusina ng AdoboScene (mas kaunting lakad). Mananatiling malaki ang AdoboPrepScene. Ituloy?",
            "Ituloy", "Cancel")) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Run();
    }

    public static void Run()
    {
        EnsureTemplate();
        var scene = EditorSceneManager.OpenScene(ADOBO, OpenSceneMode.Single);
        ApplyLayout();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[Compact] AdoboScene compact layout applied.");
    }

    public static bool TemplateExists => AssetDatabase.LoadAssetAtPath<SceneAsset>(TEMPLATE) != null;

    /// <summary>Snapshot the LARGE kitchen once (only if AdoboScene isn't compact yet).</summary>
    public static void EnsureTemplate()
    {
        if (TemplateExists) return;
        var s = EditorSceneManager.OpenScene(ADOBO, OpenSceneMode.Single);
        if (GameObject.Find(MARKER) != null)
        {
            Debug.LogError("[Compact] AdoboScene is already compact — cannot create the large template from it.");
            return;
        }
        if (!AssetDatabase.IsValidFolder("Assets/Scenes/Templates")) AssetDatabase.CreateFolder("Assets/Scenes", "Templates");
        AssetDatabase.CopyAsset(ADOBO, TEMPLATE);
        Debug.Log("[Compact] Large kitchen template saved: " + TEMPLATE);
    }

    /// <summary>Applies the compact layout to the currently open AdoboScene. Idempotent.</summary>
    public static void ApplyLayout()
    {
        float depth = NORTH_Z - SOUTH_Z, midZ = (NORTH_Z + SOUTH_Z) / 2f;

        // ── Room shell ──
        Place("RoomRoot/Floor",   new Vector3(0f, -0.05f, midZ), new Vector3(6f, 0.1f, depth));
        Place("RoomRoot/Ceiling", new Vector3(0f, 2.80f, midZ),  new Vector3(6f, 0.1f, depth));
        Place("RoomRoot/Wall_S",  new Vector3(0f, 1.40f, SOUTH_Z), new Vector3(6f, 2.8f, 0.1f));
        Place("RoomRoot/Wall_E",  new Vector3(3f, 1.40f, midZ),  new Vector3(0.1f, 2.8f, depth));
        Place("RoomRoot/Wall_W",  new Vector3(-3f, 1.40f, midZ), new Vector3(0.1f, 2.8f, depth));
        Move("Door_Double", new Vector3(0.02f, -0.01f, SOUTH_Z + 0.08f));
        Move("FurnitureRoot/DoorHandle", new Vector3(0.5f, 1.0f, SOUTH_Z));

        // ── Lights inside the smaller room ──
        Move("RoomRoot/CeilingLight_0", new Vector3(-0.9f, 2.60f, 1.9f));
        Move("RoomRoot/CeilingLight_1", new Vector3(1.6f, 2.60f, 1.0f));
        Move("4 Bulb Grey Light - LRG Tubes", new Vector3(0.56f, 2.50f, 0.45f));

        // ── Long east table: shorter, same side ──
        float t0 = SOUTH_Z + 0.05f, t1 = 3.43f;
        Place("FurnitureRoot/VeggieTable", new Vector3(2.55f, 0.40f, (t0 + t1) / 2f), new Vector3(1.46f, 0.80f, t1 - t0));
        var top = GameObject.Find("Theme_Kitchen/TableTop");
        if (top) { top.transform.position = new Vector3(2.55f, 0.803f, (t0 + t1) / 2f); top.transform.localScale = new Vector3(1.48f, 0.014f, t1 - t0 + 0.02f); }

        // ── Sink + the window above it, beside the cutting area ──
        var sink = GameObject.Find("Safety_Sink");
        if (sink) sink.transform.position = new Vector3(sink.transform.position.x, 0f, SINK_Z);
        var win = GameObject.Find("Theme_Kitchen/Window");   // children were placed around z = −2.1
        if (win) win.transform.position = new Vector3(0f, 0f, SINK_Z + 2.1f);

        // ── Pan: its root pivot sat at (−2.61, 0.97, −1.03) (outside the compact room) while the
        //    visible pan is on the stove. Gaze/grab use the root position, so re-pivot the root
        //    onto the visual (children keep their world pose). Idempotent.
        var pan = GameObject.Find("Pan");
        var panVis = pan ? pan.transform.Find("Cube.003") : null;
        if (panVis && panVis.GetComponent<Renderer>())
        {
            Vector3 c = panVis.GetComponent<Renderer>().bounds.center;
            if ((pan.transform.position - c).sqrMagnitude > 1e-4f)
            {
                var kids = new System.Collections.Generic.List<(Transform t, Vector3 p, Quaternion r)>();
                foreach (Transform k in pan.transform) kids.Add((k, k.position, k.rotation));
                pan.transform.position = c;
                foreach (var k in kids) k.t.SetPositionAndRotation(k.p, k.r);
            }
        }

        // ── One-time moves (relative): east-table items + player start ──
        if (GameObject.Find(MARKER) == null)
        {
            int moved = 0;
            foreach (var r in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (r.name == "Ingredients")
                {
                    foreach (Transform c in r.transform) if (OnEastTable(c.gameObject)) { c.position += Vector3.forward * SHIFT_Z; moved++; }
                }
                else if (OnEastTable(r)) { r.transform.position += Vector3.forward * SHIFT_Z; moved++; }
            }
            var player = GameObject.Find("First Person Controller Minimal");
            if (player) player.transform.SetPositionAndRotation(new Vector3(0.3f, player.transform.position.y, 1.0f), Quaternion.identity);
            new GameObject(MARKER);
            Debug.Log($"[Compact] moved {moved} table objects +{SHIFT_Z} m towards the stove.");
        }
    }

    // Objects sitting on the long east table (by their visual bounds).
    static bool OnEastTable(GameObject go)
    {
        if (go.name.StartsWith("Theme_") || go.name.StartsWith("Safety_") || go.name.StartsWith("Score_")
            || go.name == "FurnitureRoot" || go.name == "RoomRoot" || go.name == "Stove") return false;
        var rends = go.GetComponentsInChildren<Renderer>(true);
        if (rends.Length == 0) return false;
        Bounds b = rends[0].bounds;
        foreach (var r in rends) b.Encapsulate(r.bounds);
        Vector3 c = b.center;
        if (b.size.magnitude < 1e-4f) c = go.transform.position;   // edit-mode zero bounds fallback
        return c.x > 1.85f && c.x < 3.0f && c.y > 0.7f && c.y < 1.4f && c.z > -3.5f && c.z < 2.1f;
    }

    static void Place(string path, Vector3 pos, Vector3 scale)
    {
        var g = GameObject.Find(path);
        if (g == null) { Debug.LogWarning("[Compact] not found: " + path); return; }
        g.transform.position = pos;
        g.transform.localScale = scale;   // parents are unscaled roots
    }

    static void Move(string path, Vector3 pos)
    {
        var g = GameObject.Find(path);
        if (g == null) { Debug.LogWarning("[Compact] not found: " + path); return; }
        g.transform.position = pos;
    }
}
#endif
