using UnityEngine;

/// <summary>
/// Google-Cardboard-style lens composite for the custom stereo rig (NOT Unity XR).
///
/// Instead of two raw half-screen viewports, each eye camera renders into a square
/// RenderTexture, and a dedicated orthographic composite camera draws the two textures
/// as barrel-pre-distorted meshes over a black screen — the classic Cardboard look:
///
///   - rounded "lens shaped" image per eye (pre-distortion cancels the headset lens'
///     pincushion, so straight lines look straight through the lens)
///   - each eye image is SQUARE and centered on its lens axis (screen quarter),
///     so it lines up with the physical lenses on any phone aspect ratio
///   - black surround + thin center divider
///   - supersampled RTs (default 1.3x) so the magnified center looks sharper
///
/// Layout is recomputed whenever the screen size changes → responsive on any device.
/// Disable the component to fall back to the old plain split-screen (rects restored).
///
/// NOTE for WebRTC: the streamer uses its own shadow camera + RT, so it keeps working.
/// The old "never set targetTexture on LeftEye" warning assumed nothing else drew to
/// the screen — here the composite camera owns the screen, so it's fine.
/// </summary>
[DefaultExecutionOrder(60)] // after VRStereoRig.Start applies its half-screen rects
public class CardboardLensView : MonoBehaviour
{
    [Header("Eye cameras (auto-found under this rig if empty)")]
    public Camera leftEye;
    public Camera rightEye;

    [Header("Materials (wired by Tools > Monster Chef > Add Cardboard Lens View)")]
    [Tooltip("Unlit/Texture template — instantiated per eye. Must be an ASSET so the shader ships in Android builds.")]
    public Material eyeMaterialTemplate;
    [Tooltip("Unlit/Color template for the center divider line.")]
    public Material dividerMaterialTemplate;

    [Header("Lens distortion (barrel — cancels the headset lens' pincushion)")]
    [Tooltip("Quadratic coefficient. Higher = more rounded/bulged edges.")]
    public float k1 = 0.18f;
    [Tooltip("Quartic coefficient — extra corner pull-in.")]
    public float k2 = 0.02f;

    [Header("Fit / clarity")]
    [Tooltip("Physical distance between the VR box's lens centers, in millimeters. " +
             "The player's RoHS/VRG PRO+ box has an adjustable pupil dial (60-75mm, " +
             "42mm lenses) — set THIS to the same value the dial is on. 64mm = average " +
             "human IPD / Cardboard v2. Used with Screen.dpi to center each eye image " +
             "exactly under its lens on ANY phone size (falls back to screen quarters " +
             "in the editor / when dpi is unknown).")]
    public float lensSeparationMM = 64f;
    [Tooltip("Lens image size multiplier (1 = auto-fit to the lens spacing / screen).")]
    [Range(0.5f, 1.3f)] public float viewScale = 1f;
    [Tooltip("Vertical shift of both eye images (ortho units, 1 = half the screen height). " +
             "Set by the in-game lens calibration when the phone sits off-centre in the tray.")]
    [Range(-0.3f, 0.3f)] public float verticalOffset = 0f;
    [Tooltip("Render-resolution multiplier per eye — higher = sharper through the lens, costs GPU.")]
    [Range(1f, 2f)] public float supersample = 1.5f;

    // ── Saved lens calibration (LensCalibration screen, MainMenu) — applies in every scene ──
    public const string PrefSep = "Lens.SepMM", PrefVOff = "Lens.VOffset";
    public static bool HasSavedCalibration => PlayerPrefs.HasKey(PrefSep);
    public static CardboardLensView Active { get; private set; }
    public float DefaultSeparationMM { get; private set; }
    public float CenterOffset { get; private set; }   // current eye-centre distance from screen centre (ortho units)
    public float HalfSize { get; private set; }       // current eye image half-size (ortho units)
    public Camera CompositeCamera => compCam;
    [Tooltip("MSAA on the eye RTs (1, 2, 4). 2 is a good mobile default.")]
    public int antiAliasing = 2;
    public bool showDivider = true;

    const int LensLayer = 30;              // rarely-used layer just for the lens meshes
    static readonly Rect FullRect = new Rect(0, 0, 1, 1);

    Camera compCam;
    RenderTexture rtL, rtR;
    Transform quadL, quadR, dividerT;
    Material matL, matR, matDiv;
    int lastW, lastH;

    void Awake()
    {
        DefaultSeparationMM = lensSeparationMM;
        if (HasSavedCalibration)
        {
            lensSeparationMM = PlayerPrefs.GetFloat(PrefSep, lensSeparationMM);
            verticalOffset = PlayerPrefs.GetFloat(PrefVOff, verticalOffset);
        }
        if (leftEye == null || rightEye == null)
        {
            foreach (var c in GetComponentsInChildren<Camera>(true))
            {
                if (c.name == "LeftEye") leftEye = c;
                else if (c.name == "RightEye") rightEye = c;
            }
        }
    }

