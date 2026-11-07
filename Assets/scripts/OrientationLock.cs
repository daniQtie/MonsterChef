using UnityEngine;

/// <summary>
/// Locks the device to a specific orientation when this scene loads.
/// Attach to a GameObject in the LoginScene (portrait) or VR scenes (landscape).
/// </summary>
public class OrientationLock : MonoBehaviour
{
    public enum Mode { Portrait, LandscapeLeft }
    public Mode mode = Mode.LandscapeLeft;

    void Awake()
    {
        switch (mode)
        {
            case Mode.Portrait:
                Screen.orientation = ScreenOrientation.Portrait;
                Screen.autorotateToPortrait = true;
                Screen.autorotateToLandscapeLeft = false;
                Screen.autorotateToLandscapeRight = false;
                break;
            case Mode.LandscapeLeft:
                Screen.orientation = ScreenOrientation.LandscapeLeft;
                Screen.autorotateToPortrait = false;
                Screen.autorotateToLandscapeLeft = true;
                Screen.autorotateToLandscapeRight = true;
                break;
        }
    }
}
