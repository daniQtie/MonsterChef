using UnityEngine;

/// <summary>
/// Bridges a world-space BoxCollider to a UI GazeButton.
/// Unity's BoxCollider on RectTransform doesn't register with the physics scene properly,
/// so we use a separate world-space collider GameObject and link it back to the GazeButton
/// via this component. GazeLocomotion uses GetComponentInParent<GazeButton>() which won't
/// find it across this link, so this script forwards OnGazeEnter/Exit directly to the button.
/// </summary>
public class ButtonColliderProxy : MonoBehaviour
{
    public GazeButton button;

    /// <summary>Called by GazeLocomotion via reflection or directly when it hits this proxy.</summary>
    public void OnGazeEnter()
    {
        if (button != null) button.OnGazeEnter();
    }

    public void OnGazeExit()
    {
        if (button != null) button.OnGazeExit();
    }

    void LateUpdate()
    {
        if (button == null) return;
        // Keep proxy positioned at the button (in case the button or canvas moves)
        transform.position = button.transform.position;
        transform.rotation = button.transform.rotation;
        // Sync active state — when the parent panel (e.g. ConfirmPanel) is hidden,
        // disable the proxy so its collider doesn't intercept gaze hits.
        bool shouldBeActive = button.gameObject.activeInHierarchy;
        if (gameObject.activeSelf != shouldBeActive)
            gameObject.SetActive(shouldBeActive);
    }
}
