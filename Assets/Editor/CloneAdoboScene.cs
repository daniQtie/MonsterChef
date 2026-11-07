#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.IO;
using TMPro;

public static class CloneAdoboScene
{
    [MenuItem("Tools/Monster Chef/Clone Adobo to Other Scenes")]
    public static void CloneAll()
    {
        string source = "Assets/Scenes/AdoboScene.unity";
        (string path, string recipe, string[] ingredients)[] targets = {
            ("Assets/Scenes/SinigangScene.unity",  "Sinigang",
                new[]{ "Pork","Tomato","Onion","Radish","Kangkong","SinigangMix" }),
            ("Assets/Scenes/KalderetaScene.unity", "Kaldereta",
                new[]{ "Beef","Potato","Carrot","TomatoSauce","LiverSpread","BellPepper" }),
            ("Assets/Scenes/CurryScene.unity",     "Curry",
                new[]{ "Chicken","Potato","Carrot","CurryPowder","CoconutMilk","Garlic" }),
        };

        foreach (var (path, recipe, ingredients) in targets)
        {
            // Copy AdoboScene.unity → target
            File.Copy(source, path, overwrite: true);
            string srcMeta = source + ".meta";
            string dstMeta = path + ".meta";
            if (File.Exists(srcMeta) && !File.Exists(dstMeta))
                File.Copy(srcMeta, dstMeta, overwrite: false);

            AssetDatabase.Refresh();

            // Open the cloned scene and rename recipe-specific bits
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);

            // Title text
            var titleObj = GameObject.Find("TitleText");
            if (titleObj != null)
            {
                var tmp = titleObj.GetComponent<TextMeshProUGUI>();
                if (tmp != null) tmp.text = recipe;
            }

            // Completion text
            var compObj = GameObject.Find("CompletionText");
            if (compObj != null)
            {
                var tmp = compObj.GetComponent<TextMeshProUGUI>();
                if (tmp != null) tmp.text = $"{recipe} Complete!\nWell done, Chef!";
            }

            // Replace ingredients
            var ingredientsRoot = GameObject.Find("Ingredients");
            if (ingredientsRoot != null)
            {
                // Destroy old children
                while (ingredientsRoot.transform.childCount > 0)
                    Object.DestroyImmediate(ingredientsRoot.transform.GetChild(0).gameObject);

                // Spawn new ingredients
                for (int i = 0; i < ingredients.Length; i++)
                {
                    GameObject ing = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    ing.name = ingredients[i];
                    ing.transform.SetParent(ingredientsRoot.transform);
                    ing.transform.position = new Vector3(-1f + i * 0.4f, 0.62f, 1f);
                    ing.transform.localScale = Vector3.one * 0.12f;

                    var interactable = ing.AddComponent<IngredientInteractable>();
                    var so = new SerializedObject(interactable);
                    so.FindProperty("ingredientName").stringValue = ingredients[i];
                    so.ApplyModifiedProperties();

                    var mat = new Material(Shader.Find("Standard"));
                    mat.color = Color.HSVToRGB((float)i / ingredients.Length, 0.7f, 0.9f);
                    ing.GetComponent<Renderer>().material = mat;
                }
            }

            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Clone] ✓ {recipe} scene cloned from Adobo.");
        }

        Debug.Log("[Clone] ✅ DONE — All 3 scenes cloned from Adobo.");
        EditorUtility.DisplayDialog("Clone Complete", "Sinigang, Kaldereta, Curry scenes cloned from Adobo!", "OK");
    }
}
#endif
