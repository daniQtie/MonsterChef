# MonsterChef — Whole Chicken Hide/Reveal Logic Deep-Dive
Generated: 2026-06-25
Scope: AUDIT ONLY — no code was modified.

Playtest symptom: On the **first chop (1/9)** the ENTIRE whole chicken mesh disappears
all at once, then the 9 parts appear one-by-one over the following chops. We want to
understand WHY the whole mesh hides "all-or-nothing" instead of gradually.

---

## ROOT CAUSE (one-line)

The whole chicken is a **single GameObject "Chicken" with ONE MeshRenderer** (the
`dinde_Low` mesh from `chicken.fbx`). On the first chop, `SlicedIngredient.RevealNext()`
runs `wholeRenderer.enabled = false` on that single renderer — so the entire mesh
vanishes in one frame. There is no per-region geometry to fade gradually; it's one mesh,
one renderer, one on/off switch.

The 9 `ChickenPart_00..08` are SEPARATE child GameObjects/meshes (under
`_SlicedChunks/Root`), which is why THEY can appear progressively, one per chop.

---

## 1. FULL SlicedIngredient.cs (untruncated)

```csharp
using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Attached to an ingredient that uses pre-cut chunks (chicken, garlic) instead
/// of the legacy cube primitives. The chunks are instanced into the scene under
/// this object once (by BuildSlicedIngredients.cs), in their authored relative
/// positions, so the whole assembly LOOKS like a single intact ingredient.
///
/// When the player chops:
///   - Chicken (Chunk mode):   one chunk pops off per chop and falls aside
///   - Garlic  (Mince mode):   a wave of tiny bits appears per chop (revealed
///                              from initially-hidden minced fragments)
///
/// On Dice (final chop), CuttingStation hides the original whole ingredient,
/// keeps the chunks visible on the board, and groups them as the new grabbable
/// for the later Add step — same contract as the old cube spawner.
/// </summary>
public class SlicedIngredient : MonoBehaviour
{
    public enum Mode { Chunks, Mince }

    [Header("Setup (filled by BuildSlicedIngredients.cs)")]
    public Mode mode = Mode.Chunks;
    [Tooltip("All pre-cut chunks, children of this GO. In Chunks mode each one " +
             "represents a real cut piece. In Mince mode each one is a tiny bit.")]
    public List<Transform> chunks = new List<Transform>();
    [Tooltip("Mesh that represents the whole un-cut ingredient. Hidden once the " +
             "first chunk is revealed so the chunks-only view takes over.")]
    public Renderer wholeRenderer;

    [Header("Chunk mode (chicken-style)")]
    [Tooltip("Random direction-and-strength a popped-off chunk drifts before settling on the board.")]
    public float chunkPopForce = 0.06f;
    public float chunkSettleTime = 0.45f;

    [Header("Mince mode (garlic-style)")]
    [Tooltip("Bits revealed per chop. Total bits / total chops.")]
    public int bitsPerChop = 18;

    // Reveal state — pieces still hidden / waiting to appear.
    readonly List<Transform> queue = new List<Transform>();
    bool initialised;

    void Awake() { Initialise(); }

    void Initialise()
    {
        if (initialised) return;
        initialised = true;

        // Both modes start the same way: the WHOLE ingredient mesh stays visible (the
        // player carries/sees a whole chicken or garlic), and the pre-cut pieces start
        // HIDDEN. The whole mesh is hidden only on the first chop (see RevealNext), and
        // the pieces appear one wave per chop from there.
        foreach (var c in chunks)
            if (c != null) c.gameObject.SetActive(false);
        queue.Clear();
        foreach (var c in chunks) if (c != null) queue.Add(c);
    }

    /// <summary>How many "reveal events" are still available (drives required-chop count).</summary>
    public int RemainingActions
    {
        get
        {
            if (mode == Mode.Mince) return Mathf.CeilToInt(queue.Count / (float)Mathf.Max(1, bitsPerChop));
            return queue.Count;
        }
    }

    /// <summary>Called once per chop. Returns true if anything was revealed.</summary>
    public bool RevealNext()
    {
        Initialise();
        if (queue.Count == 0) return false;

        // First chop hides the whole-ingredient placeholder mesh (if any) so what
        // the player sees from then on is the chunks themselves.
        if (wholeRenderer != null && wholeRenderer.enabled) wholeRenderer.enabled = false;   // <<< ALL-OR-NOTHING HIDE

        if (mode == Mode.Mince)
        {
            int n = Mathf.Min(bitsPerChop, queue.Count);
            for (int i = 0; i < n; i++)
            {
                var t = queue[0]; queue.RemoveAt(0);
                if (t != null) t.gameObject.SetActive(true);
            }
            return true;
        }
        else
        {
            // Chunks mode: take the LAST queued chunk, make it appear, and pop it
            // sideways onto the board so the chicken visibly falls into pieces.
            int last = queue.Count - 1;
            var t = queue[last]; queue.RemoveAt(last);
            if (t != null) { t.gameObject.SetActive(true); StartCoroutine(PopChunk(t)); }
            return true;
        }
    }

    System.Collections.IEnumerator PopChunk(Transform t)
    {
        Vector3 start = t.localPosition;
        Vector2 dir = Random.insideUnitCircle;
        Vector3 end = start + new Vector3(dir.x, 0.01f, dir.y) * chunkPopForce;
        float u = 0f;
        while (u < 1f)
        {
            u += Time.deltaTime / Mathf.Max(0.05f, chunkSettleTime);
            float e = 1f - (1f - u) * (1f - u);   // ease-out
            t.localPosition = Vector3.Lerp(start, end, e);
            yield return null;
        }
        t.localPosition = end;
    }

    /// <summary>After dicing completes, transfer the chunks under newParent so they
    /// stay on the board even when the original ingredient GO gets disabled.</summary>
    public void DetachChunksTo(Transform newParent)
    {
        Initialise();
        foreach (var c in chunks)
        {
            if (c == null) continue;
            if (!c.gameObject.activeSelf) c.gameObject.SetActive(true);   // make sure mince bits are all visible at the end
            c.SetParent(newParent, true);
        }
        chunks.Clear();
    }
}
```

