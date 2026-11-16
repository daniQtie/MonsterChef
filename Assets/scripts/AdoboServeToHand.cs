using UnityEngine;
using System.Collections;

/// <summary>
/// Adobo serve flow (session 2026-07-11): when the Cook/simmer step auto-completes and the
/// recipe reaches the final Serve step, the finished plated adobo appears **in the player's
/// hand** (held out in front). The player then presses the GRAB button while looking at a
/// table/counter to **set the dish down** — that final placement completes the recipe.
///
/// No "Next" button is needed: CookTimer auto-advances into the Serve step, and this
/// component reacts to `RecipeManager.IsServeStep` on its own.
///
/// Replaces the old AdoboServeReveal (which just popped the dish onto the plate). Wired by
/// Assets/Editor/BuildAdoboProps.cs.
/// </summary>
public class AdoboServeToHand : MonoBehaviour
{
    [Header("Refs (wired by BuildAdoboProps.cs)")]
    [Tooltip("The finished plated-adobo model. Hidden until the Serve step.")]
    public GameObject platedAdobo;
    [Tooltip("Recipe whose Serve step puts this dish in the hand (Adobo, Sinigang...).")]
    public string serveRecipe = "Adobo";
    public HandController hand;
    public GrabSystem grab;
    public Camera headCamera;

    [Header("Held pose in the hand (tune, then tell me the values to bake)")]
    [Tooltip("ON in Play mode = stop auto-posing so you can drag/rotate the DISH with the " +
             "gizmo, and rotate the whole VRHand (for wrist tilt) with the gizmo. All values " +
             "auto-fill below AND mirror to adobo_pose.txt so you can copy them back.")]
    public bool editPose = false;
    public Vector3 heldLocalPos = new Vector3(0f, 0.02f, 0.14f);
    public Vector3 heldLocalEuler = new Vector3(-90f, 0f, 0f);

    [Header("Hand pose while serving (read live when editPose is on)")]
    [Range(0f, 1f)] public float heldGrip = 1f;
    [Tooltip("Whole VRHand rotation while holding the dish. Read live from the hand root " +
             "when editPose is on. Only applied while the cooked adobo is in the hand; " +
             "the normal rest pose returns as soon as the dish is placed.")]
    public Vector3 handHeldEuler = new Vector3(0f, 0f, 0f);
    public bool overrideHandRotation = false;
    [Tooltip("Whole VRHand position while holding the dish. Same lifecycle as the rotation " +
             "override — only active while holding the cooked adobo.")]
    public Vector3 handHeldPos = new Vector3(0f, 0f, 0f);
    public bool overrideHandPosition = false;

    // Cached original VRHand transform so we can perfectly restore it when the dish is set down.
    Vector3 handRestPos;
    Quaternion handRestRot;
    bool handRestCaptured;

    [Header("Placement on a surface")]
    [Tooltip("How far the 'look at a table and press GRAB' place-ray reaches.")]
    public float placeRayDistance = 5f;
    [Tooltip("World rotation of the dish once set down (lays the FBX flat).")]
    public Vector3 placedWorldEuler = new Vector3(-90f, 0f, 0f);
    public float popTime = 0.4f;

    RecipeManager rm;
    Vector3 origLocalScale, origWorldScale;
    bool holding;

    /// <summary>The cooked dish while it is in the hand (null otherwise) — FirstPersonArms holds it palm-up.</summary>
    public static Transform HeldDish { get; private set; }
    /// <summary>World rotation of the dish lying flat (its "up" axis is the plate's up).</summary>
    public static Quaternion DishRestRotation { get; private set; } = Quaternion.identity;
    void LateUpdate() { HeldDish = holding && !editPose && platedAdobo != null ? platedAdobo.transform : null; DishRestRotation = Quaternion.Euler(placedWorldEuler); }
    void OnDisable() { if (HeldDish == (platedAdobo ? platedAdobo.transform : null)) HeldDish = null; }
    bool done;

