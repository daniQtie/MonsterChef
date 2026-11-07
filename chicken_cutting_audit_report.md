# MonsterChef - Chicken Cutting System Audit Report
Generated: 2026-06-26 21:45:22
Project Root: C:\Users\umipi\MonsterChef

---

## 1. Folder Structure Overview

```
Assets\Scripts\ButtonColliderProxy.cs
Assets\Scripts\CookTimer.cs
Assets\Scripts\CuttingStation.cs
Assets\Scripts\DataLogger.cs
Assets\Scripts\FaceCamera.cs
Assets\Scripts\GazeButton.cs
Assets\Scripts\GazeLocomotion.cs
Assets\Scripts\GrabSystem.cs
Assets\Scripts\HandController.cs
Assets\Scripts\HeadTracking.cs
Assets\Scripts\HoldToWalk.cs
Assets\Scripts\IGazeInteractable.cs
Assets\Scripts\IngredientInteractable.cs
Assets\Scripts\JoystickButtonHUD.cs
Assets\Scripts\JoystickMovement.cs
Assets\Scripts\KnifeGrabbable.cs
Assets\Scripts\menumanager.cs
Assets\Scripts\OrientationLock.cs
Assets\Scripts\ProfileSceneController.cs
Assets\Scripts\RecipeManager.cs
Assets\Scripts\Reticle.cs
Assets\Scripts\SceneRecipeBootstrap.cs
Assets\Scripts\SettingsManager.cs
Assets\Scripts\SlicedIngredient.cs
Assets\Scripts\StirStation.cs
Assets\Scripts\StudentProfile.cs
Assets\Scripts\VRControllerInput.cs
Assets\Scripts\VRStereoRig.cs
Assets\Scripts\Firebase\AuthManager.cs
Assets\Scripts\Firebase\FirebaseManager.cs
Assets\Scripts\Firebase\FirestoreScoreLogger.cs
Assets\Scripts\Firebase\LoginSceneController.cs
Assets\Scripts\Firebase\WebRTCStreamer.cs
```

## 2. Scripts Matching Keywords
(Keywords: chop, cut, chicken, ingredient, knife, slice, dice, mesh, stage, piece, chunk, cuttable)

### Assets\Scripts\CookTimer.cs
```csharp
using UnityEngine;

/// <summary>
/// Cook (simmer) auto-timer. Starts when a Cook step becomes current; counts down
/// over RecipeStep.duration seconds, then advances the step automatically.
/// Compressed: 15s in real time can represent "20 simmering minutes" in the recipe.
/// </summary>
public class CookTimer : MonoBehaviour
{
    [Header("Refs (wired by BuildCookingStations.cs)")]
    public TextMesh guideLabel;

    RecipeManager rm;
    float elapsed;
    bool armed;

    void Awake() { rm = FindFirstObjectByType<RecipeManager>(); }

    bool IsCookStep => rm != null && rm.CurrentStepType == RecipeManager.StepType.Cook;

    void Update()
    {
        bool cook = IsCookStep;
        if (cook != armed) { armed = cook; elapsed = 0f; }
        if (!cook) { if (guideLabel != null) guideLabel.text = ""; return; }

        float need = Mathf.Max(1f, rm.CurrentDuration);
        elapsed += Time.deltaTime;
        if (elapsed >= need)
        {
            elapsed = need;
            rm.CompleteCurrentStep(0, "[OK] Simmered!");
            return;
        }
        if (guideLabel != null)
            guideLabel.text = $"SIMMERINGâ€¦\n{Mathf.CeilToInt(need - elapsed)}s left";
    }
}

```

### Assets\Scripts\CuttingStation.cs
```csharp
using UnityEngine;

/// <summary>
/// Cutting board orchestrator. The player brings the cut-target ingredient to the board
/// (releases it here via GrabSystem) and holds the knife. Pressing the CHOP button
/// (GrabSystem) calls DoChop(); after the required chops the piece becomes diced cubes,
/// which themselves become the grabbable ingredient for the later Add step.
/// </summary>
public class CuttingStation : MonoBehaviour
{
    [Header("Refs (wired by BuildCookingStations.cs)")]
    public Transform boardSlot;      // where the ingredient sits / cubes spawn
    public TextMesh counterLabel;    // world-space guide

    [Header("Dicing")]
    public int dicedCubes = 6;
    public float cubeSize = 0.04f;
    public float diceRadius = 0.05f;

    RecipeManager rm;
    HandController hand;
    GrabSystem grab;

    IngredientInteractable placed;
    int slices;
    bool wasCut;
    string lastIng;

    void Awake()
    {
        rm = FindFirstObjectByType<RecipeManager>();
        hand = FindFirstObjectByType<HandController>();
        grab = FindFirstObjectByType<GrabSystem>();
    }

    bool IsCutStep => rm != null && rm.CurrentStepType == RecipeManager.StepType.Cut
                      && !string.IsNullOrEmpty(rm.CurrentRequiredIngredient);
    bool KnifeHeld => grab != null && grab.HoldingKnife;

    public Transform BoardSlot => boardSlot != null ? boardSlot : transform;
    public bool HasPlaced => placed != null;

    /// <summary>Called by GrabSystem when the cut-target ingredient is released onto the board.</summary>
    public void OnIngredientPlaced(IngredientInteractable ing)
    {
        placed = ing;
        ing.placedOnBoard = true;
        ing.heldBySystem = false;
        ing.SetColliders(false);
        ing.transform.position = BoardSlot.position;
        // Reset rotation to the board's orientation. Without this the ingredient keeps
        // the "held pose" rotation it had in the hand, which then carries into the diced
        // pieces (wrong rotation on the board). With it upright, whatever rotation/scale
        // you author on _SlicedChunks in Edit mode is exactly what appears when diced.
        ing.transform.rotation = BoardSlot.rotation;
        slices = 0;
        UpdateGuide();
    }

    void Update()
    {
        bool cut = IsCutStep;
        string ing = cut ? rm.CurrentRequiredIngredient : null;
        if (cut != wasCut || ing != lastIng)
        {
            wasCut = cut;
            lastIng = ing;
            slices = 0;
            placed = null;
        }
        UpdateGuide();
    }

    void UpdateGuide()
    {
        if (counterLabel == null) return;
        if (!IsCutStep) { counterLabel.text = ""; return; }
        if (placed == null) counterLabel.text = $"Bring the {rm.CurrentRequiredIngredient}\nto the board";
        else if (!KnifeHeld) counterLabel.text = "Grab the KNIFE";
        else counterLabel.text = $"CHOP (chop button)  {slices}/{Mathf.Max(1, rm.CurrentRequiredQuantity)}";
    }

    /// <summary>One chop. Called by GrabSystem when the chop button is pressed while holding the knife.</summary>
    public void DoChop()
    {
        if (!IsCutStep || placed == null) return;
        if (hand != null) hand.PlayChop();
        slices++;

        // If this ingredient has pre-cut chunks (chicken/garlic), reveal one wave;
        // otherwise fall back to the legacy "shrink the whole thing" feedback.
        var sliced = placed != null ? placed.GetComponent<SlicedIngredient>() : null;
        if (sliced != null) sliced.RevealNext();
        else if (placed != null) placed.transform.localScale *= 0.88f;

        UpdateGuide();
        if (slices >= Mathf.Max(1, rm.CurrentRequiredQuantity)) Dice();
    }

    void Dice()
    {
        string ingName = rm.CurrentRequiredIngredient;
        // Where do the diced pieces appear? Per-ingredient flag:
        //  - dicedReturnsHome ON:  at the ingredient's original spot (e.g. a serving plate
        //    placed there).  â†  Chicken
        //  - dicedReturnsHome OFF: stay on the cutting board.  â†  Garlic
        bool returnHome = placed != null && placed.dicedReturnsHome && placed.HomeCaptured;
        Vector3 center = returnHome ? placed.HomePos : BoardSlot.position;

        var sliced = placed != null ? placed.GetComponent<SlicedIngredient>() : null;
        var group = new GameObject($"Diced_{ingName}");
        group.transform.position = center;

        if (sliced != null)
        {
            // New path: use the real pre-cut chunks (chicken parts / garlic mince).
            sliced.DetachChunksTo(group.transform);
            if (placed != null) placed.gameObject.SetActive(false);
        }
        else
        {
            // Legacy path: spawn the cube primitives so untouched ingredients still work.
            Color col = ColorFor(ingName);
            if (placed != null) placed.gameObject.SetActive(false);
            for (int i = 0; i < dicedCubes; i++)
            {
                var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
                c.transform.SetParent(group.transform, true);
                float a = (i / (float)dicedCubes) * Mathf.PI * 2f;
                c.transform.position = center
                    + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * diceRadius
                    + Vector3.up * 0.01f;
                c.transform.localScale = Vector3.one * cubeSize;
                c.transform.rotation = Random.rotation;
                var r = c.GetComponent<Renderer>();
                if (r != null) { r.sharedMaterial = new Material(Shader.Find("Standard")); r.material.color = col; }
                var cc = c.GetComponent<Collider>();
                if (cc != null) Destroy(cc);
            }
        }

        var ii = group.AddComponent<IngredientInteractable>();
        ii.ingredientName = ingName;
        ii.consumeOnUse = true;

        placed = null;
        rm.CompleteCurrentStep(0, $"[OK] Diced {ingName}!");
    }

    static Color 

... [TRUNCATED - file is 6752 characters total] ...
```

