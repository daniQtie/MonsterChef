using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

/// <summary>
/// In-game LENS SETUP for the Cardboard lens view (MainMenu only).
///
/// Why: each eye image must sit exactly under its VR-box lens. CardboardLensView converts
/// lensSeparationMM through Screen.dpi, but many Android phones report a rounded "density
/// bucket" dpi, and the box's pupil dial can be anywhere 60–75 mm — so the images can be
/// off-centre → the eyes strain to fuse them and everything (especially text) looks blurry
/// or doubled. This screen lets the player move the two images until the two crosses merge
/// into ONE sharp cross, then saves it (PlayerPrefs) for every scene.
///
/// Open:  automatically the first time (no saved calibration), or HOLD C for 2.5 s in the
///        MainMenu (editor: hold L).
/// Keys:  A / Right = images farther apart · B / Left = closer together
///        stick up/down or Up/Down arrows = move both images up/down
///        C (or Enter / F) = SAVE and close.
/// While open, walking, grabbing and gaze buttons are blocked (<see cref="IsOpen"/>).
/// Drawn on the lens composite camera (screen space, per eye), so nothing in the 3D
/// scene can hide it.
/// </summary>
public class LensCalibration : MonoBehaviour
{
    public static bool IsOpen { get; private set; }

    public float openHoldSeconds = 2.5f;
    public float stepMM = 0.5f;
    public float stepV = 0.01f;

    const int LensLayer = 30;

    CardboardLensView view;
    KeyCode keyA, keyB, keyC;
    float holdC, repeatAt;
    bool autoOpened;
    HoldToWalk walker; bool walkerWasEnabled;
    GrabSystem grab; bool grabHoldWas;
    Transform root;
    Transform[] eyeGroups = new Transform[2];
    TextMeshPro[] infos = new TextMeshPro[2];
    Material lineMat, backMat;

    public static void EnsureFor(CardboardLensView v)
    {
        if (SceneManager.GetActiveScene().name != "MainMenu") return;
        var c = v.GetComponent<LensCalibration>();
        if (c == null) c = v.gameObject.AddComponent<LensCalibration>();
        c.view = v;
    }

    void Awake()
    {
        bool mobile = Application.isMobilePlatform;
        keyA = mobile ? KeyCode.JoystickButton3 : KeyCode.JoystickButton4;
        keyB = KeyCode.JoystickButton0;
        keyC = mobile ? KeyCode.JoystickButton2 : KeyCode.JoystickButton3;
    }

    void OnDisable() { if (IsOpen) Close(false); }