    void Awake()
    {
        rm = FindFirstObjectByType<RecipeManager>();
        if (hand == null) hand = FindFirstObjectByType<HandController>();
        if (grab == null) grab = FindFirstObjectByType<GrabSystem>();
        if (headCamera == null && grab != null) headCamera = grab.headCamera;
        if (headCamera == null) headCamera = Camera.main;

        if (platedAdobo != null)
        {
            origLocalScale = platedAdobo.transform.localScale;
            origWorldScale = platedAdobo.transform.lossyScale;
            platedAdobo.SetActive(false);
        }
    }

    Transform Attach => hand == null ? null
        : (hand.handAttachPoint != null ? hand.handAttachPoint : hand.transform);

    void Update()
    {
        if (done || platedAdobo == null || rm == null) return;

        if (!holding)
        {
            // Auto-trigger when the cook timer advances the recipe into the Serve step.
            // Wait for an EMPTY hand: in Sinigang the Stir step comes right before Serve, so the
            // sandok is still held — the GRAB that puts it down used to set the dish down too.
            bool handFree = grab == null || (!grab.HoldingSpoon && !grab.HoldingKnife && grab.HeldIngredient == null);
            if (rm.RecipeName == serveRecipe && rm.IsServeStep && handFree) GiveToHand();
            return;
        }

        var attach = Attach;

        if (editPose)
        {
            // Live tuning: DO NOT force pose — the user is dragging the dish (and maybe the
            // whole VRHand) with the Scene gizmo. Read the live transform values back into the
            // fields, and mirror to adobo_pose.txt so they can be baked. The hand is left in
            // whatever grab amount HandController is running — just capture it.
            if (attach != null)
            {
                heldLocalPos = platedAdobo.transform.localPosition;
                heldLocalEuler = platedAdobo.transform.localEulerAngles;
            }
            if (hand != null)
            {
                heldGrip = hand.targetGrab;
                handHeldEuler = hand.transform.localEulerAngles;
                handHeldPos = hand.transform.localPosition;
            }
            WritePoseFile();
        }
        else
        {
            // Held: keep the dish posed in the hand (world size constant despite the 1.5x hand),
            // hand closed, and wait for the GRAB button to set it down.
            if (attach != null)
            {
                platedAdobo.transform.localPosition = heldLocalPos;
                platedAdobo.transform.localEulerAngles = heldLocalEuler;
                Vector3 pls = attach.lossyScale;
                platedAdobo.transform.localScale = new Vector3(
                    SafeDiv(origWorldScale.x, pls.x),
                    SafeDiv(origWorldScale.y, pls.y),
                    SafeDiv(origWorldScale.z, pls.z));
            }
            if (hand != null)
            {
                hand.SetGrab(heldGrip);
                // Cache the canonical rest pose the FIRST frame we start overriding, so we
                // can perfectly restore it when the dish is placed.
                if (!handRestCaptured && (overrideHandRotation || overrideHandPosition))
                {
                    handRestPos = hand.transform.localPosition;
                    handRestRot = hand.transform.localRotation;
                    handRestCaptured = true;
                }
                if (overrideHandPosition) hand.transform.localPosition = handHeldPos;
                if (overrideHandRotation) hand.transform.localEulerAngles = handHeldEuler;
            }

            if (grab != null && grab.GrabButtonPressed()) TryPlace();
        }
    }

    void WritePoseFile()
    {
        try
        {
            System.IO.File.WriteAllText(
                System.IO.Path.Combine(Application.dataPath, "..", "adobo_pose.txt"),
                $"heldLocalPos=({heldLocalPos.x:F4}, {heldLocalPos.y:F4}, {heldLocalPos.z:F4})\n" +
                $"heldLocalEuler=({heldLocalEuler.x:F3}, {heldLocalEuler.y:F3}, {heldLocalEuler.z:F3})\n" +
                $"heldGrip={heldGrip:F3}\n" +
                $"handHeldPos=({handHeldPos.x:F4}, {handHeldPos.y:F4}, {handHeldPos.z:F4})\n" +
                $"handHeldEuler=({handHeldEuler.x:F3}, {handHeldEuler.y:F3}, {handHeldEuler.z:F3})\n" +
                $"overrideHandPosition={overrideHandPosition}\n" +
                $"overrideHandRotation={overrideHandRotation}\n");
        }
        catch { }
    }

