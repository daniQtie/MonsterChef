using UnityEngine;
using TMPro;

/// <summary>
/// Single authority for picking things up and putting them down.
/// - GRAB button: if hands empty, grab the nearest carryable (ingredient or knife) in the
///   gaze cone — it snaps to the hand and STAYS there, following the hand.
/// - GRAB button again: release. Context decides what happens:
///     * looking at the POT during an Add step  -> drop into pot (validated by RecipeManager)
///     * looking at the BOARD during a Cut step (and it's the cut target) -> place on board
///     * otherwise -> the item flies back to where it came from
/// - CHOP button (separate): while holding the knife, chop the ingredient on the board.
/// Only one item can be held at a time (one hand).
/// </summary>
public class GrabSystem : MonoBehaviour
{
    [Header("Refs (auto-found)")]
    public Camera headCamera;
    public Transform potTransform;
    public HandController handController;

    [Header("Use detection (release target)")]
    public float potUseRange = 4f;
    public float boardUseRange = 4f;
    public float useAngle = 50f;

    [Header("Grab reach (must be roughly LOOKING at the item)")]
    [Tooltip("Max distance the grab reaches.")]
    public float grabRange = 8f;
    [Tooltip("Max angle from where you're looking. Small = must face the item; " +
             "large = grabs things off to the side. Was 90 (whole hemisphere) which grabbed " +
             "the required item even when not looking at it.")]
    public float grabAngle = 28f;

    [Header("Grab / Release button")]
    public KeyCode[] grabKeys = {
        KeyCode.Return, KeyCode.KeypadEnter, KeyCode.Space, KeyCode.E, KeyCode.G,
        KeyCode.Mouse0, KeyCode.JoystickButton0,
    };

    [Header("Chop / Pour button (separate from grab)")]
    public KeyCode[] chopKeys = {
        KeyCode.F, KeyCode.JoystickButton3,   // B3 (C button) on the player's RoHS BT pad
    };

    [Header("Follow")]
    public float followLerp = 14f;

    [Header("UI")]
    public TextMeshProUGUI hintText;

    IngredientInteractable heldIng;
    KnifeGrabbable heldKnife;
    SpoonGrabbable heldSpoon;
    CuttingStation cutting;
    RecipeManager rm;

    public bool HoldingKnife => heldKnife != null;
    StirCameraLock camLock;
    public bool HoldingSpoon => heldSpoon != null;
    bool HoldingAnything => heldIng != null || heldKnife != null || heldSpoon != null;

    /// <summary>Set true by AdoboServeToHand while the served dish is in the hand — GrabSystem
    /// stops handling grab/chop input so its buttons don't fight the serve/place flow.</summary>
    [HideInInspector] public bool serveHoldActive;
    int lastHoldFrame = -10;

    /// <summary>Exposes the platform-correct grab-button press so the serve flow can reuse it.</summary>
    public bool GrabButtonPressed() => Pressed(grabKeys) || SimGrab;

    /// <summary>ACTION (chop/pour, C) pressed this frame — used by SafetyMonitor for sink / gas knob.</summary>
    public bool ActionButtonPressed() => Pressed(chopKeys) || SimAction;

#if UNITY_EDITOR
    // ── Simulated button presses (EDITOR ONLY — PlaythroughTestRunner) ──
    // A press requested now is seen by EVERY script during the NEXT frame's Update (like GetKeyDown),
    // so the test drives the real grab / chop / pour / stir / sink / gas / serve code paths.
    static int simGrabFrame = -1, simActionFrame = -1;
    public static void SimulateGrabPress()   => simGrabFrame   = Time.frameCount + 1;
    public static void SimulateActionPress() => simActionFrame = Time.frameCount + 1;
    static bool SimGrab   => simGrabFrame   == Time.frameCount;
    static bool SimAction => simActionFrame == Time.frameCount;
#else
    static bool SimGrab   => false;
    static bool SimAction => false;
#endif
    public bool IsHoldingAnything => HoldingAnything;
    public string HeldIngredientName => heldIng != null ? heldIng.ingredientName : null;
    public IngredientInteractable HeldIngredient => heldIng;   // FirstPersonArms fits it into the palm

    /// <summary>The hand controller, so stations (e.g. StirStation) can drive its motion.</summary>
    public HandController Hand => handController;

