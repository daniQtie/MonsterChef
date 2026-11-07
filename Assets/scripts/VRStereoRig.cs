using UnityEngine;

/// <summary>
/// Manages a proper stereo VR camera rig (left + right eye).
/// Adjust IPD at runtime/editor to fix "duling" or blurry stereo.
/// </summary>
[ExecuteAlways]
public class VRStereoRig : MonoBehaviour
{
    [Header("Cameras")]
    public Camera leftEye;
    public Camera rightEye;

    [Header("Eye Settings")]
    [Tooltip("Distance between eyes in meters. Average human IPD is 0.063m (63mm). Lower if too crossed.")]
    public float ipd = 0.063f;

    [Tooltip("Field of View for each eye. Lower = zoomed in, higher = wide angle")]
    public float fov = 90f;

    [Tooltip("How much each eye converges toward center. 0 = parallel (recommended for distance). Small positive value for close objects.")]
    public float convergence = 0f;

    void OnValidate() { Apply(); }
    void Start() { Apply(); }

    public void Apply()
    {
        if (leftEye != null)
        {
            leftEye.transform.localPosition = new Vector3(-ipd / 2f, 0, 0);
            leftEye.transform.localRotation = Quaternion.Euler(0, convergence, 0);
            leftEye.fieldOfView = fov;
            leftEye.rect = new Rect(0, 0, 0.5f, 1);
            leftEye.stereoTargetEye = StereoTargetEyeMask.None;
            leftEye.tag = "MainCamera";
        }
        if (rightEye != null)
        {
            rightEye.transform.localPosition = new Vector3(ipd / 2f, 0, 0);
            rightEye.transform.localRotation = Quaternion.Euler(0, -convergence, 0);
            rightEye.fieldOfView = fov;
            rightEye.rect = new Rect(0.5f, 0, 0.5f, 1);
            rightEye.stereoTargetEye = StereoTargetEyeMask.None;
        }
    }
}
