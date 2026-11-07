using UnityEngine;

/// <summary>
/// Label-only gaze target for props that are NOT grabbable — the cooking pot, serving
/// plates, and any other fixture the student should be able to identify by looking at it.
///
/// It registers in <see cref="GazeRegistry"/> so GazeLocomotion's cone-search surfaces it
/// and shows its <see cref="displayName"/> via <see cref="IngredientHoverLabel"/>, but
/// <see cref="IsGazeGrabbable"/> is always false so GrabSystem never picks it up.
///
/// Attach it (with a matching displayName) to CookingPot_Active, plates, etc. — see
/// Assets/Editor/AddHoverNameTags.cs, which wires it across all four cooking scenes.
/// </summary>
public class HoverNameTag : MonoBehaviour, IGazeInteractable
{
    [Tooltip("Readable name shown in the hover label (e.g. 'Pot', 'Plate', 'Kaldero').")]
    public string displayName = "Pot";

    void OnEnable()  => GazeRegistry.Register(this);
    void OnDisable() => GazeRegistry.Unregister(this);

    // ── IGazeInteractable ──
    public Transform GazeTransform => transform;
    public string GazeDisplayName => displayName;
    public bool IsGazeVisible => isActiveAndEnabled;   // nameable whenever it's in the scene
    public bool IsGazeGrabbable => false;              // label only — never picked up
    public void OnGazeEnter() { }
    public void OnGazeExit() { }
    public void OnGazeConfirm() { }
}
