#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;

/// <summary>
/// PLACEHOLDER models for the Sinigang level (S2) — built from Unity primitives because the project
/// has no real kamatis / sibuyas / kangkong / patis / pitsel / sinigang-sa-mangkok model yet.
/// Each builder returns a fresh, unparented visual GameObject (no collider / no gameplay script);
/// BuildSinigangScene / the prep builder wrap it with BuildAdoboPrepScene.MakeItem.
/// Prefab copies are saved to Assets/Models/Placeholders/ (menu below) so Niel can preview them and
/// so they can be swapped 1:1 when real models are imported.
/// </summary>
public static class SinigangProps
{
    public const string MAT_DIR = "Assets/Materials/Sinigang";
    public const string PREFAB_DIR = "Assets/Models/Placeholders";

    static Material M(string name, Color c, float metallic = 0f, float smooth = 0.4f)
    {
        if (!AssetDatabase.IsValidFolder(MAT_DIR)) AssetDatabase.CreateFolder("Assets/Materials", "Sinigang");
        string path = $"{MAT_DIR}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Standard")); AssetDatabase.CreateAsset(m, path); }
        m.color = c;
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Glossiness", smooth);
        EditorUtility.SetDirty(m);
        return m;
    }

    static GameObject P(PrimitiveType t, string n, Transform parent, Vector3 lp, Vector3 ls, Vector3 le, Material m)
        => BuildAdoboPrepScene.Part(t, n, parent, lp, ls, le, m);

    /// Kamatis — red, slightly flattened, green star calyx + stem. ~7 cm.
    public static GameObject Tomato()
    {
        var g = new GameObject("TomatoVis");
        var red = M("Tomato", new Color(0.80f, 0.12f, 0.08f), 0f, 0.75f);
        var green = M("TomatoCalyx", new Color(0.20f, 0.45f, 0.15f), 0f, 0.3f);
        P(PrimitiveType.Sphere, "Body", g.transform, Vector3.zero, new Vector3(0.070f, 0.058f, 0.070f), Vector3.zero, red);
        for (int i = 0; i < 5; i++)
            P(PrimitiveType.Cube, "Sepal" + i, g.transform, new Vector3(0, 0.028f, 0), new Vector3(0.030f, 0.003f, 0.007f), new Vector3(0, i * 72f, 0), green);
        P(PrimitiveType.Cylinder, "Stem", g.transform, new Vector3(0, 0.034f, 0), new Vector3(0.005f, 0.006f, 0.005f), Vector3.zero, green);
        return g;
    }

    /// Sibuyas (red onion) — same shape the Adobo prep level uses.
    public static GameObject Onion()
    {
        var body = M("Onion", new Color(0.58f, 0.26f, 0.30f), 0f, 0.55f);
        var tip = M("OnionTip", new Color(0.70f, 0.58f, 0.40f), 0f, 0.2f);
        return BuildAdoboPrepScene.Onion(body, tip);
    }

    /// Kangkong — a tied bunch of hollow green stems with arrow leaves at one end. ~30 cm long.
    public static GameObject Kangkong()
    {
        var g = new GameObject("KangkongVis");
        var stem = M("KangkongStem", new Color(0.45f, 0.66f, 0.30f), 0f, 0.45f);
        var leaf = M("KangkongLeaf", new Color(0.16f, 0.45f, 0.14f), 0f, 0.35f);
        var band = M("KangkongBand", new Color(0.85f, 0.15f, 0.12f), 0f, 0.5f);
        var rng = new System.Random(7);
        for (int i = 0; i < 8; i++)
        {
            float z = (i - 3.5f) * 0.008f, y = (i % 2) * 0.007f;
            float yaw = ((float)rng.NextDouble() - 0.5f) * 8f;
            // stems lie along X (cylinder axis Y → rotate 90° about Z)
            P(PrimitiveType.Cylinder, "Stem" + i, g.transform, new Vector3(-0.02f, y, z), new Vector3(0.007f, 0.13f, 0.007f), new Vector3(0, yaw, 90f), stem);
            for (int k = 0; k < 2; k++)
                P(PrimitiveType.Sphere, $"Leaf{i}_{k}", g.transform,
                  new Vector3(0.12f + k * 0.035f, y + 0.004f, z + (k == 0 ? 0.012f : -0.012f)),
                  new Vector3(0.050f, 0.004f, 0.020f), new Vector3(0, yaw + (k == 0 ? 25f : -25f), 0), leaf);
        }
        P(PrimitiveType.Cylinder, "Band", g.transform, new Vector3(-0.06f, 0.004f, 0), new Vector3(0.050f, 0.004f, 0.050f), new Vector3(0, 0, 90f), band);
        return g;
    }

    /// Patis — the soy-sauce bottle model, re-coloured amber with a yellow label. ~22 cm.
    public static GameObject Patis()
    {
        var g = BuildAdoboPrepScene.Model("Assets/Models/SoysauceBottle.fbx", 0.22f);
        if (g == null)
        {   // fallback: primitive bottle
            g = new GameObject("PatisVis");
            P(PrimitiveType.Cylinder, "Body", g.transform, Vector3.zero, new Vector3(0.065f, 0.075f, 0.065f), Vector3.zero, M("PatisGlass", new Color(0.78f, 0.50f, 0.15f), 0f, 0.9f));
            P(PrimitiveType.Cylinder, "Neck", g.transform, new Vector3(0, 0.10f, 0), new Vector3(0.025f, 0.03f, 0.025f), Vector3.zero, M("PatisGlass", new Color(0.78f, 0.50f, 0.15f), 0f, 0.9f));
        }
        g.name = "PatisVis";
        var glass = M("PatisGlass", new Color(0.78f, 0.50f, 0.15f), 0f, 0.9f);
        foreach (var r in g.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++) mats[i] = glass;
            r.sharedMaterials = mats;
        }
        var b = BuildAdoboPrepScene.WorldBounds(g);
        var label = P(PrimitiveType.Cylinder, "Label", null, Vector3.zero, Vector3.one, Vector3.zero, M("PatisLabel", new Color(0.98f, 0.82f, 0.20f), 0f, 0.4f));
        label.transform.position = new Vector3(b.center.x, b.min.y + b.size.y * 0.32f, b.center.z);
        label.transform.localScale = new Vector3(Mathf.Min(b.size.x, b.size.z) * 1.04f, b.size.y * 0.10f, Mathf.Min(b.size.x, b.size.z) * 1.04f);
        label.transform.SetParent(g.transform, true);
        return g;
    }

    /// Pitsel ng tubig — clear-blue jug with water inside, handle and spout. ~18 cm.
    public static GameObject WaterPitcher()
    {
        var g = new GameObject("WaterPitcherVis");
        var jug = M("PitcherPlastic", new Color(0.72f, 0.86f, 0.96f), 0f, 0.92f);
        var water = M("Water", new Color(0.30f, 0.58f, 0.85f), 0f, 0.95f);
        P(PrimitiveType.Cylinder, "Jug", g.transform, Vector3.zero, new Vector3(0.11f, 0.09f, 0.11f), Vector3.zero, jug);
        P(PrimitiveType.Cylinder, "WaterTop", g.transform, new Vector3(0, 0.07f, 0), new Vector3(0.10f, 0.002f, 0.10f), Vector3.zero, water);
        P(PrimitiveType.Cube, "Handle", g.transform, new Vector3(-0.066f, 0.01f, 0), new Vector3(0.016f, 0.12f, 0.022f), Vector3.zero, jug);
        P(PrimitiveType.Cube, "Spout", g.transform, new Vector3(0.058f, 0.08f, 0), new Vector3(0.03f, 0.012f, 0.03f), new Vector3(0, 0, -20f), jug);
        return g;
    }

    /// Sinigang na nasa mangkok (served dish) — a copy of the scene's deep plate + broth, pork,
    /// radish slices, tomato wedges and kangkong leaves. `plateSource` = an existing plate object.
    public static GameObject SinigangBowl(GameObject plateSource)
    {
        GameObject g;
        if (plateSource != null)
        {
            g = Object.Instantiate(plateSource);
            foreach (var mb in g.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(mb);
            foreach (var c in g.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            BuildAdoboPrepScene.FitMax(g, 0.22f);
        }
        else
        {
            g = new GameObject("Bowl");
            P(PrimitiveType.Cylinder, "Bowl", g.transform, Vector3.zero, new Vector3(0.20f, 0.03f, 0.20f), Vector3.zero, M("BowlWhite", new Color(0.95f, 0.95f, 0.93f), 0f, 0.8f));
        }
        g.name = "SinigangBowlVis";
        var b = BuildAdoboPrepScene.WorldBounds(g);
        float r = Mathf.Min(b.size.x, b.size.z) * 0.36f;
        Vector3 top = new Vector3(b.center.x, b.max.y - 0.012f, b.center.z);
        var broth = M("SinigangBroth", new Color(0.72f, 0.55f, 0.28f), 0f, 0.92f);
        var pork = M("PorkCooked", new Color(0.86f, 0.74f, 0.64f), 0f, 0.35f);
        var radish = M("RadishSlice", new Color(0.96f, 0.95f, 0.90f), 0f, 0.4f);
        var tomato = M("Tomato", new Color(0.80f, 0.12f, 0.08f), 0f, 0.75f);
        var leaf = M("KangkongLeaf", new Color(0.16f, 0.45f, 0.14f), 0f, 0.35f);

        void Add(PrimitiveType t, string n, Vector3 off, Vector3 s, Vector3 e, Material m)
        {
            var p = P(t, n, null, Vector3.zero, s, e, m);
            p.transform.position = top + off;
            p.transform.SetParent(g.transform, true);
        }
        Add(PrimitiveType.Cylinder, "Broth", new Vector3(0, -0.004f, 0), new Vector3(r * 2f, 0.003f, r * 2f), Vector3.zero, broth);
        var rng = new System.Random(11);
        for (int i = 0; i < 6; i++)
        {
            float a = i * 60f * Mathf.Deg2Rad, d = r * 0.55f;
            Add(PrimitiveType.Cube, "Pork" + i, new Vector3(Mathf.Cos(a) * d, 0.004f, Mathf.Sin(a) * d), new Vector3(0.03f, 0.018f, 0.025f), new Vector3(0, (float)rng.NextDouble() * 90f, 0), pork);
        }
        for (int i = 0; i < 4; i++)
        {
            float a = (i * 90f + 30f) * Mathf.Deg2Rad, d = r * 0.25f;
            Add(PrimitiveType.Cylinder, "Radish" + i, new Vector3(Mathf.Cos(a) * d, 0.002f, Mathf.Sin(a) * d), new Vector3(0.03f, 0.003f, 0.03f), new Vector3(8f, 0, 0), radish);
        }
        for (int i = 0; i < 3; i++)
        {
            float a = (i * 120f + 75f) * Mathf.Deg2Rad, d = r * 0.7f;
            Add(PrimitiveType.Sphere, "Tomato" + i, new Vector3(Mathf.Cos(a) * d, 0.004f, Mathf.Sin(a) * d), new Vector3(0.025f, 0.012f, 0.018f), Vector3.zero, tomato);
        }
        for (int i = 0; i < 5; i++)
        {
            float a = (i * 72f + 10f) * Mathf.Deg2Rad, d = r * 0.45f;
            Add(PrimitiveType.Sphere, "Leaf" + i, new Vector3(Mathf.Cos(a) * d, 0.006f, Mathf.Sin(a) * d), new Vector3(0.045f, 0.003f, 0.018f), new Vector3(0, i * 40f, 0), leaf);
        }
        return g;
    }

    /// Saves every placeholder as a prefab (for preview / later 1:1 swap).
    [MenuItem("Tools/Monster Chef/Sinigang/Save Placeholder Prefabs")]
    public static void SavePrefabs()
    {
        if (!AssetDatabase.IsValidFolder(PREFAB_DIR)) AssetDatabase.CreateFolder("Assets/Models", "Placeholders");
        void Save(GameObject g, string file)
        {
            if (g == null) return;
            g.transform.position = Vector3.zero;
            PrefabUtility.SaveAsPrefabAsset(g, $"{PREFAB_DIR}/{file}.prefab");
            Object.DestroyImmediate(g);
        }
        Save(Tomato(), "Tomato_Placeholder");
        Save(Onion(), "Onion_Placeholder");
        Save(Kangkong(), "Kangkong_Placeholder");
        Save(Patis(), "Patis_Placeholder");
        Save(WaterPitcher(), "WaterPitcher_Placeholder");
        Save(SinigangBowl(null), "SinigangBowl_Placeholder");
        AssetDatabase.SaveAssets();
        Debug.Log("[SinigangProps] Placeholder prefabs saved to " + PREFAB_DIR);
    }
}
#endif
