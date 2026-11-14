using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A kitchen-safety fixture the player USES with the ACTION button (C) while looking at it:
/// the sink (wash hands) or the stove gas knob (turn the gas off). Label-only for gaze
/// (never picked up). SafetyMonitor reads the button and decides what happens.
/// </summary>
public class SafetyStation : MonoBehaviour, IGazeInteractable
{
    public enum Kind { Sink, GasKnob }

    public static readonly List<SafetyStation> All = new List<SafetyStation>();

    public Kind kind = Kind.Sink;
    public string displayName = "Lababo";
    public string actionHint = "(pindutin ang C)";
    public Transform gazePoint;

    void OnEnable()  { if (!All.Contains(this)) All.Add(this); GazeRegistry.Register(this); }
    void OnDisable() { All.Remove(this); GazeRegistry.Unregister(this); }

    /// <summary>Station the player is looking at, if any (cone test like GrabSystem).</summary>
    public static SafetyStation InView(Vector3 camPos, Vector3 camFwd, float range = 2.6f, float maxAngle = 30f)
    {
        SafetyStation best = null;
        float bestScore = float.MaxValue;
        for (int i = 0; i < All.Count; i++)
        {
            var s = All[i];
            if (s == null || !s.isActiveAndEnabled) continue;
            Vector3 to = s.GazeTransform.position - camPos;
            float d = to.magnitude; if (d > range) continue;
            float a = Vector3.Angle(camFwd, to); if (a > maxAngle) continue;
            float score = d * (1f + a / 30f);
            if (score < bestScore) { bestScore = score; best = s; }
        }
        return best;
    }

    // ── IGazeInteractable (label only) ──
    public Transform GazeTransform => gazePoint != null ? gazePoint : transform;
    public string GazeDisplayName => displayName + " " + actionHint;
    // Hidden while washing so the "Lababo" hover label doesn't cover the wash pop-up.
    public bool IsGazeVisible => isActiveAndEnabled && !(SafetyMonitor.Instance != null && SafetyMonitor.Instance.IsWashing);
    public bool IsGazeGrabbable => false;
    public void OnGazeEnter() { }
    public void OnGazeExit() { }
    public void OnGazeConfirm() { }
}
