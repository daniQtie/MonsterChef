using UnityEngine;

/// <summary>
/// While the player is holding the stirring spoon, snaps the camera rig to a fixed
/// POV anchor (position + look angle) and holds it there — a stable "look into the pot"
/// shot for stirring. Releasing the spoon restores normal head tracking.
///
/// Runs in LateUpdate so it overrides HeadTracking (which writes CameraRig.localRotation
/// in Update) and HoldToWalk. The POV is defined by an anchor Transform you can place +
/// aim in the Scene view — no code editing to retune the shot.
/// </summary>
public class StirCameraLock : MonoBehaviour
{
    [Header("Refs (auto-found if blank)")]
    [Tooltip("The camera rig whose world pose is overridden while stirring (the parent of the eyes).")]
    public Transform cameraRig;
    public GrabSystem grab;

    [Header("POV anchors")]
    [Tooltip("Empty GameObject placed + rotated in the Scene view to frame the pot. " +
             "While holding the SPOON, the camera snaps here.")]
    public Transform povAnchor;
    [Tooltip("Empty GameObject placed + rotated to frame the cutting board. " +
             "While holding the KNIFE, the camera snaps here. Leave null to skip.")]
    public Transform chopPovAnchor;

    [Tooltip("Seconds to smoothly blend into / out of the locked POV (0 = instant snap).")]
    public float blendTime = 0.25f;

    [Tooltip("Hold the chop close-up until the safety pop-up has disappeared (it would cover the board).")]
    public bool waitForSafetyPopup = true;

    float blend;   // 0 = free, 1 = fully locked
    bool chopEngaged;
    SafetyMonitor safety; bool safetySearched;

    /// <summary>False while the knife is held but the close-up is still waiting for a safety pop-up — chopping waits too.</summary>
    public bool ChopReady => chopPovAnchor == null || !waitForSafetyPopup || chopEngaged;

    bool SafetyBusy()
    {
        if (!safetySearched) { safety = FindFirstObjectByType<SafetyMonitor>(); safetySearched = true; }
        return safety != null && safety.isActiveAndEnabled && safety.IsPopupShowing;
    }
    Vector3    freePos;
    Quaternion freeRot;

    void Start()
    {
        if (grab == null) grab = FindFirstObjectByType<GrabSystem>();
        if (cameraRig == null)
        {
            var rigGO = GameObject.Find("CameraRig");
            if (rigGO != null) cameraRig = rigGO.transform;
        }
    }

    void LateUpdate()
    {
        if (cameraRig == null || grab == null) return;

        // Pick the anchor that matches what the player is holding.
        Transform anchor =
              grab.HoldingSpoon                                        ? povAnchor
            : grab.HoldingKnife && chopPovAnchor != null               ? chopPovAnchor
            :                                                            null;

        // Safety pop-ups ("INGAT SA KUTSILYO" ...) appear when the knife is grabbed. Show them in
        // the normal view and only lean into the chop close-up once they are gone, so the card
        // never covers the food on the board. Once engaged, later pop-ups don't kick us out.
        if (!grab.HoldingKnife) chopEngaged = false;
        else if (anchor == chopPovAnchor && !chopEngaged)
        {
            if (waitForSafetyPopup && SafetyBusy()) anchor = null;
            else chopEngaged = true;
        }

        // Remember the rig's own (un-locked) local position while free. The lock below writes the rig's
        // WORLD position; without restoring this on release the head stayed at the POV anchor offset
        // (~1 m from the body, 1.84 m high) after stirring/chopping — Kaldereta K3: the served dish was
        // set down outside the north wall because the camera was floating behind the stove.
        if (blend <= 0.001f && anchor == null && !overriding) baseLocalPos = cameraRig.localPosition;

        float target = anchor != null ? 1f : 0f;
        float step = blendTime > 1e-3f ? Time.deltaTime / blendTime : 1f;
        blend = Mathf.MoveTowards(blend, target, step);
        if (blend <= 0.001f)
        {
            if (overriding) { cameraRig.localPosition = baseLocalPos; overriding = false; }
            return;
        }

        // Undo last frame's override, then capture the "free" pose (what HeadTracking/rig produced
        // this frame) so we can blend smoothly from it into the anchor, and back out on release.
        if (overriding) cameraRig.localPosition = baseLocalPos;
        freePos = cameraRig.position;
        freeRot = cameraRig.rotation;

        Vector3 aPos; Quaternion aRot;
        if (anchor != null)
        {
            aPos = anchor.position; aRot = anchor.rotation;
            if (anchor == chopPovAnchor) CloseChopPose(ref aPos, ref aRot);
            lastAPos = aPos; lastARot = aRot;
        }
        else { aPos = lastAPos; aRot = lastARot; }   // releasing: blend back out from the last POV

        float e = Mathf.SmoothStep(0f, 1f, blend);
        cameraRig.SetPositionAndRotation(
            Vector3.Lerp(freePos, aPos, e),
            Quaternion.Slerp(freeRot, aRot, e));
        overriding = true;
    }
    Vector3 baseLocalPos, lastAPos; Quaternion lastARot = Quaternion.identity; bool overriding;