    static bool IsJoyKey(KeyCode k) { int i = (int)k; return i >= 330 && i < 510; }
    static KeyCode[] WithJoy(KeyCode[] src, KeyCode joy)
    {
        var list = new System.Collections.Generic.List<KeyCode>();
        foreach (var k in src) if (!IsJoyKey(k)) list.Add(k);
        if (!list.Contains(joy)) list.Add(joy);
        return list.ToArray();
    }

    void Awake()
    {
        // B (grab) is JoystickButton0 on both PC and Android — same physical button.
        // C (chop/pour) is JoystickButton3 on PC but JoystickButton2 on Android.
        grabKeys = WithJoy(grabKeys, KeyCode.JoystickButton0);
        chopKeys = WithJoy(chopKeys, Application.isMobilePlatform ? KeyCode.JoystickButton2 : KeyCode.JoystickButton3);

        if (headCamera == null) headCamera = GetComponentInChildren<Camera>();
        if (potTransform == null)
        {
            var pot = GameObject.Find("CookingPot_Active");
            if (pot != null) potTransform = pot.transform;
        }
        if (handController == null) handController = GetComponentInChildren<HandController>();
        cutting = FindFirstObjectByType<CuttingStation>();
        rm = FindFirstObjectByType<RecipeManager>();
    }

    Transform Attach => handController == null ? null
        : (handController.handAttachPoint != null ? handController.handAttachPoint : handController.transform);

    void Update()
    {
        // Carry: held item follows the hand (parented; pose driven by the shared held pose).
        if (heldIng != null && Attach != null && !heldIng.editPose)
            heldIng.ApplyHeldPose();
        if (heldKnife != null && Attach != null && !heldKnife.editPose)
        {
            heldKnife.ApplyHeldPose(Attach);
            if (handController != null) handController.SetGrab(heldKnife.grip);
        }
        if (heldSpoon != null && Attach != null && !heldSpoon.editPose)
        {
            heldSpoon.ApplyHeldPose(Attach);
            if (handController != null) handController.SetGrab(heldSpoon.grip);
        }

        // During the Adobo serve-to-hand beat, AdoboServeToHand owns the grab button
        // (to set the dish down), so GrabSystem must not also react to it here.
        if (serveHoldActive) { lastHoldFrame = Time.frameCount; UpdateHint(); return; }
        // The press that ENDED the hold (dish set down, briefing closed, wash done…) must not also grab
        // whatever is in the cone — it put the knife in the hand right after serving the sinigang.
        bool holdJustEnded = Time.frameCount - lastHoldFrame <= 1;

        // Context-sensitive action button:
        //   holding knife  + at the board -> chop
        //   holding bottle + at the pot   -> pour (Measure step)
        if (ActionButtonPressed())
        {
            if (heldKnife != null && cutting != null)
            {
                if (camLock == null) camLock = FindFirstObjectByType<StirCameraLock>();
                if (camLock == null || camLock.ChopReady) cutting.DoChop();   // wait for the safety pop-up / close-up
            }
            else if (heldIng != null && rm != null && rm.CurrentStepType == RecipeManager.StepType.Measure
                     && heldIng.IsMeasureTargetNow && InUse(potTransform, potUseRange))
            {
                if (rm.TryPour(heldIng.ingredientName))
                {
                    // The bottle is parented to the hand, so the hand's Pour swing tips
                    // the bottle for us. Fall back to the bottle-only tilt if no hand.
                    if (handController != null) handController.PlayPour();
                    else StartCoroutine(PourTiltAnim(heldIng));
                }
                // When the step completes, the next Update sees Measure ended -> bottle
                // is no longer a valid hold target; return it home to clear the hand.
                if (rm.CurrentStepType != RecipeManager.StepType.Measure
                    || rm.CurrentRequiredIngredient != heldIng.ingredientName)
                    ForceReturnHeld();
            }
        }

        if (GrabButtonPressed() && !holdJustEnded)
        {
            if (!HoldingAnything) TryGrab();
            else Release();
        }

        UpdateHint();
    }

    static bool Pressed(KeyCode[] keys)
    {
        for (int i = 0; i < keys.Length; i++) if (Input.GetKeyDown(keys[i])) return true;
        return false;
    }

