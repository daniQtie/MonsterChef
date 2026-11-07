using UnityEngine;

/// <summary>
/// Set PlayerPrefs "Recipe" key BEFORE RecipeManager.Start() runs.
/// Runs early via DefaultExecutionOrder.
/// </summary>
[DefaultExecutionOrder(-1000)]
public class SceneRecipeBootstrap : MonoBehaviour
{
    public string recipeName = "Adobo";

    void Awake()
    {
        PlayerPrefs.SetString("Recipe", recipeName);
        PlayerPrefs.Save();
    }
}
