using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;

/// <summary>
/// Kitchen safety for the Adobo cooking level (NC II "Follow workplace safety and hygiene
/// procedures"). Not a guided step: the rules are taught in the prep-scene Safety Briefing,
/// and here the player is checked on whether they REMEMBER them.
///   - Wash hands at the sink (ACTION/C) before the first chop   → else −10
///   - Don't leave the stove while it is simmering (Cook step)   → else −5 (once)
///   - Turn the gas knob OFF (ACTION/C) after cooking, before serving → else −10 at completion
/// Plus contextual reminders (knife, raw chicken, fire on). Penalties go through
/// RecipeManager.ApplySafetyPenalty so they count in score + errors like any other mistake.
/// </summary>
public class SafetyMonitor : MonoBehaviour
{
    public static SafetyMonitor Instance { get; private set; }

    [Header("Scene refs")]
    public Transform stoveCenter;          // CookingPot_Active (drop marker on the burner)
    public GameObject flame;               // StoveFlame (particles + light)
    public Transform knobRotator;          // gas knob mesh (turns 90° when off)
    public Renderer knobIndicator;         // red when gas on, grey when off
    public ParticleSystem sinkWater;
    [Tooltip("Top surface of the basin (Safety_Sink/BasinInside) — turns water-coloured while washing.")]
    public Renderer sinkBasin;

    [Header("Hand-washing animation")]
    public float washSeconds = 3.0f;
    public Color waterColor = new Color(0.32f, 0.60f, 0.86f);

    [Header("HUD pop-up")]
    public GameObject popupRoot;
    public TextMeshProUGUI popupTitle;
    public TextMeshProUGUI popupText;
    public UnityEngine.UI.Image popupBorder;
    public float popupSeconds = 4f;

    [Header("Penalties")]
    public int noWashPenalty = 10;
    public int leaveStovePenalty = 5;
    public int gasOnPenalty = 10;
    public float leaveDistance = 3.0f;
    [Tooltip("Seconds the player must stay away (continuously) before the leave-stove penalty.")]
    public float awayGrace = 2.0f;
    float awayTimer;

    static readonly Color Warn = new Color(1f, 0.55f, 0.15f);
    static readonly Color Bad  = new Color(1f, 0.35f, 0.30f);
    static readonly Color Good = new Color(0.55f, 0.90f, 0.55f);

    RecipeManager rm;
    GrabSystem grab;
    Camera cam;
    bool ignited, gasOn, cookSeen, cookDone, handsWashed;
    bool chopPenalized, leavePenalized, knifeTip, chickenTip, wasHoldingKnife;
    readonly Queue<(string title, string body, Color col)> queue = new Queue<(string, string, Color)>();
    float popupUntil;
    Material indicatorMat;

    public bool GasOn => gasOn;
    public bool HandsWashed => handsWashed;