    void Update()
    {
        if (view == null) view = GetComponent<CardboardLensView>();
        if (view == null || !view.isActiveAndEnabled || view.CompositeCamera == null) return;

        if (!IsOpen)
        {
            if (!autoOpened && !CardboardLensView.HasSavedCalibration && Time.timeSinceLevelLoad > 1.5f)
            {
                autoOpened = true;
                Open();
                return;
            }
            bool cHeld = Input.GetKey(keyC) || Input.GetKey(KeyCode.L);
            holdC = cHeld ? holdC + Time.unscaledDeltaTime : 0f;
            if (holdC >= openHoldSeconds) { holdC = 0f; Open(); }
            return;
        }

        // ── adjusting ──
        float sep = view.lensSeparationMM, vo = view.verticalOffset;
        int h = Step(Input.GetKey(keyA) || Input.GetKey(KeyCode.RightArrow), Input.GetKey(keyB) || Input.GetKey(KeyCode.LeftArrow),
                     Input.GetKeyDown(keyA) || Input.GetKeyDown(KeyCode.RightArrow), Input.GetKeyDown(keyB) || Input.GetKeyDown(KeyCode.LeftArrow));
        float axisV = 0f;
        try { axisV = Input.GetAxisRaw("Vertical"); } catch { }
        int v = Step(Input.GetKey(KeyCode.UpArrow) || axisV > 0.5f, Input.GetKey(KeyCode.DownArrow) || axisV < -0.5f,
                     Input.GetKeyDown(KeyCode.UpArrow), Input.GetKeyDown(KeyCode.DownArrow), h != 0);
        if (h != 0 || v != 0) view.ApplyCalibration(sep + h * stepMM, vo + v * stepV);

        if (Input.GetKeyDown(keyC) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.F))
        {
            Close(true);
            return;
        }
        LayoutOverlay();
    }

    // +1 / -1 / 0 with key-repeat (first step on press, then every 0.1 s after 0.4 s held).
    int Step(bool plusHeld, bool minusHeld, bool plusDown, bool minusDown, bool consumed = false)
    {
        if (consumed) return 0;
        if (plusDown) { repeatAt = Time.unscaledTime + 0.4f; return 1; }
        if (minusDown) { repeatAt = Time.unscaledTime + 0.4f; return -1; }
        if ((plusHeld || minusHeld) && Time.unscaledTime >= repeatAt)
        {
            repeatAt = Time.unscaledTime + 0.1f;
            return plusHeld ? 1 : -1;
        }
        return 0;
    }

    void Open()
    {
        IsOpen = true;
        walker = FindFirstObjectByType<HoldToWalk>();
        if (walker) { walkerWasEnabled = walker.enabled; walker.enabled = false; }
        grab = FindFirstObjectByType<GrabSystem>();
        if (grab) { grabHoldWas = grab.serveHoldActive; grab.serveHoldActive = true; }
        BuildOverlay();
        LayoutOverlay();
    }

    void Close(bool save)
    {
        if (save && view != null) view.SaveCalibration();
        if (walker) walker.enabled = walkerWasEnabled;
        if (grab) grab.serveHoldActive = grabHoldWas;
        if (root) Destroy(root.gameObject);
        if (lineMat) Destroy(lineMat);
        if (backMat) Destroy(backMat);
        IsOpen = false;
        holdC = 0f;
    }

    // ───────────────────────── overlay (composite-camera space) ─────────────────────────

    void BuildOverlay()
    {
        var cam = view.CompositeCamera;
        root = new GameObject("LensCalibrationOverlay").transform;
        root.SetParent(cam.transform, false);
        lineMat = view.dividerMaterialTemplate != null ? new Material(view.dividerMaterialTemplate) : null;
        if (lineMat) lineMat.color = new Color(0.35f, 1f, 0.45f);
        backMat = view.dividerMaterialTemplate != null ? new Material(view.dividerMaterialTemplate) : null;
        if (backMat) backMat.color = new Color(0.05f, 0.04f, 0.03f);

        for (int e = 0; e < 2; e++)
        {
            var g = new GameObject(e == 0 ? "Eye_L" : "Eye_R").transform;
            g.SetParent(root, false);
            eyeGroups[e] = g;
            Bar(g, new Vector3(0f, 0f, 0f), new Vector3(0.36f, 0.012f, 1f));    // cross
            Bar(g, new Vector3(0f, 0f, 0f), new Vector3(0.012f, 0.36f, 1f));
            Ring(g, 0.30f, 0.010f);
            Ring(g, 0.62f, 0.008f);

            var t = new GameObject("Info").AddComponent<TextMeshPro>();
            t.gameObject.layer = LensLayer;
            t.transform.SetParent(g, false);
            t.rectTransform.sizeDelta = new Vector2(1.7f, 0.9f);
            t.alignment = TextAlignmentOptions.Center;
            t.fontSize = 0.75f;
            t.fontStyle = FontStyles.Bold;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.color = Color.white;
            t.transform.localPosition = new Vector3(0f, -0.58f, -0.3f);   // below the cross, in front of the eye image
            infos[e] = t;
            var back = Bar(g, new Vector3(0f, -0.58f, -0.2f), new Vector3(1.5f, 0.56f, 1f));   // dark backing for contrast
            back.sharedMaterial = backMat;
        }
    }

    void LayoutOverlay()
    {
        if (root == null) return;
        float c = view.CenterOffset, y = view.verticalOffset;
        float s = Mathf.Max(0.2f, view.HalfSize);
        for (int e = 0; e < 2; e++)
        {
            eyeGroups[e].localPosition = new Vector3(e == 0 ? -c : c, y, 1.6f);
            eyeGroups[e].localScale = Vector3.one * s;
        }
        string txt =
            "<size=130%><color=#FFD45A>LENS SETUP</color></size>\n" +
            "Gawing ISA at malinaw ang krus\n" +
            "A = palayuin   B = paglapitin\n" +
            "Stick taas/baba = itaas/ibaba\n" +
            $"<color=#7CFF8A>C = I-SAVE</color>    ({view.lensSeparationMM:0.0} mm)";
        foreach (var t in infos) if (t) t.text = txt;
    }

    MeshRenderer Bar(Transform parent, Vector3 pos, Vector3 scale)
    {
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(q.GetComponent<Collider>());
        q.layer = LensLayer;
        q.transform.SetParent(parent, false);
        q.transform.localPosition = pos;
        q.transform.localScale = scale;
        var r = q.GetComponent<MeshRenderer>();
        r.sharedMaterial = lineMat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return r;
    }

    void Ring(Transform parent, float radius, float width)
    {
        const int N = 64;
        var verts = new Vector3[N * 2];
        var tris = new int[N * 12];   // both windings → visible regardless of cull mode
        for (int i = 0; i < N; i++)
        {
            float a = i / (float)N * Mathf.PI * 2f;
            var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
            verts[i * 2] = d * (radius - width * 0.5f);
            verts[i * 2 + 1] = d * (radius + width * 0.5f);
            int j = (i + 1) % N;
            int k = i * 12;
            tris[k] = i * 2; tris[k + 1] = j * 2; tris[k + 2] = i * 2 + 1;
            tris[k + 3] = i * 2 + 1; tris[k + 4] = j * 2; tris[k + 5] = j * 2 + 1;
            tris[k + 6] = i * 2; tris[k + 7] = i * 2 + 1; tris[k + 8] = j * 2;
            tris[k + 9] = i * 2 + 1; tris[k + 10] = j * 2 + 1; tris[k + 11] = j * 2;
        }
        var m = new Mesh { vertices = verts, triangles = tris };
        var go = new GameObject("Ring");
        go.layer = LensLayer;
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = m;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = lineMat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }
}
