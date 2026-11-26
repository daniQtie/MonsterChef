using System.Collections;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// PLUG-AND-PLAY tutorial videos (MainMenu only). Self-installs at runtime, so NO scene editing is needed.
///
/// Ilagay lang ang mga video (mp4, H.264 + AAC) sa  Assets/StreamingAssets/Tutorials/  na may EKSAKTONG pangalang ito:
///     adobo.mp4   sinigang.mp4   kaldereta.mp4   curry.mp4
/// (lowercase ang pangalan; palitan ang <see cref="Keys"/> sa baba kung gusto ng ibang pangalan.)
///
/// Sa MainMenu may "TUTORIAL" gaze button sa ibaba ng view -> pumili ng recipe -> nagpe-play ang video sa isang
/// panel sa harap ng player. Walang video file = lalabas ang mensahe kung saan ilalagay ito (hindi nagka-crash).
/// Gaze button (2 s) o GRAB/B button ang pindot, pareho sa ibang menu buttons.
/// </summary>
public class TutorialVideo : MonoBehaviour
{
    // ====== DITO ANG MGA PANGALAN NG FILE (walang .mp4) ======
    public static readonly string[] Keys   = { "adobo", "sinigang", "kaldereta", "curry" };
    public static readonly string[] Labels = { "ADOBO", "SINIGANG", "KALDERETA", "CURRY" };
    public const string Folder = "Tutorials";          // sa loob ng Assets/StreamingAssets
    public const string Extension = ".mp4";

    const float HudDist = 1.5f;      // >= 1.5 m para komportable sa stereo (tingnan ang CLAUDE.md "HUD depth")
    const float Scale = 0.002f;

    public static string UrlFor(string key) => Application.streamingAssetsPath + "/" + Folder + "/" + key + Extension;