    void Awake()
    {
        Instance = this;
        if (popupRoot) popupRoot.SetActive(false);
        if (flame) flame.SetActive(false);   // stove starts OFF
        if (knobIndicator) indicatorMat = knobIndicator.material;
        SetIndicator(false);
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    void Start()
    {
        rm = FindFirstObjectByType<RecipeManager>();
        grab = FindFirstObjectByType<GrabSystem>();
        cam = grab != null ? grab.headCamera : Camera.main;
    }

    void Update()
    {
        UpdatePopup();
        if (rm == null || grab == null || rm.StepCount == 0) return;   // recipe not loaded yet
        var type = rm.CurrentStepType;

        // Stove lights when the cooking part starts (after the cutting steps).
        if (!ignited && type != RecipeManager.StepType.Cut)
        {
            ignited = gasOn = true;
            if (flame) flame.SetActive(true);
            SetIndicator(true);
            Popup("NAKASINDI NA ANG KALAN", "Huwag iwanan habang nagluluto.\nIlayo ang basahan, papel at plastik sa apoy.", Warn);
        }

        if (type == RecipeManager.StepType.Cook) cookSeen = true;
        if (!cookDone && ((cookSeen && type != RecipeManager.StepType.Cook) || rm.IsServeStep)) cookDone = true;

        // Don't leave the stove while simmering.
        if (type == RecipeManager.StepType.Cook && gasOn && !leavePenalized && stoveCenter != null && cam != null)
        {
            Vector3 d = cam.transform.position - stoveCenter.position; d.y = 0f;
            awayTimer = d.magnitude > leaveDistance ? awayTimer + Time.deltaTime : 0f;
            if (awayTimer >= awayGrace)
            {
                leavePenalized = true;
                rm.ApplySafetyPenalty(leaveStovePenalty, "Iniwan ang niluluto");
                Popup($"HUWAG IWAN ANG NILULUTO!  (-{leaveStovePenalty})", "Bumalik sa kalan habang nakasindi ang apoy.", Bad);
            }
        }

        // Contextual reminders.
        if (grab.HoldingKnife && !wasHoldingKnife && !knifeTip)
        {
            knifeTip = true;
            Popup("INGAT SA KUTSILYO", "Ihiwa palayo sa katawan, sa cutting board lang.\nHuwag saluhin kapag nahulog.", Warn);
        }
        wasHoldingKnife = grab.HoldingKnife;
        if (!chickenTip && grab.HeldIngredientName == "Chicken" && type == RecipeManager.StepType.Cut)
        {
            chickenTip = true;
            Popup("HILAW NA MANOK", "Huwag ipagdikit sa lutong pagkain.\nMaghugas ng kamay bago at pagkatapos humawak.", Warn);
        }

        // ACTION (C) on a sink / gas knob.
        // While a knife / sandok is held, C belongs to chop / stir — never to the sink or gas knob
        // (the knob sits right in front of the pan, so starting to stir used to also "use" it and
        // pop "HINDI PA TAPOS ANG LUTO"). Holding an ingredient, C is a pour → only the sink still
        // answers (with its "BITAWAN MUNA ANG HAWAK" reminder).
        if (cam != null && grab.ActionButtonPressed() && !grab.HoldingKnife && !grab.HoldingSpoon)
        {
            var st = SafetyStation.InView(cam.transform.position, cam.transform.forward);
            if (st != null && !(grab.IsHoldingAnything && st.kind == SafetyStation.Kind.GasKnob)) Use(st);
        }
    }

    void Use(SafetyStation st)
    {
        if (st.kind == SafetyStation.Kind.Sink)
        {
            if (washing) return;
            if (grab.IsHoldingAnything) { Popup("BITAWAN MUNA ANG HAWAK", "Hindi makakapaghugas habang may hawak.", Warn); return; }
            StartCoroutine(WashRoutine(st));
        }
        else
        {
            if (!gasOn) { Popup("PATAY NA ANG GAS", "Walang nakasinding apoy.", Good); return; }
            if (!cookDone) { Popup("HINDI PA TAPOS ANG LUTO", "Hintayin munang maluto bago patayin ang gas.", Warn); return; }
            TurnGasOff();
            Popup("TAMA! PINATAY ANG GAS", "Ligtas ang kusina. Ugaliing i-check ang gas pagkatapos magluto.", Good);
        }
    }

    // ── Hand-washing: camera moves in front of the sink, both hands dip into the basin and
    //    rub together, water runs, and the basin fills with water colour. ──

    bool washing;
    float camW;                     // 0..1 camera blend into the wash POV (applied in LateUpdate)
    Vector3 povPos, rigFreeLocalPos;
    Quaternion povRot;
    Transform rig;
    FirstPersonArms arms;
    Material basinMat;
    Color basinOrigColor;
    float basinOrigGloss;

    public bool IsWashing => washing;

    IEnumerator WashRoutine(SafetyStation st)
    {
        washing = true;
        if (rig == null) { var ht = FindFirstObjectByType<HeadTracking>(); rig = ht != null ? ht.transform : (cam != null ? cam.transform.parent : null); }
        if (arms == null) arms = FindFirstObjectByType<FirstPersonArms>();
        if (sinkBasin == null) { var b = st.transform.Find("BasinInside"); if (b) sinkBasin = b.GetComponent<Renderer>(); }
        if (sinkBasin != null && basinMat == null)
        {
            basinMat = sinkBasin.material;   // runtime instance (asset untouched)
            basinOrigColor = basinMat.color;
            basinOrigGloss = basinMat.HasProperty("_Glossiness") ? basinMat.GetFloat("_Glossiness") : 0.5f;
        }
        var walker = FindFirstObjectByType<HoldToWalk>();
        bool prevHold = grab.serveHoldActive;
        grab.serveHoldActive = true;              // no grabbing while washing
        if (walker) walker.enabled = false;       // no walking while washing

        Vector3 basin = sinkBasin != null ? sinkBasin.bounds.center : st.GazeTransform.position;
        Vector3 front = -st.transform.forward; front.y = 0f;
        if (front.sqrMagnitude < 1e-4f) front = Vector3.forward;
        front.Normalize();
        povPos = basin + front * 0.30f + Vector3.up * 0.45f;   // leaning over the sink, ~58° look-down
        povRot = Quaternion.LookRotation((basin + front * 0.03f) - povPos, Vector3.up);
        if (rig != null) rigFreeLocalPos = rig.localPosition;
        if (arms != null) arms.washCenter = basin;

        // The wash camera is close to the basin, so the head-locked pop-up (0.62 m ahead) would sink
        // into the sink. Pull it to half the distance at half the scale (same apparent size).
        Transform hud = popupRoot != null ? popupRoot.GetComponentInParent<Canvas>(true)?.transform : null;
        Vector3 hudPos = hud ? hud.localPosition : Vector3.zero, hudScale = hud ? hud.localScale : Vector3.one;
        if (hud) { hud.localPosition = hudPos * 0.5f; hud.localScale = hudScale * 0.5f; }

        Popup("NAGHUHUGAS NG KAMAY...", "Kuskusin ang palad, likod ng kamay at pagitan ng mga daliri.", Warn);
        if (sinkWater) { var m = sinkWater.main; m.loop = true; sinkWater.Play(); }

        // Blend in (camera + hands into the basin).
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.45f)
        {
            camW = t; if (arms) arms.washWeight = t;
            yield return null;
        }
        camW = 1f; if (arms) arms.washWeight = 1f;

        // Wash: water fills the basin, hands rub.
        for (float t = 0f; t < washSeconds; t += Time.deltaTime)
        {
            float f = Mathf.Clamp01(t / 1.2f);
            if (basinMat != null)
            {
                basinMat.color = Color.Lerp(basinOrigColor, waterColor, f);
                if (basinMat.HasProperty("_Glossiness")) basinMat.SetFloat("_Glossiness", Mathf.Lerp(basinOrigGloss, 0.95f, f));
            }
            yield return null;
        }
        if (sinkWater) { var m = sinkWater.main; m.loop = false; sinkWater.Stop(true, ParticleSystemStopBehavior.StopEmitting); }

        // Blend out.
        for (float t = 1f; t > 0f; t -= Time.deltaTime / 0.45f)
        {
            camW = t; if (arms) arms.washWeight = t;
            yield return null;
        }
        camW = 0f; if (arms) arms.washWeight = 0f;
        if (rig != null) rig.localPosition = rigFreeLocalPos;
        if (hud) { hud.localPosition = hudPos; hud.localScale = hudScale; }

        handsWashed = true;
        Popup("TAMA! MALINIS NA ANG KAMAY", "Laging maghugas bago humawak ng pagkain.", Good);
        grab.serveHoldActive = prevHold;
        if (walker) walker.enabled = true;
        washing = false;
    }

