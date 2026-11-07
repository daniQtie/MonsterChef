using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>
/// Copies the selected ingredient's custom held pose (useCustomHeldPose + heldLocalPos +
/// heldLocalEuler) onto every OTHER ingredient in the scene that shares the same
/// `ingredientName`. Handy for the multi-instance items (10× Garlic, 7× BayLeaves): tweak one
/// with the editPose gizmo, paste the values back onto it in edit mode, then run this to
/// propagate to all its twins. Singletons (Chicken / SoySauce / Vinegar / Pan) don't need it.
///
/// Menu: Tools -> Monster Chef -> Copy Held Pose To Same-Name Ingredients
/// </summary>
public static class CopyIngredientHeldPose
{
    [MenuItem("Tools/Monster Chef/Copy Held Pose To Same-Name Ingredients")]
    public static void Run()
    {
        var go = Selection.activeGameObject;
        var src = go != null ? go.GetComponent<IngredientInteractable>() : null;
        if (src == null)
        {
            EditorUtility.DisplayDialog("Copy Held Pose",
                "Select an ingredient (a GameObject with an IngredientInteractable) first, " +
                "then run this menu again.", "OK");
            return;
        }

        int changed = 0;
        foreach (var ing in Object.FindObjectsByType<IngredientInteractable>(FindObjectsSortMode.None))
        {
            if (ing == src) continue;
            if (ing.ingredientName != src.ingredientName) continue;
            Undo.RecordObject(ing, "Copy Held Pose");
            ing.useCustomHeldPose = src.useCustomHeldPose;
            ing.heldLocalPos = src.heldLocalPos;
            ing.heldLocalEuler = src.heldLocalEuler;
            EditorUtility.SetDirty(ing);
            changed++;
        }

        if (changed > 0)
        {
            var scene = src.gameObject.scene;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        Debug.Log($"[CopyIngredientHeldPose] Copied '{src.ingredientName}' held pose to {changed} " +
                  $"twin(s). pos={src.heldLocalPos} euler={src.heldLocalEuler} custom={src.useCustomHeldPose}");
        EditorUtility.DisplayDialog("Copy Held Pose",
            $"Copied the '{src.ingredientName}' held pose to {changed} other instance(s) + saved.", "OK");
    }
}