### Methods that hide/disable/destroy the WHOLE chicken
- **`RevealNext()` line:** `if (wholeRenderer != null && wholeRenderer.enabled) wholeRenderer.enabled = false;`
  → fires on the FIRST chop only (the `&& wholeRenderer.enabled` guard makes it run once).
  → disables the single whole-chicken MeshRenderer = all-or-nothing.
- **`Initialise()` (Awake):** hides the 9 CHUNK GameObjects (`SetActive(false)`), NOT the whole mesh.
  The whole mesh stays visible until the first chop.
- **`DetachChunksTo()`:** only re-parents chunks; does not touch the whole mesh.
- NOTE: `CuttingStation.Dice()` ALSO disables the whole host GO at the very end
  (`placed.gameObject.SetActive(false)`), but by then the whole renderer is already off.

---

## 2. FULL CuttingStation.cs (untruncated)

```csharp
using UnityEngine;

/// <summary>
/// Cutting board orchestrator. The player brings the cut-target ingredient to the board
/// (releases it here via GrabSystem) and holds the knife. Pressing the CHOP button
/// (GrabSystem) calls DoChop(); after the required chops the piece becomes diced cubes,
/// which themselves become the grabbable ingredient for the later Add step.
/// </summary>
public class CuttingStation : MonoBehaviour
{
    [Header("Refs (wired by BuildCookingStations.cs)")]
    public Transform boardSlot;      // where the ingredient sits / cubes spawn
    public TextMesh counterLabel;    // world-space guide

    [Header("Dicing")]
    public int dicedCubes = 6;
    public float cubeSize = 0.04f;
    public float diceRadius = 0.05f;

    RecipeManager rm;
    HandController hand;
    GrabSystem grab;

    IngredientInteractable placed;
    int slices;
    bool wasCut;
    string lastIng;

    void Awake()
    {
        rm = FindFirstObjectByType<RecipeManager>();
        hand = FindFirstObjectByType<HandController>();
        grab = FindFirstObjectByType<GrabSystem>();
    }

    bool IsCutStep => rm != null && rm.CurrentStepType == RecipeManager.StepType.Cut
                      && !string.IsNullOrEmpty(rm.CurrentRequiredIngredient);
    bool KnifeHeld => grab != null && grab.HoldingKnife;

    public Transform BoardSlot => boardSlot != null ? boardSlot : transform;
    public bool HasPlaced => placed != null;

    /// <summary>Called by GrabSystem when the cut-target ingredient is released onto the board.</summary>
    public void OnIngredientPlaced(IngredientInteractable ing)
    {
        placed = ing;
        ing.placedOnBoard = true;
        ing.heldBySystem = false;
        ing.SetColliders(false);
        ing.transform.position = BoardSlot.position;
        // Reset rotation to the board's orientation. Without this the ingredient keeps
        // the "held pose" rotation it had in the hand, which then carries into the diced
        // pieces (wrong rotation on the board). With it upright, whatever rotation/scale
        // you author on _SlicedChunks in Edit mode is exactly what appears when diced.
        ing.transform.rotation = BoardSlot.rotation;
        slices = 0;
        UpdateGuide();
    }

    void Update()
    {
        bool cut = IsCutStep;
        string ing = cut ? rm.CurrentRequiredIngredient : null;
        if (cut != wasCut || ing != lastIng)
        {
            wasCut = cut;
            lastIng = ing;
            slices = 0;
            placed = null;
        }
        UpdateGuide();
    }

    void UpdateGuide()
    {
        if (counterLabel == null) return;
        if (!IsCutStep) { counterLabel.text = ""; return; }
        if (placed == null) counterLabel.text = $"Bring the {rm.CurrentRequiredIngredient}\nto the board";
        else if (!KnifeHeld) counterLabel.text = "Grab the KNIFE";
        else counterLabel.text = $"CHOP (chop button)  {slices}/{Mathf.Max(1, rm.CurrentRequiredQuantity)}";
    }

    /// <summary>One chop. Called by GrabSystem when the chop button is pressed while holding the knife.</summary>
    public void DoChop()
    {
        if (!IsCutStep || placed == null) return;
        if (hand != null) hand.PlayChop();
        slices++;

        // If this ingredient has pre-cut chunks (chicken/garlic), reveal one wave;
        // otherwise fall back to the legacy "shrink the whole thing" feedback.
        var sliced = placed != null ? placed.GetComponent<SlicedIngredient>() : null;
        if (sliced != null) sliced.RevealNext();
        else if (placed != null) placed.transform.localScale *= 0.88f;

        UpdateGuide();
        if (slices >= Mathf.Max(1, rm.CurrentRequiredQuantity)) Dice();
    }

    void Dice()
    {
        string ingName = rm.CurrentRequiredIngredient;
        // Where do the diced pieces appear? Per-ingredient flag:
        //  - dicedReturnsHome ON:  at the ingredient's original spot (e.g. a serving plate
        //    placed there).  ←  Chicken
        //  - dicedReturnsHome OFF: stay on the cutting board.  ←  Garlic
        bool returnHome = placed != null && placed.dicedReturnsHome && placed.HomeCaptured;
        Vector3 center = returnHome ? placed.HomePos : BoardSlot.position;

        var sliced = placed != null ? placed.GetComponent<SlicedIngredient>() : null;
        var group = new GameObject($"Diced_{ingName}");
        group.transform.position = center;

        if (sliced != null)
        {
            // New path: use the real pre-cut chunks (chicken parts / garlic mince).
            sliced.DetachChunksTo(group.transform);
            if (placed != null) placed.gameObject.SetActive(false);
        }
        else
        {
            // Legacy path: spawn the cube primitives so untouched ingredients still work.
            Color col = ColorFor(ingName);
            if (placed != null) placed.gameObject.SetActive(false);
            for (int i = 0; i < dicedCubes; i++)
            {
                var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
                c.transform.SetParent(group.transform, true);
                float a = (i / (float)dicedCubes) * Mathf.PI * 2f;
                c.transform.position = center
                    + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * diceRadius
                    + Vector3.up * 0.01f;
                c.transform.localScale = Vector3.one * cubeSize;
                c.transform.rotation = Random.rotation;
                var r = c.GetComponent<Renderer>();
                if (r != null) { r.sharedMaterial = new Material(Shader.Find("Standard")); r.material.color = col; }
                var cc = c.GetComponent<Collider>();
                if (cc != null) Destroy(cc);
            }
        }

        var ii = group.AddComponent<IngredientInteractable>();
        ii.ingredientName = ingName;
        ii.consumeOnUse = true;

        placed = null;
        rm.CompleteCurrentStep(0, $"[OK] Diced {ingName}!");
    }

    static Color ColorFor(string n)
    {
        switch (n)
        {
            case "Chicken":  return new Color(0.95f, 0.78f, 0.72f);
            case "Garlic":   return new Color(0.96f, 0.95f, 0.86f);
            case "Pork":     return new Color(0.92f, 0.62f, 0.62f);
            case "Beef":     return new Color(0.62f, 0.30f, 0.28f);
            case "Onion":    return new Color(0.85f, 0.80f, 0.92f);
            case "Tomato":   return new Color(0.90f, 0.30f, 0.25f);
            case "Carrot":   return new Color(0.95f, 0.55f, 0.20f);
            case "Potato":   return new Color(0.85f, 0.75f, 0.55f);
            case "Radish":   return new Color(0.95f, 0.92f, 0.90f);
            default:         return new Color(0.82f, 0.80f, 0.70f);
        }
    }
}
```

