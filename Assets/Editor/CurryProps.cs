#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;

/// <summary>
/// C2 — models for the Chicken Curry level (recipe approved by Niel 2026-11-19: 5 cuts, saute, patis,
/// curry powder, gata, potato, carrot, simmer, bell pepper, stir, serve on a PLATE, cooked in the PAN).
/// Reuses what the project already has (Vegetable Pack potato / carrot / red bell pepper, the Sinigang onion
/// and patis, the prep-level curry-powder jar and gata can) and builds the one missing model procedurally:
/// the finished curry on a plate. Each builder returns a fresh, unparented visual GameObject (no collider,
/// no gameplay script); BuildCurryScene / the prep builder wrap it with BuildAdoboPrepScene.MakeItem.
/// Prefab copies: menu below → Assets/Models/Placeholders/Curry_*.prefab (preview + 1:1 swap later).
/// </summary>
public static class CurryProps
{
    public const string MAT_DIR = "Assets/Materials/Curry";
    public const string MESH_DIR = "Assets/Models/Generated/Curry";

    static Material M(string name, Color c, float metallic = 0f, float smooth = 0.4f)
    {
        if (!AssetDatabase.IsValidFolder(MAT_DIR)) AssetDatabase.CreateFolder("Assets/Materials", "Curry");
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
        if (!AssetDatabase.IsValidFolder(MESH_DIR)) AssetDatabase.CreateFolder("Assets/Models/Generated", "Curry");
    }

    static GameObject P(PrimitiveType t, string n, Transform parent, Vector3 lp, Vector3 ls, Vector3 le, Material m)
        => BuildAdoboPrepScene.Part(t, n, parent, lp, ls, le, m);

    // ── Raw ingredients (reuse) ─────────────────────────────────────────────

    /// Patatas — Vegetable Pack potato (textured); primitive fallback. ~9 cm.
    public static GameObject Potato()
        => BuildAdoboPrepScene.VegPack("Potato", 0.09f)
           ?? BuildAdoboPrepScene.Potato(M("Potato", new Color(0.66f, 0.50f, 0.31f), 0f, 0.25f));

    /// Carrot — Vegetable Pack carrot (textured); primitive fallback. ~15 cm.
    public static GameObject Carrot()
        => BuildAdoboPrepScene.VegPack("Carrot", 0.15f)
           ?? BuildAdoboPrepScene.Carrot(M("Carrot", new Color(0.95f, 0.45f, 0.10f), 0f, 0.4f),
                                         M("CarrotLeaf", new Color(0.27f, 0.56f, 0.18f), 0f, 0.3f));

    /// Red bell pepper — Vegetable Pack (textured). ~9 cm.
    public static GameObject BellPepper() => BuildAdoboPrepScene.VegPack("Red Bell Pepper", 0.09f);

    /// Sibuyas — same red onion the Sinigang level uses (planar-sliceable there).
    public static GameObject Onion() => SinigangProps.Onion();

    /// Patis — amber bottle from the Sinigang level.
    public static GameObject Patis() => SinigangProps.Patis();

    /// Curry powder — the prep-level spice jar (golden powder, green lid).
    public static GameObject CurryPowder() => BuildAdoboPrepScene.SpiceJar(new Color(0.93f, 0.68f, 0.12f), "CurryPowder");

    /// Gata (coconut milk) — the prep-level can.
    public static GameObject CoconutMilk()
        => BuildAdoboPrepScene.Gata(BuildAdoboPrepScene.Mat("GataCan", new Color(0.93f, 0.93f, 0.90f), 0.60f, 0.70f),
                                    BuildAdoboPrepScene.Mat("GataBand", new Color(0.12f, 0.36f, 0.68f), 0.10f, 0.50f));

    // ── Finished dish (new) ─────────────────────────────────────────────────