    void TryGrab()
    {
        if (headCamera == null) return;
        Vector3 cp = headCamera.transform.position;
        Vector3 cf = headCamera.transform.forward;

        IGazeInteractable best = null;
        float bestScore = float.MaxValue;
        var list = GazeRegistry.Active;
        for (int i = 0; i < list.Count; i++)
        {
            var t = list[i];
            if (t == null || !t.IsGazeGrabbable) continue;   // strict per-step grab filter
            if (!(t is IngredientInteractable) && !(t is KnifeGrabbable) && !(t is SpoonGrabbable)) continue;
            var tr = t.GazeTransform; if (tr == null) continue;
            Vector3 to = tr.position - cp;
            float d = to.magnitude; if (d > grabRange) continue;
            float a = Vector3.Angle(cf, to); if (a > grabAngle) continue;   // must be facing it
            float s = d * (1f + a / 30f);
            if (s < bestScore) { bestScore = s; best = t; }
        }

        if (best == null)
        {
            // Nothing to pick up → maybe the player is looking at a ref/cabinet door (prep level).
            PrepContainerDoor.TryToggleInView(cp, cf, 3f, 35f);
            return;
        }

        if (best is KnifeGrabbable kg)
        {
            heldKnife = kg;
            kg.EquipTo(Attach);
            if (handController != null) handController.SetGrab(kg.grip);
        }
        else if (best is SpoonGrabbable sg)
        {
            heldSpoon = sg;
            sg.EquipTo(Attach);
            if (handController != null) handController.SetGrab(sg.grip);
        }
        else if (best is IngredientInteractable ing)
        {
            heldIng = ing;
            ing.CaptureHome();
            ing.heldBySystem = true;
            ing.SetColliders(false);
            if (ing.pickupSound != null) AudioSource.PlayClipAtPoint(ing.pickupSound, ing.transform.position);
            ing.transform.SetParent(Attach, false);
            ing.ApplyHeldPose();
            if (handController != null) handController.SetGrab(1f);
        }
    }

    /// <summary>Test helper (editor/MCP): put the knife in the hand as if grabbed.</summary>
    public void ForceGrabKnife(KnifeGrabbable kg)
    {
        if (kg == null) return;
        if (HoldingAnything) Release();
        heldKnife = kg;
        kg.EquipTo(Attach);
        if (handController != null) handController.SetGrab(kg.grip);
    }

    /// <summary>Test helper (editor/MCP): drop whatever is held (same as pressing GRAB again).</summary>
    public void ForceRelease() { if (HoldingAnything) Release(); }

    /// <summary>Test helper (editor/MCP): put the sandok in the hand as if grabbed.</summary>
    public void ForceGrabSpoon(SpoonGrabbable sg)
    {
        if (sg == null) return;
        if (HoldingAnything) Release();
        heldSpoon = sg;
        sg.EquipTo(Attach);
        if (handController != null) handController.SetGrab(sg.grip);
    }

    /// <summary>Test helper (editor/MCP): put this ingredient in the hand as if grabbed.</summary>
    public void ForceGrab(IngredientInteractable ing)
    {
        if (ing == null) return;
        if (HoldingAnything) Release();
        heldIng = ing;
        ing.CaptureHome();
        ing.heldBySystem = true;
        ing.SetColliders(false);
        ing.transform.SetParent(Attach, false);
        ing.ApplyHeldPose();
        if (handController != null) handController.SetGrab(1f);
    }

