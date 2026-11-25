using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Attaches pre-cut chunks (from chicken_parts_ai.fbx and garlic_minced.fbx) to
/// the Chicken and Garlic ingredient GameObjects in every cooking scene, plus a
/// SlicedIngredient component that hooks into the cutting flow.
///
/// Idempotent: existing chunk children + SlicedIngredient are removed and rebuilt
/// each run, so re-running after a model change just refreshes the assembly.
///
/// Menu: Tools -> Monster Chef -> Build Sliced Ingredients (all cooking scenes)
/// </summary>
public static class BuildSlicedIngredients
{
    const string CHICKEN_FBX = "Assets/Models/chicken_parts_ai.fbx";
    const string GARLIC_FBX  = "Assets/Models/garlic_minced.fbx";

    static readonly string[] CookingScenes =
    {
        "Assets/Scenes/AdoboScene.unity",
        "Assets/Scenes/SinigangScene.unity",
        "Assets/Scenes/KalderetaScene.unity",
        "Assets/Scenes/CurryScene.unity",
    };

    [MenuItem("Tools/Monster Chef/Build Sliced Ingredients (all cooking scenes)")]
    public static void Apply()
    {
        // Guard: this rebuilds the chunk system and HIDES the whole chicken/garlic mesh.
        // It was triggered by accident before, so require an explicit confirmation.
        if (!EditorUtility.DisplayDialog(
                "Build Sliced Ingredients?",
                "This will attach pre-cut chunks to Chicken & Garlic in all cooking scenes " +
                "and HIDE their original whole meshes.\n\n" +
                "Only run this if you want the slicing system. Otherwise cancel.",
                "Yes, build slicing", "Cancel"))
        {
            Debug.Log("[BuildSlicedIngredients] Cancelled — no changes made.");
            return;
        }
        Rebuild();
    }

    /// <summary>The actual build, without the confirmation dialog (callable from tooling).</summary>
    public static void Rebuild()
    {
        // Make sure both FBX files are imported with Read/Write OFF (Unity default;
        // we only need them to render, not slice at runtime).
        EnsureImportSettings(CHICKEN_FBX);
        EnsureImportSettings(GARLIC_FBX);

        var chickenSrc = AssetDatabase.LoadAssetAtPath<GameObject>(CHICKEN_FBX);
        var garlicSrc  = AssetDatabase.LoadAssetAtPath<GameObject>(GARLIC_FBX);
        if (chickenSrc == null) { Debug.LogError($"[BuildSlicedIngredients] Missing {CHICKEN_FBX}"); return; }
        if (garlicSrc  == null) { Debug.LogError($"[BuildSlicedIngredients] Missing {GARLIC_FBX}");  return; }

        string current = EditorSceneManager.GetActiveScene().path;
        if (!string.IsNullOrEmpty(current))
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());

        int updated = 0;
        foreach (var path in CookingScenes)
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            bool changed = false;

            // Chicken: chunk mode.
            var chicken = FindIngredient("Chicken");
            if (chicken != null)
            {
                BuildAssembly(chicken, chickenSrc, SlicedIngredient.Mode.Chunks, fitTargetSize: 0.20f);
                changed = true;
            }
            else
            {
                Debug.LogWarning($"[BuildSlicedIngredients] Chicken ingredient not found in {path}");
            }

            // Garlic: mince mode.
            var garlic = FindIngredient("Garlic");
            if (garlic != null)
            {
                BuildAssembly(garlic, garlicSrc, SlicedIngredient.Mode.Mince, fitTargetSize: 0.08f);
                FixMincedGarlicColor.ApplyToOpenScene();   // cream, not the FBX's glassy white (C6 QA)
                changed = true;
            }
            else
            {
                Debug.LogWarning($"[BuildSlicedIngredients] Garlic ingredient not found in {path}");
            }