    /// Chicken curry sa plato — the project has no curry model. Procedural: a white ceramic plate with a
    /// blue rim band (lathe, Ø 24 cm), a mound of thick yellow-orange curry sauce, chicken pieces,
    /// potato + carrot cubes and red/green bell-pepper strips. ~24 × 5 cm. First child renderer = Plate.
    public static GameObject CurryPlate()
    {
        EnsureMeshDir();
        // plate profile (radius, height): foot → floor → raised rim → lip → inner rim slope → inner floor
        var plateMesh = SinigangProps.LatheAsset(new[] {
                new Vector2(0f, 0.004f), new Vector2(0.060f, 0.004f), new Vector2(0.062f, 0f), new Vector2(0.070f, 0f),
                new Vector2(0.074f, 0.006f), new Vector2(0.100f, 0.014f), new Vector2(0.118f, 0.022f),
                new Vector2(0.121f, 0.024f), new Vector2(0.119f, 0.026f), new Vector2(0.098f, 0.018f),
                new Vector2(0.078f, 0.011f), new Vector2(0.040f, 0.009f), new Vector2(0f, 0.009f) },
            48, "CurryPlate_Body", MESH_DIR + "/CurryPlate_Body.asset");
        // band follows the INNER rim slope ((0.098,0.018)→(0.119,0.026)) 0.8 mm above it
        var bandMesh = SinigangProps.LatheAsset(new[] {
                new Vector2(0.104f, 0.0211f), new Vector2(0.110f, 0.0234f), new Vector2(0.115f, 0.0253f) },
            48, "CurryPlate_RimBand", MESH_DIR + "/CurryPlate_RimBand.asset");

        var g = new GameObject("CurryPlateVis");
        var plate = new GameObject("Plate"); plate.transform.SetParent(g.transform, false);
        plate.AddComponent<MeshFilter>().sharedMesh = plateMesh;
        plate.AddComponent<MeshRenderer>().sharedMaterial = M("PlateCeramic", new Color(0.97f, 0.96f, 0.93f), 0f, 0.85f);
        var band = new GameObject("RimBand"); band.transform.SetParent(g.transform, false);
        band.AddComponent<MeshFilter>().sharedMesh = bandMesh;
        band.AddComponent<MeshRenderer>().sharedMaterial = M("PlateBand", new Color(0.18f, 0.35f, 0.70f), 0f, 0.8f);

        var sauce   = M("CurrySauce",   new Color(0.90f, 0.56f, 0.10f), 0f, 0.85f);
        var potato  = M("CurryPotato",  new Color(0.97f, 0.83f, 0.42f), 0f, 0.35f);
        var carrot  = M("CurryCarrot",  new Color(0.95f, 0.42f, 0.08f), 0f, 0.45f);
        var redPep  = M("CurryPepperRed",   new Color(0.80f, 0.08f, 0.06f), 0f, 0.70f);
        var grnPep  = M("CurryPepperGreen", new Color(0.18f, 0.50f, 0.12f), 0f, 0.70f);

        Vector3 floor = new Vector3(0f, 0.009f, 0f);
        void Add(PrimitiveType t, string n, Vector3 off, Vector3 sc, Vector3 e, Material m)
        {
            var p = P(t, n, g.transform, floor + off, sc, e, m);
            var col = p.GetComponent<Collider>(); if (col != null) Object.DestroyImmediate(col);
        }

        // sauce: a wide flat pool + a low dome so it reads as thick gravy, not paint
        // irregular edge: a few overlapping flat blobs instead of one hard disc (read as "pizza")
        Add(PrimitiveType.Sphere, "SauceDome", new Vector3(0, 0.002f, 0), new Vector3(0.140f, 0.008f, 0.140f), Vector3.zero, sauce);
        for (int i = 0; i < 5; i++)
        {
            float a = (i * 72f + 20f) * Mathf.Deg2Rad;
            Add(PrimitiveType.Sphere, "SauceBlob" + i, new Vector3(Mathf.Cos(a) * 0.040f, 0.001f, Mathf.Sin(a) * 0.040f),
                new Vector3(0.090f, 0.006f, 0.070f), new Vector3(0, i * 72f + 20f, 0), sauce);
        }

        var rng = new System.Random(23);
        float Rnd(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        // chicken: the real AI chicken parts (same model the Adobo chop uses), tinted golden curry-brown.
        // Primitive capsules read as hotdogs and spheres as eggs.
        var cooked = M("CurryChickenCooked", new Color(0.95f, 0.66f, 0.30f), 0f, 0.55f);
        var src = AssetDatabase.LoadAssetAtPath<Material>("Assets/Models/AdoboTex/ChickenPartsAI_Mat.mat");
        if (src != null && src.mainTexture != null)
        {
            cooked.mainTexture = src.mainTexture;
            if (src.HasProperty("_BumpMap") && src.GetTexture("_BumpMap") != null)
            { cooked.SetTexture("_BumpMap", src.GetTexture("_BumpMap")); cooked.EnableKeyword("_NORMALMAP"); }
        }
        var parts = new System.Collections.Generic.List<Mesh>();
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath("Assets/Models/chicken_parts_ai.fbx"))
            if (o is Mesh mesh) parts.Add(mesh);
        if (parts.Count > 0)
        {
            for (int i = 0; i < 6; i++)
            {
                var mesh = parts[i % parts.Count];
                float a = (i * 60f + 15f) * Mathf.Deg2Rad, d = i % 2 == 0 ? 0.045f : 0.032f;
                var go = new GameObject("Chicken" + i);
                go.transform.SetParent(g.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = cooked;
                float s0 = 0.045f / Mathf.Max(mesh.bounds.size.x, mesh.bounds.size.y, mesh.bounds.size.z);
                go.transform.localScale = Vector3.one * s0;
                go.transform.localRotation = Quaternion.Euler(Rnd(-15f, 15f), Rnd(0f, 360f), Rnd(-15f, 15f));
                // centre the mesh (parts share one FBX pivot) and rest it on the sauce
                Vector3 c = go.transform.localRotation * (mesh.bounds.center * s0);
                go.transform.localPosition = floor + new Vector3(Mathf.Cos(a) * d, 0.012f, Mathf.Sin(a) * d) - c;
            }
        }
        else
        {
            var chicken = M("CurryChicken", new Color(0.68f, 0.40f, 0.16f), 0f, 0.50f);
            for (int i = 0; i < 6; i++)
            {
                float a = (i * 60f + 15f) * Mathf.Deg2Rad, d = 0.040f;
                Add(PrimitiveType.Cube, "ChickenChunk" + i, new Vector3(Mathf.Cos(a) * d, 0.010f, Mathf.Sin(a) * d),
                    new Vector3(0.026f, 0.016f, 0.022f), new Vector3(Rnd(-18f, 18f), Rnd(0f, 90f), Rnd(-18f, 18f)), chicken);
            }
        }
        // potato cubes — inner ring
        for (int i = 0; i < 5; i++)
        {
            float a = (i * 72f + 40f) * Mathf.Deg2Rad, d = 0.020f;
            Add(PrimitiveType.Cube, "Potato" + i, new Vector3(Mathf.Cos(a) * d, 0.014f, Mathf.Sin(a) * d),
                new Vector3(0.018f, 0.016f, 0.018f), new Vector3(Rnd(-15f, 15f), Rnd(0f, 90f), Rnd(-15f, 15f)), potato);
        }
        // carrot cubes — scattered between
        for (int i = 0; i < 6; i++)
        {
            float a = (i * 60f + 45f) * Mathf.Deg2Rad, d = Rnd(0.028f, 0.052f);
            Add(PrimitiveType.Cube, "Carrot" + i, new Vector3(Mathf.Cos(a) * d, 0.012f, Mathf.Sin(a) * d),
                new Vector3(0.012f, 0.011f, 0.012f), new Vector3(Rnd(-20f, 20f), Rnd(0f, 90f), Rnd(-20f, 20f)), carrot);
        }
        // bell-pepper strips on top (red + green)
        for (int i = 0; i < 6; i++)
        {
            float a = (i * 60f) * Mathf.Deg2Rad, d = Rnd(0.010f, 0.045f);
            Add(PrimitiveType.Cube, "Pepper" + i, new Vector3(Mathf.Cos(a) * d, 0.020f, Mathf.Sin(a) * d),
                new Vector3(0.030f, 0.003f, 0.007f), new Vector3(0, Rnd(0f, 180f), 0), i % 2 == 0 ? redPep : grnPep);
        }
        return g;
    }

    /// Saves every Curry model as a prefab (for preview / later 1:1 swap).
    [MenuItem("Tools/Monster Chef/Curry/Save Curry Placeholder Prefabs")]
    public static void SavePrefabs()
    {
        if (!AssetDatabase.IsValidFolder(SinigangProps.PREFAB_DIR)) AssetDatabase.CreateFolder("Assets/Models", "Placeholders");
        void Save(GameObject g, string file)
        {
            if (g == null) { Debug.LogWarning("[CurryProps] missing model: " + file); return; }
            g.transform.position = Vector3.zero;
            PrefabUtility.SaveAsPrefabAsset(g, $"{SinigangProps.PREFAB_DIR}/{file}.prefab");
            Object.DestroyImmediate(g);
        }
        Save(Potato(), "Curry_Potato");
        Save(Carrot(), "Curry_Carrot");
        Save(BellPepper(), "Curry_BellPepper");
        Save(Onion(), "Curry_Onion");
        Save(Patis(), "Curry_Patis");
        Save(CurryPowder(), "Curry_CurryPowder");
        Save(CoconutMilk(), "Curry_CoconutMilk");
        Save(CurryPlate(), "Curry_Plate_Finished");
        AssetDatabase.SaveAssets();
        Debug.Log("[CurryProps] Curry prefabs saved to " + SinigangProps.PREFAB_DIR);
    }
}
#endif