    void Release()
    {
        // Knife: just put it back.
        if (heldKnife != null)
        {
            heldKnife.RestoreHome();
            heldKnife = null;
            if (handController != null) handController.SetGrab(0f);
            return;
        }

        // Spoon: put it back (stop any ongoing stir animation first).
        if (heldSpoon != null)
        {
            if (handController != null) handController.PlayStir(false);
            heldSpoon.RestoreHome();
            heldSpoon = null;
            if (handController != null) handController.SetGrab(0f);
            return;
        }

        if (heldIng == null) return;
        var ing = heldIng;
        ing.transform.SetParent(null, true);   // detach from hand before placing/returning

        // Prep level: set it down on the prep table (correct item stays, distractor flies home).
        var prep = PrepLevelManager.Active;
        if (prep != null && prep.PlayerAtTable(headCamera) && prep.TryPlace(ing))
        {
            heldIng = null;
            if (handController != null) handController.SetGrab(0f);
            return;
        }

        bool atBoard = cutting != null && InUse(cutting.BoardSlot, boardUseRange);
        bool atPot = InUse(potTransform, potUseRange);

        // Cut step: release the cut target onto the board.
        if (rm != null && rm.CurrentStepType == RecipeManager.StepType.Cut && ing.CanGoToBoardNow && atBoard)
        {
            heldIng = null;
            if (handController != null) handController.SetGrab(0f);
            cutting.OnIngredientPlaced(ing);   // positions + flags + colliders
            return;
        }

        // Dropping in the pot — validated for EVERY step. A correct Add is consumed and
        // advances the recipe; a wrong ingredient deducts -10 (RecipeManager decides), then
        // the item flies home. This is why dropping bay leaves during the Cut step now costs
        // score instead of silently returning.
        if (rm != null && atPot)
        {
            bool consumed = rm.TryAddIngredient(ing.ingredientName);
            if (consumed)
            {
                heldIng = null;
                if (handController != null) handController.SetGrab(0f);
                if (ing.consumeOnUse) ing.gameObject.SetActive(false);
                else { ing.ReturnHome(); ing.SetColliders(true); ing.heldBySystem = false; }
                return;
            }
            // not consumed (wrong ingredient or wrong step) -> fall through and return it home
        }

        // Default: fly back to where it came from.
        ing.ReturnHome();
        ing.SetColliders(true);
        ing.heldBySystem = false;
        heldIng = null;
        if (handController != null) handController.SetGrab(0f);
    }

    System.Collections.IEnumerator PourTiltAnim(IngredientInteractable ing)
    {
        if (ing == null || ing.transform.parent == null) yield break;
        Vector3 rest = ing.transform.localEulerAngles;
        Vector3 tilt = rest + new Vector3(60f, 0f, 0f);
        const float dur = 0.12f;
        float t = 0f;
        // Temporarily disable held-pose override so the tilt is visible
        bool wasEdit = ing.editPose; ing.editPose = true;
        while (t < 1f) { t += Time.deltaTime / dur; ing.transform.localEulerAngles = Vector3.Lerp(rest, tilt, t); yield return null; }
        t = 0f;
        while (t < 1f) { t += Time.deltaTime / dur; ing.transform.localEulerAngles = Vector3.Lerp(tilt, rest, t); yield return null; }
        ing.transform.localEulerAngles = rest;
        ing.editPose = wasEdit;
    }

    void ForceReturnHeld()
    {
        if (heldIng == null) return;
        var ing = heldIng;
        ing.transform.SetParent(null, true);
        ing.ReturnHome();
        ing.SetColliders(true);
        ing.heldBySystem = false;
        heldIng = null;
        if (handController != null) handController.SetGrab(0f);
    }

    /// <summary>True while the action (chop/pour/stir) button is held this frame.</summary>
    public bool IsActionHeld()
    {
        if (SimAction) return true;
        if (chopKeys == null) return false;
        for (int i = 0; i < chopKeys.Length; i++) if (Input.GetKey(chopKeys[i])) return true;
        return false;
    }

    /// <summary>True if the player is within use-range/angle of the cooking pot.</summary>
    public bool PlayerNearPot() => InUse(potTransform, potUseRange);

    bool InUse(Transform t, float range)
    {
        if (t == null || headCamera == null) return false;
        Vector3 to = t.position - headCamera.transform.position;
        if (to.magnitude > range) return false;
        return Vector3.Angle(headCamera.transform.forward, to) <= useAngle;
    }

    void UpdateHint()
    {
        if (hintText == null) return;
        if (heldKnife != null) hintText.text = "Holding KNIFE  [CHOP button to cut, grab to release]";
        else if (heldSpoon != null) hintText.text = "Holding SPOON  [CLICK action button at the pot to stir]";
        else if (heldIng != null && rm != null && heldIng.IsMeasureTargetNow)
            hintText.text = $"Holding {heldIng.ingredientName}  [aim at POT + POUR button]";
        else if (heldIng != null) hintText.text = $"Holding {heldIng.ingredientName}  [grab button to release]";
        else if (hintText.text.StartsWith("Holding")) hintText.text = "";
    }
}