### Assets\Scripts\GazeLocomotion.cs
```csharp
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System.Collections.Generic;

public class GazeLocomotion : MonoBehaviour
{
    public float gazeTime = 2f;
    public float moveSpeed = 5f;
    public Image reticle;

    private float gazeTimer = 0f;
    private Vector3 targetPosition;
    private bool hasTarget = false;
    private Camera cam;
    private GazeButton currentGazeButton;
    private IGazeInteractable currentTarget;

    static readonly List<RaycastResult> s_uiHits = new List<RaycastResult>();

    void Start() { cam = GetComponentInChildren<Camera>(); }

    void SetTarget(IGazeInteractable t)
    {
        if (ReferenceEquals(currentTarget, t)) return;
        if (currentTarget != null) currentTarget.OnGazeExit();
        currentTarget = t;
        if (currentTarget != null) currentTarget.OnGazeEnter();
    }

    void Update()
    {
        // â”€â”€ 1. Try UI EventSystem first (catches GazeButtons on world-space canvases) â”€â”€
        GazeButton uiBtn = UIRaycastForGazeButton();
        if (uiBtn != null)
        {
            if (currentGazeButton != uiBtn)
            {
                if (currentGazeButton) currentGazeButton.OnGazeExit();
                currentGazeButton = uiBtn;
                uiBtn.OnGazeEnter();
            }
            SetTarget(null);
            return;  // button takes priority â€” done for this frame
        }

        // â”€â”€ 2. Cone-search for any IGazeInteractable (bypasses unreliable Physics.Raycast) â”€â”€
        IGazeInteractable coneTarget = FindNearestInteractableInCone();
        if (coneTarget != null)
        {
            SetTarget(coneTarget);   // highlight only â€” GrabSystem handles grab/release
            if (currentGazeButton) { currentGazeButton.OnGazeExit(); currentGazeButton = null; }
            if (reticle) reticle.fillAmount = 1f;  // fill ring to show gaze targeted
            return;
        }
        else
        {
            SetTarget(null);
        }

        // â”€â”€ 3. Physics raycast (3D world: walkable floor + collider-based fallbacks) â”€â”€
        RaycastHit hit;
        Ray ray = new Ray(cam.transform.position, cam.transform.forward);

        if (Physics.Raycast(ray, out hit, 20f))
        {
            // Proxy fallback (legacy world-space collider linked back to UI GazeButton)
            var proxy = hit.collider.GetComponentInParent<ButtonColliderProxy>();
            GazeButton btn = proxy != null ? proxy.button : hit.collider.GetComponentInParent<GazeButton>();
            var interactable = hit.collider.GetComponentInParent<IGazeInteractable>();

            if (btn != null)
            {
                if (currentGazeButton != btn)
                {
                    if (currentGazeButton) currentGazeButton.OnGazeExit();
                    currentGazeButton = btn;
                    btn.OnGazeEnter();
                }
                SetTarget(null);
            }
            else if (interactable != null && interactable.IsGazeAvailable)
            {
                SetTarget(interactable);   // highlight only â€” GrabSystem handles grab/release
                if (currentGazeButton) { currentGazeButton.OnGazeExit(); currentGazeButton = null; }
            }
            else
            {
                if (currentGazeButton)
                {
                    currentGazeButton.OnGazeExit();
                    currentGazeButton = null;
                }
                SetTarget(null);
                if (hit.collider.CompareTag("Walkable"))
                {
                    gazeTimer += Time.deltaTime;
                    if (reticle) reticle.fillAmount = gazeTimer / gazeTime;
                    if (gazeTimer >= gazeTime)
                    {
                        targetPosition = hit.point;
                        hasTarget = true;
                        gazeTimer = 0f;
                    }
                }
                else
                {
                    gazeTimer = 0f;
                    if (reticle) reticle.fillAmount = 0f;
                }
            }
        }
        else
        {
            if (currentGazeButton)
            {
                currentGazeButton.OnGazeExit();
                currentGazeButton = null;
            }
            gazeTimer = 0f;
            if (reticle) reticle.fillAmount = 0f;
        }

        if (hasTarget)
        {
            Vector3 dest = new Vector3(targetPosition.x, transform.position.y, targetPosition.z);
            Vector3 toDest = dest - transform.position;
            float maxStep = moveSpeed * Time.deltaTime;
            Vector3 step = toDest.magnitude <= maxStep ? toDest : toDest.normalized * maxStep;

            // Route through HoldToWalk's collision-aware mover if available, so we
            // don't tunnel through walls when gaze-locomoting toward an ingredient.
            var walker = GetComponent<HoldToWalk>();
            Vector3 moved = walker != null ? walker.CollideAndSlide(step) : step;
            transform.position += moved;

            if (Vector3.Distance(transform.position, dest) < 0.1f) hasTarget = false;
        }
    }

    /// <summary>
    /// Closest available IGazeInteractable inside a forward cone from the camera.
    /// Avoids relying on Physics.Raycast against small per-object colliders.
    /// </summary>
    IGazeInteractable FindNearestInteractableInCone()
    {
        if (cam == null) return null;

        const float maxDist = 8f;
        const float maxAngle = 90f;  // full forward hemisphere â€” handles side targets
        IGazeInteractable best = null;
        float bestScore = float.MaxValue;
        Vector3 camPos = cam.transform.position;
        Vector3 camFwd = cam.transform.forward;

        var list = GazeRegistry.Active;
        for (int i = 0; i < list.Count; i++)
        {
            var t = list[i];
            if (t == null || !t.IsGazeAvailable) continue;
            var tr = t.GazeTransform;
            if (tr 

... [TRUNCATED - file is 7297 characters total] ...
```

### Assets\Scripts\GrabSystem.cs
```csharp
using UnityEngine;
using TMPro;

/// <summary>
/// Single authority for picking things up and putting them down.
/// - GRAB button: if hands empty, grab the nearest carryable (ingredient or knife) in the
///   gaze cone â€” it snaps to the hand and STAYS there, following the hand.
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
    CuttingStation cutting;
    RecipeManager rm;

    public bool HoldingKnife => heldKnife != null;
    bool HoldingAnything => heldIng != null || heldKnife != null;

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
        // B (grab) is JoystickButton0 on both PC and Android â€” same physical button.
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

        // Context-sensitive action button:
        //   holding knife  + at the board -> chop
        //   holding bottle + at the pot   -> pour (Measure step)
        if (Pressed(chopKeys))
        {
            if (heldKnife != null && cutting != null) cutting.DoChop();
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

        if (Pressed(grabKeys))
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
            if (t == null || !t.IsGazeAvailable) continue;
            if (!(t is IngredientInteractable) && !(t is KnifeGrabbable)) continue;
            var tr = t.GazeTransform; if (tr == null) continue;
         

... [TRUNCATED - file is 11333 characters total] ...
```