    void OnEnable()
    {
        if (leftEye == null || rightEye == null || eyeMaterialTemplate == null)
        {
            Debug.LogWarning("[CardboardLensView] Missing eye cameras or material template — staying on plain split-screen.");
            enabled = false;
            return;
        }
        Build();
        Active = this;
        LensCalibration.EnsureFor(this);
    }

    void OnDisable() { if (Active == this) Active = null; Teardown(); }

    /// <summary>Live-apply new lens spacing / vertical shift (layout only, RTs are kept).</summary>
    public void ApplyCalibration(float sepMM, float vOffset)
    {
        lensSeparationMM = Mathf.Clamp(sepMM, 50f, 80f);
        verticalOffset = Mathf.Clamp(vOffset, -0.3f, 0.3f);
        if (compCam != null) Layout();
    }

    public void SaveCalibration()
    {
        PlayerPrefs.SetFloat(PrefSep, lensSeparationMM);
        PlayerPrefs.SetFloat(PrefVOff, verticalOffset);
        PlayerPrefs.Save();
    }

    // ─────────────────────────────────────────────────────────────────────

    void Build()
    {
        // Composite camera — parked far below the kitchen so it only ever sees the
        // lens meshes (they live on their own layer anyway).
        var camGO = new GameObject("LensCompositeCam");
        camGO.transform.SetParent(transform, false);
        camGO.transform.position = new Vector3(0f, -500f, 0f);
        compCam = camGO.AddComponent<Camera>();
        compCam.clearFlags = CameraClearFlags.SolidColor;
        compCam.backgroundColor = Color.black;
        compCam.orthographic = true;
        compCam.orthographicSize = 1f;
        compCam.nearClipPlane = 0.01f;
        compCam.farClipPlane = 10f;
        compCam.cullingMask = 1 << LensLayer;
        compCam.depth = 90f;               // draw over everything
        compCam.allowHDR = false;
        compCam.allowMSAA = false;
        compCam.useOcclusionCulling = false;

        matL = Instantiate(eyeMaterialTemplate);
        matR = Instantiate(eyeMaterialTemplate);

        quadL = CreateLensQuad("LensMesh_L", matL);
        quadR = CreateLensQuad("LensMesh_R", matR);

        if (showDivider && dividerMaterialTemplate != null)
        {
            matDiv = Instantiate(dividerMaterialTemplate);
            var div = GameObject.CreatePrimitive(PrimitiveType.Quad);
            div.name = "LensDivider";
            Destroy(div.GetComponent<Collider>());
            div.layer = LensLayer;
            div.transform.SetParent(compCam.transform, false);
            div.GetComponent<MeshRenderer>().sharedMaterial = matDiv;
            dividerT = div.transform;
        }

        RebuildForScreen();
    }

    Transform CreateLensQuad(string name, Material mat)
    {
        var go = new GameObject(name);
        go.layer = LensLayer;
        go.transform.SetParent(compCam.transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = BuildLensMesh();
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        return go.transform;
    }

    /// <summary>
    /// Grid mesh spanning [-1,1]² with barrel pre-distortion, NORMALIZED so the edge
    /// midpoints stay at the full quad size — only the corners round inward and the
    /// center magnifies. (Un-normalized distortion shrank the whole image toward the
    /// middle, which made the lens views read as "masyadong maliit" on the phone.)
    /// </summary>
    Mesh BuildLensMesh()
    {
        const int N = 32;
        var verts = new Vector3[(N + 1) * (N + 1)];
        var uvs = new Vector2[verts.Length];
        var tris = new int[N * N * 6];

        float fEdge = 1f / (1f + k1 + k2);   // raw factor at an edge midpoint (r² = 1)

        for (int y = 0; y <= N; y++)
            for (int x = 0; x <= N; x++)
            {
                float fx = x / (float)N * 2f - 1f;
                float fy = y / (float)N * 2f - 1f;
                float r2 = fx * fx + fy * fy;
                float f = (1f / (1f + k1 * r2 + k2 * r2 * r2)) / fEdge;
                int i = y * (N + 1) + x;
                verts[i] = new Vector3(fx * f, fy * f, 0f);
                uvs[i] = new Vector2(x / (float)N, y / (float)N);
            }

        int t = 0;
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                int i = y * (N + 1) + x;
                tris[t++] = i; tris[t++] = i + N + 1; tris[t++] = i + 1;
                tris[t++] = i + 1; tris[t++] = i + N + 1; tris[t++] = i + N + 2;
            }

        var m = new Mesh { vertices = verts, uv = uvs, triangles = tris };
        m.RecalculateBounds();
        return m;
    }