---

## 3. Hierarchy / prefab structure (live, from AdoboScene via MCP)

Same GameObject tree, ONE ingredient object — NOT separate prefabs:

```
Chicken                      <-- host GameObject; has MeshRenderer (the WHOLE mesh, "dinde_Low")
  │                              + IngredientInteractable + SlicedIngredient + BoxCollider
  └── _SlicedChunks          <-- container added by BuildSlicedIngredients.cs (Transform only)
        └── Root             <-- the imported chicken_parts_ai.fbx root
              ├── ChickenPart_00   <-- 9 SEPARATE child GameObjects, each its own mesh+MeshRenderer
              ├── ChickenPart_01
              ├── ChickenPart_02
              ├── ... 
              └── ChickenPart_08
```

Renderer census on the Chicken object (live): **total = 10 renderers**
- **1** = the whole-chicken MeshRenderer (GameObject name "Chicken")   ← the all-or-nothing one
- **9** = ChickenPart_00..08 (under `_SlicedChunks/Root`)

So: the whole mesh and the 9 parts live in the **same scene object tree** (children of one
`Chicken` GameObject), NOT as separate prefabs. The whole mesh is a single sibling-level
renderer; the parts are 9 separate child renderers.

---

## 4. Is there a flag controlling WHEN the whole mesh disables?