### Assets\Scripts\HandController.cs
```csharp
using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Procedural hand controller for the VR cooking hand.
///
/// Two independent layers, both written in LateUpdate (after any other system):
///   1. WHOLE-HAND MOTION â€” Chop / Stir / Pour swings, played by interpolating
///      keyframe curves onto the VRHand ROOT (transform) so the held knife/bottle,
///      which is parented to HandAttachPoint under this root, swings along WITH the
///      hand. The curves below were authored + previewed in Blender (bake_hand_anims.py)
///      and approved there, then transcribed here as view-space rotation keyframes so
///      they play reliably on the existing scene hand (no FBX re-import / Animator
///      binding needed). Rotations are applied around the player's view axes
///      (right/up/forward) and composed onto the tuned rest pose, exactly like the
///      original chop did â€” that's why the chop reads as "down" regardless of the
///      hand's twisted rest orientation.
///   2. FINGER CURL â€” procedural fist close around the held item; rotates each finger
///      joint about curlAxis by curlPerJoint * grab. Independent of layer 1 (different
///      transforms), so a fist can hold a knife WHILE the wrist chops.
///
/// No animation clips / Animator required.
/// </summary>
public class HandController : MonoBehaviour
{
    [Tooltip("Smoothing speed for grab (fist) transition")]
    public float lerpSpeed = 12f;

    [Tooltip("How tight the fist closes when grabbing (degrees per joint).")]
    public float curlPerJoint = 60f;

    [Tooltip("Manual override curl axis. (-1,0,0) curls inward into a fist on this rig.")]
    public Vector3 curlAxis = new Vector3(0, 0, 1);

    [Tooltip("Try to auto-detect curl axis per joint from rig geometry.")]
    public bool autoDetectAxis = false;  // off by default â€” manual is more predictable

    [Tooltip("Where a held ingredient should snap to.")]
    public Transform handAttachPoint;

    [Header("Whole-hand motion (Blender-authored, view-space degrees)")]
    [Tooltip("Global speed multiplier for the Chop/Stir/Pour playback (1 = authored speed).")]
    public float motionSpeed = 1f;

    [Header("Debug (read-only)")]
    public float currentGrab;
    public float targetGrab;
    public string activeMotion = "(none)";

    Quaternion restLocalRot;   // tuned rest pose (set by FixHandOrientation)

    struct JointRest
    {
        public Transform t;
        public Quaternion restRot;
        public Vector3 axis;   // local-space curl axis for this joint
    }
    readonly List<JointRest> joints = new List<JointRest>();

    // â”€â”€ Whole-hand motion curves â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
    // Each key is (time in seconds, rotation in degrees about view right/up/forward).
    // Transcribed 1:1 from bake_hand_anims.py (30 fps): frame N -> (N-1)/30 s.
    struct Key { public float t; public Vector3 e; public Key(float t, float x, float y, float z) { this.t = t; e = new Vector3(x, y, z); } }

    sealed class Motion
    {
        public string name;
        public Key[] keys;
        public bool loop;
        public float Duration => keys[keys.Length - 1].t;
    }

    // CHOP â€” tiny wind-up then a hard pitch DOWN around view-right, snap back. (15f)
    static readonly Motion Chop = new Motion
    {
        name = "Chop", loop = false,
        keys = new[] {
            new Key(0.000f,  0,  0,  0),
            new Key(0.100f, -8,  0, -3),   // wind-up
            new Key(0.267f, 55,  0,  5),   // slam down (+X around view-right = down)
            new Key(0.467f,  0,  0,  0),   // snap back
        }
    };

    // STIR â€” circular wrist motion: yaw sweeps 0->80->0 while pitch tilts Â±12. (60f loop)
    static readonly Motion Stir = new Motion
    {
        name = "Stir", loop = true,
        keys = new[] {
            new Key(0.000f,   0,  0,  0),
            new Key(0.467f,  12, 40,  8),
            new Key(0.967f,   0, 80,  0),
            new Key(1.467f, -12, 40, -8),
            new Key(1.967f,   0,  0,  0),   // == frame 1 for a seamless loop
        }
    };

    // POUR â€” roll 75Â° about view-forward (bottle tips), hold, return upright. (30f)
    static readonly Motion Pour = new Motion
    {
        name = "Pour", loop = false,
        keys = new[] {
            new Key(0.000f,   0, 0,  0),
            new Key(0.300f, -10, 0, 75),   // tip
            new Key(0.633f, -10, 0, 75),   // hold while pouring
            new Key(0.967f,   0, 0,  0),   // return upright
        }
    };

    Motion current;
    float motionTime;

    void Awake()
    {
        restLocalRot = transform.localRotation;   // tuned rest pose (set by FixHandOrientation)
        CaptureFingerJoints();
        EnsureAttachPoint();
    }

    // â”€â”€ Public motion API (called by GrabSystem / stations) â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
    /// <summary>Play one chop swing (the whole hand + held knife pitches down then back).</summary>
    public void PlayChop() => StartMotion(Chop);

    /// <summary>Play one pour (the whole hand + held bottle tips to the side, then back).</summary>
    public void PlayPour() => StartMotion(Pour);

    /// <summary>Start/stop the looping stir. Call with true while stirring, false to stop.</summary>
    public void PlayStir(bool active)
    {
        if (active) { if (current != Stir) StartMotion(Stir); }
        else if (current == Stir) StopMotion();
    }

    void StartMotion(Motion m) { current = m; motionTime = 0f; activeMotion = m.name; }
    void StopMotion() { current = null; activeMotion = "(none)"; }

    void CaptureFingerJoints()
    {
        joints.Clear();
        var allTransforms = GetComponentsInChildren<Transform>(true);

        // Find the hand root (parent of finger bases) for the palm-up reference axis
        Transform handRoot = null;
        forea

... [TRUNCATED - file is 10293 characters total] ...
```

### Assets\Scripts\HoldToWalk.cs
```csharp
using UnityEngine;

/// <summary>
/// Hold the WALK button â†’ player moves forward in the direction they're looking.
/// Designed for VR cardboard with cheap BT controllers (no joystick mapping).
///
/// Walking is applied directly via transform.position (bypassing Rigidbody) because
/// other scripts on the player root were silently overriding linearVelocity each
/// FixedUpdate, leaving the player frozen even though velocity was being set.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class HoldToWalk : MonoBehaviour
{
    [Header("Movement")]
    public float walkSpeed = 3f;

    [Header("Walk key candidates (any one triggers walking)")]
    public KeyCode[] walkKeys = new[] {
        KeyCode.C,             // literal C key on keyboard
        KeyCode.Tab,
        KeyCode.LeftControl,
        KeyCode.RightControl,
        KeyCode.JoystickButton2,
        // JoystickButton3 removed â€” reserved for SLICE/POUR (chop button)
        KeyCode.JoystickButton7,
        KeyCode.Menu,
        // KeyCode.Return removed â€” reserved for grab/confirm action
    };

    [Header("Refs")]
    public Camera headCamera;

    [Header("Mode")]
    public bool toggleMode = true;       // true = tap to start/stop; false = hold/tap-burst

    [Header("Tap-walk window (hold mode only)")]
    public float walkDuration = 0.5f;

    [Header("Stop keys (toggle mode)")]
    public KeyCode[] stopKeys = new[] {
        KeyCode.Backspace, KeyCode.Delete,   // D button
        KeyCode.Escape, KeyCode.JoystickButton1,
    };

    Rigidbody rb;
    CapsuleCollider capsule;
    float walkUntil = 0f;
    bool walkingToggle = false;
    float lastLogTime = 0f;

    const float SkinWidth = 0.05f;
    const int MaxSlideIterations = 4;
    static readonly Collider[] s_overlap = new Collider[16];

    static bool IsJoyKey(KeyCode k) { int i = (int)k; return i >= 330 && i < 510; }

    void Awake()
    {
        // Pick the joystick "A" code that this platform's BT pad reports for the A button.
        // Same physical button sends a different KeyCode on PC vs Android.
        KeyCode joyA = Application.isMobilePlatform ? KeyCode.JoystickButton3 : KeyCode.JoystickButton4;
        var list = new System.Collections.Generic.List<KeyCode>();
        foreach (var k in walkKeys) if (!IsJoyKey(k)) list.Add(k);   // keep keyboard keys
        if (!list.Contains(joyA)) list.Add(joyA);
        walkKeys = list.ToArray();

        rb = GetComponent<Rigidbody>();
        // Locomotion is fully script-authoritative (transform writes). A *dynamic*
        // Rigidbody fights this: teleporting into a thin wall makes PhysX depenetrate
        // the player out the far side â†’ wall tunneling. Force kinematic + no gravity so
        // PhysX never moves the player itself; CollideAndSlide is the sole collision authority.
        rb.isKinematic = true;
        rb.useGravity = false;
        rb.freezeRotation = true;
        // Continuous/ContinuousDynamic are invalid on kinematic bodies (logs a warning);
        // Speculative is the supported continuous mode for kinematic.
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        capsule = GetComponent<CapsuleCollider>();
        if (headCamera == null)
            headCamera = GetComponentInChildren<Camera>();
    }

    void Update()
    {
        // Log key presses for debugging â€” includes joystick buttons (330..509)
        if (Input.anyKeyDown)
        {
            for (int i = 0; i < 510; i++)
            {
                KeyCode kc = (KeyCode)i;
                if (Input.GetKeyDown(kc))
                    Debug.Log($"[HoldToWalk] Key pressed: {kc} (code={i})");
            }
        }

        if (toggleMode)
        {
            // Toggle: any walk-key press flips state
            foreach (var k in walkKeys)
            {
                if (Input.GetKeyDown(k))
                {
                    walkingToggle = !walkingToggle;
                    Debug.Log($"[HoldToWalk] Walking = {walkingToggle}");
                    break;
                }
            }
            // Stop keys force-stop
            foreach (var k in stopKeys)
            {
                if (Input.GetKeyDown(k)) { walkingToggle = false; break; }
            }
        }
        else
        {
            // Hold/tap-burst window
            foreach (var k in walkKeys)
            {
                if (Input.GetKey(k) || Input.GetKeyDown(k))
                {
                    walkUntil = Time.time + walkDuration;
                    break;
                }
            }
        }

        // â”€â”€ Walk â€” direct transform.position (bypasses Rigidbody velocity overrides) â”€â”€
        bool walking = toggleMode ? walkingToggle : (Time.time < walkUntil);
        if (walking && headCamera != null)
        {
            Vector3 fwd = headCamera.transform.forward;
            fwd.y = 0;
            fwd.Normalize();
            Vector3 step = fwd * walkSpeed * Time.deltaTime;

            // Collision-aware move: capsule-cast in step direction, slide along walls.
            Vector3 moved = CollideAndSlide(step);
            transform.position += moved;

            if (Time.time - lastLogTime > 1f)
            {
                lastLogTime = Time.time;
                Debug.Log($"[HoldToWalk] Walking step: pos={transform.position}");
            }
        }
    }

    /// <summary>
    /// Collision-aware horizontal move. Returns the delta (always y=0) the caller should
    /// add to transform.position. Sweeps the player capsule, stops short of walls, and
    /// slides along them. Also depenetrates first so a player already clipping a wall is
    /// pushed back out instead of slipping through.
    /// </summary>
    public Vector3 CollideAndSlide(Vector3 step)
    {
        if (capsule == null) capsule = GetComponent<CapsuleCollider>();
        if (capsule == null) return step;

        Vector3 startPos = transform.position;
        Vector3 pos = startPo

... [TRUNCATED - file is 9034 characters total] ...
```

### Assets\Scripts\IGazeInteractable.cs
```csharp
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Anything the player can gaze at and confirm on (ingredients, cutting station,
/// pour bottles, stir pot, cook timer). GazeLocomotion's cone-search targets these
/// generically instead of being hard-wired to IngredientInteractable.
/// </summary>
public interface IGazeInteractable
{
    /// <summary>Transform used for the gaze cone-search distance/angle test.</summary>
    Transform GazeTransform { get; }

    /// <summary>True when this target is active and ready to be gazed/confirmed.</summary>
    bool IsGazeAvailable { get; }

    void OnGazeEnter();
    void OnGazeExit();

    /// <summary>Confirm button pressed while this target is gazed.</summary>
    void OnGazeConfirm();
}

/// <summary>
/// Lightweight registry so the gaze cone-search can iterate only the live
/// interactables instead of scanning every object each frame. Interactables
/// register in OnEnable and unregister in OnDisable.
/// </summary>
public static class GazeRegistry
{
    public static readonly List<IGazeInteractable> Active = new List<IGazeInteractable>();

    public static void Register(IGazeInteractable t)
    {
        if (t != null && !Active.Contains(t)) Active.Add(t);
    }

    public static void Unregister(IGazeInteractable t)
    {
        Active.Remove(t);
    }
}

```

