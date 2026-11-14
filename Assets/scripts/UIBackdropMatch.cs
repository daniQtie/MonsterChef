using UnityEngine;

/// <summary>
/// Visual-only helper: keeps this RectTransform exactly on top of <see cref="target"/>
/// (same world position + size), even when it lives under a different parent.
/// Used by the LoginScene "frosted glass" card: the pre-blurred background sits
/// inside the card's Mask but must line up pixel-for-pixel with the full-screen
/// background behind it, on any phone resolution.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(RectTransform))]
public class UIBackdropMatch : MonoBehaviour
{
    public RectTransform target;

    RectTransform rt;

    void OnEnable() { rt = (RectTransform)transform; Match(); }
    void LateUpdate() { Match(); }

    void Match()
    {
        if (target == null) return;
        if (rt == null) rt = (RectTransform)transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = target.pivot;
        rt.rotation = target.rotation;
        rt.sizeDelta = target.rect.size;
        rt.position = target.position;
    }
}
