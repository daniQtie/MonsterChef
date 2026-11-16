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
/// 1. UI raycast via EventSystem (GraphicRaycaster on each Canvas) — RELIABLE for UI buttons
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

    Vector3 baseScale;

    void Awake()
    {
        baseScale = transform.localScale;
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
        // Keep the same on-screen size at any distance: the dot used to keep its 1.5 m world size when
        // it moved in to a close surface (0.3 m) → a big white square in the middle of the view.
        transform.localScale = baseScale * (dotDistance / Mathf.Max(0.01f, reticleDistance));

        bool hovering = false;
        Transform hitTarget = null;
        bool isButton = false;

        // ── 1. UI raycast via EventSystem (catches GazeButtons on world-space canvases) ──
        var btnUI = UIRaycastForGazeButton();
        if (btnUI != null)
        {
            hovering = true;
            hitTarget = btnUI.transform;
            isButton = true;
        }

        // ── 2. Physics raycast (catches 3D world ingredients) ──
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

        // ── Update gaze timer + ring fill ──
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

        // Hide the reticle entirely while the player is holding the knife — the dot in the
        // middle of the chopping board is distracting during Cut. It comes right back as
        // soon as the knife is released.
        bool hideForChop = false;
        var gs = FindFirstObjectByType<GrabSystem>();
        if (gs != null && gs.HoldingKnife) hideForChop = true;

        // Show/hide
        if (dot != null) dot.gameObject.SetActive(!hovering && !hideForChop);
        if (ring != null) ring.gameObject.SetActive(hovering && !hideForChop);
    }

    /// <summary>
    /// Raycasts the UI EventSystem at the screen-center of the head camera
    /// (accounting for the camera's split-screen viewport) and returns the
    /// topmost GazeButton found, if any.
    /// </summary>
    GazeButton UIRaycastForGazeButton()
    {
        if (EventSystem.current == null) return null;

        // Center of the camera's rendered pixels. pixelRect handles BOTH cases:
        // split-screen viewport (0,0,0.5,1 → quarter of the screen) AND the Cardboard
        // lens mode where the eye renders into a RenderTexture (center of the RT).
        Vector2 center = headCamera.pixelRect.center;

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
