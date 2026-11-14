using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A hinged container (ref / cabinet) for the "Preparing the Dish" level.
/// Look at it + press GRAB (B) with empty hands to open / close (GrabSystem falls back
/// to <see cref="TryToggleInView"/> when nothing grabbable is in the grab cone).
/// Items parented under this GameObject are only nameable/grabbable while it is open
/// (see PrepLevelManager.IsAccessible).
/// </summary>
public class PrepContainerDoor : MonoBehaviour, IGazeInteractable
{
    public static readonly List<PrepContainerDoor> All = new List<PrepContainerDoor>();

    public string displayName = "Ref";
    [Tooltip("Door leaves; each rotates about its local Y axis by the matching open angle.")]
    public Transform[] hinges;
    public float[] openAngles;
    [Tooltip("Point used for gaze aiming (usually the handle). Defaults to this transform.")]
    public Transform gazePoint;
    public Light interiorLight;
    public float duration = 0.6f;
    public bool isOpen;
    [Tooltip("Low container (cabinet): the camera crouches while the player is near it and it is open (PrepLevelManager).")]
    public bool crouchWhenOpen;
    [Tooltip("How far (m) the camera drops at this container. Cabinet 0.45; fridge less (its top shelf is at chest height).")]
    public float crouchAmount = 0.45f;

    float t;   // 0 = closed, 1 = open
    Quaternion[] closedRot;

    public bool IsOpenEnough => t > 0.55f;

    void Awake()
    {
        closedRot = new Quaternion[hinges != null ? hinges.Length : 0];
        for (int i = 0; i < closedRot.Length; i++) closedRot[i] = hinges[i] ? hinges[i].localRotation : Quaternion.identity;
        t = isOpen ? 1f : 0f;
        Apply();
    }

    void OnEnable()  { if (!All.Contains(this)) All.Add(this); GazeRegistry.Register(this); }
    void OnDisable() { All.Remove(this); GazeRegistry.Unregister(this); }

    void Update()
    {
        float target = isOpen ? 1f : 0f;
        if (Mathf.Approximately(t, target)) return;
        t = Mathf.MoveTowards(t, target, Time.deltaTime / Mathf.Max(0.05f, duration));
        Apply();
    }

    void Apply()
    {
        float e = Mathf.SmoothStep(0f, 1f, t);
        for (int i = 0; i < closedRot.Length; i++)
        {
            if (!hinges[i]) continue;
            float a = (openAngles != null && i < openAngles.Length) ? openAngles[i] : 100f;
            hinges[i].localRotation = closedRot[i] * Quaternion.Euler(0f, a * e, 0f);
        }
        if (interiorLight) interiorLight.enabled = t > 0.05f;
    }

    public void Toggle() { isOpen = !isOpen; }

    /// <summary>Toggle the container the player is looking at, if any. Returns true if one toggled.</summary>
    public static bool TryToggleInView(Vector3 camPos, Vector3 camFwd, float range, float maxAngle)
    {
        PrepContainerDoor best = null;
        float bestScore = float.MaxValue;
        for (int i = 0; i < All.Count; i++)
        {
            var d = All[i];
            if (d == null || !d.isActiveAndEnabled) continue;
            Vector3 to = d.GazeTransform.position - camPos;
            float dist = to.magnitude; if (dist > range) continue;
            float a = Vector3.Angle(camFwd, to); if (a > maxAngle) continue;
            float s = dist * (1f + a / 30f);
            if (s < bestScore) { bestScore = s; best = d; }
        }
        if (best == null) return false;
        best.Toggle();
        return true;
    }

    // ── IGazeInteractable ── (label only; never picked up)
    public Transform GazeTransform => gazePoint != null ? gazePoint : transform;
    public string GazeDisplayName => displayName + (isOpen ? " [isara]" : " [buksan]");
    public bool IsGazeVisible => isActiveAndEnabled;
    public bool IsGazeGrabbable => false;
    public void OnGazeEnter() { }
    public void OnGazeExit() { }
    public void OnGazeConfirm() { }
}