    void LateUpdate()
    {
        if (camW <= 0f || rig == null) return;
        rig.localPosition = rigFreeLocalPos;      // undo last frame's override, then blend from the free pose
        float e = Mathf.SmoothStep(0f, 1f, camW);
        rig.SetPositionAndRotation(Vector3.Lerp(rig.position, povPos, e), Quaternion.Slerp(rig.rotation, povRot, e));
    }

    void TurnGasOff()
    {
        gasOn = false;
        if (flame) flame.SetActive(false);
        SetIndicator(false);
        if (knobRotator) StartCoroutine(TurnKnob());
    }

    IEnumerator TurnKnob()
    {
        Quaternion a = knobRotator.localRotation, b = a * Quaternion.Euler(0f, 0f, 90f);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.3f)
        { knobRotator.localRotation = Quaternion.Slerp(a, b, t); yield return null; }
        knobRotator.localRotation = b;
    }

    void SetIndicator(bool on)
    {
        if (indicatorMat == null) return;
        Color c = on ? new Color(1f, 0.15f, 0.1f) : new Color(0.25f, 0.25f, 0.25f);
        indicatorMat.color = c;
        if (indicatorMat.HasProperty("_EmissionColor"))
        {
            if (on) indicatorMat.EnableKeyword("_EMISSION"); else indicatorMat.DisableKeyword("_EMISSION");
            indicatorMat.SetColor("_EmissionColor", on ? c * 2f : Color.black);
        }
    }

    // ── Hooks ──

    /// <summary>Called by CuttingStation.DoChop for each real chop.</summary>
    public static void NotifyChop()
    {
        var m = Instance;
        if (m == null || m.handsWashed || m.chopPenalized || m.rm == null) return;
        m.chopPenalized = true;
        m.rm.ApplySafetyPenalty(m.noWashPenalty, "Hindi naghugas ng kamay");
        m.Popup($"HINDI NAGHUGAS NG KAMAY!  (-{m.noWashPenalty})", "Maghugas muna sa lababo bago humawak at maghiwa ng pagkain.", Bad);
    }

    /// <summary>Called by RecipeManager right before it scores the finished recipe.</summary>
    public void OnBeforeCompletion(RecipeManager r)
    {
        if (!gasOn) return;
        r.ApplySafetyPenalty(gasOnPenalty, "Hindi pinatay ang gas");
        TurnGasOff();
        Popup($"NAKALIMUTANG PATAYIN ANG GAS!  (-{gasOnPenalty})", "Laging patayin ang gas pagkatapos magluto.", Bad);
    }

    // ── Pop-up queue ──

    /// <summary>True while a pop-up is on screen or waiting in the queue (ScoreHUD waits for it
    /// before showing the result card, so the two never overlap).</summary>
    public bool IsPopupShowing => (popupRoot != null && popupRoot.activeSelf) || queue.Count > 0;

    /// <summary>Every pop-up title shown this scene, in order (checked by the playthrough test).</summary>
    public readonly List<string> PopupLog = new List<string>();

    void Popup(string title, string body, Color col)
    {
        PopupLog.Add(title);
        queue.Enqueue((title, body, col));
        if (popupRoot == null || !popupRoot.activeSelf) ShowNext();
    }

    void ShowNext()
    {
        if (popupRoot == null || queue.Count == 0) return;
        var p = queue.Dequeue();
        if (popupTitle) { popupTitle.text = p.title; popupTitle.color = p.col; }
        if (popupText) popupText.text = p.body;
        if (popupBorder) popupBorder.color = p.col;
        popupRoot.SetActive(true);
        popupUntil = Time.time + popupSeconds;
    }

    [Tooltip("Once the dish is placed (recipe complete) the head-locked pop-up moves up by this much (m, rig space) " +
             "so the dish the player is looking at stays visible under it (C6 QA, 2026-11-23).")]
    public float completeLift = 0.20f;
    Transform hudTf; Vector3 hudBasePos; bool hudLifted;

    void LiftPopupWhenComplete()
    {
        if (washing || popupRoot == null) return;
        bool want = rm != null && rm.IsComplete;
        if (want == hudLifted) return;
        if (hudTf == null) hudTf = popupRoot.GetComponentInParent<Canvas>(true)?.transform;
        if (hudTf == null) return;
        if (want) { hudBasePos = hudTf.localPosition; hudTf.localPosition = hudBasePos + Vector3.up * completeLift; }
        else hudTf.localPosition = hudBasePos;
        hudLifted = want;
    }

    void UpdatePopup()
    {
        LiftPopupWhenComplete();
        if (popupRoot == null || !popupRoot.activeSelf || Time.time < popupUntil) return;
        popupRoot.SetActive(false);
        ShowNext();
    }
}
