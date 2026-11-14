#if UNITY_EDITOR
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using TMPro;

/// <summary>
/// DESIGN ONLY restyle of LoginScene (no logic/backend changes — LoginSceneController
/// and its field references are untouched).
///  - Full-screen kitchen poster background (Assets/UI/Login/LoginBG.jpg), envelope-fit.
///  - Login form moved down over the wooden cabinet area of the poster.
///  - "Frosted glass" card: a pre-blurred copy of the background (LoginBG_Blur.png),
///    masked to a rounded card and aligned to the real background via UIBackdropMatch,
///    plus a dark semi-transparent tint so the text is easy to read.
/// Idempotent: re-running rebuilds the decorative objects only.
/// </summary>
public static class StyleLoginScene
{
    const string SCENE = "Assets/Scenes/LoginScene.unity";
    const string BG_PATH = "Assets/UI/Login/LoginBG.jpg";
    const string BLUR_PATH = "Assets/UI/Login/LoginBG_Blur.png";

    static readonly Color Cream = new Color(0.98f, 0.93f, 0.84f);
    static readonly Color CreamDim = new Color(0.90f, 0.83f, 0.72f);
    static readonly Color Gold = new Color(1f, 0.78f, 0.25f);

    [MenuItem("Tools/Monster Chef/Style LoginScene (kitchen background + blur form)")]
    public static void Run()
    {
        if (!File.Exists(BG_PATH)) { Debug.LogError("[LoginStyle] Missing " + BG_PATH); return; }

        MakeBlur();
        SetSpriteImport(BG_PATH);
        SetSpriteImport(BLUR_PATH);
        var bgSprite = AssetDatabase.LoadAssetAtPath<Sprite>(BG_PATH);
        var blurSprite = AssetDatabase.LoadAssetAtPath<Sprite>(BLUR_PATH);
        var round = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

        var scene = EditorSceneManager.OpenScene(SCENE, OpenSceneMode.Single);
        var canvas = GameObject.Find("LoginCanvas");
        var bg = canvas.transform.Find("BG");
        var card = bg.Find("LoginCard");

        // ── Background photo ──
        bg.GetComponent<Image>().color = Color.black;
        Kill(bg, "BGImage");
        var photo = NewUI("BGImage", bg);
        photo.SetSiblingIndex(0);
        Stretch(photo);
        var photoImg = photo.gameObject.AddComponent<Image>();
        photoImg.sprite = bgSprite;
        photoImg.raycastTarget = false;
        var fit = photo.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fit.aspectRatio = (float)bgSprite.texture.width / bgSprite.texture.height;

        // Old branding is already painted on the poster; hide (not delete).
        foreach (var n in new[] { "Logo", "Title", "Subtitle" })
        { var t = bg.Find(n); if (t) t.gameObject.SetActive(false); }

        // ── Card: bottom of the screen, over the wooden cabinet ──
        var cardRT = (RectTransform)card;
        cardRT.anchorMin = cardRT.anchorMax = new Vector2(0.5f, 0f);
        cardRT.pivot = new Vector2(0.5f, 0f);
        cardRT.anchoredPosition = new Vector2(0, 50);
        cardRT.sizeDelta = new Vector2(940, 820);
        var cardImg = card.GetComponent<Image>();
        cardImg.sprite = round;
        cardImg.type = Image.Type.Sliced;
        cardImg.pixelsPerUnitMultiplier = 0.25f;   // rounder corners
        cardImg.color = Color.white;
        var mask = card.GetComponent<Mask>() ?? card.gameObject.AddComponent<Mask>();
        mask.showMaskGraphic = false;

        // Blurred background, aligned with the real one
        Kill(card, "BlurFrame"); Kill(card, "Tint"); Kill(card, "TopGlow");
        var frame = NewUI("BlurFrame", card);
        frame.SetSiblingIndex(0);
        frame.gameObject.AddComponent<UIBackdropMatch>().target = photo;
        var blur = NewUI("BlurImage", frame);
        Stretch(blur);
        var blurImg = blur.gameObject.AddComponent<Image>();
        blurImg.sprite = blurSprite;
        blurImg.raycastTarget = false;

        // Dark warm tint (opacity) for readability
        var tint = NewUI("Tint", card);
        tint.SetSiblingIndex(1);
        Stretch(tint);
        var tintImg = tint.gameObject.AddComponent<Image>();
        tintImg.color = new Color(0.10f, 0.06f, 0.03f, 0.58f);
        tintImg.raycastTarget = false;

        // Thin gold accent line at the top of the card
        var glow = NewUI("TopGlow", card);
        glow.SetSiblingIndex(2);
        glow.anchorMin = new Vector2(0.1f, 1f); glow.anchorMax = new Vector2(0.9f, 1f);
        glow.pivot = new Vector2(0.5f, 1f);
        glow.anchoredPosition = new Vector2(0, -18); glow.sizeDelta = new Vector2(0, 4);
        var glowImg = glow.gameObject.AddComponent<Image>();
        glowImg.color = new Color(Gold.r, Gold.g, Gold.b, 0.85f);
        glowImg.raycastTarget = false;

        // ── Card contents (positions relative to card centre; card is 820 tall) ──
        // Re-parent the register hints + footer into the card so everything sits on the glass.
        foreach (var n in new[] { "RegisterHint1", "RegisterHint2", "Footer" })
        { var t = bg.Find(n); if (t) t.SetParent(card, false); }

        Txt(card, "CardTitle",     0,  335, 820, 70, 50, Cream, FontStyles.Bold);
        Txt(card, "CardSubtitle",  0,  282, 820, 44, 26, CreamDim, FontStyles.Normal);
        Txt(card, "EmailLabel", -260,  218, 300, 40, 24, Gold, FontStyles.Bold);
        Box(card, "EmailInput",       165, 86, round);
        Txt(card, "PasswordLabel", -260, 95, 300, 40, 24, Gold, FontStyles.Bold);
        Box(card, "PasswordInput",     42, 86, round);

        var btn = card.Find("LoginButton");
        var btnRT = (RectTransform)btn;
        btnRT.anchoredPosition = new Vector2(0, -80); btnRT.sizeDelta = new Vector2(820, 104);
        var btnImg = btn.GetComponent<Image>();
        btnImg.sprite = round; btnImg.type = Image.Type.Sliced; btnImg.pixelsPerUnitMultiplier = 0.35f;
        var shadow = btn.GetComponent<Shadow>() ?? btn.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0, 0, 0, 0.45f); shadow.effectDistance = new Vector2(0, -5);

