#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;

/// <summary>
/// K2 — models for the Beef Kaldereta level (recipe approved by Niel 2026-11-23: cut beef / garlic / onion /
/// potato / carrot → saute garlic, onion, beef → tomato sauce → water → simmer → potato, carrot, liver spread,
/// bell pepper → stir → serve on a PLATE, cooked in the KALDERO like Sinigang).
/// Reuses what the project already has: raw beef (`beef steak.glb`, re-saved as a CPU-readable mesh so the
/// planar knife cut can draw its cap), Curry onion / potato / carrot / bell pepper, the Sinigang water pitcher
/// and kaldero, the prep-level tomato-sauce can and liver-spread can. NEW: the finished kaldereta on a plate.
/// Each builder returns a fresh, unparented visual (no collider, no gameplay script).
/// Prefab copies: menu below → Assets/Models/Placeholders/Kaldereta_*.prefab.
/// </summary>
public static class KalderetaProps
{
    public const string MAT_DIR = "Assets/Materials/Kaldereta";
    public const string MESH_DIR = "Assets/Models/Generated/Kaldereta";

    internal static Material M(string name, Color c, float metallic = 0f, float smooth = 0.4f)
    {
        if (!AssetDatabase.IsValidFolder(MAT_DIR)) AssetDatabase.CreateFolder("Assets/Materials", "Kaldereta");
        string path = $"{MAT_DIR}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Standard")); AssetDatabase.CreateAsset(m, path); }
        m.color = c;
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Glossiness", smooth);
        EditorUtility.SetDirty(m);
        return m;
    }

    static void EnsureMeshDir()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Models/Generated")) AssetDatabase.CreateFolder("Assets/Models", "Generated");
        if (!AssetDatabase.IsValidFolder(MESH_DIR)) AssetDatabase.CreateFolder("Assets/Models/Generated", "Kaldereta");
    }

    // ── Raw ingredients ─────────────────────────────────────────────────────

    /// Raw beef slab (~17 cm). The glb's meshes are re-saved as readable mesh assets (the planar cut builds
    /// its cap from the CPU vertices) and get a Standard material carrying the glb's own colour texture
    /// (the cross-section shader copies _MainTex — the glTF shader's texture slot has another name).
    public static GameObject Beef()
    {
        var g = BuildAdoboPrepScene.Model("Assets/Models/beef steak.glb", 0.17f);
        if (g == null) return null;
        EnsureMeshDir();
        int i = 0;
        foreach (var mf in g.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null) continue;
            string path = $"{MESH_DIR}/Beef_Raw_{i}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = Object.Instantiate(mf.sharedMesh);
                mesh.name = "Beef_Raw_" + i;
                AssetDatabase.CreateAsset(mesh, path);
            }
            mf.sharedMesh = mesh;
            var r = mf.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = BeefMaterial(r.sharedMaterial);
            i++;
        }
        return g;
    }

    static Material BeefMaterial(Material src)
    {
        var m = M("BeefRaw", Color.white, 0f, 0.45f);
        Texture tex = null;
        if (src != null)
            foreach (var p in src.GetTexturePropertyNames())
            {
                var t = src.GetTexture(p);
                if (t != null && (p.ToLower().Contains("base") || p.ToLower().Contains("main") || p.ToLower().Contains("albedo"))) { tex = t; break; }
            }
        if (tex != null) m.mainTexture = tex;
        else m.color = new Color(0.62f, 0.14f, 0.13f);   // no texture → plain raw-beef red
        EditorUtility.SetDirty(m);
        return m;
    }

    public static GameObject Onion() => CurryProps.Onion();
    public static GameObject Potato() => CurryProps.Potato();
    public static GameObject Carrot() => CurryProps.Carrot();
    public static GameObject BellPepper() => CurryProps.BellPepper();
    public static GameObject WaterPitcher() => SinigangProps.WaterPitcher();

    /// Tomato sauce — the prep-level tomato can (Models/TomatoCan_Closed.fbx, 11 cm tall).
    public static GameObject TomatoSauce()
    {
        var src = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/TomatoCan_Closed.fbx");
        if (src == null)
        {   // fallback: red-label can
            var f = new GameObject("TomatoCanVis");
            BuildAdoboPrepScene.Part(PrimitiveType.Cylinder, "Can", f.transform, Vector3.zero, new Vector3(0.075f, 0.055f, 0.075f), Vector3.zero, M("CanSteel", new Color(0.85f, 0.85f, 0.83f), 0.6f, 0.7f));
            BuildAdoboPrepScene.Part(PrimitiveType.Cylinder, "Label", f.transform, Vector3.zero, new Vector3(0.077f, 0.035f, 0.077f), Vector3.zero, M("TomatoLabel", new Color(0.80f, 0.12f, 0.08f), 0f, 0.5f));
            return f;
        }
        var g = (GameObject)PrefabUtility.InstantiatePrefab(src);
        PrefabUtility.UnpackPrefabInstance(g, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        g.name = "TomatoCanVis";
        var b = BuildAdoboPrepScene.WorldBounds(g);
        if (b.size.y > 1e-6f) g.transform.localScale *= 0.11f / b.size.y;
        return g;
    }

    /// Liver spread — the prep-level short can with a red label (same look as in the prep cabinet).
    public static GameObject LiverSpread()
    {
        var g = new GameObject("LiverSpreadVis");
        var can = BuildAdoboPrepScene.Mat("GataCan", new Color(0.93f, 0.93f, 0.90f), 0.60f, 0.70f);
        var lbl = BuildAdoboPrepScene.Mat("LiverSpreadLabel", new Color(0.85f, 0.15f, 0.12f), 0.05f, 0.45f);
        BuildAdoboPrepScene.Part(PrimitiveType.Cylinder, "Can", g.transform, Vector3.zero, new Vector3(0.075f, 0.022f, 0.075f), Vector3.zero, can);
        BuildAdoboPrepScene.Part(PrimitiveType.Cylinder, "Label", g.transform, Vector3.zero, new Vector3(0.077f, 0.014f, 0.077f), Vector3.zero, lbl);
        return g;
    }

    // ── Finished dish (new) ─────────────────────────────────────────────────

    /// Beef kaldereta sa plato — procedural: the Curry white/blue-rim plate (same lathe meshes), a thick
    /// red-orange tomato sauce, dark-brown beef cubes, potato + carrot cubes and red/green bell-pepper strips.
    /// ~24 × 5 cm. First child renderer = Plate.
    public static GameObject KalderetaPlate()
    {
        var plateMesh = SinigangProps.LatheAsset(new[] {
                new Vector2(0f, 0.004f), new Vector2(0.060f, 0.004f), new Vector2(0.062f, 0f), new Vector2(0.070f, 0f),
                new Vector2(0.074f, 0.006f), new Vector2(0.100f, 0.014f), new Vector2(0.118f, 0.022f),
                new Vector2(0.121f, 0.024f), new Vector2(0.119f, 0.026f), new Vector2(0.098f, 0.018f),
                new Vector2(0.078f, 0.011f), new Vector2(0.040f, 0.009f), new Vector2(0f, 0.009f) },
            48, "CurryPlate_Body", CurryProps.MESH_DIR + "/CurryPlate_Body.asset");
        var bandMesh = SinigangProps.LatheAsset(new[] {
                new Vector2(0.104f, 0.0211f), new Vector2(0.110f, 0.0234f), new Vector2(0.115f, 0.0253f) },
            48, "CurryPlate_RimBand", CurryProps.MESH_DIR + "/CurryPlate_RimBand.asset");

        var g = new GameObject("KalderetaPlateVis");
        var plate = new GameObject("Plate"); plate.transform.SetParent(g.transform, false);
        plate.AddComponent<MeshFilter>().sharedMesh = plateMesh;
        plate.AddComponent<MeshRenderer>().sharedMaterial = M("PlateCeramic", new Color(0.97f, 0.96f, 0.93f), 0f, 0.85f);
        var band = new GameObject("RimBand"); band.transform.SetParent(g.transform, false);
        band.AddComponent<MeshFilter>().sharedMesh = bandMesh;
        band.AddComponent<MeshRenderer>().sharedMaterial = M("PlateBand", new Color(0.18f, 0.35f, 0.70f), 0f, 0.8f);

        var sauce  = M("KalderetaSauce",  new Color(0.72f, 0.20f, 0.07f), 0f, 0.85f);
        var beef   = M("KalderetaBeef",   new Color(0.36f, 0.17f, 0.09f), 0f, 0.45f);
        var potato = M("KalderetaPotato", new Color(0.95f, 0.76f, 0.38f), 0f, 0.40f);
        var carrot = M("KalderetaCarrot", new Color(0.95f, 0.42f, 0.08f), 0f, 0.45f);
        var redPep = M("KalderetaPepperRed",   new Color(0.85f, 0.08f, 0.05f), 0f, 0.70f);
        var grnPep = M("KalderetaPepperGreen", new Color(0.18f, 0.50f, 0.12f), 0f, 0.70f);

        Vector3 floor = new Vector3(0f, 0.009f, 0f);
        void Add(PrimitiveType t, string n, Vector3 off, Vector3 sc, Vector3 e, Material m)
        {
            var p = BuildAdoboPrepScene.Part(t, n, g.transform, floor + off, sc, e, m);
            var col = p.GetComponent<Collider>(); if (col != null) Object.DestroyImmediate(col);
        }
        var rng = new System.Random(31);
        float Rnd(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        // thick sauce: low dome + overlapping blobs (irregular edge)
        Add(PrimitiveType.Sphere, "SauceDome", new Vector3(0, 0.002f, 0), new Vector3(0.140f, 0.009f, 0.140f), Vector3.zero, sauce);
        for (int i = 0; i < 5; i++)
        {
            float a = (i * 72f + 20f) * Mathf.Deg2Rad;
            Add(PrimitiveType.Sphere, "SauceBlob" + i, new Vector3(Mathf.Cos(a) * 0.040f, 0.001f, Mathf.Sin(a) * 0.040f),
                new Vector3(0.090f, 0.006f, 0.070f), new Vector3(0, i * 72f + 20f, 0), sauce);
        }
        // beef cubes — the main ring (bigger, darker, a bit rounded by being slightly squashed + tilted)
        for (int i = 0; i < 7; i++)
        {
            float a = (i * 51f + 10f) * Mathf.Deg2Rad, d = i % 2 == 0 ? 0.046f : 0.034f;
            Add(PrimitiveType.Cube, "Beef" + i, new Vector3(Mathf.Cos(a) * d, 0.013f, Mathf.Sin(a) * d),
                new Vector3(0.024f, 0.019f, 0.022f), new Vector3(Rnd(-18f, 18f), Rnd(0f, 90f), Rnd(-18f, 18f)), beef);
        }
        // potato cubes — inner ring
        for (int i = 0; i < 5; i++)
        {
            float a = (i * 72f + 40f) * Mathf.Deg2Rad, d = 0.018f;
            Add(PrimitiveType.Cube, "Potato" + i, new Vector3(Mathf.Cos(a) * d, 0.014f, Mathf.Sin(a) * d),
                new Vector3(0.018f, 0.016f, 0.018f), new Vector3(Rnd(-15f, 15f), Rnd(0f, 90f), Rnd(-15f, 15f)), potato);
        }
        // carrot cubes — scattered between
        for (int i = 0; i < 6; i++)
        {
            float a = (i * 60f + 45f) * Mathf.Deg2Rad, d = Rnd(0.026f, 0.054f);
            Add(PrimitiveType.Cube, "Carrot" + i, new Vector3(Mathf.Cos(a) * d, 0.012f, Mathf.Sin(a) * d),
                new Vector3(0.012f, 0.011f, 0.012f), new Vector3(Rnd(-20f, 20f), Rnd(0f, 90f), Rnd(-20f, 20f)), carrot);
        }
        // bell-pepper strips on top (red + green)
        for (int i = 0; i < 6; i++)
        {
            float a = (i * 60f) * Mathf.Deg2Rad, d = Rnd(0.010f, 0.045f);
            Add(PrimitiveType.Cube, "Pepper" + i, new Vector3(Mathf.Cos(a) * d, 0.022f, Mathf.Sin(a) * d),
                new Vector3(0.030f, 0.003f, 0.007f), new Vector3(0, Rnd(0f, 180f), 0), i % 2 == 0 ? redPep : grnPep);
        }
        return g;
    }

    /// Saves every Kaldereta model as a prefab (preview / later 1:1 swap).
    [MenuItem("Tools/Monster Chef/Kaldereta/Save Kaldereta Placeholder Prefabs")]
    public static void SavePrefabs()
    {
        if (!AssetDatabase.IsValidFolder(SinigangProps.PREFAB_DIR)) AssetDatabase.CreateFolder("Assets/Models", "Placeholders");
        void Save(GameObject g, string file)
        {
            if (g == null) { Debug.LogWarning("[KalderetaProps] missing model: " + file); return; }
            g.transform.position = Vector3.zero;
            PrefabUtility.SaveAsPrefabAsset(g, $"{SinigangProps.PREFAB_DIR}/{file}.prefab");
            Object.DestroyImmediate(g);
        }
        Save(Beef(), "Kaldereta_Beef");
        Save(TomatoSauce(), "Kaldereta_TomatoSauce");
        Save(LiverSpread(), "Kaldereta_LiverSpread");
        Save(KalderetaPlate(), "Kaldereta_Plate_Finished");
        AssetDatabase.SaveAssets();
        Debug.Log("[KalderetaProps] Kaldereta prefabs saved to " + SinigangProps.PREFAB_DIR);
    }
}
#endif
