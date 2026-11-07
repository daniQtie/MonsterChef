using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Builds the "adobo cooking in the pot" visual inside the Pan:
///   • Flat sauce disc (warm-brown liquid surface just below the rim)
///   • 4-6 pieces of chicken poking above the sauce (irregular ovoids)
///   • 2 bay leaves floating on top
///   • Steam ParticleSystem rising slowly from the surface
///
/// Auto-fits to the Pan's actual visible bounds so it stays inside the vessel.
/// Idempotent — deletes existing "AdoboInPot" then rebuilds. Runtime visibility is
/// gated by the AdoboInPot component (shows during Stir/Cook/Serve steps).
///
/// Menu: Tools -> Monster Chef -> Add Adobo In Pot (current scene)
/// </summary>
public static class AddAdoboInPot
{
    [MenuItem("Tools/Monster Chef/Add Adobo In Pot (current scene)")]
    public static void Build()
    {
        var pan = GameObject.Find("Pan");
        if (pan == null) { Debug.LogError("[AddAdoboInPot] No 'Pan' in scene."); return; }
        var panR = pan.GetComponentInChildren<Renderer>(true);
        if (panR == null) { Debug.LogError("[AddAdoboInPot] Pan has no renderer."); return; }

        // Pot inner: use the Pan's visible bounds. Adobo surface sits ~3 cm below the rim.
        Bounds pb = panR.bounds;
        Vector3 center = pb.center;
        float surfaceY = pb.max.y - 0.025f;
        float innerR   = Mathf.Min(pb.size.x, pb.size.z) * 0.40f;   // 80% of diameter

        // Tear down any previous build.
        var prev = GameObject.Find("AdoboInPot");
        if (prev != null) Object.DestroyImmediate(prev);

        var root = new GameObject("AdoboInPot");
        root.transform.SetParent(pan.transform, true);
        root.transform.position = new Vector3(center.x, surfaceY, center.z);
        root.transform.rotation = Quaternion.identity;

        // ── Materials ─────────────────────────────────────────────────────
        // Realistic adobo colors — dark saucy brown, not glowy.
        Material sauceMat   = MakeMat("AdoboSauce",   new Color(0.20f, 0.09f, 0.04f), 0.65f, 0.05f);
        Material chickenMat = MakeMat("AdoboChicken", new Color(0.42f, 0.22f, 0.10f), 0.30f, 0f);
        Material bayLeafMat = MakeMat("AdoboBayLeaf", new Color(0.15f, 0.28f, 0.10f), 0.20f, 0f);

        // ── Sauce disc ────────────────────────────────────────────────────
        var sauce = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Object.DestroyImmediate(sauce.GetComponent<Collider>());
        sauce.name = "SauceSurface";
        sauce.transform.SetParent(root.transform, true);
        sauce.transform.position   = new Vector3(center.x, surfaceY - 0.008f, center.z);
        sauce.transform.localScale = new Vector3(innerR * 2f, 0.015f, innerR * 2f);
        sauce.GetComponent<Renderer>().sharedMaterial = sauceMat;

        // ── Chicken chunks (irregular ovoids) ─────────────────────────────
        var chunks = new List<Transform>();
        Random.InitState(9);   // deterministic layout
        int chunkCount = 5;
        for (int i = 0; i < chunkCount; i++)
        {
            var c = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(c.GetComponent<Collider>());
            c.name = $"ChickenChunk_{i}";
            c.transform.SetParent(root.transform, true);
            float a = (i / (float)chunkCount) * Mathf.PI * 2f + Random.Range(-0.3f, 0.3f);
            float rd = innerR * Random.Range(0.15f, 0.65f);
            Vector3 p = new Vector3(center.x + Mathf.Cos(a) * rd, surfaceY + 0.003f, center.z + Mathf.Sin(a) * rd);
            c.transform.position   = p;
            c.transform.localScale = new Vector3(Random.Range(0.045f, 0.062f),
                                                 Random.Range(0.028f, 0.042f),
                                                 Random.Range(0.045f, 0.062f));
            c.transform.rotation   = Random.rotation;
            c.GetComponent<Renderer>().sharedMaterial = chickenMat;
            chunks.Add(c.transform);
        }

        // ── Bay leaves (flat elongated boxes) ─────────────────────────────
        for (int i = 0; i < 2; i++)
        {
            var leaf = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(leaf.GetComponent<Collider>());
            leaf.name = $"BayLeaf_{i}";
            leaf.transform.SetParent(root.transform, true);
            float a = i == 0 ? 0.6f : -1.4f;
            float rd = innerR * 0.4f;
            leaf.transform.position   = new Vector3(center.x + Mathf.Cos(a) * rd, surfaceY + 0.005f, center.z + Mathf.Sin(a) * rd);
            leaf.transform.localScale = new Vector3(0.05f, 0.003f, 0.02f);
            leaf.transform.rotation   = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            leaf.GetComponent<Renderer>().sharedMaterial = bayLeafMat;
        }

        // ── 5 boiling bubbles (small white cubes) ─────────────────────────
        Material bubbleMat = MakeMat("AdoboBubble", new Color(0.95f, 0.95f, 0.95f), 0.85f, 0f);
        var bubbles = new List<Transform>();
        for (int i = 0; i < 5; i++)
        {
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(b.GetComponent<Collider>());
            b.name = $"Bubble_{i}";
            b.transform.SetParent(root.transform, true);
            float a = (i / 5f) * Mathf.PI * 2f + Random.Range(-0.4f, 0.4f);
            float rd = innerR * Random.Range(0.15f, 0.55f);
            // REST position at the sauce surface — runtime moves each bubble up/down.
            b.transform.position   = new Vector3(center.x + Mathf.Cos(a) * rd, surfaceY - 0.008f, center.z + Mathf.Sin(a) * rd);
            b.transform.localScale = Vector3.one * Random.Range(0.014f, 0.022f);
            b.transform.rotation   = Random.rotation;
            b.GetComponent<Renderer>().sharedMaterial = bubbleMat;
            bubbles.Add(b.transform);
        }

        // ── Steam ParticleSystem ──────────────────────────────────────────
        var steamGO = new GameObject("Steam");
        steamGO.transform.SetParent(root.transform, true);
        steamGO.transform.position = new Vector3(center.x, surfaceY + 0.01f, center.z);
        var ps = steamGO.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.startColor      = new ParticleSystem.MinMaxGradient(new Color(0.95f, 0.95f, 0.95f, 0.55f));
        main.startSize       = new ParticleSystem.MinMaxCurve(0.035f, 0.070f);
        main.startSpeed      = new ParticleSystem.MinMaxCurve(0.10f, 0.18f);
        main.startLifetime   = new ParticleSystem.MinMaxCurve(1.5f, 2.2f);
        main.gravityModifier = -0.05f;
        main.maxParticles    = 100;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emit = ps.emission; emit.rateOverTime = 12f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 12f;
        shape.radius = innerR * 0.55f;
        shape.rotation = new Vector3(-90f, 0f, 0f);   // point up
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.5f, 0.2f), new GradientAlphaKey(0f, 1f) }
        );
        col.color = new ParticleSystem.MinMaxGradient(grad);
        var sz = ps.sizeOverLifetime;
        sz.enabled = true;
        sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 2.2f)));
        var rend = steamGO.GetComponent<ParticleSystemRenderer>();
        rend.material = new Material(Shader.Find("Particles/Standard Unlit"));
        rend.material.SetFloat("_Mode", 4f);
        rend.material.mainTexture = MakeSoftBlobTexture(64);
        rend.material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        rend.material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);

        // ── Attach runtime component ──────────────────────────────────────
        var aip = root.AddComponent<AdoboInPot>();
        aip.bobbingChunks = chunks.ToArray();
        aip.bubbles       = bubbles.ToArray();
        aip.steam         = ps;

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        Debug.Log($"[AddAdoboInPot] Adobo built at {root.transform.position}, {chunkCount} chunks + steam.");
    }

    static Material MakeMat(string name, Color color, float smoothness, float metallic)
    {
        var m = new Material(Shader.Find("Standard")) { name = name };
        m.color = color;
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);
        if (m.HasProperty("_Metallic"))   m.SetFloat("_Metallic",   metallic);
        return m;
    }

    static Texture2D MakeSoftBlobTexture(int n)
    {
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float u = (x - n * 0.5f) / (n * 0.5f);
            float v = (y - n * 0.5f) / (n * 0.5f);
            float d = Mathf.Sqrt(u * u + v * v);
            float a = Mathf.Clamp01(1f - d); a *= a;
            tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
        }
        tex.Apply();
        return tex;
    }
}
