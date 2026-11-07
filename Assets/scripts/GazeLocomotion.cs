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
        if (currentTarget != null)
        {
            currentTarget.OnGazeExit();
            var oldTr = currentTarget.GazeTransform;
            if (IngredientHoverLabel.Instance != null && oldTr != null)
                IngredientHoverLabel.Instance.Hide(oldTr);
        }
        currentTarget = t;
        if (currentTarget != null)
        {
            currentTarget.OnGazeEnter();
            // Central hover label for ANY nameable target — ingredients, knife, sandok, pot, plate.
            var newTr = currentTarget.GazeTransform;
            if (IngredientHoverLabel.Instance != null && newTr != null)
                IngredientHoverLabel.Instance.Show(newTr, currentTarget.GazeDisplayName);
        }
    }

    void Update()
    {
        // ── 1. Try UI EventSystem first (catches GazeButtons on world-space canvases) ──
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
            return;  // button takes priority — done for this frame
        }

        // ── 2. Cone-search for any IGazeInteractable (bypasses unreliable Physics.Raycast) ──
        IGazeInteractable coneTarget = FindNearestInteractableInCone();
        if (coneTarget != null)
        {
            SetTarget(coneTarget);   // highlight only — GrabSystem handles grab/release
            if (currentGazeButton) { currentGazeButton.OnGazeExit(); currentGazeButton = null; }
            if (reticle) reticle.fillAmount = 1f;  // fill ring to show gaze targeted
            return;
        }
        else
        {
            SetTarget(null);
        }

        // ── 3. Physics raycast (3D world: walkable floor + collider-based fallbacks) ──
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
            else if (interactable != null && interactable.IsGazeVisible)
            {
                SetTarget(interactable);   // highlight only — GrabSystem handles grab/release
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
    /// Closest VISIBLE (nameable) IGazeInteractable inside a forward cone from the camera —
    /// used to highlight + show the hover name label. Grab uses the stricter IsGazeGrabbable.
    /// Avoids relying on Physics.Raycast against small per-object colliders.
    /// </summary>
    IGazeInteractable FindNearestInteractableInCone()
    {
        if (cam == null) return null;

        const float maxDist = 8f;
        const float maxAngle = 28f;  // must be roughly LOOKING at it (matches GrabSystem.grabAngle)
        IGazeInteractable best = null;
        float bestScore = float.MaxValue;
        Vector3 camPos = cam.transform.position;
        Vector3 camFwd = cam.transform.forward;

        var list = GazeRegistry.Active;
        for (int i = 0; i < list.Count; i++)
        {
            var t = list[i];
            if (t == null || !t.IsGazeVisible) continue;
            var tr = t.GazeTransform;
            if (tr == null) continue;
            Vector3 to = tr.position - camPos;
            float dist = to.magnitude;
            if (dist > maxDist) continue;
            float angle = Vector3.Angle(camFwd, to);
            if (angle > maxAngle) continue;
            float score = dist * (1f + angle / 25f);  // weight prefers tighter angle
            if (score < bestScore) { bestScore = score; best = t; }
        }
        return best;
    }

    /// <summary>
    /// EventSystem raycast at the screen-center of the head camera viewport.
    /// For stereo split-screen, viewport center maps to (rect.x + rect.width/2) of screen X.
    /// </summary>
    GazeButton UIRaycastForGazeButton()
    {
        if (cam == null || EventSystem.current == null) return null;

        // Center of the camera's rendered pixels. pixelRect handles BOTH cases:
        // split-screen viewport (rect 0,0,0.5,1 → quarter of the screen) AND the
        // Cardboard lens mode where the eye renders into a RenderTexture.
        Vector2 center = cam.pixelRect.center;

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
