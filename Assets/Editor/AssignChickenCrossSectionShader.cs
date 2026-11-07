using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Assigns the MonsterChef/ChickenCrossSection shader to every Chunks-mode
/// SlicedIngredient (the chicken) in all cooking scenes, WITHOUT rebuilding the
/// chunk assembly. Use this instead of "Build Sliced Ingredients" when you only
/// want to (re)wire the carve shader and keep your hand-authored _SlicedChunks
/// position/rotation/scale intact.
///
/// Menu: Tools -> Monster Chef -> Assign Chicken Cross-Section Shader (all cooking scenes)
/// </summary>
public static class AssignChickenCrossSectionShader
{
    const string SHADER_NAME = "MonsterChef/ChickenCrossSection";

    static readonly string[] CookingScenes =
    {
        "Assets/Scenes/AdoboScene.unity",
        "Assets/Scenes/SinigangScene.unity",
        "Assets/Scenes/KalderetaScene.unity",
        "Assets/Scenes/CurryScene.unity",
    };

    [MenuItem("Tools/Monster Chef/Assign Chicken Cross-Section Shader (all cooking scenes)")]
    public static void Assign()
    {
        var shader = Shader.Find(SHADER_NAME);
        if (shader == null)
        {
            EditorUtility.DisplayDialog("Shader missing",
                $"Could not find shader \"{SHADER_NAME}\".\n\nMake sure " +
                "Assets/Shaders/ChickenCrossSection.shader compiled without errors.", "OK");
            return;
        }

        string current = EditorSceneManager.GetActiveScene().path;
        if (!string.IsNullOrEmpty(current) && EditorSceneManager.GetActiveScene().isDirty)
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());

        int assigned = 0;
        foreach (var path in CookingScenes)
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            bool changed = false;

            foreach (var si in Object.FindObjectsByType<SlicedIngredient>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (si.mode != SlicedIngredient.Mode.Chunks) continue;  // chicken only — never garlic/mince

                Undo.RecordObject(si, "Assign cross-section shader");
                si.crossSectionShader = shader;
                if (si.clipRadius <= 0f) si.clipRadius = 0.13f;
                if (si.interiorColor.a <= 0f) si.interiorColor = new Color(0.55f, 0.12f, 0.10f, 1f);
                EditorUtility.SetDirty(si);
                assigned++;
                changed = true;
                Debug.Log($"[AssignChickenCrossSectionShader] {path} -> {si.gameObject.name}: shader assigned " +
                          $"(chunks={si.chunks.Count}, wholeRenderer={(si.wholeRenderer != null)})");
            }

            if (changed)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
        }

        if (!string.IsNullOrEmpty(current))
            EditorSceneManager.OpenScene(current, OpenSceneMode.Single);

        Debug.Log($"[AssignChickenCrossSectionShader] Done. Components updated: {assigned}");
        EditorUtility.DisplayDialog("Cross-Section Shader Assigned",
            $"Assigned to {assigned} chicken SlicedIngredient component(s) across " +
            $"{CookingScenes.Length} cooking scenes.\n\nChunk positions were NOT touched.", "OK");
    }
}