### Assets\Scripts\IngredientInteractable.cs
```csharp
using UnityEngine;

/// <summary>
/// An ingredient the player can pick up and carry. This is now a passive marker:
/// GrabSystem owns the actual grab/carry/release. This component just provides identity
/// (ingredientName), gaze highlight, "home" position for return-on-drop, and step-aware
/// availability so the gaze/grab cone only targets it when it makes sense.
/// </summary>
public class IngredientInteractable : MonoBehaviour, IGazeInteractable
{
    [Header("Settings")]
    public string ingredientName = "Chicken";
    public bool consumeOnUse = true;        // hide after a correct add to the pot
    [Tooltip("After being diced at the cutting board, where do the diced cubes appear? " +
             "ON: spawn at this ingredient's original spot (e.g. a serving plate placed there). " +
             "OFF: stay on the cutting board.")]
    public bool dicedReturnsHome = true;
    public AudioClip pickupSound;

    [Header("Held pose â€” shared by ALL ingredients (turn editPose on to tweak with gizmo)")]
    public bool editPose = false;
    public static Vector3 HeldLocalPos = new Vector3(0.0133f, -0.0011f, -0.0338f);
    public static Vector3 HeldLocalEuler = new Vector3(1.279f, 15.170f, 359.575f);

    [HideInInspector] public bool placedOnBoard;   // sitting on the cutting board
    [HideInInspector] public bool heldBySystem;    // currently carried by GrabSystem

    Renderer rend;
    Color originalColor;
    Vector3 homePos;
    Quaternion homeRot;
    bool homeCaptured;

    RecipeManager rmCache;
    RecipeManager RM => rmCache != null ? rmCache : (rmCache = FindFirstObjectByType<RecipeManager>());

    void Awake()
    {
        rend = GetComponentInChildren<Renderer>();
        if (rend != null) originalColor = rend.material.color;
        if (GetComponent<Collider>() == null)
        {
            var col = gameObject.AddComponent<BoxCollider>();
            col.isTrigger = false;
        }
        CaptureHome();
    }

    void OnEnable()  => GazeRegistry.Register(this);
    void OnDisable() => GazeRegistry.Unregister(this);

    public void CaptureHome() { homePos = transform.position; homeRot = transform.rotation; homeCaptured = true; }
    public void ReturnHome()  { if (homeCaptured) { transform.position = homePos; transform.rotation = homeRot; } }
    public void SetColliders(bool on) { foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = on; }
    public Vector3 HomePos => homeCaptured ? homePos : transform.position;
    public bool HomeCaptured => homeCaptured;

    /// <summary>Apply the shared held pose while parented to the hand.</summary>
    public void ApplyHeldPose()
    {
        transform.localPosition = HeldLocalPos;
        transform.localEulerAngles = HeldLocalEuler;
    }

    void Update()
    {
        // Edit Pose: drag/rotate with the gizmo while held -> the shared pose follows, and
        // the values are written to ingredient_pose.txt so they can be baked.
        if (editPose && heldBySystem && transform.parent != null)
        {
            HeldLocalPos = transform.localPosition;
            HeldLocalEuler = transform.localEulerAngles;
            try
            {
                System.IO.File.WriteAllText(
                    System.IO.Path.Combine(Application.dataPath, "..", "ingredient_pose.txt"),
                    $"HeldLocalPos=({HeldLocalPos.x:F4}, {HeldLocalPos.y:F4}, {HeldLocalPos.z:F4})\n" +
                    $"HeldLocalEuler=({HeldLocalEuler.x:F3}, {HeldLocalEuler.y:F3}, {HeldLocalEuler.z:F3})\n");
            }
            catch { }
        }
    }

    // True when this ingredient is what the current Cut step wants brought to the board.
    public bool IsCutTargetNow =>
        RM != null && RM.CurrentStepType == RecipeManager.StepType.Cut
        && RM.CurrentRequiredIngredient == ingredientName;
    public bool CanGoToBoardNow => IsCutTargetNow;

    // â”€â”€ IGazeInteractable â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
    public Transform GazeTransform => transform;
    // True when this ingredient is what the current Measure step wants poured.
    public bool IsMeasureTargetNow =>
        RM != null && RM.CurrentStepType == RecipeManager.StepType.Measure
        && RM.CurrentRequiredIngredient == ingredientName;

    // Strict gaze: only the ingredient the recipe currently needs is grabbable.
    // Prevents accidentally grabbing soy sauce / vinegar / bay leaves on the way
    // to the stove when the step actually needs (say) the Pan.
    public bool IsGazeAvailable =>
        isActiveAndEnabled && !heldBySystem && !placedOnBoard
        && RM != null
        && RM.CurrentRequiredIngredient == ingredientName;
    public void OnGazeEnter() { if (rend != null) rend.material.color = Color.yellow; }
    public void OnGazeExit()  { if (rend != null) rend.material.color = originalColor; }
    public void OnGazeConfirm() { /* GrabSystem owns grab/release */ }
}

```

### Assets\Scripts\KnifeGrabbable.cs
```csharp
using UnityEngine;

/// <summary>
/// The kitchen knife as a carryable tool. GrabSystem grabs/holds/releases it.
/// This component supplies the in-hand pose/scale and the return-home transform.
/// </summary>
public class KnifeGrabbable : MonoBehaviour, IGazeInteractable
{
    [Header("Held pose (tweak live, then bake)")]
    public Vector3 heldLocalPos = new Vector3(-0.0774f, 0.0366f, 0.1761f);
    public Vector3 heldLocalEuler = new Vector3(354.792f, 82.727f, 161.726f);
    [Range(0f, 1f)] public float grip = 0.5f;
    [Tooltip("Multiplier on the knife's real-world size while held (1 = unchanged).")]
    public float sizeMultiplier = 1f;

    [Tooltip("ON: stop auto-posing so you can drag/rotate the knife with the gizmo while held; " +
             "Held Local Pos/Euler auto-fill with the result. Turn OFF (or tell me the values) to bake.")]
    public bool editPose = false;

    [HideInInspector] public bool heldBySystem;

    RecipeManager rm;
    Transform origParent;
    Vector3 origLocalPos, origLocalScale, origWorldScale;
    Quaternion origLocalRot;

    void OnEnable()  => GazeRegistry.Register(this);
    void OnDisable() => GazeRegistry.Unregister(this);

    void Awake()
    {
        rm = FindFirstObjectByType<RecipeManager>();
        origParent = transform.parent;
        origLocalPos = transform.localPosition;
        origLocalRot = transform.localRotation;
        origLocalScale = transform.localScale;
        origWorldScale = transform.lossyScale;
    }

    void Update()
    {
        // While editing the held pose with the gizmo, read the live transform back into
        // the fields so you can copy the final numbers (GrabSystem skips ApplyHeldPose then).
        if (editPose && heldBySystem && transform.parent != null)
        {
            heldLocalPos = transform.localPosition;
            heldLocalEuler = transform.localEulerAngles;
            try
            {
                System.IO.File.WriteAllText(
                    System.IO.Path.Combine(Application.dataPath, "..", "knife_pose.txt"),
                    $"heldLocalPos=({heldLocalPos.x:F4}, {heldLocalPos.y:F4}, {heldLocalPos.z:F4})\n" +
                    $"heldLocalEuler=({heldLocalEuler.x:F3}, {heldLocalEuler.y:F3}, {heldLocalEuler.z:F3})\n" +
                    $"sizeMultiplier={sizeMultiplier}\ngrip={grip}\n");
            }
            catch { }
        }
    }

    bool CutPhase => rm != null && rm.CurrentStepType == RecipeManager.StepType.Cut;

    // â”€â”€ IGazeInteractable (so the grab cone can find it; only during cutting) â”€â”€
    public Transform GazeTransform => transform;
    public bool IsGazeAvailable => isActiveAndEnabled && CutPhase && !heldBySystem;
    public void OnGazeEnter() { }
    public void OnGazeExit() { }
    public void OnGazeConfirm() { }

    public void EquipTo(Transform attach)
    {
        transform.SetParent(attach, false);
        ApplyHeldPose(attach);
        heldBySystem = true;
    }

    public void ApplyHeldPose(Transform attach)
    {
        if (attach == null) return;
        transform.localPosition = heldLocalPos;
        transform.localEulerAngles = heldLocalEuler;
        Vector3 pls = attach.lossyScale;
        transform.localScale = new Vector3(
            SafeDiv(origWorldScale.x, pls.x),
            SafeDiv(origWorldScale.y, pls.y),
            SafeDiv(origWorldScale.z, pls.z)) * sizeMultiplier;
    }

    public void RestoreHome()
    {
        transform.SetParent(origParent, false);
        transform.localPosition = origLocalPos;
        transform.localRotation = origLocalRot;
        transform.localScale = origLocalScale;
        heldBySystem = false;
    }

    static float SafeDiv(float a, float b) => Mathf.Abs(b) < 1e-5f ? a : a / b;
}

```

