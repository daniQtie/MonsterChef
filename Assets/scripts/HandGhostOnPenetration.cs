using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// VR-comfort "ghost hand": when the VRHand mesh (or the tool it's holding) visibly
/// clips into another solid object, fade its alpha down so it reads as a translucent
/// / ghosted hand instead of a hard visible intersection. Industry-standard VR pattern
/// (Meta, Valve) — you can't physically stop a hand rigidly attached to the head, so
/// you cheat the rendering.
///
/// Design:
///   • Small OverlapSphere probe at handTip each LateUpdate.
///   • Any collider hit that is NOT owned by the player (see <see cref="playerRoot"/>)
///     counts as a clip. Triggers are ignored.
///   • Alpha eases toward `ghostAlpha` when clipping, back to 1.0 otherwise.
///   • All renderers under `handRoot` are affected (mesh + held knife).
///   • Materials are switched to a transparent rendering mode on Start so alpha is
///     visually respected (Standard shader opaque mode ignores it).
///
/// Attach to VRHand. It auto-finds handRoot=this.transform and playerRoot=transform.root.
/// </summary>
public class HandGhostOnPenetration : MonoBehaviour
{
    [Header("Refs (auto-found)")]
    [Tooltip("Root transform of the VR hand hierarchy. Renderers under here are ghosted.")]
    public Transform handRoot;
    [Tooltip("The player rig root. Any collider under this is treated as 'self' and ignored.")]
    public Transform playerRoot;
    [Tooltip("Where to sample the clip probe. Default: the HandAttachPoint child if present.")]
    public Transform probePoint;

    [Header("Behaviour")]
    [Tooltip("Master switch — turn OFF to keep the hand fully solid at all times.")]
    public bool ghostingEnabled = true;
    [Tooltip("Don't ghost while holding the stirring spoon (the spoon dipping into the " +
             "pot is expected, not a clipping glitch).")]
    public bool skipWhileHoldingSpoon = true;
    [Tooltip("Don't ghost while holding the knife (the blade touching the chicken is " +
             "expected during a chop).")]
    public bool skipWhileHoldingKnife = true;

    GrabSystem grab;

    [Header("Probe")]
    [Tooltip("Sphere radius used to detect clipping into other geometry (meters).")]
    public float probeRadius = 0.05f;
    [Tooltip("Physics layers to check for clipping. Default = everything.")]
    public LayerMask solidLayers = ~0;

    [Header("Ghost look")]
    [Tooltip("Alpha the hand fades to while clipping. 0 = fully invisible, 1 = no fade.")]
    [Range(0f, 1f)] public float ghostAlpha = 0.30f;
    [Tooltip("How fast the fade eases in/out (alpha units per second).")]
    public float fadeSpeed = 8f;

    // ── runtime state ─────────────────────────────────────────────────────
    readonly List<Material> materialsWithColor = new List<Material>();
    float currentAlpha = 1f;
    Collider[] hitBuffer = new Collider[8];

    void Start()
    {
        if (handRoot == null)  handRoot  = transform;
        if (playerRoot == null) playerRoot = transform.root;
        grab = FindFirstObjectByType<GrabSystem>();
        if (probePoint == null)
        {
            var hap = handRoot.Find("HandAttachPoint");
            if (hap == null)
            {
                // Recursive find
                foreach (var t in handRoot.GetComponentsInChildren<Transform>(true))
                    if (t.name == "HandAttachPoint") { hap = t; break; }
            }
            probePoint = hap != null ? hap : handRoot;
        }

        // Collect all renderer materials under handRoot, switch to transparent, remember them.
        RefreshMaterials();
    }

    /// <summary>Re-scan hand renderers (call this after equipping/switching held tools).</summary>
    public void RefreshMaterials()
    {
        materialsWithColor.Clear();
        if (handRoot == null) return;
        foreach (var r in handRoot.GetComponentsInChildren<Renderer>(true))
        {
            // Skip particle systems etc.
            if (r is ParticleSystemRenderer) continue;
            // r.materials creates per-renderer instances (per-instance so we don't leak).
            foreach (var m in r.materials)
            {
                if (m == null) continue;
                if (!m.HasProperty("_Color")) continue;
                SetMaterialTransparent(m);
                materialsWithColor.Add(m);
            }
        }
    }

    static void SetMaterialTransparent(Material m)
    {
        // Standard shader transparency setup — mirrors Unity's Standard Shader GUI.
        if (m.HasProperty("_Mode")) m.SetFloat("_Mode", 3f);
        m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetInt("_ZWrite", 0);
        m.DisableKeyword("_ALPHATEST_ON");
        m.EnableKeyword("_ALPHABLEND_ON");
        m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        m.renderQueue = 3000;
    }

    void LateUpdate()
    {
        if (probePoint == null || playerRoot == null) return;

        // Keep the hand fully solid when ghosting is off, or while holding the spoon
        // (dipping the sandok into the pot is expected — not a clipping glitch).
        bool suppress = !ghostingEnabled
                        || (skipWhileHoldingSpoon && grab != null && grab.HoldingSpoon)
                        || (skipWhileHoldingKnife && grab != null && grab.HoldingKnife);
        if (suppress)
        {
            currentAlpha = Mathf.MoveTowards(currentAlpha, 1f, fadeSpeed * Time.deltaTime);
            ApplyAlpha(currentAlpha);
            return;
        }

        int count = Physics.OverlapSphereNonAlloc(probePoint.position, probeRadius, hitBuffer,
                                                  solidLayers, QueryTriggerInteraction.Ignore);
        bool clipping = false;
        for (int i = 0; i < count; i++)
        {
            var h = hitBuffer[i];
            if (h == null) continue;
            // Ignore anything under the player rig (own capsule, own hand mesh, etc.)
            if (h.transform == playerRoot || h.transform.IsChildOf(playerRoot)) continue;
            clipping = true;
            break;
        }

        float target = clipping ? ghostAlpha : 1f;
        currentAlpha = Mathf.MoveTowards(currentAlpha, target, fadeSpeed * Time.deltaTime);
        ApplyAlpha(currentAlpha);
    }

    void ApplyAlpha(float a)
    {
        for (int i = 0; i < materialsWithColor.Count; i++)
        {
            var m = materialsWithColor[i];
            if (m == null) continue;
            var c = m.color; c.a = a; m.color = c;
        }
    }
}
