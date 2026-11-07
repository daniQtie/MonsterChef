using UnityEngine;
using UnityEngine.UI;
using System.Collections;

/// <summary>
/// Lightweight singleton VR comfort vignette. Auto-creates a ScreenSpaceOverlay
/// canvas + a full-screen radial-gradient Image (transparent center, dark edges)
/// the first time something requests it. Spans the whole framebuffer so both
/// halves of the split-screen stereo rig get the same vignette.
///
/// Call <see cref="Pulse"/> for a quick fade-in + fade-out comfort cue (e.g.
/// during a snap turn or a brief rig translation). No textures or sprites need
/// to be authored — the radial gradient is generated procedurally on Awake.
/// </summary>
public class VignetteOverlay : MonoBehaviour
{
    static VignetteOverlay instance;

    public static VignetteOverlay Instance
    {
        get
        {
            if (instance == null)
            {
                var go = new GameObject("VignetteOverlay");
                instance = go.AddComponent<VignetteOverlay>();
                DontDestroyOnLoad(go);
            }
            return instance;
        }
    }

    Image image;
    Coroutine running;

    void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        Build();
    }

    void Build()
    {
        var canvasGO = new GameObject("VignetteCanvas");
        canvasGO.transform.SetParent(transform, false);
        var canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode  = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10000;
        canvasGO.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;

        var imgGO = new GameObject("Vignette");
        imgGO.transform.SetParent(canvas.transform, false);
        image = imgGO.AddComponent<Image>();
        image.raycastTarget = false;
        image.sprite = BuildVignetteSprite();
        image.type   = Image.Type.Simple;
        image.color  = new Color(0f, 0f, 0f, 0f);
        var rt = image.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    static Sprite BuildVignetteSprite()
    {
        const int N = 128;
        var tex = new Texture2D(N, N, TextureFormat.Alpha8, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < N; y++)
        for (int x = 0; x < N; x++)
        {
            float u = (x - N * 0.5f) / (N * 0.5f);
            float v = (y - N * 0.5f) / (N * 0.5f);
            float d = Mathf.Sqrt(u * u + v * v);          // 0 center → ~1.41 corner
            float a = Mathf.SmoothStep(0.55f, 1.05f, d);  // begins fading in at ~55% radius
            tex.SetPixel(x, y, new Color(0f, 0f, 0f, a));
        }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f));
    }

    /// <summary>Fade in to peakAlpha then fade back out, total `duration` seconds (half in, half out).</summary>
    public void Pulse(float duration = 0.25f, float peakAlpha = 0.35f)
    {
        if (running != null) StopCoroutine(running);
        running = StartCoroutine(PulseRoutine(duration, peakAlpha));
    }

    IEnumerator PulseRoutine(float dur, float peak)
    {
        float half = Mathf.Max(0.02f, dur * 0.5f);
        float t = 0f;
        while (t < half) { t += Time.deltaTime; SetAlpha(Mathf.SmoothStep(0f, peak, t / half)); yield return null; }
        t = 0f;
        while (t < half) { t += Time.deltaTime; SetAlpha(Mathf.SmoothStep(peak, 0f, t / half)); yield return null; }
        SetAlpha(0f);
        running = null;
    }

    void SetAlpha(float a)
    {
        if (image == null) return;
        var c = image.color; c.a = a; image.color = c;
    }
}
