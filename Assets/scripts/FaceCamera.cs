using UnityEngine;

/// <summary>
/// Makes the GameObject always face the main camera (billboard).
/// </summary>
public class FaceCamera : MonoBehaviour
{
    Camera cam;

    void Start() { cam = Camera.main; }

    void LateUpdate()
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) return;
        transform.rotation = Quaternion.LookRotation(transform.position - cam.transform.position);
    }
}
