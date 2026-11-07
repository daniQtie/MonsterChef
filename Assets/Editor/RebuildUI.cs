#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using TMPro;

public static class RebuildUI
{
    [MenuItem("Tools/Monster Chef/Rebuild UI Only (current scene)")]
    public static void Rebuild()
    {
        // Find recipe name from scene
        string sceneName = EditorSceneManager.GetActiveScene().name;
        string recipe = sceneName.Replace("Scene", "").Trim();

        // Destroy existing UI
        Destroy("GameUI");

        // ── Create UI root ──
        GameObject uiRoot = new GameObject("GameUI");
        Canvas canvas = uiRoot.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        uiRoot.AddComponent<CanvasScaler>();
        uiRoot.AddComponent<GraphicRaycaster>();
        uiRoot.transform.position = new Vector3(0, 1.5f, 1.5f);
        uiRoot.transform.localScale = Vector3.one * 0.005f;
        var uiRect = uiRoot.GetComponent<RectTransform>();
        uiRect.sizeDelta = new Vector2(800, 500);

        // Background
        Panel(uiRoot.transform, "Background",
            Vector2.zero, new Vector2(800, 500),
            new Color(0.1f, 0.1f, 0.1f, 0.85f));

        // Title
        var title = Text(uiRoot.transform, "TitleText",
            new Vector2(0, 200), new Vector2(760, 60),
            recipe, 36, Color.yellow);

        // Step counter
        var step = Text(uiRoot.transform, "StepCounter",
            new Vector2(0, 155), new Vector2(760, 40),
            "Step 1 / 7", 22, new Color(0.8f, 0.8f, 0.8f));

        // Instruction
        var instr = Text(uiRoot.transform, "InstructionText",
            new Vector2(0, 50), new Vector2(720, 150),
            "Loading...", 24, Color.white);

        // Feedback (✓/✗)
        var feedback = Text(uiRoot.transform, "FeedbackText",
            new Vector2(0, -50), new Vector2(700, 70),
            "", 32, Color.green);

        // Score (top-right)
        var score = Text(uiRoot.transform, "ScoreText",
            new Vector2(280, 200), new Vector2(220, 40),
            "Score: 100", 24, Color.cyan);
        score.alignment = TextAlignmentOptions.TopRight;

        // Next Step button
        GameObject nextBtn = Button(uiRoot.transform, "NextStepButton",
            new Vector2(0, -150), new Vector2(300, 70),
            ">> Next Step", new Color(0.2f, 0.6f, 0.2f));

        // Completion panel (hidden)
        GameObject completion = Panel(uiRoot.transform, "CompletionPanel",
            Vector2.zero, new Vector2(800, 500),
            new Color(0.05f, 0.3f, 0.05f, 0.95f));
        Text(completion.transform, "CompletionText",
            Vector2.zero, new Vector2(700, 300),
            $"{recipe} Complete!", 38, Color.white);
        completion.SetActive(false);

        // ── Wire RecipeManager ──
        var rm = Object.FindFirstObjectByType<RecipeManager>();
        if (rm != null)
        {
            var so = new SerializedObject(rm);
            so.FindProperty("instructionText").objectReferenceValue = instr;
            so.FindProperty("stepCounterText").objectReferenceValue = step;
            so.FindProperty("recipeTitleText").objectReferenceValue = title;
            so.FindProperty("feedbackText").objectReferenceValue = feedback;
            so.FindProperty("scoreText").objectReferenceValue = score;
            so.FindProperty("nextStepButton").objectReferenceValue = nextBtn;
            so.FindProperty("completionPanel").objectReferenceValue = completion;
            so.ApplyModifiedProperties();

            // Wire Next button onGaze
            var gb = nextBtn.GetComponent<GazeButton>();
            if (gb != null)
            {
                int count = gb.onGaze.GetPersistentEventCount();
                for (int i = count - 1; i >= 0; i--)
                    UnityEditor.Events.UnityEventTools.RemovePersistentListener(gb.onGaze, i);
                UnityEditor.Events.UnityEventTools.AddPersistentListener(gb.onGaze, rm.NextStep);
            }
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());

        Debug.Log("[RebuildUI] ✓ UI rebuilt and wired");
        EditorUtility.DisplayDialog("UI Rebuilt", "GameUI recreated + wired to RecipeManager.", "OK");
    }

    static GameObject Panel(Transform parent, string name, Vector2 pos, Vector2 size, Color color)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.color = color;
        var rt = go.GetComponent<RectTransform>();
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return go;
    }

    static TextMeshProUGUI Text(Transform parent, string name, Vector2 pos, Vector2 size, string text, float size_, Color color)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = size_;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = color;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        var rt = go.GetComponent<RectTransform>();
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return tmp;
    }

    static GameObject Button(Transform parent, string name, Vector2 pos, Vector2 size, string label, Color bg)
    {
        GameObject go = Panel(parent, name, pos, size, bg);
        var img = go.GetComponent<Image>();

        GameObject fillGO = new GameObject("Fill");
        fillGO.transform.SetParent(go.transform, false);
        var fill = fillGO.AddComponent<Image>();
        fill.color = new Color(1, 1, 0, 0.4f);
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Radial360;
        fill.fillAmount = 0;
        var fillRT = fillGO.GetComponent<RectTransform>();
        fillRT.anchorMin = Vector2.zero; fillRT.anchorMax = Vector2.one;
        fillRT.offsetMin = Vector2.zero; fillRT.offsetMax = Vector2.zero;

        Text(go.transform, "Label", Vector2.zero, size - new Vector2(10, 10), label, 22, Color.white);

        var gb = go.AddComponent<GazeButton>();
        var s = new SerializedObject(gb);
        s.FindProperty("fillImage").objectReferenceValue = fill;
        s.FindProperty("buttonImage").objectReferenceValue = img;
        s.ApplyModifiedProperties();

        var col = go.AddComponent<BoxCollider>();
        col.size = new Vector3(size.x, size.y, 1);
        return go;
    }

    static void Destroy(string name)
    {
        var go = GameObject.Find(name);
        if (go != null) Object.DestroyImmediate(go);
    }
}
#endif
