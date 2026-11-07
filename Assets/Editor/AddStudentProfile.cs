#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using TMPro;

public static class AddStudentProfile
{
    [MenuItem("Tools/Monster Chef/Add Student Profile to MainMenu")]
    public static void Add()
    {
        // Open MainMenu if not active
        if (EditorSceneManager.GetActiveScene().name != "MainMenu")
        {
            EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);
        }

        var uiRoot = GameObject.Find("MainMenuUI");
        if (uiRoot == null)
        {
            EditorUtility.DisplayDialog("Error", "MainMenuUI not found in scene.", "OK");
            return;
        }

        // Remove if existing
        Destroy("StudentProfilePanel");
        Destroy("ProfileButton");

        // ── 1. Profile button (top-right corner) ──
        GameObject profileBtn = Button(uiRoot.transform, "ProfileButton",
            new Vector2(340, 280), new Vector2(140, 50),
            "Profile", new Color(0.2f, 0.4f, 0.6f));

        // ── 2. Student Profile Panel ──
        GameObject panel = Panel(uiRoot.transform, "StudentProfilePanel",
            Vector2.zero, new Vector2(700, 550),
            new Color(0.08f, 0.08f, 0.2f, 0.97f));

        Text(panel.transform, "Title",
            new Vector2(0, 230), new Vector2(640, 60),
            "STUDENT PROFILE", 36, new Color(1f, 0.85f, 0.2f));

        // Name label + input
        Text(panel.transform, "NameLabel",
            new Vector2(-180, 140), new Vector2(200, 40),
            "Name:", 24, Color.white);

        TMP_InputField nameInput = CreateInputField(panel.transform, "NameInput",
            new Vector2(120, 140), new Vector2(380, 50),
            "Enter your name");

        // Section label + input
        Text(panel.transform, "SectionLabel",
            new Vector2(-180, 70), new Vector2(200, 40),
            "Section:", 24, Color.white);

        TMP_InputField sectionInput = CreateInputField(panel.transform, "SectionInput",
            new Vector2(120, 70), new Vector2(380, 50),
            "e.g. 11-Bonifacio");

        // Welcome display
        TextMeshProUGUI welcome = Text(panel.transform, "WelcomeText",
            new Vector2(0, 0), new Vector2(640, 40),
            "Welcome, Anonymous", 22, new Color(0.6f, 1f, 0.6f));

        // Save button
        GameObject saveBtn = Button(panel.transform, "SaveProfileButton",
            new Vector2(0, -70), new Vector2(380, 60),
            "Save Profile", new Color(0.2f, 0.6f, 0.2f));

        // Data path display
        TextMeshProUGUI pathText = Text(panel.transform, "DataPathText",
            new Vector2(0, -150), new Vector2(640, 60),
            "Data file path...", 14, new Color(0.7f, 0.7f, 0.7f));

        // Close
        GameObject closeBtn = Button(panel.transform, "CloseProfileButton",
            new Vector2(0, -220), new Vector2(200, 50),
            "Close", new Color(0.3f, 0.3f, 0.3f));

        panel.SetActive(false);

        // ── 3. Attach StudentProfile script ──
        var spGO = GameObject.Find("StudentProfileGO");
        if (spGO == null)
        {
            spGO = new GameObject("StudentProfileGO");
        }
        var sp = spGO.GetComponent<StudentProfile>();
        if (sp == null) sp = spGO.AddComponent<StudentProfile>();

        var so = new SerializedObject(sp);
        so.FindProperty("nameInput").objectReferenceValue = nameInput;
        so.FindProperty("sectionInput").objectReferenceValue = sectionInput;
        so.FindProperty("welcomeText").objectReferenceValue = welcome;
        so.FindProperty("dataPathText").objectReferenceValue = pathText;
        so.ApplyModifiedProperties();

        // ── 4. Wire buttons ──
        // Profile button → show panel
        var gbProfile = profileBtn.GetComponent<GazeButton>();
        ClearListeners(gbProfile);
        UnityEditor.Events.UnityEventTools.AddBoolPersistentListener(
            gbProfile.onGaze, panel.SetActive, true);

        // Save button → SaveProfile
        WireGaze(saveBtn, sp.SaveProfile);

        // Close button → hide panel
        var gbClose = closeBtn.GetComponent<GazeButton>();
        ClearListeners(gbClose);
        UnityEditor.Events.UnityEventTools.AddBoolPersistentListener(
            gbClose.onGaze, panel.SetActive, false);

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());

        Debug.Log("[Profile] Added Student Profile UI to MainMenu");
        EditorUtility.DisplayDialog("Profile Added",
            "Student Profile added to MainMenu.\nGaze 'Profile' to enter name/section.\nData auto-saves to CSV on recipe completion.", "OK");
    }

    static TMP_InputField CreateInputField(Transform parent, string name, Vector2 pos, Vector2 size, string placeholder)
    {
        // Background
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var bgImg = go.AddComponent<Image>();
        bgImg.color = new Color(1, 1, 1, 0.85f);
        var rt = go.GetComponent<RectTransform>();
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        // Text Area child
        GameObject textArea = new GameObject("Text Area");
        textArea.transform.SetParent(go.transform, false);
        var taRect = textArea.AddComponent<RectTransform>();
        taRect.anchorMin = Vector2.zero;
        taRect.anchorMax = Vector2.one;
        taRect.offsetMin = new Vector2(10, 5);
        taRect.offsetMax = new Vector2(-10, -5);
        var taMask = textArea.AddComponent<RectMask2D>();

        // Placeholder
        GameObject ph = new GameObject("Placeholder");
        ph.transform.SetParent(textArea.transform, false);
        var phTMP = ph.AddComponent<TextMeshProUGUI>();
        phTMP.text = placeholder;
        phTMP.fontSize = 22;
        phTMP.color = new Color(0.5f, 0.5f, 0.5f);
        phTMP.alignment = TextAlignmentOptions.Left;
        var phRect = ph.GetComponent<RectTransform>();
        phRect.anchorMin = Vector2.zero; phRect.anchorMax = Vector2.one;
        phRect.offsetMin = Vector2.zero; phRect.offsetMax = Vector2.zero;

        // Actual text
        GameObject txt = new GameObject("Text");
        txt.transform.SetParent(textArea.transform, false);
        var txtTMP = txt.AddComponent<TextMeshProUGUI>();
        txtTMP.text = "";
        txtTMP.fontSize = 22;
        txtTMP.color = Color.black;
        txtTMP.alignment = TextAlignmentOptions.Left;
        var txtRect = txt.GetComponent<RectTransform>();
        txtRect.anchorMin = Vector2.zero; txtRect.anchorMax = Vector2.one;
        txtRect.offsetMin = Vector2.zero; txtRect.offsetMax = Vector2.zero;

        // InputField
        var input = go.AddComponent<TMP_InputField>();
        input.textViewport = taRect;
        input.textComponent = txtTMP;
        input.placeholder = phTMP;
        input.characterLimit = 50;

        return input;
    }

    static void WireGaze(GameObject btn, UnityEngine.Events.UnityAction action)
    {
        var gb = btn.GetComponent<GazeButton>();
        if (gb == null) return;
        ClearListeners(gb);
        UnityEditor.Events.UnityEventTools.AddPersistentListener(gb.onGaze, action);
    }

    static void ClearListeners(GazeButton gb)
    {
        if (gb == null) return;
        int count = gb.onGaze.GetPersistentEventCount();
        for (int i = count - 1; i >= 0; i--)
            UnityEditor.Events.UnityEventTools.RemovePersistentListener(gb.onGaze, i);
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
