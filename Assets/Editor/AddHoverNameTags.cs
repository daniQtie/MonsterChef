using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using System.Collections.Generic;

/// <summary>
/// Attaches <see cref="HoverNameTag"/> (label-only gaze target) to the non-grabbable
/// fixtures the student should still be able to identify by looking at them — the cooking
/// pot marker and the serving plates — across all four cooking scenes.
///
/// Grabbable items (ingredients, knife, sandok) already carry their own IGazeInteractable
/// with a GazeDisplayName, so they are NOT touched here. Idempotent: re-running just
/// re-affirms the tag + name (never duplicates the component).
///
/// Menu: Tools -> Monster Chef -> Add Hover Name Tags (all cooking scenes)
/// </summary>
public static class AddHoverNameTags
{
    static readonly string[] Scenes =
    {
        "Assets/Scenes/AdoboScene.unity",
        "Assets/Scenes/SinigangScene.unity",
        "Assets/Scenes/KalderetaScene.unity",
        "Assets/Scenes/CurryScene.unity",
    };

    // Exact-name fixtures -> label. (Plates are matched fuzzily below by "plate" substring.)
    static readonly Dictionary<string, string> NamedFixtures = new Dictionary<string, string>
    {
        { "CookingPot_Active", "Pot" },
    };

    [MenuItem("Tools/Monster Chef/Add Hover Name Tags (all cooking scenes)")]
    public static void Run()
    {
        int totalTagged = 0;
        string prevScenePath = SceneManager.GetActiveScene().path;

        foreach (var scenePath in Scenes)
        {
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            int taggedHere = 0;

            foreach (var root in scene.GetRootGameObjects())
                foreach (var tr in root.GetComponentsInChildren<Transform>(true))
                {
                    string label = ResolveLabel(tr.gameObject.name);
                    if (label == null) continue;
                    if (Tag(tr.gameObject, label)) taggedHere++;
                }

            if (taggedHere > 0)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            Debug.Log($"[AddHoverNameTags] {scene.name}: tagged/affirmed {taggedHere} fixture(s).");
            totalTagged += taggedHere;
        }

        if (!string.IsNullOrEmpty(prevScenePath))
            EditorSceneManager.OpenScene(prevScenePath, OpenSceneMode.Single);

        Debug.Log($"[AddHoverNameTags] DONE — {totalTagged} fixture(s) tagged across {Scenes.Length} scenes.");
    }

    /// <summary>Returns the label for a fixture name, or null if it shouldn't be tagged.</summary>
    static string ResolveLabel(string goName)
    {
        if (NamedFixtures.TryGetValue(goName, out var exact)) return exact;
        // Serving plates come in as "deep_porcelain_plate", "plate", etc.
        if (goName.ToLowerInvariant().Contains("plate")) return "Plate";
        return null;
    }

    /// <summary>Ensure the object has a HoverNameTag with the given label. Returns true if changed.</summary>
    static bool Tag(GameObject go, string label)
    {
        var tag = go.GetComponent<HoverNameTag>();
        bool created = false;
        if (tag == null) { tag = go.AddComponent<HoverNameTag>(); created = true; }
        if (tag.displayName != label) { tag.displayName = label; EditorUtility.SetDirty(tag); return true; }
        return created;
    }
}