### Assets\Scripts\menumanager.cs
```csharp
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

public class menumanager : MonoBehaviour
{
    public GameObject confirmPanel;
    public TextMeshProUGUI confirmText;
    private string selectedScene;

    void Start() { confirmPanel.SetActive(false); }

    public void ShowAdobo() { Show("Let's cook Adobo?", "AdoboScene"); }
    public void ShowSinigang() { Show("Let's cook Sinigang?", "SinigangScene"); }
    public void ShowKaldereta() { Show("Let's cook Kaldereta?", "KalderetaScene"); }
    public void ShowCurry() { Show("Let's cook Chicken Curry?", "CurryScene"); }

    void Show(string text, string scene)
    {
        selectedScene = scene;
        confirmText.text = text;
        confirmPanel.SetActive(true);
    }

    public void ConfirmYes() { SceneManager.LoadScene(selectedScene); }
    public void HidePanel() { confirmPanel.SetActive(false); }
}
```

### Assets\Scripts\ProfileSceneController.cs
```csharp
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

public class ProfileSceneController : MonoBehaviour
{
    public TMP_InputField nameInput;
    public TMP_InputField sectionInput;
    public TextMeshProUGUI welcomeText;

    public string targetSceneName = "MainMenu";

    void Start()
    {
        // Pre-fill if previously saved
        if (nameInput != null)    nameInput.text = StudentProfile.StudentName == "Anonymous" ? "" : StudentProfile.StudentName;
        if (sectionInput != null) sectionInput.text = StudentProfile.StudentSection == "N/A" ? "" : StudentProfile.StudentSection;

        UpdateWelcome();
    }

    public void SaveAndContinue()
    {
        string n = nameInput != null ? nameInput.text.Trim() : "";
        string s = sectionInput != null ? sectionInput.text.Trim() : "";

        if (string.IsNullOrEmpty(n))
        {
            if (welcomeText) { welcomeText.text = "Please enter your name."; welcomeText.color = Color.red; }
            return;
        }

        StudentProfile.StudentName = n;
        StudentProfile.StudentSection = string.IsNullOrEmpty(s) ? "N/A" : s;

        UpdateWelcome();
        Invoke(nameof(LoadMenu), 0.5f);
    }

    public void SkipAndContinue()
    {
        StudentProfile.StudentName = "Anonymous";
        StudentProfile.StudentSection = "N/A";
        LoadMenu();
    }

    void LoadMenu()
    {
        SceneManager.LoadScene(targetSceneName);
    }

    void UpdateWelcome()
    {
        if (welcomeText == null) return;
        welcomeText.text = $"Welcome, {StudentProfile.StudentName}!";
        welcomeText.color = new Color(0.5f, 1f, 0.5f);
    }
}

```

### Assets\Scripts\RecipeManager.cs
```csharp
using UnityEngine;
using TMPro;
using System.Collections;

public class RecipeManager : MonoBehaviour
{
    [Header("UI References")]
    public TextMeshProUGUI instructionText;
    public TextMeshProUGUI stepCounterText;
    public TextMeshProUGUI recipeTitleText;
    public TextMeshProUGUI feedbackText;     // NEW â€” shows âœ“/âœ— feedback
    public TextMeshProUGUI scoreText;        // NEW â€” score display
    public GameObject nextStepButton;
    public GameObject completionPanel;

    // â”€â”€ Recipe Step Definition â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
    public enum StepType
    {
        Add,      // grab ingredient -> drop in pot (the original mechanic)
        Cut,      // slice an ingredient at the cutting board N times
        Measure,  // pour N tablespoons of an ingredient
        Stir,     // hold-stir the pot for `duration` seconds
        Cook      // wait out a (compressed) simmer timer of `duration` seconds
    }

    [System.Serializable]
    public class RecipeStep
    {
        public string instruction;
        public string requiredIngredient;  // empty = no ingredient needed (info step)
        public StepType type = StepType.Add;
        public int requiredQuantity = 0;    // Measure: tbsp; Cut: slices
        public float duration = 0f;         // Stir/Cook: seconds (compressed)
    }

    // â”€â”€ All Recipes â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
    static readonly RecipeStep[] AdoboSteps = {
        new() { instruction = "Cut the Chicken: carry it to the board, hold the knife, press CHOP x9.", type = StepType.Cut, requiredIngredient = "Chicken", requiredQuantity = 9 },
        new() { instruction = "Cut the Garlic: carry it to the board, hold the knife, press CHOP x6.",  type = StepType.Cut, requiredIngredient = "Garlic",  requiredQuantity = 6 },
        new() { instruction = "Place the Chicken in the pot.",            requiredIngredient = "Chicken" },
        new() { instruction = "Hold the SoySauce over the pot. Pour 2 tbsp (press CHOP/POUR).", type = StepType.Measure, requiredIngredient = "SoySauce", requiredQuantity = 2 },
        new() { instruction = "Hold the Vinegar over the pot. Pour 1 tbsp.",                    type = StepType.Measure, requiredIngredient = "Vinegar",  requiredQuantity = 1 },
        new() { instruction = "Add the crushed Garlic.",                  requiredIngredient = "Garlic" },
        new() { instruction = "Add Bay Leaves for aroma.",                requiredIngredient = "BayLeaves" },
        new() { instruction = "Place a Pan on the stove.",                requiredIngredient = "Pan" },
        new() { instruction = "Stir the pot â€” HOLD the action button.",   type = StepType.Stir, duration = 3f },
        new() { instruction = "Simmer 20 min (compressed). Wait...",      type = StepType.Cook, duration = 15f },
        new() { instruction = "Adobo is done. Serve hot!",                requiredIngredient = "" }
    };

    static readonly RecipeStep[] SinigangSteps = {
        new() { instruction = "Add Pork to the boiling pot.",             requiredIngredient = "Pork" },
        new() { instruction = "Drop in the Tomato.",                      requiredIngredient = "Tomato" },
        new() { instruction = "Add the Onion.",                           requiredIngredient = "Onion" },
        new() { instruction = "Add Sinigang Mix for the sour broth.",     requiredIngredient = "SinigangMix" },
        new() { instruction = "Add sliced Radish.",                       requiredIngredient = "Radish" },
        new() { instruction = "Add the Kangkong (water spinach).",        requiredIngredient = "Kangkong" },
        new() { instruction = "Simmer 2 minutes. Serve hot!",             requiredIngredient = "" }
    };

    static readonly RecipeStep[] KalderetaSteps = {
        new() { instruction = "Add Beef to the pot.",                     requiredIngredient = "Beef" },
        new() { instruction = "Pour in the Tomato Sauce.",                requiredIngredient = "TomatoSauce" },
        new() { instruction = "Add the Potato cubes.",                    requiredIngredient = "Potato" },
        new() { instruction = "Add the Carrot slices.",                   requiredIngredient = "Carrot" },
        new() { instruction = "Stir in the Liver Spread.",                requiredIngredient = "LiverSpread" },
        new() { instruction = "Add Bell Pepper.",                         requiredIngredient = "BellPepper" },
        new() { instruction = "Simmer until tender. Serve!",              requiredIngredient = "" }
    };

    static readonly RecipeStep[] CurrySteps = {
        new() { instruction = "Add Chicken to the pot.",                  requiredIngredient = "Chicken" },
        new() { instruction = "Add Garlic.",                              requiredIngredient = "Garlic" },
        new() { instruction = "Sprinkle in the Curry Powder.",            requiredIngredient = "CurryPowder" },
        new() { instruction = "Pour in the Coconut Milk.",                requiredIngredient = "CoconutMilk" },
        new() { instruction = "Add the Potato.",                          requiredIngredient = "Potato" },
        new() { instruction = "Add the Carrot.",                          requiredIngredient = "Carrot" },
        new() { instruction = "Simmer 20 min. Serve hot!",                requiredIngredient = "" }
    };

    // â”€â”€ Runtime State â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
    RecipeStep[] currentSteps;
    int currentStep = 0;
    int score = 100;
    int errorCount = 0;
    string recipeName;
    float startTime;

    int measureCount = 0;  // Measure step: how many tbsp poured so far
    public int MeasureCount => measureCount;

    bool HasStep => currentSteps != null && currentStep < currentSteps.Length;



... [TRUNCATED - file is 12707 characters total] ...
```

