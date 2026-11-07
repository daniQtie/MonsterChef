#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using TMPro;

public static class AddSettingsMenu
{
    [MenuItem("Tools/Monster Chef/Add Settings Menu (current scene)")]
    public static void Add()
    {
        // Find or create UI root
        var uiRoot = GameObject.Find("GameUI");
        if (uiRoot == null)
        {
            uiRoot = GameObject.Find("MainMenuUI");
        }
        if (uiRoot == null)
        {
            EditorUtility.DisplayDialog("Error", "No GameUI/MainMenuUI canvas found in scene.", "OK");
            return;
        }

        // Remove old if exists
        Destroy("SettingsButton");
        Destroy("SettingsPanel");
        Destroy("SettingsManagerGO");

        // ── 1. Gear/Settings Gaze Button (top-left of UI) ──
        GameObject gearBtn = Button(uiRoot.transform, "SettingsButton",
            new Vector2(-340, 215), new Vector2(120, 50),
            "Settings", new Color(0.3f, 0.3f, 0.5f));

        // ── 2. Settings Panel (hidden by default) ──
        GameObject panel = Panel(uiRoot.transform, "SettingsPanel",
            Vector2.zero, new Vector2(600, 480),
            new Color(0.08f, 0.08f, 0.15f, 0.97f));

        Text(panel.transform, "SettingsTitle",
            new Vector2(0, 190), new Vector2(560, 50),
            "SETTINGS", 38, new Color(1f, 0.85f, 0.2f));

        // Sound toggle button
        GameObject soundBtn = Button(panel.transform, "SoundToggle",
            new Vector2(0, 100), new Vector2(380, 65),
            "Sound: ON", new Color(0.15f, 0.4f, 0.6f));
        var soundLabel = soundBtn.transform.Find("Label").GetComponent<TextMeshProUGUI>();

        // Restart button
        GameObject restartBtn = Button(panel.transform, "RestartButton",
            new Vector2(0, 20), new Vector2(380, 65),
            "Restart Recipe", new Color(0.5f, 0.4f, 0.1f));

        // Back to Menu
        GameObject menuBtn = Button(panel.transform, "BackToMenuButton",
            new Vector2(0, -60), new Vector2(380, 65),
            "Back to Menu", new Color(0.2f, 0.5f, 0.2f));

        // Quit
        GameObject quitBtn = Button(panel.transform, "QuitButton",
            new Vector2(0, -140), new Vector2(380, 65),
            "Quit Game", new Color(0.6f, 0.15f, 0.15f));

        // Close (X)
        GameObject closeBtn = Button(panel.transform, "CloseButton",
            new Vector2(0, -210), new Vector2(200, 50),
            "Close", new Color(0.3f, 0.3f, 0.3f));

        panel.SetActive(false);

        // ── 3. SettingsManager GameObject ──
        GameObject smGO = new GameObject("SettingsManagerGO");
        var sm = smGO.AddComponent<SettingsManager>();
        var so = new SerializedObject(sm);
        so.FindProperty("settingsPanel").objectReferenceValue = panel;
        so.FindProperty("soundLabel").objectReferenceValue = soundLabel;
        so.ApplyModifiedProperties();

        // ── 4. Wire all gaze buttons ──
        WireGaze(gearBtn, sm.OpenSettings);
        WireGaze(soundBtn, sm.ToggleSound);
        WireGaze(restartBtn, sm.RestartScene);
        WireGaze(menuBtn, sm.BackToMenu);
        WireGaze(quitBtn, sm.QuitGame);
        WireGaze(closeBtn, sm.CloseSettings);

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());

        Debug.Log("[Settings] ✓ Settings menu added");
        EditorUtility.DisplayDialog("Settings Added",
            "Settings button + panel added.\nGaze on 'Settings' to open.", "OK");
    }

    static void WireGaze(GameObject btn, UnityEngine.Events.UnityAction action)
    {
        var gb = btn.GetComponent<GazeButton>();
        if (gb == null) return;
        int count = gb.onGaze.GetPersistentEventCount();
        for (int i = count - 1; i >= 0; i--)
            UnityEditor.Events.UnityEventTools.RemovePersistentListener(gb.onGaze, i);
        UnityEditor.Events.UnityEventTools.AddPersistentListener(gb.onGaze, action);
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

    static TextMeshProUGUI Text(Transform parent, string name, Vector2 pos, Vector2 size, string text, float fontSize, Color color)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = fontSize;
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