    [Header("Close-up while cutting (lean over the board)")]
    [Tooltip("Lean in over the ingredient on the board while chopping — close enough for the left " +
             "hand to hold it, and a real zoom on small things like garlic.")]
    public bool closeUpChop = true;
    public float chopBack = 0.38f, chopUp = 0.45f;          // chicken / big items
    public float smallChopBack = 0.40f, smallChopUp = 0.47f; // garlic / small items (mild zoom — closer made the knife hand fill the view)
    public float smallItemSize = 0.12f;
    [Tooltip("Small items only: move the close-up camera this far to the LEFT (m) so the knife hand doesn't hide the food. 0 = straight behind (Adobo).")]
    public float smallChopSide = 0f;
    CuttingStation cutting;
    Vector3 chopPosSm; Quaternion chopRotSm; bool chopSmInit;

    void CloseChopPose(ref Vector3 pos, ref Quaternion rot)
    {
        if (!closeUpChop) return;
        if (cutting == null) cutting = FindFirstObjectByType<CuttingStation>();
        var ing = cutting != null ? cutting.Placed : null;
        if (ing == null) { chopSmInit = false; chopFor = null; return; }
        // Frame the shot ONCE per item (the item shrinks while it is cut → a live re-frame made
        // the camera drift/rotate between chops).
        if (chopFor == ing && chopSmInit) { pos = chopPosSm; rot = chopRotSm; return; }
        chopFor = ing;
        bool has = false; Bounds b = new Bounds(ing.transform.position, Vector3.zero);
        foreach (var r in ing.GetComponentsInChildren<Renderer>(false))
        {
            if (!r.enabled) continue;
            if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds);
        }
        if (!has) return;
        bool small = Mathf.Max(b.size.x, b.size.z) < smallItemSize;
        Vector3 c = new Vector3(b.center.x, b.max.y, b.center.z);
        Vector3 dir = rot * Vector3.forward; dir.y = 0f;         // the anchor's viewing direction
        if (dir.sqrMagnitude < 1e-4f) dir = c - pos; dir.y = 0f;
        dir.Normalize();
        Vector3 p = c - dir * (small ? smallChopBack : chopBack) + Vector3.up * (small ? smallChopUp : chopUp);
        if (small && smallChopSide != 0f) p -= Vector3.Cross(Vector3.up, dir) * smallChopSide;
        Quaternion q = Quaternion.LookRotation((c - Vector3.up * 0.02f) - p, Vector3.up);
        chopPosSm = p; chopRotSm = q; chopSmInit = true;
        pos = p; rot = q;
    }
    IngredientInteractable chopFor;
}
