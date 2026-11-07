#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class AddReticle
{
    [MenuItem("Tools/Monster Chef/Add Reticle (current scene)")]
    public static void Add()
    {
        var fpc = GameObject.Find("First Person Controller Minimal") ?? GameObject.Find("VRPlayer");
        if (fpc == null) { Debug.LogWarning("No player in scene"); return; }

        var rig = fpc.transform.Find("CameraRig");
        if (rig == null) { Debug.LogWarning("No CameraRig — run Reset Stereo Cameras first"); return; }

        var leftEye = rig.Find("LeftEye")?.GetComponent<Camera>();
        if (leftEye == null) { Debug.LogWarning("No LeftEye"); return; }

        // Destroy old reticle if exists
        var oldRet = GameObject.Find("ReticleCanvas");
        if (oldRet != null) Object.DestroyImmediate(oldRet);

        // ── Create ReticleCanvas as child of CameraRig (visible to both eyes) ──
        var canvasGO = new GameObject("ReticleCanvas");
        canvasGO.transform.SetParent(rig, false);
        canvasGO.transform.localPosition = new Vector3(0, 0, 1.5f);  // 1.5m in front of rig
        canvasGO.transform.localRotation = Quaternion.identity;
        canvasGO.transform.localScale = Vector3.one * 0.005f;  // small in world

        var canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvasGO.AddComponent<CanvasScaler>();
        var rect = canvasGO.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(200, 200);

        // ── Dot (default state — small white dot) ──
        var dotGO = new GameObject("Dot");
        dotGO.transform.SetParent(canvasGO.transform, false);
        var dotImg = dotGO.AddComponent<Image>();
        dotImg.color = new Color(1, 1, 1, 0.9f);
        var dotRT = dotGO.GetComponent<RectTransform>();
        dotRT.anchoredPosition = Vector2.zero;
        dotRT.sizeDelta = new Vector2(14, 14);

        // ── Ring (hover state — cyan ring) ──
        var ringGO = new GameObject("Ring");
        ringGO.transform.SetParent(canvasGO.transform, false);
        var ringImg = ringGO.AddComponent<Image>();
        ringImg.color = new Color(0.3f, 0.95f, 1f, 0.95f);
        ringImg.type = Image.Type.Filled;
        ringImg.fillMethod = Image.FillMethod.Radial360;
        ringImg.fillAmount = 0f;

        // Generate a ring texture (hollow circle) via runtime sprite
        ringImg.sprite = GenerateRingSprite(64, 6);

        var ringRT = ringGO.GetComponent<RectTransform>();
        ringRT.anchoredPosition = Vector2.zero;
        ringRT.sizeDelta = new Vector2(50, 50);
        ringGO.SetActive(false);

        // ── Add Reticle script ──
        var reticle = canvasGO.AddComponent<Reticle>();
        var so = new SerializedObject(reticle);
        so.FindProperty("headCamera").objectReferenceValue = leftEye;
        so.FindProperty("dot").objectReferenceValue = dotImg;
        so.FindProperty("ring").objectReferenceValue = ringImg;
        so.ApplyModifiedProperties();

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());

        Debug.Log("[Reticle] Added — visible to both eyes");
        EditorUtility.DisplayDialog("Reticle Added",
            "Centered dot + cyan ring on hover.\nWorks for both eyes (stereo).", "OK");
    }

    [MenuItem("Tools/Monster Chef/Add Reticle (ALL cooking scenes)")]
    public static void AddAll()
    {
        string[] scenes = {
            "Assets/Scenes/AdoboScene.unity",
            "Assets/Scenes/SinigangScene.unity",
            "Assets/Scenes/KalderetaScene.unity",
            "Assets/Scenes/CurryScene.unity",
        };
        foreach (var p in scenes)
        {
            EditorSceneManager.OpenScene(p, OpenSceneMode.Single);
            Add();
        }
        EditorUtility.DisplayDialog("Done", "Reticle added to all 4 scenes.", "OK");
    }

    /// <summary>
    /// Procedurally generate a hollow ring sprite at runtime.
    /// </summary>
    static Sprite GenerateRingSprite(int size, int thickness)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[size * size];
        float center = size / 2f;
        float outerR = size / 2f - 1f;
        float innerR = outerR - thickness;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - center;
                float dy = y - center;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                bool inRing = dist <= outerR && dist >= innerR;
                pixels[y * size + x] = inRing ? Color.white : Color.clear;
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }
}
#endif
