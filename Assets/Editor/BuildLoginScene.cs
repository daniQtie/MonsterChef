#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using TMPro;
using System.Linq;

public static class BuildLoginScene
{
    const string LOGIN_SCENE = "Assets/Scenes/LoginScene.unity";

    [MenuItem("Tools/Monster Chef/Firebase/Build LoginScene (replaces ProfileScene)")]
    public static void Build()
    {
        // Create new scene
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        // Camera (solid dark background)
        var cam = Object.FindFirstObjectByType<Camera>();
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.04f, 0.02f, 0.05f);
            cam.orthographic = false;
        }

        // ── FirebaseManager + EventSystem ──
        if (Object.FindFirstObjectByType<FirebaseManager>() == null)
        {
            var fm = new GameObject("FirebaseManager");
            fm.AddComponent<FirebaseManager>();
        }
        if (Object.FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
        {
            var es = new GameObject("EventSystem");
            es.AddComponent<UnityEngine.EventSystems.EventSystem>();
            es.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
        }

        // ── Canvas (Screen Space Overlay = portrait 2D) ──
        var canvasGO = new GameObject("LoginCanvas");
        var canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGO.AddComponent<GraphicRaycaster>();

        // Background panel (full screen, dark warm)
        var bg = Panel(canvasGO.transform, "BG",
            Vector2.zero, new Vector2(1080, 1920),
            new Color(0.06f, 0.04f, 0.08f, 1f));
        var bgRT = bg.GetComponent<RectTransform>();
        bgRT.anchorMin = Vector2.zero;
        bgRT.anchorMax = Vector2.one;
        bgRT.offsetMin = Vector2.zero;
        bgRT.offsetMax = Vector2.zero;

        // Top branding area
        var logo = Text(bg.transform, "Logo",
            new Vector2(0, 650), new Vector2(900, 140),
            "🍳", 130, Color.white);

        var title = Text(bg.transform, "Title",
            new Vector2(0, 530), new Vector2(900, 100),
            "MONSTER CHEF", 72, new Color(1f, 0.78f, 0.18f));
        title.fontStyle = FontStyles.Bold;

        var subtitle = Text(bg.transform, "Subtitle",
            new Vector2(0, 440), new Vector2(900, 60),
            "VR Cooking Simulation", 32, new Color(0.7f, 0.7f, 0.7f));

        // Login card
        var card = Panel(bg.transform, "LoginCard",
            new Vector2(0, -40), new Vector2(900, 800),
            new Color(0.12f, 0.10f, 0.16f, 1f));

        Text(card.transform, "CardTitle",
            new Vector2(0, 320), new Vector2(820, 70),
            "Log in", 50, Color.white).fontStyle = FontStyles.Bold;

        Text(card.transform, "CardSubtitle",
            new Vector2(0, 250), new Vector2(820, 50),
            "Enter your registered email & password", 28, new Color(0.65f, 0.65f, 0.65f));

        // Email field
        Text(card.transform, "EmailLabel",
            new Vector2(-380, 150), new Vector2(300, 40),
            "EMAIL", 24, new Color(0.7f, 0.7f, 0.7f)).alignment = TextAlignmentOptions.Left;
        var emailInput = InputField(card.transform, "EmailInput",
            new Vector2(0, 100), new Vector2(820, 90),
            "you@example.com", TMP_InputField.ContentType.EmailAddress);

        // Password field
        Text(card.transform, "PasswordLabel",
            new Vector2(-380, 25), new Vector2(300, 40),
            "PASSWORD", 24, new Color(0.7f, 0.7f, 0.7f)).alignment = TextAlignmentOptions.Left;
        var passwordInput = InputField(card.transform, "PasswordInput",
            new Vector2(0, -25), new Vector2(820, 90),
            "••••••••", TMP_InputField.ContentType.Password);

        // Login button
        var loginBtn = TallButton(card.transform, "LoginButton",
            new Vector2(0, -160), new Vector2(820, 110),
            "LOGIN", new Color(0.95f, 0.78f, 0.18f), Color.black);
        var loginBtnLabel = loginBtn.GetComponentInChildren<TextMeshProUGUI>();

        // Status text (errors / success)
        var status = Text(card.transform, "StatusText",
            new Vector2(0, -270), new Vector2(820, 60),
            "", 26, Color.white);

        // Register link area
        Text(bg.transform, "RegisterHint1",
            new Vector2(0, -510), new Vector2(900, 50),
            "Don't have an account?", 26, new Color(0.7f, 0.7f, 0.7f));

        Text(bg.transform, "RegisterHint2",
            new Vector2(0, -560), new Vector2(900, 50),
            "Register at monsterchef-uep.web.app", 28, new Color(1f, 0.78f, 0.18f));

        Text(bg.transform, "Footer",
            new Vector2(0, -780), new Vector2(900, 50),
            "Powered by Firebase", 22, new Color(0.4f, 0.4f, 0.4f));

        // ── LoginSceneController ──
        var ctrlGO = new GameObject("LoginController");
        var ctrl = ctrlGO.AddComponent<LoginSceneController>();
        var so = new SerializedObject(ctrl);
        so.FindProperty("emailInput").objectReferenceValue = emailInput;
        so.FindProperty("passwordInput").objectReferenceValue = passwordInput;
        so.FindProperty("loginButton").objectReferenceValue = loginBtn.GetComponent<Button>();
        so.FindProperty("buttonLabel").objectReferenceValue = loginBtnLabel;
        so.FindProperty("statusText").objectReferenceValue = status;
        so.ApplyModifiedProperties();

        // ── Save scene ──
        EditorSceneManager.SaveScene(scene, LOGIN_SCENE);

        // ── Replace ProfileScene with LoginScene as first build scene ──
        var scenes = EditorBuildSettings.scenes.ToList();
        scenes.RemoveAll(s => s.path.EndsWith("ProfileScene.unity") || s.path.EndsWith("LoginScene.unity"));
        scenes.Insert(0, new EditorBuildSettingsScene(LOGIN_SCENE, true));
        EditorBuildSettings.scenes = scenes.ToArray();

        // ── Lock orientation to portrait ──
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
        PlayerSettings.allowedAutorotateToPortrait = true;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = false;
        PlayerSettings.allowedAutorotateToLandscapeRight = false;

        Debug.Log("[Login] LoginScene built and set as first build scene");
        EditorUtility.DisplayDialog("LoginScene Ready",
            "LoginScene.unity created.\nSet as first scene in build.\nOrientation locked to portrait.\n\nNote: in-game scenes will revert to landscape via script.", "OK");
    }

    // ── Helpers ──

    static GameObject Panel(Transform parent, string name, Vector2 pos, Vector2 size, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.color = color;
        var rt = go.GetComponent<RectTransform>();
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return go;
    }

    static TextMeshProUGUI Text(Transform parent, string name, Vector2 pos, Vector2 size,
                                 string text, float fontSize, Color color)
    {
        var go = new GameObject(name);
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

    static TMP_InputField InputField(Transform parent, string name, Vector2 pos, Vector2 size,
                                     string placeholder, TMP_InputField.ContentType contentType)
    {
        var go = Panel(parent, name, pos, size, new Color(0.18f, 0.16f, 0.22f, 1f));

        // Outline / border via image color border
        var taGO = new GameObject("Text Area");
        taGO.transform.SetParent(go.transform, false);
        var taRect = taGO.AddComponent<RectTransform>();
        taRect.anchorMin = Vector2.zero;
        taRect.anchorMax = Vector2.one;
        taRect.offsetMin = new Vector2(30, 10);
        taRect.offsetMax = new Vector2(-30, -10);
        taGO.AddComponent<RectMask2D>();

        var phGO = new GameObject("Placeholder");
        phGO.transform.SetParent(taGO.transform, false);
        var phTMP = phGO.AddComponent<TextMeshProUGUI>();
        phTMP.text = placeholder;
        phTMP.fontSize = 36;
        phTMP.color = new Color(0.45f, 0.45f, 0.5f);
        phTMP.alignment = TextAlignmentOptions.MidlineLeft;
        var phRect = phGO.GetComponent<RectTransform>();
        phRect.anchorMin = Vector2.zero; phRect.anchorMax = Vector2.one;
        phRect.offsetMin = Vector2.zero; phRect.offsetMax = Vector2.zero;

        var txtGO = new GameObject("Text");
        txtGO.transform.SetParent(taGO.transform, false);
        var txtTMP = txtGO.AddComponent<TextMeshProUGUI>();
        txtTMP.text = "";
        txtTMP.fontSize = 36;
        txtTMP.color = Color.white;
        txtTMP.alignment = TextAlignmentOptions.MidlineLeft;
        var txtRect = txtGO.GetComponent<RectTransform>();
        txtRect.anchorMin = Vector2.zero; txtRect.anchorMax = Vector2.one;
        txtRect.offsetMin = Vector2.zero; txtRect.offsetMax = Vector2.zero;

        var input = go.AddComponent<TMP_InputField>();
        input.textViewport = taRect;
        input.textComponent = txtTMP;
        input.placeholder = phTMP;
        input.contentType = contentType;
        input.characterLimit = 80;
        return input;
    }

    static GameObject TallButton(Transform parent, string name, Vector2 pos, Vector2 size,
                                 string label, Color bg, Color textColor)
    {
        var go = Panel(parent, name, pos, size, bg);
        var btn = go.AddComponent<Button>();
        btn.targetGraphic = go.GetComponent<Image>();

        var colors = btn.colors;
        colors.normalColor = bg;
        colors.highlightedColor = bg * 1.15f;
        colors.pressedColor = bg * 0.7f;
        colors.disabledColor = bg * 0.5f;
        btn.colors = colors;

        var tmp = Text(go.transform, "Label", Vector2.zero, size - new Vector2(40, 20),
            label, 44, textColor);
        tmp.fontStyle = FontStyles.Bold;
        return go;
    }
}
#endif