### Assets\Scripts\Reticle.cs
```csharp
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System.Collections.Generic;

/// <summary>
/// Reticle in center of view:
/// - Default: small white dot
/// - When targeting button/ingredient: cyan ring fills up
///
/// Hover detection uses TWO methods (whichever hits first wins):
/// 1. UI raycast via EventSystem (GraphicRaycaster on each Canvas) â€” RELIABLE for UI buttons
/// 2. Physics.Raycast for 3D world objects (ingredients with colliders)
///
/// The UI raycast path bypasses Unity's broken handling of BoxColliders on
/// RectTransform-based objects, which is why the old physics-only flow could
/// not register hits against gaze buttons living on a world-space Canvas.
/// </summary>
public class Reticle : MonoBehaviour
{
    [Header("References")]
    public Camera headCamera;       // LeftEye (raycast source)
    public Image dot;               // small white dot (always visible)
    public Image ring;              // cyan ring (visible when hovering)

    [Header("Settings")]
    public float maxRayDistance = 20f;
    public float gazeTime = 1.2f;
    public float reticleDistance = 1.5f;  // how far in front of camera

    Transform currentTarget = null;
    float gazeTimer = 0f;
    float _lastLogTime = 0f;

    // Reused per-frame scratch buffer for EventSystem.RaycastAll
    static readonly List<RaycastResult> s_uiHits = new List<RaycastResult>();

    void Awake()
    {
        if (headCamera == null) headCamera = Camera.main;
        if (ring != null) ring.fillAmount = 0f;
    }

    void LateUpdate()
    {
        if (headCamera == null) return;

        // Cast a ray to find what we're looking at, so the reticle can sit
        // ON the surface (instead of always floating at a fixed distance and
        // appearing to clip through objects).
        Ray sightRay = new Ray(headCamera.transform.position, headCamera.transform.forward);
        float dotDistance = reticleDistance;
        if (Physics.Raycast(sightRay, out RaycastHit sightHit, maxRayDistance))
        {
            // Sit a bit in front of the surface to avoid z-fight
            dotDistance = Mathf.Min(reticleDistance, sightHit.distance - 0.05f);
            if (dotDistance < 0.3f) dotDistance = 0.3f;  // don't get too close

            // Diagnostic: log what we're aiming at (once per second)
            if (Time.time - _lastLogTime > 1f)
            {
                _lastLogTime = Time.time;
                Debug.Log($"[Reticle] Aimed at: {sightHit.collider.name} (dist={sightHit.distance:F2}m, has-GazeButton={(sightHit.collider.GetComponentInParent<GazeButton>() != null)}, has-Ingredient={(sightHit.collider.GetComponentInParent<IngredientInteractable>() != null)})");
            }
        }
        transform.position = headCamera.transform.position
            + headCamera.transform.forward * dotDistance;
        transform.rotation = headCamera.transform.rotation;

        bool hovering = false;
        Transform hitTarget = null;
        bool isButton = false;

        // â”€â”€ 1. UI raycast via EventSystem (catches GazeButtons on world-space canvases) â”€â”€
        var btnUI = UIRaycastForGazeButton();
        if (btnUI != null)
        {
            hovering = true;
            hitTarget = btnUI.transform;
            isButton = true;
        }

        // â”€â”€ 2. Physics raycast (catches 3D world ingredients) â”€â”€
        if (!hovering)
        {
            Ray ray = new Ray(headCamera.transform.position, headCamera.transform.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, maxRayDistance))
            {
                var proxy = hit.collider.GetComponentInParent<ButtonColliderProxy>();
                var btn = proxy != null ? proxy.button : hit.collider.GetComponentInParent<GazeButton>();
                var ing = hit.collider.GetComponentInParent<IngredientInteractable>();

                if (btn != null || ing != null)
                {
                    hovering = true;
                    hitTarget = hit.collider.transform;
                }
            }
        }

        // â”€â”€ Update gaze timer + ring fill â”€â”€
        if (hovering)
        {
            if (currentTarget != hitTarget)
            {
                currentTarget = hitTarget;
                gazeTimer = 0f;
            }
            gazeTimer += Time.deltaTime;
            if (ring != null) ring.fillAmount = Mathf.Clamp01(gazeTimer / gazeTime);
        }
        else
        {
            currentTarget = null;
            gazeTimer = 0f;
            if (ring != null) ring.fillAmount = 0f;
        }

        // Show/hide
        if (dot != null) dot.gameObject.SetActive(!hovering);
        if (ring != null) ring.gameObject.SetActive(hovering);
    }

    /// <summary>
    /// Raycasts the UI EventSystem at the screen-center of the head camera
    /// (accounting for the camera's split-screen viewport) and returns the
    /// topmost GazeButton found, if any.
    /// </summary>
    GazeButton UIRaycastForGazeButton()
    {
        if (EventSystem.current == null) return null;

        // For stereo split-screen LeftEye (viewport 0,0,0.5,1), the *center of
        // its rendered region* in screen space is (Screen.width * 0.25, Screen.height * 0.5).
        // For a full-screen camera (rect 0,0,1,1), this collapses to the center.
        var r = headCamera.rect;
        Vector2 center = new Vector2(
            (r.x + r.width * 0.5f) * Screen.width,
            (r.y + r.height * 0.5f) * Screen.height);

        var ped = new PointerEventData(EventSystem.current) { position = center };
        s_uiHits.Clear();
        EventSystem.current.RaycastAll(ped, s_uiHits);

        foreach (var hit in s_uiHits)
        {
            var btn = hit.gameObject.GetComponentInParent<GazeButton>();
            if (btn != null) return btn;
        }
        return null;
    }
}

```

### Assets\Scripts\SceneRecipeBootstrap.cs
```csharp
using UnityEngine;

/// <summary>
/// Set PlayerPrefs "Recipe" key BEFORE RecipeManager.Start() runs.
/// Runs early via DefaultExecutionOrder.
/// </summary>
[DefaultExecutionOrder(-1000)]
public class SceneRecipeBootstrap : MonoBehaviour
{
    public string recipeName = "Adobo";

    void Awake()
    {
        PlayerPrefs.SetString("Recipe", recipeName);
        PlayerPrefs.Save();
    }
}

```

### Assets\Scripts\SettingsManager.cs
```csharp
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

public class SettingsManager : MonoBehaviour
{
    [Header("UI Refs")]
    public GameObject settingsPanel;       // the popup
    public TextMeshProUGUI soundLabel;     // shows "Sound: ON" / "OFF"

    bool soundOn = true;

    void Start()
    {
        soundOn = PlayerPrefs.GetInt("SoundOn", 1) == 1;
        AudioListener.volume = soundOn ? 1f : 0f;
        UpdateSoundLabel();
        if (settingsPanel) settingsPanel.SetActive(false);
    }

    public void OpenSettings()
    {
        if (settingsPanel) settingsPanel.SetActive(true);
    }

    public void CloseSettings()
    {
        if (settingsPanel) settingsPanel.SetActive(false);
    }

    public void ToggleSound()
    {
        soundOn = !soundOn;
        AudioListener.volume = soundOn ? 1f : 0f;
        PlayerPrefs.SetInt("SoundOn", soundOn ? 1 : 0);
        PlayerPrefs.Save();
        UpdateSoundLabel();
    }

    public void RestartScene()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    public void BackToMenu()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene("MainMenu");
    }

    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void UpdateSoundLabel()
    {
        if (soundLabel != null)
            soundLabel.text = soundOn ? "Sound: ON" : "Sound: OFF";
    }
}

```

### Assets\Scripts\SlicedIngredient.cs
```csharp
using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Attached to an ingredient that uses pre-cut chunks (chicken, garlic) instead
/// of the legacy cube primitives. The chunks are instanced into the scene under
/// this object once (by BuildSlicedIngredients.cs), in their authored relative
/// positions, so the whole assembly LOOKS like a single intact ingredient.
///
/// When the player chops:
///   - Chicken (Chunk mode):   one chunk pops off per chop and falls aside
///   - Garlic  (Mince mode):   a wave of tiny bits appears per chop (revealed
///                              from initially-hidden minced fragments)
///
/// On Dice (final chop), CuttingStation hides the original whole ingredient,
/// keeps the chunks visible on the board, and groups them as the new grabbable
/// for the later Add step â€” same contract as the old cube spawner.
/// </summary>
public class SlicedIngredient : MonoBehaviour
{
    public enum Mode { Chunks, Mince }

    [Header("Setup (filled by BuildSlicedIngredients.cs)")]
    public Mode mode = Mode.Chunks;
    [Tooltip("All pre-cut chunks, children of this GO. In Chunks mode each one " +
             "represents a real cut piece. In Mince mode each one is a tiny bit.")]
    public List<Transform> chunks = new List<Transform>();
    [Tooltip("Mesh that represents the whole un-cut ingredient. Hidden once the " +
             "first chunk is revealed so the chunks-only view takes over.")]
    public Renderer wholeRenderer;

    [Header("Chunk mode (chicken-style)")]
    [Tooltip("Random direction-and-strength a popped-off chunk drifts before settling on the board.")]
    public float chunkPopForce = 0.06f;
    public float chunkSettleTime = 0.45f;

    [Header("Mince mode (garlic-style)")]
    [Tooltip("Bits revealed per chop. Total bits / total chops.")]
    public int bitsPerChop = 18;

    // Reveal state â€” pieces still hidden / waiting to appear.
    readonly List<Transform> queue = new List<Transform>();
    bool initialised;

    void Awake() { Initialise(); }

    void Initialise()
    {
        if (initialised) return;
        initialised = true;

        // Both modes start the same way: the WHOLE ingredient mesh stays visible (the
        // player carries/sees a whole chicken or garlic), and the pre-cut pieces start
        // HIDDEN. The whole mesh is hidden only on the first chop (see RevealNext), and
        // the pieces appear one wave per chop from there.
        foreach (var c in chunks)
            if (c != null) c.gameObject.SetActive(false);
        queue.Clear();
        foreach (var c in chunks) if (c != null) queue.Add(c);
    }

    /// <summary>How many "reveal events" are still available (drives required-chop count).</summary>
    public int RemainingActions
    {
        get
        {
            if (mode == Mode.Mince) return Mathf.CeilToInt(queue.Count / (float)Mathf.Max(1, bitsPerChop));
            return queue.Count;
        }
    }

    /// <summary>Called once per chop. Returns true if anything was revealed.</summary>
    public bool RevealNext()
    {
        Initialise();
        if (queue.Count == 0) return false;

        // First chop hides the whole-ingredient placeholder mesh (if any) so what
        // the player sees from then on is the chunks themselves.
        if (wholeRenderer != null && wholeRenderer.enabled) wholeRenderer.enabled = false;

        if (mode == Mode.Mince)
        {
            int n = Mathf.Min(bitsPerChop, queue.Count);
            for (int i = 0; i < n; i++)
            {
                var t = queue[0]; queue.RemoveAt(0);
                if (t != null) t.gameObject.SetActive(true);
            }
            return true;
        }
        else
        {
            // Chunks mode: take the LAST queued chunk, make it appear, and pop it
            // sideways onto the board so the chicken visibly falls into pieces.
            int last = queue.Count - 1;
            var t = queue[last]; queue.RemoveAt(last);
            if (t != null) { t.gameObject.SetActive(true); StartCoroutine(PopChunk(t)); }
            return true;
        }
    }

    System.Collections.IEnumerator PopChunk(Transform t)
    {
        Vector3 start = t.localPosition;
        Vector2 dir = Random.insideUnitCircle;
        Vector3 end = start + new Vector3(dir.x, 0.01f, dir.y) * chunkPopForce;
        float u = 0f;
        while (u < 1f)
        {
            u += Time.deltaTime / Mathf.Max(0.05f, chunkSettleTime);
            float e = 1f - (1f - u) * (1f - u);   // ease-out
            t.localPosition = Vector3.Lerp(start, end, e);
            yield return null;
        }
        t.localPosition = end;
    }

    /// <summary>After dicing completes, transfer the chunks under newParent so they
    /// stay on the board even when the original ingredient GO gets disabled.</summary>
    public void DetachChunksTo(Transform newParent)
    {
        Initialise();
        foreach (var c in chunks)
        {
            if (c == null) continue;
            if (!c.gameObject.activeSelf) c.gameObject.SetActive(true);   // make sure mince bits are all visible at the end
            c.SetParent(newParent, true);
        }
        chunks.Clear();
    }
}

```

