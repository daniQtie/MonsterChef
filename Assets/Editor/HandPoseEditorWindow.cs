#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools → Monster Chef → Hand Pose Editor
/// MANUAL hand / finger / thumb / held-item placement, edited live in PLAY mode.
///  1. Play AdoboScene (or AdoboPrepScene) — buttons in the window.
///  2. Pick an item under "Ipahawak" (or grab it normally) → the window edits THAT item's pose.
///  3. Turn on KAMAY / DALIRI / INGREDIENT, move the sliders (or drag the gizmo in the Scene view).
///  4. Saved to Assets/Resources/HandPoseLibrary.asset (kept after Play stops, ships in the APK).
/// "Ibalik sa auto" deletes the entry → back to the automatic grip.
/// </summary>
public class HandPoseEditorWindow : EditorWindow
{
    const string AssetPath = "Assets/Resources/HandPoseLibrary.asset";
    static readonly string[] FingerNames = { "Hinlalaki (thumb)", "Hintuturo (index)", "Hinlalato (middle)", "Palasingsingan (ring)", "Hinliliit (pinky)" };

    HandPoseLibrary lib;
    bool sceneOnly;
    bool itemGizmo = true;
    int grabPick;
    Vector2 scroll;
    double nextRepaint;
    string pendingCaptureKey, lastKey; int pendingCaptureFrame;

    [MenuItem("Tools/Monster Chef/Hand Pose Editor")]
    static void Open() => GetWindow<HandPoseEditorWindow>("Hand Pose Editor").Show();

    void OnEnable()
    {
        SceneView.duringSceneGui += OnSceneGUI;
        EditorApplication.playModeStateChanged += OnPlayMode;
        lib = LoadOrNull();
    }
    void OnDisable()
    {
        SceneView.duringSceneGui -= OnSceneGUI;
        EditorApplication.playModeStateChanged -= OnPlayMode;
    }

    void OnPlayMode(PlayModeStateChange s)
    {
        if (s == PlayModeStateChange.ExitingPlayMode) Save();
    }

    static HandPoseLibrary LoadOrNull() => AssetDatabase.LoadAssetAtPath<HandPoseLibrary>(AssetPath);

