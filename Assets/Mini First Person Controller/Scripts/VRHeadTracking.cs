using UnityEngine;

public class VRHeadTracking : MonoBehaviour
{
    void Start()
    {
        Input.gyro.enabled = true;
    }

    void Update()
    {
        if (SystemInfo.supportsGyroscope)
        {
            Quaternion gyro = Input.gyro.attitude;
            Quaternion fixedRotation = new Quaternion(
                gyro.x, gyro.y, -gyro.z, -gyro.w
            );
            transform.localRotation =
                Quaternion.Euler(90f, 0f, 0f) * fixedRotation;
        }
    }
}