There is **NO dedicated flag** like `hasStartedCutting` or `isWholeVisible`.
The disable is gated ONLY by the renderer's own current `enabled` state. Exact block,
`SlicedIngredient.RevealNext()`:

```csharp
public bool RevealNext()
{
    Initialise();
    if (queue.Count == 0) return false;

    // First chop hides the whole-ingredient placeholder mesh (if any) so what
    // the player sees from then on is the chunks themselves.
    if (wholeRenderer != null && wholeRenderer.enabled) wholeRenderer.enabled = false;
    ...
}
```

- `RevealNext()` is called once per chop from `CuttingStation.DoChop()` (`sliced.RevealNext();`).
- On the FIRST chop, `wholeRenderer.enabled` is `true` → it sets it to `false`.
- On chops 2..9, `wholeRenderer.enabled` is already `false` → the `if` is skipped.
- Net effect: the single whole mesh is switched off entirely on chop #1.

There is no logic that hides "part of" the whole mesh — it is one renderer, so it can only
be fully on or fully off. Progressive hiding is impossible with the current single-mesh
whole-chicken; it would require either (a) not showing the whole mesh and instead building
the "whole" look out of the 9 parts pre-assembled, or (b) splitting the whole mesh into
matching regions.

---

## 5. SlicedIngredient Inspector values on the Chicken (live, from AdoboScene)

| Field | Value |
|---|---|
| Host GameObject | `Chicken` |
| `mode` | **Chunks** |
| `bitsPerChop` | **18**  (DEFAULT — only used in Mince mode; IGNORED in Chunks mode) |
| `chunks.Count` | **9** (ChickenPart_00..08) |
| `wholeRenderer` | `Chicken` (MeshRenderer, single) — currently `enabled = true` in edit mode |
| `chunkPopForce` | 0.06 (default) |
| `chunkSettleTime` | 0.45 (default) |

Note: because mode = Chunks, `bitsPerChop = 18` has no effect on the chicken. In Chunks
mode `RevealNext()` reveals exactly ONE chunk per call (the last queued one), so 9 chops
reveal all 9 parts.

---

## SUMMARY OF FINDINGS

1. The whole chicken = **one single mesh / one MeshRenderer** ("Chicken", from `chicken.fbx`).
2. It is hidden in **one line, one frame, on chop #1**:
   `wholeRenderer.enabled = false` inside `RevealNext()`.
3. The 9 parts are separate child meshes (`ChickenPart_00..08`) — those reveal gradually
   (one per chop), which is why ONLY the parts look progressive.
4. There is **no flag** controlling the hide other than the renderer's own `enabled` guard.
5. To make the whole chicken disappear *gradually* you cannot just toggle the existing
   single renderer — the whole mesh has no sub-regions. Design options (for later, NOT
   implemented here):
   - (A) Never show the separate whole mesh; assemble the "whole" look from the 9 parts
     and just pop them off one per chop (the whole IS the 9 parts from the start).
   - (B) Shrink/scale or fade-via-material the whole mesh progressively as chops increase.
   - (C) Replace the single whole mesh with a 9-region version aligned to the parts.
```