    void GiveToHand()
    {
        holding = true;
        if (grab != null) grab.serveHoldActive = true;   // GrabSystem stands down; we own input now

        var attach = Attach;
        platedAdobo.SetActive(true);
        if (attach != null) platedAdobo.transform.SetParent(attach, false);
        platedAdobo.transform.localPosition = heldLocalPos;
        platedAdobo.transform.localEulerAngles = heldLocalEuler;
        if (hand != null) hand.SetGrab(1f);

        StartCoroutine(Pop());
        rm.SetInstruction("Adobo is served! Dalhin sa lamesa, tapos pindutin ang GRAB para ilapag.");
    }

    void TryPlace()
    {
        // Look-to-place: raycast where the player is aiming; set the dish on that surface.
        Vector3 placePos;
        var ray = new Ray(headCamera.transform.position, headCamera.transform.forward);
        // Nearest hit that is NOT the player's own rig/held stuff (a single Raycast stopped on a
        // collider under the camera rig and fell back to "keep the hand height" -> floating dish).
        bool found = false; RaycastHit hit = default;
        var hits = Physics.RaycastAll(ray, placeRayDistance, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (var h in hits) if (!IsSelf(h.collider) && !h.collider.transform.IsChildOf(platedAdobo.transform)) { hit = h; found = true; break; }
        if (found)
        {
            placePos = hit.point;
        }
        else
        {
            Vector3 fwd = headCamera.transform.forward; fwd.y = 0f; fwd.Normalize();
            placePos = headCamera.transform.position + fwd * 1.2f;
            placePos.y = platedAdobo.transform.position.y;   // last resort — keep current height
        }

        // Detach to world, restore real size + flat orientation, seat bounds-bottom on the surface.
        platedAdobo.transform.SetParent(null, true);
        platedAdobo.transform.localScale = origLocalScale;
        platedAdobo.transform.rotation = Quaternion.Euler(placedWorldEuler);
        Bounds b = CombinedBounds(platedAdobo);
        float pivotToBottom = platedAdobo.transform.position.y - b.min.y;
        platedAdobo.transform.position = new Vector3(placePos.x, placePos.y + pivotToBottom, placePos.z);

        holding = false;
        done = true;
        if (hand != null)
        {
            hand.SetGrab(0f);
            // Restore the canonical rest pose so the hand looks normal again for the
            // completion screen (and for any post-serve interactions).
            if (handRestCaptured)
            {
                hand.transform.localPosition = handRestPos;
                hand.transform.localRotation = handRestRot;
            }
        }
        if (grab != null) grab.serveHoldActive = false;
        StartCoroutine(Pop());

        // Placing the dish is the final beat — complete the recipe (logs score + shows panel).
        rm.NextStep();
    }

    IEnumerator Pop()
    {
        Vector3 target = platedAdobo.transform.localScale;
        Vector3 from = target * 0.4f;
        float t = 0f;
        platedAdobo.transform.localScale = from;
        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(0.05f, popTime);
            float e = 1f - (1f - t) * (1f - t);
            platedAdobo.transform.localScale = Vector3.Lerp(from, target, e);
            yield return null;
        }
        platedAdobo.transform.localScale = target;
    }

    bool IsSelf(Collider c) => c != null && headCamera != null && c.transform.root == headCamera.transform.root;

    static float SafeDiv(float a, float b) => Mathf.Abs(b) < 1e-5f ? a : a / b;

    static Bounds CombinedBounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one * 0.01f);
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }
}