### Assets\Scripts\StirStation.cs
```csharp
using UnityEngine;

/// <summary>
/// Stir orchestrator. Active only during a Stir step. The player must be near the pot
/// and HOLD the action/chop button â€” the stir progress fills over RecipeStep.duration
/// seconds. When full, the step advances.
/// </summary>
public class StirStation : MonoBehaviour
{
    [Header("Refs (wired by BuildCookingStations.cs)")]
    public TextMesh guideLabel;     // world-space text near the pot

    RecipeManager rm;
    GrabSystem grab;
    float progress;
    bool armed;

    void Awake()
    {
        rm = FindFirstObjectByType<RecipeManager>();
        grab = FindFirstObjectByType<GrabSystem>();
    }

    bool IsStirStep => rm != null && rm.CurrentStepType == RecipeManager.StepType.Stir;

    void Update()
    {
        bool stir = IsStirStep;
        if (stir != armed) { armed = stir; progress = 0f; }
        if (!stir)
        {
            if (grab != null && grab.Hand != null) grab.Hand.PlayStir(false);
            UpdateGuide(0f, 0f);
            return;
        }

        float need = Mathf.Max(0.5f, rm.CurrentDuration);
        bool nearPot = grab != null && grab.PlayerNearPot();
        bool holding = grab != null && grab.IsActionHeld();
        bool stirring = nearPot && holding;

        // Drive the hand's looping stir animation only while actually stirring.
        if (grab != null && grab.Hand != null) grab.Hand.PlayStir(stirring);

        if (stirring)
        {
            progress += Time.deltaTime;
            if (progress >= need)
            {
                progress = need;
                rm.CompleteCurrentStep(0, "[OK] Stirred!");
            }
        }

        UpdateGuide(progress, need);
    }

    void UpdateGuide(float p, float n)
    {
        if (guideLabel == null) return;
        if (!IsStirStep) { guideLabel.text = ""; return; }
        if (grab == null || !grab.PlayerNearPot())
            guideLabel.text = "Lapit sa POT";
        else
            guideLabel.text = $"STIR â€” hold action button\n{p:F1} / {n:F1}s";
    }
}

```

### Assets\Scripts\StudentProfile.cs
```csharp
using UnityEngine;
using TMPro;
using UnityEngine.UI;

/// <summary>
/// Manages student name + section input on MainMenu.
/// Uses Android native keyboard or InputField.
/// </summary>
public class StudentProfile : MonoBehaviour
{
    [Header("Input Fields")]
    public TMP_InputField nameInput;
    public TMP_InputField sectionInput;

    [Header("Display")]
    public TextMeshProUGUI welcomeText;
    public TextMeshProUGUI dataPathText;

    public static string StudentName
    {
        get => PlayerPrefs.GetString("StudentName", "Anonymous");
        set { PlayerPrefs.SetString("StudentName", value); PlayerPrefs.Save(); }
    }

    public static string StudentSection
    {
        get => PlayerPrefs.GetString("StudentSection", "N/A");
        set { PlayerPrefs.SetString("StudentSection", value); PlayerPrefs.Save(); }
    }

    void Start()
    {
        if (nameInput != null)    nameInput.text = StudentName;
        if (sectionInput != null) sectionInput.text = StudentSection;

        UpdateWelcome();

        if (dataPathText != null)
            dataPathText.text = $"Data: {DataLogger.GetFilePath()}";
    }

    public void SaveProfile()
    {
        if (nameInput != null && !string.IsNullOrWhiteSpace(nameInput.text))
            StudentName = nameInput.text.Trim();
        if (sectionInput != null && !string.IsNullOrWhiteSpace(sectionInput.text))
            StudentSection = sectionInput.text.Trim();

        UpdateWelcome();
    }

    void UpdateWelcome()
    {
        if (welcomeText != null)
            welcomeText.text = $"Welcome, {StudentName} ({StudentSection})";
    }
}

```

### Assets\Scripts\VRStereoRig.cs
```csharp
using UnityEngine;

/// <summary>
/// Manages a proper stereo VR camera rig (left + right eye).
/// Adjust IPD at runtime/editor to fix "duling" or blurry stereo.
/// </summary>
[ExecuteAlways]
public class VRStereoRig : MonoBehaviour
{
    [Header("Cameras")]
    public Camera leftEye;
    public Camera rightEye;

    [Header("Eye Settings")]
    [Tooltip("Distance between eyes in meters. Average human IPD is 0.063m (63mm). Lower if too crossed.")]
    public float ipd = 0.063f;

    [Tooltip("Field of View for each eye. Lower = zoomed in, higher = wide angle")]
    public float fov = 90f;

    [Tooltip("How much each eye converges toward center. 0 = parallel (recommended for distance). Small positive value for close objects.")]
    public float convergence = 0f;

    void OnValidate() { Apply(); }
    void Start() { Apply(); }

    public void Apply()
    {
        if (leftEye != null)
        {
            leftEye.transform.localPosition = new Vector3(-ipd / 2f, 0, 0);
            leftEye.transform.localRotation = Quaternion.Euler(0, convergence, 0);
            leftEye.fieldOfView = fov;
            leftEye.rect = new Rect(0, 0, 0.5f, 1);
            leftEye.stereoTargetEye = StereoTargetEyeMask.None;
            leftEye.tag = "MainCamera";
        }
        if (rightEye != null)
        {
            rightEye.transform.localPosition = new Vector3(ipd / 2f, 0, 0);
            rightEye.transform.localRotation = Quaternion.Euler(0, -convergence, 0);
            rightEye.fieldOfView = fov;
            rightEye.rect = new Rect(0.5f, 0, 0.5f, 1);
            rightEye.stereoTargetEye = StereoTargetEyeMask.None;
        }
    }
}

```

### Assets\Scripts\Firebase\LoginSceneController.cs
```csharp
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using System.Threading.Tasks;

public class LoginSceneController : MonoBehaviour
{
    [Header("UI")]
    public TMP_InputField emailInput;
    public TMP_InputField passwordInput;
    public Button loginButton;
    public TextMeshProUGUI statusText;
    public TextMeshProUGUI buttonLabel;
    public GameObject loadingSpinner;

    [Header("Scene")]
    public string nextScene = "MainMenu";

    void Start()
    {
        if (loginButton) loginButton.onClick.AddListener(OnLoginClicked);
        if (statusText) statusText.text = "";
        if (loadingSpinner) loadingSpinner.SetActive(false);

        // Show waiting message while Firebase initializes
        if (FirebaseManager.Instance != null && !FirebaseManager.Instance.IsReady)
        {
            SetStatus("Connecting to server...", Color.gray);
            FirebaseManager.OnReady += OnFirebaseReady;
        }
        else if (FirebaseManager.Instance != null)
        {
            OnFirebaseReady();
        }
    }

    void OnDestroy()
    {
        FirebaseManager.OnReady -= OnFirebaseReady;
    }

    void OnFirebaseReady()
    {
        SetStatus("", Color.white);
        Debug.Log("[Login] Firebase ready");
    }

    async void OnLoginClicked()
    {
        if (FirebaseManager.Instance == null || !FirebaseManager.Instance.IsReady)
        {
            SetStatus("Server not ready. Please wait...", Color.yellow);
            return;
        }

        string email = emailInput?.text?.Trim() ?? "";
        string password = passwordInput?.text ?? "";

        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password))
        {
            SetStatus("Enter email and password.", Color.yellow);
            return;
        }

        SetBusy(true, "Logging in...");
        var result = await AuthManager.LoginAsync(email, password);
        SetBusy(false, "");

        if (result.Success)
        {
            AuthManager.CurrentStudent = result.Student;
            SetStatus($"Welcome, {result.Student.DisplayName}!", Color.green);
            await Task.Delay(800);
            SceneManager.LoadScene(nextScene);
        }
        else
        {
            SetStatus(result.ErrorMessage, new Color(1f, 0.4f, 0.4f));
        }
    }

    void SetStatus(string msg, Color color)
    {
        if (statusText == null) return;
        statusText.text = msg;
        statusText.color = color;
    }

    void SetBusy(bool busy, string label)
    {
        if (loginButton) loginButton.interactable = !busy;
        if (buttonLabel) buttonLabel.text = busy ? label : "LOGIN";
        if (loadingSpinner) loadingSpinner.SetActive(busy);
    }
}

```