    HandPoseLibrary EnsureLib()
    {
        if (lib == null) lib = LoadOrNull();
        if (lib == null)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
            lib = CreateInstance<HandPoseLibrary>();
            AssetDatabase.CreateAsset(lib, AssetPath);
            AssetDatabase.SaveAssets();
        }
        HandPoseLibrary.SetInstance(lib);
        return lib;
    }

    void Save()
    {
        if (lib == null) return;
        EditorUtility.SetDirty(lib);
        AssetDatabase.SaveAssets();
    }

    void Update()
    {
        if (EditorApplication.isPlaying && EditorApplication.timeSinceStartup > nextRepaint)
        {
            nextRepaint = EditorApplication.timeSinceStartup + 0.2;
            Repaint();
        }
        // re-capture the item pose once the auto grip has run a few frames
        if (EditorApplication.isPlaying && pendingCaptureKey != null && Time.frameCount >= pendingCaptureFrame && lib != null)
        {
            var a = FindFirstObjectByType<FirstPersonArms>();
            var x = lib.Find(pendingCaptureKey);
            if (a != null && x != null) { CaptureItem(a, x); x.overrideItem = true; Save(); }
            pendingCaptureKey = null;
        }
    }

    // ─────────────────────────────── GUI ───────────────────────────────
    void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.HelpBox(
            "Manu-manong pag-ayos ng KAMAY, DALIRI/HINLALAKI at pwesto ng INGREDIENT sa kamay.\n" +
            "Gumagana sa Play mode. Naka-save agad sa Assets/Resources/HandPoseLibrary.asset " +
            "(hindi nawawala pag-stop ng Play, kasama sa APK).", MessageType.Info);

        if (!EditorApplication.isPlaying)
        {
            EditorGUILayout.Space();
            if (GUILayout.Button("Play AdoboScene", GUILayout.Height(30))) PlayScene("Assets/Scenes/AdoboScene.unity");
            if (GUILayout.Button("Play AdoboPrepScene", GUILayout.Height(30))) PlayScene("Assets/Scenes/AdoboPrepScene.unity");
            if (GUILayout.Button("Play SinigangScene", GUILayout.Height(30))) PlayScene("Assets/Scenes/SinigangScene.unity");
            ListEntries();
            EditorGUILayout.EndScrollView();
            return;
        }

        var arms = FindFirstObjectByType<FirstPersonArms>();
        var grab = FindFirstObjectByType<GrabSystem>();
        if (arms == null || grab == null)
        {
            EditorGUILayout.HelpBox("Walang FirstPersonArms / GrabSystem sa scene na ito.", MessageType.Warning);
            EditorGUILayout.EndScrollView();
            return;
        }
        EnsureLib();

        GrabPicker(grab);
        EditorGUILayout.Space();

        string key = arms.PoseKey;
        if (key == null)
        {
            EditorGUILayout.HelpBox("Walang hawak ang kanang kamay. Pumili sa \"Ipahawak\" sa itaas.", MessageType.None);
            EditorGUILayout.EndScrollView();
            return;
        }

        string scene = arms.gameObject.scene.name;
        string sceneKey = scene + "/" + key;
        if (key != lastKey) { lastKey = key; sceneOnly = lib.Find(sceneKey) != null; }
        EditorGUILayout.LabelField("Hawak ngayon:", key, EditorStyles.boldLabel);
        bool newSceneOnly = EditorGUILayout.ToggleLeft($"Para lang sa {scene} (hindi sa ibang scene)", sceneOnly);
        if (newSceneOnly != sceneOnly)
        {
            // move the entry between the two keys
            var from = lib.Find(sceneOnly ? sceneKey : key);
            sceneOnly = newSceneOnly;
            if (from != null)
            {
                Undo.RecordObject(lib, "Hand pose scope");
                var to = lib.GetOrAdd(sceneOnly ? sceneKey : key);
                Copy(from, to); lib.entries.Remove(from); Save();
            }
        }
        string editKey = sceneOnly ? sceneKey : key;
        var e = lib.Find(editKey);
        if (e != null && (e.curls == null || e.curls.Length != 5)) e = lib.GetOrAdd(editKey);

        EditorGUI.BeginChangeCheck();
        Undo.RecordObject(lib, "Hand pose");

        // ── HAND ──
        EditorGUILayout.Space();
        bool hOn = Section("KAMAY (posisyon + ikot ng pulso)", e != null && e.overrideHand);
        if (hOn && (e == null || !e.overrideHand)) { e = lib.GetOrAdd(editKey); e.overrideHand = true; e.handPos = Vector3.zero; e.handEuler = Vector3.zero; }
        else if (!hOn && e != null) e.overrideHand = false;
        if (e != null && e.overrideHand)
        {
            e.handPos = SlidersCm(e.handPos, 15f, "Labas/Loob ng palad", "Pinky → Hinlalaki", "Likod → Daliri");
            e.handEuler = SlidersDeg(e.handEuler, "Ikot X (yuko/tingala)", "Ikot Y (kaliwa/kanan)", "Ikot Z (pihit ng pulso)");
            if (GUILayout.Button("Reset kamay sa 0")) { e.handPos = Vector3.zero; e.handEuler = Vector3.zero; }
        }

        // ── FINGERS ──
        EditorGUILayout.Space();
        bool fOn = Section("DALIRI + HINLALAKI", e != null && e.overrideFingers);
        if (fOn && (e == null || !e.overrideFingers))
        {
            e = lib.GetOrAdd(editKey); e.overrideFingers = true;
            for (int i = 0; i < 5; i++) e.curls[i] = arms.LastCurl;
            e.thumbOppose = arms.thumbOppose; e.thumbCurlScale = arms.thumbCurlScale;
        }
        else if (!fOn && e != null) e.overrideFingers = false;
        if (e != null && e.overrideFingers)
        {
            EditorGUILayout.LabelField("0 = bukas, 1 = sarado (kamao)", EditorStyles.miniLabel);
            float all = e.curls.Average();
            float nAll = EditorGUILayout.Slider("LAHAT ng daliri", all, 0f, 1f);
            if (!Mathf.Approximately(nAll, all)) for (int i = 0; i < 5; i++) e.curls[i] = Mathf.Clamp01(e.curls[i] + (nAll - all));
            for (int i = 0; i < 5; i++) e.curls[i] = EditorGUILayout.Slider(FingerNames[i], e.curls[i], 0f, 1f);
            e.thumbOppose = EditorGUILayout.Slider(new GUIContent("Hinlalaki: tawid sa palad (°)", "Gaano kalayo tatawid ang hinlalaki sa ibabaw ng hawak"), e.thumbOppose, -45f, 110f);
            e.thumbCurlScale = EditorGUILayout.Slider(new GUIContent("Hinlalaki: baluktot", "Bahagi ng baluktot ng hinlalaki kumpara sa ibang daliri"), e.thumbCurlScale, 0f, 1.6f);
        }

        // ── ITEM ──
        EditorGUILayout.Space();
        if (arms.PoseIsTool)
        {
            EditorGUILayout.HelpBox("Kutsilyo / sandok: ang pwesto nito ay nakatakda sa hiwa/halo. " +
                                    "Igalaw ang KAMAY at DALIRI sa paligid nito.", MessageType.None);
        }
        else
        {
            bool iOn = Section("INGREDIENT (pwesto sa kamay)", e != null && e.overrideItem);
            if (iOn && (e == null || !e.overrideItem))
            {
                e = lib.GetOrAdd(editKey); e.overrideItem = true;
                CaptureItem(arms, e);
            }
            else if (!iOn && e != null) e.overrideItem = false;
            if (e != null && e.overrideItem)
            {
                e.itemPos = SlidersCm(e.itemPos, 30f, "Labas/Loob ng palad", "Pinky → Hinlalaki", "Likod → Daliri");
                e.itemEuler = SlidersDeg(e.itemEuler, "Ikot X", "Ikot Y", "Ikot Z");
                itemGizmo = EditorGUILayout.ToggleLeft("Gizmo sa Scene view (hilahin/ikutin doon)", itemGizmo);
                if (GUILayout.Button("Kunin ang kasalukuyang pwesto (auto)"))
                {
                    e.overrideItem = false; pendingCaptureKey = editKey; pendingCaptureFrame = Time.frameCount + 3;
                }
            }
        }

        if (EditorGUI.EndChangeCheck()) EditorUtility.SetDirty(lib);

        EditorGUILayout.Space(10);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("I-SAVE", GUILayout.Height(28))) Save();
            if (e != null && GUILayout.Button("Ibalik sa AUTO (burahin)", GUILayout.Height(28)))
            {
                Undo.RecordObject(lib, "Remove hand pose");
                lib.entries.Remove(e); Save();
            }
        }
        if (!sceneOnly && lib.Find(sceneKey) == null && arms.gameObject.scene.name != "")
            EditorGUILayout.LabelField("Tip: ang pose na ito ay para sa LAHAT ng scene na may \"" + key + "\".", EditorStyles.miniLabel);

        ListEntries();
        EditorGUILayout.EndScrollView();
    }

    static bool Section(string title, bool on)
    {
        EditorGUILayout.LabelField("", GUI.skin.horizontalSlider);
        return EditorGUILayout.ToggleLeft(title + (on ? "  — MANUAL" : "  — auto"), on, EditorStyles.boldLabel);
    }

    static Vector3 SlidersCm(Vector3 v, float rangeCm, string x, string y, string z)
    {
        v.x = EditorGUILayout.Slider(x + " (cm)", v.x * 100f, -rangeCm, rangeCm) / 100f;
        v.y = EditorGUILayout.Slider(y + " (cm)", v.y * 100f, -rangeCm, rangeCm) / 100f;
        v.z = EditorGUILayout.Slider(z + " (cm)", v.z * 100f, -rangeCm, rangeCm) / 100f;
        return v;
    }

    static Vector3 SlidersDeg(Vector3 v, string x, string y, string z)
    {
        v.x = EditorGUILayout.Slider(x + " (°)", Wrap(v.x), -180f, 180f);
        v.y = EditorGUILayout.Slider(y + " (°)", Wrap(v.y), -180f, 180f);
        v.z = EditorGUILayout.Slider(z + " (°)", Wrap(v.z), -180f, 180f);
        return v;
    }

    static float Wrap(float a) { a %= 360f; if (a > 180f) a -= 360f; if (a < -180f) a += 360f; return a; }

    static void CaptureItem(FirstPersonArms arms, HandPoseLibrary.Entry e)
    {
        if (arms.PoseItem == null || !arms.TryGetPalmFrame(out Vector3 w, out Quaternion hf)) return;
        Quaternion inv = Quaternion.Inverse(hf);
        e.itemPos = inv * (arms.PoseItem.position - w);
        Vector3 eu = (inv * arms.PoseItem.rotation).eulerAngles;
        e.itemEuler = new Vector3(Wrap(eu.x), Wrap(eu.y), Wrap(eu.z));
    }

    static void Copy(HandPoseLibrary.Entry a, HandPoseLibrary.Entry b)
    {
        b.overrideHand = a.overrideHand; b.handPos = a.handPos; b.handEuler = a.handEuler;
        b.overrideFingers = a.overrideFingers; b.curls = (float[])a.curls.Clone();
        b.thumbOppose = a.thumbOppose; b.thumbCurlScale = a.thumbCurlScale;
        b.overrideItem = a.overrideItem; b.itemPos = a.itemPos; b.itemEuler = a.itemEuler;
    }

    // ── quick grab ──
    void GrabPicker(GrabSystem grab)
    {
        var names = new List<string>();
        var knife = FindFirstObjectByType<KnifeGrabbable>();
        var spoon = FindFirstObjectByType<SpoonGrabbable>();
        if (knife) names.Add("Knife (tool)");
        if (spoon) names.Add("Sandok (tool)");
        var ings = FindObjectsByType<IngredientInteractable>(FindObjectsSortMode.None)
                   .Where(i => i.gameObject.activeInHierarchy && !string.IsNullOrEmpty(i.ingredientName)).ToList();
        names.AddRange(ings.Select(i => i.ingredientName).Distinct().OrderBy(n => n));
        if (names.Count == 0) return;
        using (new EditorGUILayout.HorizontalScope())
        {
            grabPick = Mathf.Clamp(grabPick, 0, names.Count - 1);
            grabPick = EditorGUILayout.Popup("Ipahawak", grabPick, names.ToArray());
            if (GUILayout.Button("Hawakan", GUILayout.Width(80)))
            {
                string n = names[grabPick];
                if (n == "Knife (tool)") grab.ForceGrabKnife(knife);
                else if (n == "Sandok (tool)") grab.ForceGrabSpoon(spoon);
                else
                {
                    // prefer the instance that has cut pieces (chicken/garlic), like the report does
                    var pick = ings.FirstOrDefault(i => i.ingredientName == n && i.GetComponent<SlicedIngredient>() != null)
                               ?? ings.First(i => i.ingredientName == n);
                    grab.ForceGrab(pick);
                }
            }
            if (GUILayout.Button("Bitawan", GUILayout.Width(70))) grab.ForceRelease();
        }
        EditorGUILayout.LabelField("Tip: lumayo muna sa kaldero bago bitawan (baka mabilang na mali).", EditorStyles.miniLabel);
    }

    void ListEntries()
    {
        if (lib == null) lib = LoadOrNull();
        if (lib == null || lib.entries.Count == 0) return;
        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("Mga naka-save na manual pose:", EditorStyles.boldLabel);
        foreach (var x in lib.entries.ToList())
        {
            if (x == null) continue;
            string parts = (x.overrideHand ? "kamay " : "") + (x.overrideFingers ? "daliri " : "") + (x.overrideItem ? "ingredient" : "");
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(x.key, parts == "" ? "(walang naka-on)" : parts);
                if (GUILayout.Button("Burahin", GUILayout.Width(70)))
                {
                    Undo.RecordObject(lib, "Remove hand pose");
                    lib.entries.Remove(x); Save();
                }
            }
        }
    }

    static void PlayScene(string path)
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        EditorApplication.isPlaying = true;
    }

    // ── Scene view gizmo for the held item ──
    void OnSceneGUI(SceneView sv)
    {
        if (!EditorApplication.isPlaying || !itemGizmo || lib == null) return;
        var arms = FindFirstObjectByType<FirstPersonArms>();
        if (arms == null || arms.PoseIsTool || arms.PoseItem == null) return;
        var e = arms.ManualPose;
        if (e == null || !e.overrideItem) return;
        if (!arms.TryGetPalmFrame(out Vector3 w, out Quaternion hf)) return;

        Vector3 p = w + hf * e.itemPos;
        Quaternion r = hf * Quaternion.Euler(e.itemEuler);
        EditorGUI.BeginChangeCheck();
        Vector3 np = Handles.PositionHandle(p, r);
        Quaternion nr = Handles.RotationHandle(r, p);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(lib, "Move held item");
            Quaternion inv = Quaternion.Inverse(hf);
            e.itemPos = inv * (np - w);
            Vector3 eu = (inv * nr).eulerAngles;
            e.itemEuler = new Vector3(Wrap(eu.x), Wrap(eu.y), Wrap(eu.z));
            EditorUtility.SetDirty(lib);
            Repaint();
        }
    }
}
#endif