    /// <summary>(Re)allocate the eye RTs + lay the lens meshes out for the CURRENT screen.</summary>
    void RebuildForScreen()
    {
        lastW = Screen.width;
        lastH = Screen.height;

        // Square RT sized from the smaller of (half width, height), supersampled.
        int side = Mathf.RoundToInt(Mathf.Min(lastH, lastW * 0.5f) * supersample);
        side = Mathf.Clamp(side, 512, 2048);

        ReleaseRT(ref rtL);
        ReleaseRT(ref rtR);
        rtL = MakeRT(side, "LensRT_L");
        rtR = MakeRT(side, "LensRT_R");

        leftEye.targetTexture = rtL;
        rightEye.targetTexture = rtR;
        leftEye.rect = FullRect;    // render into the WHOLE texture (not the old half-screen rect)
        rightEye.rect = FullRect;

        matL.mainTexture = rtL;
        matR.mainTexture = rtR;
        Layout();
    }

    void Layout()
    {
        // Ortho view: half-height = 1, half-width = aspect (in these units, H/2 px = 1).
        // Each eye image is centered under its PHYSICAL lens: lensSeparationMM converted
        // through the device dpi. On desktop/editor (no meaningful dpi) fall back to the
        // screen quarters. Size auto-fits the lens spacing so the two views almost meet
        // at the middle (like the Cardboard SDK) without leaving the screen.
        float aspect = lastW / (float)lastH;

        float centerOffset;                       // lens center distance from screen center
        float dpi = Screen.dpi;
        if (Application.isMobilePlatform && dpi > 50f)
        {
            float halfSepPx = (lensSeparationMM * 0.5f / 25.4f) * dpi;
            centerOffset = halfSepPx / (lastH * 0.5f);
            centerOffset = Mathf.Clamp(centerOffset, 0.35f, aspect - 0.35f);
        }
        else
        {
            // editor / unknown dpi: screen quarters, scaled by the calibration so it can be previewed
            centerOffset = aspect * 0.5f * (lensSeparationMM / Mathf.Max(1f, DefaultSeparationMM));
            centerOffset = Mathf.Clamp(centerOffset, 0.35f, aspect - 0.35f);
        }

        // Half-size: as big as fits between the middle and the outer edge, capped by height.
        float half = Mathf.Min(centerOffset * 0.96f, aspect - centerOffset, 1f - Mathf.Abs(verticalOffset)) * viewScale;
        CenterOffset = centerOffset;
        HalfSize = half;

        quadL.localPosition = new Vector3(-centerOffset, verticalOffset, 2f);
        quadR.localPosition = new Vector3(+centerOffset, verticalOffset, 2f);
        quadL.localScale = Vector3.one * half;
        quadR.localScale = Vector3.one * half;

        if (dividerT != null)
        {
            dividerT.localPosition = new Vector3(0f, 0f, 2.5f);
            dividerT.localScale = new Vector3(0.006f, Mathf.Min(1.6f, half * 1.6f), 1f);
        }
    }

    RenderTexture MakeRT(int side, string name)
    {
        var rt = new RenderTexture(side, side, 24)
        {
            name = name,
            antiAliasing = Mathf.Clamp(antiAliasing, 1, 4),
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
        };
        rt.Create();
        return rt;
    }

    void LateUpdate()
    {
        if (compCam == null) return;

        // Responsive: relayout when the device/window resolution changes.
        if (Screen.width != lastW || Screen.height != lastH) RebuildForScreen();

        // Guard: VRStereoRig.Apply() re-writes the old half-screen rects (OnValidate /
        // Start). With a targetTexture that would squash each eye into half of its own
        // texture, so keep them full.
        if (leftEye.rect != FullRect) leftEye.rect = FullRect;
        if (rightEye.rect != FullRect) rightEye.rect = FullRect;
    }

    void Teardown()
    {
        if (leftEye != null)
        {
            leftEye.targetTexture = null;
            leftEye.rect = new Rect(0f, 0f, 0.5f, 1f);     // back to plain split-screen
        }
        if (rightEye != null)
        {
            rightEye.targetTexture = null;
            rightEye.rect = new Rect(0.5f, 0f, 0.5f, 1f);
        }
        ReleaseRT(ref rtL);
        ReleaseRT(ref rtR);
        if (compCam != null) Destroy(compCam.gameObject);   // meshes + divider are children
        if (matL != null) Destroy(matL);
        if (matR != null) Destroy(matR);
        if (matDiv != null) Destroy(matDiv);
        compCam = null;
    }

    static void ReleaseRT(ref RenderTexture rt)
    {
        if (rt == null) return;
        rt.Release();
        Object.Destroy(rt);
        rt = null;
    }
}