### Assets\Scripts\Firebase\WebRTCStreamer.cs
```csharp
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.WebRTC;
using Firebase.Database;
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// Listens for teacher view requests via Firebase RTDB.
/// Uses a separate "shadow" camera that mirrors LeftEye so the phone screen keeps rendering normally.
/// Persists across scene changes (DontDestroyOnLoad).
/// </summary>
public class WebRTCStreamer : MonoBehaviour
{
    public static WebRTCStreamer Instance { get; private set; }

    [Header("Stream Settings")]
    public int width = 640;
    public int height = 360;

    RTCPeerConnection pc;
    VideoStreamTrack videoTrack;
    RenderTexture renderTexture;
    Camera streamCamera;        // our shadow camera that renders to texture
    Camera trackedCamera;       // the LeftEye / main camera we follow
    DatabaseReference streamRef;
    string currentStudentId;
    bool streaming = false;
    Coroutine webrtcUpdateRoutine;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (streamRef != null)
            streamRef.Child("request").ValueChanged -= OnRequestChanged;
        StopStream();
    }

    void Start()
    {
        try { TryStart(); }
        catch (System.Exception ex) { Debug.LogError($"[WebRTC] Start: {ex.Message}"); }
    }

    void TryStart()
    {
        if (FirebaseManager.Instance == null || !FirebaseManager.Instance.IsReady)
        {
            FirebaseManager.OnReady += OnFirebaseReady;
            return;
        }
        OnFirebaseReady();
    }

    void OnFirebaseReady()
    {
        FirebaseManager.OnReady -= OnFirebaseReady;
        if (AuthManager.CurrentStudent == null) return;
        currentStudentId = AuthManager.CurrentStudent.Uid;
        ListenForRequest();
    }

    void ListenForRequest()
    {
        var db = FirebaseDatabase.DefaultInstance.RootReference;
        streamRef = db.Child("streams").Child(currentStudentId);
        streamRef.Child("request").ValueChanged += OnRequestChanged;
        Debug.Log($"[WebRTC] Listening on /streams/{currentStudentId}/request");
    }

    void OnRequestChanged(object sender, ValueChangedEventArgs args)
    {
        if (args.DatabaseError != null) { Debug.LogError(args.DatabaseError); return; }
        if (!args.Snapshot.Exists || args.Snapshot.Value == null)
        {
            if (streaming) StopStream();
            return;
        }
        Debug.Log("[WebRTC] View request received");
        StartCoroutine(StartStreamCoroutine());
    }

    // Called when ANY scene loads
    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // Re-bind to new scene's camera
        TrackNewCamera();
    }

    Camera FindLeftEyeCamera()
    {
        var rig = GameObject.Find("CameraRig");
        if (rig != null)
        {
            var leftEye = rig.transform.Find("LeftEye");
            if (leftEye != null) return leftEye.GetComponent<Camera>();
        }
        return Camera.main;
    }

    void TrackNewCamera()
    {
        if (!streaming) return;
        var newCam = FindLeftEyeCamera();
        if (newCam == null)
        {
            Debug.LogWarning("[WebRTC] No camera in new scene");
            trackedCamera = null;
            return;
        }
        trackedCamera = newCam;

        // Update streamCamera to match new camera's settings
        if (streamCamera != null && trackedCamera != null)
        {
            streamCamera.fieldOfView = trackedCamera.fieldOfView;
            streamCamera.nearClipPlane = trackedCamera.nearClipPlane;
            streamCamera.farClipPlane = trackedCamera.farClipPlane;
            streamCamera.cullingMask = trackedCamera.cullingMask;
        }
        Debug.Log($"[WebRTC] Tracking camera: {trackedCamera.name}");
    }

    void EnsureWebRTCUpdate()
    {
        if (webrtcUpdateRoutine == null)
            webrtcUpdateRoutine = StartCoroutine(WebRTC.Update());
    }

    void EnsureStreamCamera()
    {
        if (streamCamera != null) return;

        var camGO = new GameObject("WebRTC_StreamCamera");
        camGO.transform.SetParent(transform, false);
        streamCamera = camGO.AddComponent<Camera>();
        streamCamera.clearFlags = CameraClearFlags.Skybox;
        streamCamera.backgroundColor = new Color(0, 0, 0);
        streamCamera.depth = -100;   // render before others
        streamCamera.cullingMask = -1;
        streamCamera.targetTexture = renderTexture;
        streamCamera.enabled = true;
    }

    void LateUpdate()
    {
        if (!streaming) return;
        if (trackedCamera == null)
        {
            TrackNewCamera();
            return;
        }
        // Match transform every frame
        if (streamCamera != null)
        {
            streamCamera.transform.position = trackedCamera.transform.position;
            streamCamera.transform.rotation = trackedCamera.transform.rotation;
        }
    }

    IEnumerator StartStreamCoroutine()
    {
        if (streaming) yield break;
        streaming = true;
        EnsureWebRTCUpdate();

        // Find camera to track
        TrackNewCamera();
        if (trackedCamera == null)
        {
            Debug.LogError("[WebRTC] No camera to stream");
            streaming = false;
            yield break;
        }

        // Create render texture + shadow camera (doesn't override LeftEye's target)
        renderTexture = new RenderTexture(width, height, 24, RenderTextureFormat.BGRA32);
        renderTexture.Create();
        EnsureStreamCamera();
        streamCamera.targetTexture = renderTexture;
        streamCamera.fieldOfView = trackedCamera.fieldOfView;

        // Configure WebRTC
        var config = new RTCConfiguration
        {
            iceServers = new[]
     

... [TRUNCATED - file is 10371 characters total] ...
```

## 3. Models Folder - Chicken/Ingredient Related Files

```
Assets\Models\ChickenParts_AI\ChickenPartsAI.fbx
Assets\Models\hand\source\Player hand.fbx
Assets\Models\hand\source\Player_hand_animated.fbx
Assets\Models\chicken.fbx
Assets\Models\chicken_chunks.fbx
Assets\Models\chicken_parts.fbx
Assets\Models\chicken_parts_ai.fbx
Assets\Models\CookingPot.fbx
Assets\Models\Crate.fbx
Assets\Models\cutting board.fbx
Assets\Models\CuttingBoard_low_J.fbx
Assets\Models\Daikonleavs.fbx
Assets\Models\Door_Double.fbx
Assets\Models\Egg.fbx
Assets\Models\fps-hands.fbx
Assets\Models\fridge_export.fbx
Assets\Models\Garlic.fbx
Assets\Models\garlic_chunks.fbx
Assets\Models\garlic_minced.fbx
Assets\Models\GasStove1.fbx
Assets\Models\Idle.fbx
Assets\Models\KitchenKnife.fbx
Assets\Models\pan.fbx
Assets\Models\Small_Kitchen.fbx
Assets\Models\SoysauceBottle.fbx
Assets\Models\TomatoCan_Closed.fbx
Assets\Models\Vegetable Pack.fbx
Assets\Models\VinegarBottle.fbx
Assets\Models\Walking Left Turn.fbx
```

## 4. Prefabs Matching Keywords (anywhere in Assets)

```
Assets\TextMesh Pro\Examples & Extras\Prefabs\TextMeshPro - Prefab 1.prefab
Assets\TextMesh Pro\Examples & Extras\Prefabs\TextMeshPro - Prefab 2.prefab
```

## 5. Scenes Mentioning 'Chicken' or 'Chop'

```
Assets\Scenes\AdoboScene.unity
Assets\Scenes\CurryScene.unity
Assets\Scenes\KalderetaScene.unity
Assets\Scenes\SinigangScene.unity
```

## 6. Editor Scripts (Custom Tools/Inspectors)

```
Assets\Editor\AddReticle.cs
Assets\Editor\AddSettingsMenu.cs
Assets\Editor\AddStudentProfile.cs
Assets\Editor\AddWebRTCStreamer.cs
Assets\Editor\BuildCookingStations.cs
Assets\Editor\BuildLoginScene.cs
Assets\Editor\BuildSlicedIngredients.cs
Assets\Editor\CloneAdoboScene.cs
Assets\Editor\EnableGrabSystem.cs
Assets\Editor\EnableJoystickMovement.cs
Assets\Editor\FixAllRecipes.cs
Assets\Editor\FixGraphicsAPI.cs
Assets\Editor\FixHandOrientation.cs
Assets\Editor\FixSceneCollisions.cs
Assets\Editor\KitchenFinal.cs
Assets\Editor\RebuildUI.cs
Assets\Editor\ResetStereoCameras.cs
Assets\Editor\SetOrientation.cs
Assets\Editor\SetupStereoVR.cs
Assets\Editor\UnityMCPConnectionFix.cs
```

## 7. ScriptableObject / .asset Files Matching Keywords

```
```

## 8. Quick Stats

- Total .cs scripts in Assets/Scripts: 33
- Scripts matched to chop/cut/chicken keywords: 21

---

**Susunod na hakbang:** I-upload o i-paste ang report na ito (chicken_cutting_audit_report.md) pabalik sa Claude para makagawa ng tumpak, project-specific na prompt para sa Claude Code.