        Txt(card, "StatusText",    0, -165, 820, 56, 26, Cream, FontStyles.Normal);
        Txt(card, "RegisterHint1", 0, -232, 820, 44, 25, CreamDim, FontStyles.Normal);
        Txt(card, "RegisterHint2", 0, -274, 820, 44, 28, Gold, FontStyles.Bold);
        Txt(card, "Footer",        0, -340, 820, 40, 20, new Color(0.75f, 0.68f, 0.58f, 0.8f), FontStyles.Normal);

        // Labels left-aligned to the input's left edge
        foreach (var n in new[] { "EmailLabel", "PasswordLabel" })
            card.Find(n).GetComponent<TextMeshProUGUI>().alignment = TextAlignmentOptions.Left;

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[LoginStyle] LoginScene restyled (design only).");
    }

    // ── helpers ──

    static void Txt(Transform card, string name, float x, float y, float w, float h,
                    float size, Color col, FontStyles style)
    {
        var t = card.Find(name); if (!t) return;
        var rt = (RectTransform)t;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(x, y); rt.sizeDelta = new Vector2(w, h);
        var tmp = t.GetComponent<TextMeshProUGUI>();
        tmp.fontSize = size; tmp.color = col; tmp.fontStyle = style;
    }

    static void Box(Transform card, string name, float y, float h, Sprite round)
    {
        var t = card.Find(name); if (!t) return;
        var rt = (RectTransform)t;
        rt.anchoredPosition = new Vector2(0, y); rt.sizeDelta = new Vector2(820, h);
        var img = t.GetComponent<Image>();
        img.sprite = round; img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 0.35f;
        img.color = new Color(1f, 0.97f, 0.92f, 0.16f);
        var ol = t.GetComponent<Outline>() ?? t.gameObject.AddComponent<Outline>();
        ol.effectColor = new Color(1f, 0.85f, 0.55f, 0.35f); ol.effectDistance = new Vector2(2, -2);
        var ph = t.Find("Text Area/Placeholder");
        if (ph) ph.GetComponent<TextMeshProUGUI>().color = new Color(0.92f, 0.86f, 0.78f, 0.55f);
        var tx = t.Find("Text Area/Text");
        if (tx) tx.GetComponent<TextMeshProUGUI>().color = Color.white;
    }

    static RectTransform NewUI(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
    }

    static void Kill(Transform parent, string name)
    {
        var t = parent.Find(name);
        if (t) Object.DestroyImmediate(t.gameObject);
    }

    static void SetSpriteImport(string path)
    {
        AssetDatabase.ImportAsset(path);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.mipmapEnabled = false;
        imp.alphaIsTransparency = false;
        imp.wrapMode = TextureWrapMode.Clamp;
        imp.SetPlatformTextureSettings(new TextureImporterPlatformSettings
        {
            name = "Android", overridden = true, maxTextureSize = 1024,
            format = TextureImporterFormat.ASTC_6x6
        });
        imp.SaveAndReimport();
    }

    /// CPU blur: downscale ×1/4, 3-pass box blur, save PNG.
    static void MakeBlur()
    {
        var src = new Texture2D(2, 2);
        src.LoadImage(File.ReadAllBytes(BG_PATH));
        int w = src.width / 4, h = src.height / 4;
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                px[y * w + x] = src.GetPixelBilinear((x + 0.5f) / w, (y + 0.5f) / h);
        for (int pass = 0; pass < 3; pass++) { px = BoxH(px, w, h, 5); px = BoxV(px, w, h, 5); }
        var dst = new Texture2D(w, h, TextureFormat.RGB24, false);
        dst.SetPixels(px); dst.Apply();
        File.WriteAllBytes(BLUR_PATH, dst.EncodeToPNG());
        Object.DestroyImmediate(src); Object.DestroyImmediate(dst);
        AssetDatabase.ImportAsset(BLUR_PATH);
    }

    static Color[] BoxH(Color[] p, int w, int h, int r)
    {
        var o = new Color[p.Length];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Color s = Color.clear; int n = 0;
                for (int k = -r; k <= r; k++) { int xx = Mathf.Clamp(x + k, 0, w - 1); s += p[y * w + xx]; n++; }
                o[y * w + x] = s / n;
            }
        return o;
    }

    static Color[] BoxV(Color[] p, int w, int h, int r)
    {
        var o = new Color[p.Length];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Color s = Color.clear; int n = 0;
                for (int k = -r; k <= r; k++) { int yy = Mathf.Clamp(y + k, 0, h - 1); s += p[yy * w + x]; n++; }
                o[y * w + x] = s / n;
            }
        return o;
    }
}
#endif
