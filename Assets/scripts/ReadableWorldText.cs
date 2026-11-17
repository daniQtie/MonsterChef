using UnityEngine;

/// <summary>
/// S6 - keeps a diegetic world label (TextMesh / TMP on a transform) readable from any distance:
/// sized for the close-up chop/stir POV (refDistance), it grows with the camera distance (constant
/// angular size, up to maxScale) and turns to face the camera. Before, the "Bring the Onion to the
/// board" / "Kunin ang SANDOK" hints were a few pixels tall from the player's normal standing spot.
/// </summary>
public class ReadableWorldText : MonoBehaviour
{
    public float refDistance = 0.8f;
    public float maxScale = 4f;
    public bool faceCamera = true;

    Vector3 baseScale;
    bool captured;

    void Awake() { baseScale = transform.localScale; captured = true; }

    void LateUpdate()
    {
        if (!captured) return;
        var cam = Camera.main;
        if (cam == null) return;
        Vector3 to = transform.position - cam.transform.position;
        float d = to.magnitude;
        transform.localScale = baseScale * Mathf.Clamp(d / Mathf.Max(0.01f, refDistance), 1f, maxScale);
        if (faceCamera && d > 1e-3f) transform.rotation = Quaternion.LookRotation(to / d, Vector3.up);
    }
}
