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

    [Header("Held pose")]
    [Tooltip("Turn ON, grab this item in Play mode, then drag it with the MOVE gizmo to where it " +
             "should sit in the hand. The values below auto-fill + write ingredient_pose_<name>.txt, " +
             "and this item switches to its own custom pose. Copy Component -> Paste Values after " +
             "stopping Play to keep it.")]
    public bool editPose = false;
    [Tooltip("ON = this ingredient uses its OWN Held Local Pos/Euler below (for items that sit too " +
             "high/far in the hand). OFF = uses the shared default (fine for most items).")]
    public bool useCustomHeldPose = false;

    // ── How the realistic first-person hand holds this item (FirstPersonArms auto-grip) ──
    public enum HandGrip { Auto, Wrap, Tray, Handle, None }
    [Tooltip("Auto = decided from the item's size/shape (round/bottle -> Wrap, flat/big -> Tray). " +
             "Handle = held by its handle (needs hasHandle, baked by the editor). None = keep heldLocalPos/Euler.")]
    public HandGrip handGrip = HandGrip.Auto;
    [HideInInspector] public bool hasHandle;
    [Tooltip("Handle grip point, in the item's rotation frame (world metres from the pivot).")]
    [HideInInspector] public Vector3 handlePoint;
    [Tooltip("Unit direction from the grip point toward the handle END (rotation frame).")]
    [HideInInspector] public Vector3 handleAxis;
    [Tooltip("Handle is a VERTICAL bar (pitcher/mug): thumb-up fist around it, body out past the fingers. Off = horizontal pan handle.")]
    public bool handleVertical;
    public Vector3 heldLocalPos = new Vector3(0.0133f, -0.0011f, -0.0338f);
    public Vector3 heldLocalEuler = new Vector3(1.279f, 15.170f, 359.575f);

    // Shared default pose — used by every ingredient that doesn't opt into a custom pose.
    public static Vector3 HeldLocalPos = new Vector3(0.0133f, -0.0011f, -0.0338f);
    public static Vector3 HeldLocalEuler = new Vector3(1.279f, 15.170f, 359.575f);

    [HideInInspector] public bool placedOnBoard;   // sitting on the cutting board
    [HideInInspector] public bool heldBySystem;    // currently carried by GrabSystem

    Renderer rend;
    Color originalColor;
    Vector3 homePos;
    Quaternion homeRot;
    bool homeCaptured;

    // Original scale, captured ONCE in Awake. The hand attach point lives under the 1.5x
    // VRHand, so SetParent(hand,false) at grab then SetParent(null,true) at release bakes the
    // parent scale into localScale every cycle → the ingredient grows 1.5x each grab/ungrab.
    // We pin the world size while held and restore the original localScale on return.
    Vector3 origLocalScale;
    Vector3 origWorldScale;
    bool scaleCaptured;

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
        if (!scaleCaptured)
        {
            origLocalScale = transform.localScale;
            origWorldScale = transform.lossyScale;
            scaleCaptured = true;
        }
        CaptureHome();
    }

    void OnEnable()  => GazeRegistry.Register(this);
    void OnDisable() => GazeRegistry.Unregister(this);

    public void CaptureHome() { homePos = transform.position; homeRot = transform.rotation; homeCaptured = true; }
    public void ReturnHome()
    {
        if (homeCaptured) { transform.position = homePos; transform.rotation = homeRot; }
        if (scaleCaptured) transform.localScale = origLocalScale;   // undo any hand-scale inflation
    }
    public void SetColliders(bool on) { foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = on; }
    public Vector3 HomePos => homeCaptured ? homePos : transform.position;
    public Quaternion HomeRotation => homeCaptured ? homeRot : transform.rotation;
    public bool HomeCaptured => homeCaptured;
    /// <summary>Undo hand-scale inflation without moving the item (used by the prep table).</summary>
    public void RestoreOriginalScale() { if (scaleCaptured) transform.localScale = origLocalScale; }

    /// <summary>Apply the held pose (custom per-ingredient, or the shared default) while parented to the hand.</summary>
    public void ApplyHeldPose()
    {
        transform.localPosition   = useCustomHeldPose ? heldLocalPos   : HeldLocalPos;
        transform.localEulerAngles = useCustomHeldPose ? heldLocalEuler : HeldLocalEuler;
        // Keep the real-world size constant regardless of the (1.5x) hand scale.
        if (transform.parent != null && scaleCaptured)
        {
            Vector3 pls = transform.parent.lossyScale;
            transform.localScale = new Vector3(
                SafeDiv(origWorldScale.x, pls.x),
                SafeDiv(origWorldScale.y, pls.y),
                SafeDiv(origWorldScale.z, pls.z));
        }
    }

    static float SafeDiv(float a, float b) => Mathf.Abs(b) < 1e-5f ? a : a / b;

    void Update()
    {
        // Edit Pose: drag/rotate this held item with the gizmo -> its OWN custom pose follows,
        // and the values are written to ingredient_pose_<name>.txt so they can be baked.
        if (editPose && heldBySystem && transform.parent != null)
        {
            heldLocalPos = transform.localPosition;
            heldLocalEuler = transform.localEulerAngles;
            useCustomHeldPose = true;   // editing gives THIS ingredient its own pose
            try
            {
                System.IO.File.WriteAllText(
                    System.IO.Path.Combine(Application.dataPath, "..", $"ingredient_pose_{ingredientName}.txt"),
                    $"[{ingredientName}] useCustomHeldPose = true\n" +
                    $"heldLocalPos=({heldLocalPos.x:F4}, {heldLocalPos.y:F4}, {heldLocalPos.z:F4})\n" +
                    $"heldLocalEuler=({heldLocalEuler.x:F3}, {heldLocalEuler.y:F3}, {heldLocalEuler.z:F3})\n");
            }
            catch { }
        }
    }

    // True when this ingredient is what the current Cut step wants brought to the board.
    public bool IsCutTargetNow =>
        RM != null && RM.CurrentStepType == RecipeManager.StepType.Cut
        && RM.CurrentRequiredIngredient == ingredientName;
    public bool CanGoToBoardNow => IsCutTargetNow;

    // ── IGazeInteractable ────────────────────────────────────────
    public Transform GazeTransform => transform;
    public string GazeDisplayName => ingredientName;
    // True when this ingredient is what the current Measure step wants poured.
    public bool IsMeasureTargetNow =>
        RM != null && RM.CurrentStepType == RecipeManager.StepType.Measure
        && RM.CurrentRequiredIngredient == ingredientName;

    // VISIBLE: every ingredient that's out on a table (not held, not on the board) is
    // nameable, so the hover label shows for ALL of them regardless of the current step.
    // Prep level: items inside a CLOSED ref/cabinet are hidden from gaze.
    public bool IsGazeVisible =>
        isActiveAndEnabled && !heldBySystem && !placedOnBoard
        && (PrepLevelManager.Active == null || PrepLevelManager.Active.IsAccessible(this));

    // GRABBABLE — the player may freely pick up ANY ingredient during the hands-on steps
    // (Add / Measure / Cut). Dropping/pouring the WRONG one at the pot/bottle is how the -10
    // penalty fires (RecipeManager.TryAddIngredient / TryPour); during Cut only the cut target
    // actually lands on the board (GrabSystem checks CanGoToBoardNow), the rest just fly home.
    // The tight 28° grab cone means you must still be FACING the item, so this doesn't cause
    // accidental grabs. Stir / Cook take no ingredient (you use the sandok, or just wait).
    public bool IsGazeGrabbable
    {
        get
        {
            if (!IsGazeVisible) return false;
            // Prep level (no RecipeManager): everything is grabbable until it is on the table.
            if (PrepLevelManager.Active != null) return !PrepLevelManager.Active.IsPlaced(this);
            if (RM == null) return false;
            switch (RM.CurrentStepType)
            {
                case RecipeManager.StepType.Add:
                case RecipeManager.StepType.Measure:
                case RecipeManager.StepType.Cut:
                    return true;
                default:   // Stir, Cook
                    return false;
            }
        }
    }

    public void OnGazeEnter()
    {
        // Yellow highlight only for the item you can actually grab now; the hover label
        // (shown centrally by GazeLocomotion) still names everything you look at.
        if (rend != null && IsGazeGrabbable) rend.material.color = Color.yellow;
    }
    public void OnGazeExit()
    {
        if (rend != null) rend.material.color = originalColor;
    }
    public void OnGazeConfirm() { /* GrabSystem owns grab/release */ }
}
