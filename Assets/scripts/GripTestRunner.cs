using System.Collections;
using UnityEngine;

/// <summary>
/// EDITOR-ONLY test helper: in Play mode, puts each named ingredient in the hand in turn and
/// saves a screenshot to Temp/grip_&lt;name&gt;.png (used to check the FirstPersonArms auto-grip).
/// Add it at runtime (MCP / inspector), fill <see cref="items"/>; it removes itself when done.
/// </summary>
public class GripTestRunner : MonoBehaviour
{
#if UNITY_EDITOR
    public string[] items;
    public float settle = 0.6f;
    public Vector3 lookEuler = new Vector3(25f, 0f, 0f);
    public bool done;

    IEnumerator Start()
    {
        var grab = FindFirstObjectByType<GrabSystem>();
        var rig = FindFirstObjectByType<HeadTracking>()?.transform;
        foreach (var n in items)
        {
            IngredientInteractable target = null;
            foreach (var ii in FindObjectsByType<IngredientInteractable>(FindObjectsSortMode.None))
                if (ii.ingredientName == n && ii.gameObject.activeInHierarchy) { target = ii; break; }
            if (target == null) { Debug.LogWarning("[GripTest] not found: " + n); continue; }
            Cursor.lockState = CursorLockMode.None;
            if (rig) rig.localRotation = Quaternion.Euler(lookEuler);
            grab.ForceGrab(target);
            yield return new WaitForSeconds(settle);
            if (rig) rig.localRotation = Quaternion.Euler(lookEuler);
            yield return null;
            ScreenCapture.CaptureScreenshot("Temp/grip_" + n + ".png");
            yield return null;
            yield return null;
        }
        done = true;
        Debug.Log("[GripTest] done");
    }
#endif
}