            if (changed)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                updated++;
                Debug.Log($"[BuildSlicedIngredients] Updated {path}");
            }
        }

        if (!string.IsNullOrEmpty(current))
            EditorSceneManager.OpenScene(current, OpenSceneMode.Single);

        Debug.Log($"[BuildSlicedIngredients] Done. Scenes updated: {updated}/{CookingScenes.Length}");
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    static void EnsureImportSettings(string path)
    {
        var imp = AssetImporter.GetAtPath(path) as ModelImporter;
        if (imp == null) return;
        bool dirty = false;
        if (imp.isReadable) { imp.isReadable = false; dirty = true; }       // we don't slice at runtime
        if (imp.importAnimation) { imp.importAnimation = false; dirty = true; }
        if (dirty) { imp.SaveAndReimport(); }
    }

    static GameObject FindIngredient(string ingredientName)
    {
        foreach (var ii in Object.FindObjectsByType<IngredientInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (ii.ingredientName == ingredientName) return ii.gameObject;
        }
        return null;
    }

    /// <summary>
    /// Instances the source FBX as children of host, removing any previous chunk
    /// container, then wires a SlicedIngredient component to point at them. The
    /// assembled chunks are uniformly scaled so the whole bundle fits within
    /// `fitTargetSize` meters (so a giant AI-source mesh matches the in-game
    /// ingredient slot).
    /// </summary>
    static void BuildAssembly(GameObject host, GameObject sourcePrefab,
                              SlicedIngredient.Mode mode, float fitTargetSize)
    {
        // Idempotent: nuke previous container FIRST so the only renderers left are the
        // original whole-ingredient mesh — then capture it as the "whole" renderer
        // (never a chunk).
        var prev = host.transform.Find("_SlicedChunks");
        if (prev != null) Object.DestroyImmediate(prev.gameObject);

        Renderer whole = host.GetComponentInChildren<Renderer>(true);

        var container = new GameObject("_SlicedChunks");
        container.transform.SetParent(host.transform, false);
        container.transform.localPosition = Vector3.zero;
        container.transform.localRotation = Quaternion.identity;
        container.transform.localScale    = Vector3.one;

        // Instantiate the FBX as a *scene* copy (not prefab instance — we'll be
        // moving its children around and don't want prefab override warnings).
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(sourcePrefab);
        inst.transform.SetParent(container.transform, false);
        PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        inst.name = "Root";

        // Collect the mesh children (each represents one chunk / one mince bit).
        var chunks = new List<Transform>();
        CollectMeshTransforms(inst.transform, chunks);

        // Fit the whole assembly to the target size in local space (so the
        // ingredient looks the right size on the board, no matter the source units).
        var worldBounds = CombinedWorldBounds(chunks);
        float biggest = Mathf.Max(worldBounds.size.x, worldBounds.size.y, worldBounds.size.z);
        if (biggest > 1e-4f)
        {
            float scale = fitTargetSize / biggest;
            container.transform.localScale = Vector3.one * scale;
        }

        // Wire the component.
        var sliced = host.GetComponent<SlicedIngredient>();
        if (sliced == null) sliced = host.AddComponent<SlicedIngredient>();
        sliced.mode = mode;
        sliced.chunks = chunks;
        sliced.wholeRenderer = whole;   // the original ingredient mesh (captured before chunks added)

        // For mince mode (many bits), use roughly N bits per chop.
        if (mode == SlicedIngredient.Mode.Mince) sliced.bitsPerChop = Mathf.Max(1, chunks.Count / 6);

        // Chunks mode (chicken): wire the cross-section carve shader so the whole mesh is
        // gradually carved per chop instead of vanishing all-at-once. Mince keeps legacy.
        if (mode == SlicedIngredient.Mode.Chunks)
        {
            var shader = Shader.Find("MonsterChef/ChickenCrossSection");
            if (shader != null) sliced.crossSectionShader = shader;
            else Debug.LogWarning("[BuildSlicedIngredients] MonsterChef/ChickenCrossSection shader not found — chicken will use legacy hide.");

            // Replace the FBX-embedded "ChickenAI" material (renders bright yellow) with a
            // raw-chicken meat material so the cut pieces look like real meat.
            var meat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Models/AdoboTex/ChickenMeat_Mat.mat");
            if (meat != null)
                foreach (var c in chunks)
                    if (c != null)
                        foreach (var r in c.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = meat;

            // Default reveal order = left -> right (local X ascending). Editable later by
            // reordering the `chunks` list in the Inspector (index 0 = chopped first).
            chunks.Sort((a, b) =>
            {
                var ra = a != null ? a.GetComponentInChildren<Renderer>(true) : null;
                var rb = b != null ? b.GetComponentInChildren<Renderer>(true) : null;
                if (ra == null || rb == null) return 0;
                float ax = whole.transform.InverseTransformPoint(ra.bounds.center).x;
                float bx = whole.transform.InverseTransformPoint(rb.bounds.center).x;
                return ax.CompareTo(bx);
            });
            sliced.chunks = chunks;
        }

        // The whole ingredient mesh stays VISIBLE — both in edit mode and at runtime
        // until the first chop. The pre-cut pieces only appear as you chop (handled by
        // SlicedIngredient at runtime; in edit mode they're left active so they can be
        // positioned by hand, but they sit hidden under the whole mesh in play).
        if (whole != null) whole.enabled = true;

        EditorUtility.SetDirty(host);
    }

    static void CollectMeshTransforms(Transform root, List<Transform> outList)
    {
        if (root.GetComponent<MeshRenderer>() != null && root.GetComponent<MeshFilter>() != null)
            outList.Add(root);
        for (int i = 0; i < root.childCount; i++)
            CollectMeshTransforms(root.GetChild(i), outList);
    }

    static Bounds CombinedWorldBounds(List<Transform> chunks)
    {
        bool init = false;
        Bounds b = new Bounds();
        foreach (var t in chunks)
        {
            var r = t.GetComponent<Renderer>();
            if (r == null) continue;
            if (!init) { b = r.bounds; init = true; }
            else { b.Encapsulate(r.bounds); }
        }
        return b;
    }
}