    // ---------------------------------------------------------------------------------------------------------

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded += (s, m) => TryInstall(s);
        TryInstall(SceneManager.GetActiveScene());
    }

    static void TryInstall(Scene s)
    {
        if (s.name != "MainMenu") return;
        if (FindFirstObjectByType<TutorialVideo>() != null) return;
        new GameObject("TutorialVideo").AddComponent<TutorialVideo>();
    }

    // ---------------------------------------------------------------------------------------------------------

    Camera cam;
    Vector3 origin;   // mata ng player sa simula; WORLD-FIXED ang mga panel (kung head-locked, hindi matatamaan ng gaze)
    GameObject launchCanvas, choiceCanvas, playerCanvas;
    VideoPlayer vp;
    RenderTexture rt;
    RawImage screen;
    TextMeshProUGUI status, pauseLabel;
    GameObject menuUI, menuColliders;
    bool menuUIWasOn, menuCollidersWasOn, menuHidden;
    Sprite white;
    Coroutine timeoutRoutine;

    IEnumerator Start()
    {
        yield return null;   // let VRStereoRig / CardboardLensView finish their Awake/Start
        cam = Camera.main;
        if (cam == null) { Debug.LogWarning("[TutorialVideo] no Camera.main"); yield break; }
        origin = cam.transform.position;
        white = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, Texture2D.whiteTexture.width, Texture2D.whiteTexture.height), new Vector2(0.5f, 0.5f));

        BuildLaunch();
        BuildChoice();
        BuildPlayer();
        ShowOnly(launchCanvas);
    }

    void Update()
    {
        // laging nakatago habang bukas ang LENS SETUP (calibration)
        if (launchCanvas != null && launchCanvas.activeSelf && LensCalibration.IsOpen) launchCanvas.SetActive(false);
        else if (launchCanvas != null && !launchCanvas.activeSelf && !LensCalibration.IsOpen && !choiceCanvas.activeSelf && !playerCanvas.activeSelf) launchCanvas.SetActive(true);
    }

    void OnDestroy()
    {
        if (rt != null) { rt.Release(); Destroy(rt); }
    }

    // ------------------------------------------------------------------------------------------ UI building

    GameObject MakeCanvas(string name, Vector2 size, Vector3 localPos)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
        go.transform.SetParent(transform, false);   // ang TutorialVideo GO ay nasa (0,0,0)
        var c = go.GetComponent<Canvas>();
        c.renderMode = RenderMode.WorldSpace;
        c.worldCamera = cam;
        var rt2 = (RectTransform)go.transform;
        rt2.sizeDelta = size;
        rt2.position = origin + localPos;
        rt2.localRotation = Quaternion.identity;
        rt2.localScale = Vector3.one * Scale;
        return go;
    }

    Image MakeImage(Transform parent, string name, Vector2 pos, Vector2 size, Color col, bool raycast = true)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rt2 = (RectTransform)go.transform;
        rt2.anchoredPosition = pos;
        rt2.sizeDelta = size;
        var im = go.GetComponent<Image>();
        im.sprite = white;
        im.color = col;
        im.raycastTarget = raycast;
        return im;
    }

    TextMeshProUGUI MakeText(Transform parent, string text, Vector2 pos, Vector2 size, float fontSize, Color col)
    {
        var go = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var rt2 = (RectTransform)go.transform;
        rt2.anchoredPosition = pos;
        rt2.sizeDelta = size;
        var t = go.GetComponent<TextMeshProUGUI>();
        t.text = text;
        t.fontSize = fontSize;
        t.fontStyle = FontStyles.Bold;
        t.alignment = TextAlignmentOptions.Center;
        t.color = col;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.Normal;
        return t;
    }

    TextMeshProUGUI MakeButton(Transform parent, string label, Vector2 pos, Vector2 size, UnityAction onClick, Color? bg = null)
    {
        var baseCol = bg ?? new Color(0.10f, 0.10f, 0.12f, 0.92f);
        var img = MakeImage(parent, "Btn_" + label, pos, size, baseCol);
        var fill = MakeImage(img.transform, "Fill", Vector2.zero, Vector2.zero, new Color(1f, 0.8f, 0.2f, 0.55f), false);
        var frt = (RectTransform)fill.transform;
        frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one; frt.offsetMin = Vector2.zero; frt.offsetMax = Vector2.zero;
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillAmount = 0f;

        var gb = img.gameObject.AddComponent<GazeButton>();
        gb.gazeTime = 2f;
        gb.fillImage = fill;
        gb.buttonImage = img;
        gb.normalColor = baseCol;
        gb.hoverColor = new Color(0.25f, 0.22f, 0.10f, 0.95f);
        gb.onGaze = new UnityEvent();
        gb.onGaze.AddListener(onClick);

        var txt = MakeText(img.transform, label, Vector2.zero, size, size.y * 0.42f, Color.white);
        var trt = (RectTransform)txt.transform;
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
        return txt;
    }

    void BuildLaunch()
    {
        launchCanvas = MakeCanvas("Tutorial_Launch", new Vector2(520, 90), new Vector3(0f, -0.42f, HudDist));
        MakeButton(launchCanvas.transform, "TUTORIAL (VIDEO)", Vector2.zero, new Vector2(520, 90), OpenChoice, new Color(0.55f, 0.2f, 0.1f, 0.95f));
    }

    void BuildChoice()
    {
        choiceCanvas = MakeCanvas("Tutorial_Choice", new Vector2(900, 330), new Vector3(0f, -0.05f, HudDist));
        var tr = choiceCanvas.transform;
        MakeImage(tr, "BG", Vector2.zero, new Vector2(900, 330), new Color(0.05f, 0.05f, 0.07f, 0.96f), false);
        MakeText(tr, "PUMILI NG TUTORIAL", new Vector2(0, 125), new Vector2(860, 60), 44, new Color(1f, 0.8f, 0.2f));
        for (int i = 0; i < Keys.Length; i++)
        {
            string key = Keys[i];
            float x = (i % 2 == 0) ? -215f : 215f;
            float y = (i < 2) ? 45f : -45f;
            MakeButton(tr, Labels[i], new Vector2(x, y), new Vector2(400, 80), () => Play(key));
        }
        MakeButton(tr, "BALIK", new Vector2(0, -125), new Vector2(300, 60), CloseAll, new Color(0.3f, 0.1f, 0.1f, 0.95f));
    }

    void BuildPlayer()
    {
        playerCanvas = MakeCanvas("Tutorial_Player", new Vector2(960, 640), new Vector3(0f, 0f, HudDist));
        var tr = playerCanvas.transform;
        MakeImage(tr, "BG", Vector2.zero, new Vector2(960, 640), new Color(0f, 0f, 0f, 0.97f), false);

        var go = new GameObject("Screen", typeof(RectTransform), typeof(RawImage));
        go.transform.SetParent(tr, false);
        var srt = (RectTransform)go.transform;
        srt.anchoredPosition = new Vector2(0, 40);
        srt.sizeDelta = new Vector2(960, 540);
        screen = go.GetComponent<RawImage>();
        screen.raycastTarget = false;
        screen.color = Color.black;

        status = MakeText(tr, "", new Vector2(0, 40), new Vector2(880, 300), 38, Color.white);
        pauseLabel = MakeButton(tr, "PAUSE", new Vector2(-170, -285), new Vector2(300, 60), TogglePause);
        MakeButton(tr, "ISARA", new Vector2(170, -285), new Vector2(300, 60), CloseVideoToChoice, new Color(0.3f, 0.1f, 0.1f, 0.95f));

        var vpGO = new GameObject("VideoPlayer");
        vpGO.transform.SetParent(transform, false);
        var src = vpGO.AddComponent<AudioSource>();
        src.playOnAwake = false;
        vp = vpGO.AddComponent<VideoPlayer>();
        vp.playOnAwake = false;
        vp.isLooping = false;
        vp.renderMode = VideoRenderMode.RenderTexture;
        vp.audioOutputMode = VideoAudioOutputMode.AudioSource;
        vp.SetTargetAudioSource(0, src);
        vp.errorReceived += OnVideoError;
        vp.prepareCompleted += OnPrepared;
        vp.loopPointReached += OnFinished;
    }

    // ------------------------------------------------------------------------------------------ flow

    void ShowOnly(GameObject which)
    {
        launchCanvas.SetActive(which == launchCanvas);
        choiceCanvas.SetActive(which == choiceCanvas);
        playerCanvas.SetActive(which == playerCanvas);
    }

    // Itinatago ang MainMenuUI habang bukas ang tutorial: kung hindi, ang RaycastAll ay makakakuha ng
    // mga menu button sa likod ng panel (ang unang GazeButton lang ang hinahanap ng Reticle).
    void HideMenu()
    {
        if (menuHidden) return;
        menuUI = GameObject.Find("MainMenuUI");
        menuColliders = GameObject.Find("_ButtonColliders");
        menuUIWasOn = menuUI != null && menuUI.activeSelf;
        menuCollidersWasOn = menuColliders != null && menuColliders.activeSelf;
        if (menuUI != null) menuUI.SetActive(false);
        if (menuColliders != null) menuColliders.SetActive(false);
        menuHidden = true;
    }

    void RestoreMenu()
    {
        if (!menuHidden) return;
        if (menuUI != null && menuUIWasOn) menuUI.SetActive(true);
        if (menuColliders != null && menuCollidersWasOn) menuColliders.SetActive(true);
        menuHidden = false;
    }

    void OpenChoice()
    {
        HideMenu();
        ShowOnly(choiceCanvas);
    }

    void CloseAll()
    {
        StopVideo();
        RestoreMenu();
        ShowOnly(launchCanvas);
    }

    void CloseVideoToChoice()
    {
        StopVideo();
        ShowOnly(choiceCanvas);
    }

    void StopVideo()
    {
        if (timeoutRoutine != null) { StopCoroutine(timeoutRoutine); timeoutRoutine = null; }
        if (vp != null) vp.Stop();
    }

    void Play(string key)
    {
        ShowOnly(playerCanvas);
        screen.texture = null;
        screen.color = Color.black;
        pauseLabel.text = "PAUSE";

#if UNITY_EDITOR || UNITY_STANDALONE
        string path = Application.streamingAssetsPath + "/" + Folder + "/" + key + Extension;
        if (!File.Exists(path)) { NoVideo(key); return; }
#endif
        status.text = "Naglo-load...";
        if (rt == null)
        {
            rt = new RenderTexture(1280, 720, 0, RenderTextureFormat.ARGB32);
            rt.Create();
        }
        vp.targetTexture = rt;
        vp.source = VideoSource.Url;
        vp.url = UrlFor(key);
        vp.Prepare();
        if (timeoutRoutine != null) StopCoroutine(timeoutRoutine);
        timeoutRoutine = StartCoroutine(PrepareTimeout(key));
    }

    IEnumerator PrepareTimeout(string key)
    {
        yield return new WaitForSeconds(12f);
        if (vp != null && !vp.isPrepared) { vp.Stop(); NoVideo(key); }
        timeoutRoutine = null;
    }

    void OnPrepared(VideoPlayer v)
    {
        if (timeoutRoutine != null) { StopCoroutine(timeoutRoutine); timeoutRoutine = null; }
        status.text = "";
        screen.texture = rt;
        screen.color = Color.white;
        v.Play();
    }

    void OnFinished(VideoPlayer v)
    {
        status.text = "TAPOS NA ANG TUTORIAL\n(ISARA para bumalik, o panoorin ulit)";
        screen.color = new Color(1, 1, 1, 0.25f);
        pauseLabel.text = "ULIT";
    }

    void OnVideoError(VideoPlayer v, string msg)
    {
        Debug.LogWarning("[TutorialVideo] " + msg + " :: " + v.url);
        NoVideo(KeyFromUrl(v.url));
    }

    static string KeyFromUrl(string url)
    {
        if (string.IsNullOrEmpty(url)) return "?";
        return Path.GetFileNameWithoutExtension(url);
    }

    void NoVideo(string key)
    {
        screen.color = Color.black;
        status.text = "MALAPIT NA!\n\nIhahanda pa ang tutorial video na ito.";
        Debug.Log("[TutorialVideo] walang video: Assets/StreamingAssets/" + Folder + "/" + key + Extension);
    }

    void TogglePause()
    {
        if (vp == null) return;
        if (vp.isPlaying) { vp.Pause(); pauseLabel.text = "PLAY"; }
        else if (vp.isPrepared)
        {
            if (pauseLabel.text == "ULIT") { vp.time = 0; status.text = ""; screen.color = Color.white; }
            vp.Play(); pauseLabel.text = "PAUSE";
        }
    }
}
