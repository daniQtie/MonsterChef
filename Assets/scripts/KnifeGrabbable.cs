using UnityEngine;

/// <summary>
/// The kitchen knife as a carryable tool. GrabSystem grabs/holds/releases it.
/// This component supplies the in-hand pose/scale and the return-home transform.
/// </summary>
public class KnifeGrabbable : MonoBehaviour, IGazeInteractable
{
    [Header("Held pose (tweak live, then bake)")]
    public Vector3 heldLocalPos = new Vector3(-0.0774f, 0.0366f, 0.1761f);
    public Vector3 heldLocalEuler = new Vector3(354.792f, 82.727f, 161.726f);
    [Range(0f, 1f)] public float grip = 0.5f;
    [Tooltip("Multiplier on the knife's real-world size while held (1 = unchanged).")]
    public float sizeMultiplier = 1f;

    [Tooltip("Name shown in the hover label when you look at the knife.")]
    public string displayName = "Knife";

    [Tooltip("ON: stop auto-posing so you can drag/rotate the knife with the gizmo while held; " +
             "Held Local Pos/Euler auto-fill with the result. Turn OFF (or tell me the values) to bake.")]
    public bool editPose = false;

    [HideInInspector] public bool heldBySystem;

    RecipeManager rm;
    Transform origParent;
    Vector3 origLocalPos, origLocalScale, origWorldScale;
    Quaternion origLocalRot;

    void OnEnable()  => GazeRegistry.Register(this);
    void OnDisable() => GazeRegistry.Unregister(this);

    void Awake()
    {
        rm = FindFirstObjectByType<RecipeManager>();
        origParent = transform.parent;
        origLocalPos = transform.localPosition;
        origLocalRot = transform.localRotation;
        origLocalScale = transform.localScale;
        origWorldScale = transform.lossyScale;
    }

    void Update()
    {
        // While editing the held pose with the gizmo, read the live transform back into
        // the fields so you can copy the final numbers (GrabSystem skips ApplyHeldPose then).
        if (editPose && heldBySystem && transform.parent != null)
        {
            heldLocalPos = transform.localPosition;
            heldLocalEuler = transform.localEulerAngles;
            try
            {
                System.IO.File.WriteAllText(
                    System.IO.Path.Combine(Application.dataPath, "..", "knife_pose.txt"),
                    $"heldLocalPos=({heldLocalPos.x:F4}, {heldLocalPos.y:F4}, {heldLocalPos.z:F4})\n" +
                    $"heldLocalEuler=({heldLocalEuler.x:F3}, {heldLocalEuler.y:F3}, {heldLocalEuler.z:F3})\n" +
                    $"sizeMultiplier={sizeMultiplier}\ngrip={grip}\n");
            }
            catch { }
        }
    }

    bool CutPhase => rm != null && rm.CurrentStepType == RecipeManager.StepType.Cut;

    // ── IGazeInteractable ──
    public Transform GazeTransform => transform;
    public string GazeDisplayName => displayName;
    // Visible/labelled whenever it's out and not held (so you can always read "Knife").
    public bool IsGazeVisible => isActiveAndEnabled && !heldBySystem;
    // Grabbable whenever it's out — the player can always pick up the knife (chopping only
    // does anything during a Cut step, so holding it at other times is harmless).
    public bool IsGazeGrabbable => isActiveAndEnabled && !heldBySystem;
    public void OnGazeEnter() { }
    public void OnGazeExit() { }
    public void OnGazeConfirm() { }

    public void EquipTo(Transform attach)
    {
        transform.SetParent(attach, false);
        ApplyHeldPose(attach);
        heldBySystem = true;
    }

    public void ApplyHeldPose(Transform attach)
    {
        if (attach == null) return;
        transform.localPosition = heldLocalPos;
        transform.localEulerAngles = heldLocalEuler;
        Vector3 pls = attach.lossyScale;
        transform.localScale = new Vector3(
            SafeDiv(origWorldScale.x, pls.x),
            SafeDiv(origWorldScale.y, pls.y),
            SafeDiv(origWorldScale.z, pls.z)) * sizeMultiplier;
    }

    public void RestoreHome()
    {
        transform.SetParent(origParent, false);
        transform.localPosition = origLocalPos;
        transform.localRotation = origLocalRot;
        transform.localScale = origLocalScale;
        heldBySystem = false;
    }

    static float SafeDiv(float a, float b) => Mathf.Abs(b) < 1e-5f ? a : a / b;
}
