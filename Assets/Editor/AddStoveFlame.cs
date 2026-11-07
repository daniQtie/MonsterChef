using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>
/// Adds a realistic gas-stove flame under the Pan in AdoboScene (or any cooking
/// scene with a "Pan" object). Two stacked ParticleSystems:
///   1. Blue cone — the inner gas jet (cool blue at the base)
///   2. Orange flicker — the visible flame plume on top
///
/// Both loop, billboarded, additive — looks like a real burner from any angle.
/// Idempotent: removes "StoveFlame" if present, then rebuilds.
///
/// Menu: Tools -> Monster Chef -> Add Stove Flame (current scene)
/// </summary>
public static class AddStoveFlame
{
    [MenuItem("Tools/Monster Chef/Add Stove Flame (current scene)")]
    public static void AddFlame()
    {
        var stove = GameObject.Find("GasStove1");
        if (stove == null) { Debug.LogError("[AddStoveFlame] GasStove1 not found"); return; }

        var pan = GameObject.Find("Pan");
        // Burner XZ comes from the Pan (it sits on the lit burner); fall back to stove top.
        Vector3 burnerXZ;
        float stoveTopY;
        var stoveR = stove.GetComponentInChildren<Renderer>(true);
        stoveTopY = stoveR != null ? stoveR.bounds.max.y : stove.transform.position.y + 0.55f;

        if (pan != null)
        {
            var pr = pan.GetComponentInChildren<Renderer>(true);
            if (pr != null) burnerXZ = new Vector3(pr.bounds.center.x, stoveTopY, pr.bounds.center.z);
            else            burnerXZ = new Vector3(pan.transform.position.x, stoveTopY, pan.transform.position.z);
        }
        else burnerXZ = new Vector3(stove.transform.position.x, stoveTopY, stove.transform.position.z);

        // Tear down any previous flame
        var prev = GameObject.Find("StoveFlame");
        if (prev != null) Object.DestroyImmediate(prev);

        var root = new GameObject("StoveFlame");
        root.transform.SetParent(stove.transform, true);
        root.transform.position = burnerXZ + Vector3.up * 0.005f;   // just above the burner ring

        var additiveMat = new Material(Shader.Find("Particles/Standard Unlit"));
        if (additiveMat.HasProperty("_Mode")) additiveMat.SetFloat("_Mode", 4f);  // additive
        additiveMat.EnableKeyword("_EMISSION");
        // Procedural soft round blob (radial gradient) for the particle splat.
        additiveMat.mainTexture = BuildSoftRoundTexture(64);

        // ── 1. Blue gas jet (inner cone) ──────────────────────────────────
        BuildLayer(
            root.transform, "FlameBlue",
            additiveMat,
            startColor: new Color(0.30f, 0.60f, 1.0f, 0.85f),
            endColor:   new Color(0.60f, 0.80f, 1.0f, 0.0f),
            startSizeMin: 0.025f, startSizeMax: 0.05f,
            startSpeedMin: 0.4f,  startSpeedMax: 0.6f,
            lifetimeMin: 0.25f,   lifetimeMax: 0.35f,
            emissionRate: 60f,
            coneRadius: 0.04f, coneAngle: 6f,
            yOffset: 0.0f
        );

        // ── 2. Orange/yellow flame plume (taller, flickerier) ─────────────
        BuildLayer(
            root.transform, "FlameOrange",
            additiveMat,
            startColor: new Color(1.0f, 0.55f, 0.05f, 0.85f),
            endColor:   new Color(1.0f, 0.85f, 0.30f, 0.0f),
            startSizeMin: 0.04f, startSizeMax: 0.075f,
            startSpeedMin: 0.7f, startSpeedMax: 1.0f,
            lifetimeMin: 0.35f,  lifetimeMax: 0.55f,
            emissionRate: 80f,
            coneRadius: 0.05f, coneAngle: 8f,
            yOffset: 0.015f
        );

        // ── 3. Warm point light for "cooking glow" ────────────────────────
        var lightGO = new GameObject("FlameLight");
        lightGO.transform.SetParent(root.transform, false);
        lightGO.transform.localPosition = new Vector3(0f, 0.10f, 0f);
        var lt = lightGO.AddComponent<Light>();
        lt.type      = LightType.Point;
        lt.color     = new Color(1f, 0.65f, 0.30f);
        lt.intensity = 1.2f;
        lt.range     = 0.6f;

        // Put the whole flame (particles + light) on the WebRTC-hidden layer so the
        // shadow camera CULLS it. Player still sees the flame through the eye cameras;
        // the teacher's live stream drops the busy particles that were spiking the video
        // encoder bitrate and lagging the site. The flame effect is a player-visual only.
        SetLayerRecursively(root, WebRTCStreamer.WebRTCHiddenLayer);

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        Debug.Log($"[AddStoveFlame] Flame at {burnerXZ}, parented to GasStove1, on WebRTC-hidden layer.");
    }

    static void SetLayerRecursively(GameObject go, int layer)
    {
        go.layer = layer;
        foreach (Transform child in go.transform) SetLayerRecursively(child.gameObject, layer);
    }

    static Texture2D BuildSoftRoundTexture(int n)
    {
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float u = (x - n * 0.5f) / (n * 0.5f);
            float v = (y - n * 0.5f) / (n * 0.5f);
            float d = Mathf.Sqrt(u * u + v * v);
            float a = Mathf.Clamp01(1f - d);             // 1 at center → 0 at edge
            a = a * a;                                   // soft falloff
            tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
        }
        tex.Apply();
        return tex;
    }

    static void BuildLayer(
        Transform parent, string name, Material mat,
        Color startColor, Color endColor,
        float startSizeMin, float startSizeMax,
        float startSpeedMin, float startSpeedMax,
        float lifetimeMin, float lifetimeMax,
        float emissionRate,
        float coneRadius, float coneAngle,
        float yOffset)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0f, yOffset, 0f);
        // Cone emitter points along +Y by default in Unity if rotated -90° on X.
        go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.startColor       = new ParticleSystem.MinMaxGradient(startColor);
        main.startSize        = new ParticleSystem.MinMaxCurve(startSizeMin, startSizeMax);
        main.startSpeed       = new ParticleSystem.MinMaxCurve(startSpeedMin, startSpeedMax);
        main.startLifetime    = new ParticleSystem.MinMaxCurve(lifetimeMin, lifetimeMax);
        main.maxParticles     = 200;
        main.simulationSpace  = ParticleSystemSimulationSpace.World;
        main.gravityModifier  = -0.05f;          // very slight buoyancy upward

        var emission = ps.emission;
        emission.rateOverTime = emissionRate;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle     = coneAngle;
        shape.radius    = coneRadius;

        // Fade alpha across lifetime so particles die out, not pop.
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(startColor, 0f), new GradientColorKey(endColor, 1f) },
            new[] { new GradientAlphaKey(startColor.a, 0.05f), new GradientAlphaKey(0f, 1f) }
        );
        col.color = new ParticleSystem.MinMaxGradient(grad);

        // Soft size falloff so the flame tip narrows.
        var sz = ps.sizeOverLifetime;
        sz.enabled = true;
        var sizeCurve = new AnimationCurve(
            new Keyframe(0f, 0.4f), new Keyframe(0.3f, 1.0f), new Keyframe(1f, 0.0f)
        );
        sz.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

        // Renderer setup — billboard + additive.
        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.renderMode  = ParticleSystemRenderMode.Billboard;
        rend.material    = mat;
        rend.sortingFudge = -1f;   // draw on top of stove
    }
}
