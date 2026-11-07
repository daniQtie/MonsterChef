#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class FixAllRecipes
{
    [MenuItem("Tools/Monster Chef/Fix ALL Recipe Bootstrap")]
    public static void FixAll()
    {
        (string path, string recipe)[] map = {
            ("Assets/Scenes/AdoboScene.unity",     "Adobo"),
            ("Assets/Scenes/SinigangScene.unity",  "Sinigang"),
            ("Assets/Scenes/KalderetaScene.unity", "Kaldereta"),
            ("Assets/Scenes/CurryScene.unity",     "Curry"),
        };

        foreach (var (path, recipe) in map)
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);

            var existing = GameObject.Find("RecipeBootstrap");
            if (existing != null) Object.DestroyImmediate(existing);

            var go = new GameObject("RecipeBootstrap");
            var bs = go.AddComponent<SceneRecipeBootstrap>();
            bs.recipeName = recipe;

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Fix] {path} → recipe={recipe}");
        }

        EditorUtility.DisplayDialog("All Recipes Fixed",
            "All 4 cooking scenes now force the correct recipe on load.", "OK");
    }
}
#endif
