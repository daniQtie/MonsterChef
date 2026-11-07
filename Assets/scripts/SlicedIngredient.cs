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
    public enum Mode { Chunks, Mince, EqualSlices }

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
    [Tooltip("Keep each revealed chunk in its assembled position so the SOLID meat piece " +
             "fills the carved hole (no see-through). If false, chunks fly off (to pieceTarget).")]
    public bool keepChunksInPlace = true;
    [Tooltip("If set (and keepChunksInPlace is OFF), each cut piece flies here and piles up — " +
             "e.g. the serving plate. The whole mesh is still carved where the piece was.")]
    public Transform pieceTarget;
    [Tooltip("Per-chunk landing offset from pieceTarget (indexed to the `chunks` list). When " +
             "set, each cut piece flies to pieceTarget.position + this offset (a hand-authored " +
             "plate layout) instead of the auto grid. Baked from a play-mode arrangement.")]
    public List<Vector3> pieceOffsets = new List<Vector3>();

    [Header("Diced-group bake (overrides CuttingStation defaults)")]
    [Tooltip("If non-zero, the Diced_<Name> group at runtime is moved to this WORLD position " +
             "(instead of the cutting-board / HomePos default). Bake this from a play-mode " +
             "arrangement so the final pile sits where you placed it.")]
    public Vector3 dicedGroupWorldPos = Vector3.zero;
    [Tooltip("If non-one, this is applied as the Diced_<Name> group's localScale at runtime — " +
             "lets you stretch/squash the whole mince pile from a play-mode authored layout.")]
    public Vector3 dicedGroupScale = Vector3.one;

    [Header("Mince mode (garlic-style)")]
    [Tooltip("Bits revealed per chop. Total bits / total chops.")]
    public int bitsPerChop = 18;

    [Header("Knife-through-mesh fix")]
    [Tooltip("On each chop, briefly hide the whole-ingredient renderer so the knife/hand " +
             "doesn't visibly clip through it. Sync this to the chop animation's apex (the " +
             "moment the blade is deepest). Set 0 to disable.")]
    public float briefHideOnChopSec = 0.10f;

    [Header("Equal-slices mode (chicken)")]
    [Tooltip("Gap (meters) each successive slice fans apart when cut — small, stays on the board.")]
    public float sliceFanGap = 0.022f;
    public float sliceSlideTime = 0.3f;

    // Brief-hide-on-chop runtime state.
    Coroutine briefHideRoutine;

    // Equal-slices runtime state.
    readonly List<Transform> orderedSlices = new List<Transform>();
    readonly List<Vector3> sliceStart = new List<Vector3>();
    Vector3 sliceAxisDir = Vector3.right;
    float sliceWidthWorld;
    Vector3 sliceLowCenter;
    int sliceCut;
    bool slicesShown;

    [Header("Cross-section carve (Chunks mode only — chicken)")]
    [Tooltip("Custom clip shader (MonsterChef/ChickenCrossSection). When assigned, the " +
             "whole mesh is carved gradually — one sphere per revealed chunk — instead of " +
             "being hidden all-at-once on the first chop. Leave empty for legacy behaviour.")]
    public Shader crossSectionShader;
    [Tooltip("Carve-size multiplier relative to each piece's own size. ~1.0 = the skin " +
             "hole matches the chunk that fills it; <1 = chunk overlaps the hole edges (no gaps).")]
    public float clipRadius = 0.9f;
    [Tooltip("Raw-meat interior colour shown inside the carved cross-section.")]
    public Color interiorColor = new Color(0.55f, 0.12f, 0.10f, 1f);

    const int MAX_CLIPS = 9;

    // Reveal state — pieces still hidden / waiting to appear.
    readonly List<Transform> queue = new List<Transform>();
    bool initialised;

    // Cross-section carve state (Chunks mode).
    Material clipMatInstance;                       // runtime instance on wholeRenderer (never the FBX material)
    readonly List<Vector4> activeClips = new List<Vector4>();
    Vector4[] clipCentersBuf = new Vector4[MAX_CLIPS];
    float[]   clipRadiiBuf   = new float[MAX_CLIPS];

    void Awake() { Initialise(); }

    void Initialise()
    {
        if (initialised) return;
        initialised = true;

        // Both modes start the same way: the WHOLE ingredient mesh stays visible (the
        // player carries/sees a whole chicken or garlic), and the pre-cut pieces start
        // HIDDEN. The pieces appear one wave per chop from there.
        foreach (var c in chunks)
            if (c != null) c.gameObject.SetActive(false);
        queue.Clear();
        foreach (var c in chunks) if (c != null) queue.Add(c);
        piecesFlown = 0;

        if (mode == Mode.EqualSlices) { SetupSlices(); return; }
        SetupClipMaterial();
    }

    // ── Equal slices (solid, even cuts) ───────────────────────────────────────

    static Vector3 SliceCenter(Transform t)
    {
        var mf = t.GetComponentInChildren<MeshFilter>(true);
        if (mf != null && mf.sharedMesh != null)
            return mf.transform.TransformPoint(mf.sharedMesh.bounds.center);
        return t.position;
    }

    void SetupSlices()
    {
        orderedSlices.Clear();
        foreach (var c in chunks) if (c != null) orderedSlices.Add(c);
        if (orderedSlices.Count == 0) return;

        // Arrangement axis = direction of greatest spread among slice centers.
        Vector3 mn = Vector3.one * 1e9f, mx = -Vector3.one * 1e9f;
        foreach (var s in orderedSlices) { var p = SliceCenter(s); mn = Vector3.Min(mn, p); mx = Vector3.Max(mx, p); }
        Vector3 span = mx - mn;
        sliceAxisDir = span.sqrMagnitude > 1e-8f ? span.normalized : Vector3.right;

        orderedSlices.Sort((a, b) => Vector3.Dot(SliceCenter(a), sliceAxisDir).CompareTo(Vector3.Dot(SliceCenter(b), sliceAxisDir)));
        float lo = Vector3.Dot(SliceCenter(orderedSlices[0]), sliceAxisDir);
        float hi = Vector3.Dot(SliceCenter(orderedSlices[orderedSlices.Count - 1]), sliceAxisDir);
        sliceWidthWorld = (hi - lo) / Mathf.Max(1, orderedSlices.Count - 1);
        sliceLowCenter = SliceCenter(orderedSlices[0]);

        // Capture each slice's assembled world position so cutting just fans it slightly.
        sliceStart.Clear();
        foreach (var s in orderedSlices) sliceStart.Add(s.position);

        sliceCut = 0;
        slicesShown = false;
        // Slices stay hidden (Initialise hid them); the intact TEXTURED whole chicken shows
        // until the first chop, so the un-cut chicken looks clean (no internal cut lines).
    }

    bool SliceNext()
    {
        if (orderedSlices.Count == 0) return false;

        // First chop: swap the clean whole mesh for the assembled solid slices (same shape
        // + texture), then start cutting them off one even slice at a time.
        if (!slicesShown)
        {
            slicesShown = true;
            if (wholeRenderer != null) wholeRenderer.enabled = false;
            foreach (var s in orderedSlices) if (s != null) s.gameObject.SetActive(true);
        }

        if (sliceCut >= orderedSlices.Count) return false;
        var sl = orderedSlices[sliceCut];
        if (sl != null) StartCoroutine(SlideSliceOff(sl, sliceCut));
        sliceCut++;
        return true;
    }

    System.Collections.IEnumerator SlideSliceOff(Transform sl, int i)
    {
        Vector3 start = sl.position;
        // Fan the slice apart from its assembled spot by a small symmetric offset along the
        // body axis, so the chicken visibly separates into even pieces while staying put on
        // the board (the fresh pink cut faces become visible in the gaps).
        float n = Mathf.Max(1, orderedSlices.Count);
        float offset = (i - (n - 1) * 0.5f) * sliceFanGap;
        Vector3 home = (i < sliceStart.Count) ? sliceStart[i] : start;
        Vector3 target = home + sliceAxisDir * offset;
        float u = 0f;
        while (u < 1f)
        {
            u += Time.deltaTime / Mathf.Max(0.05f, sliceSlideTime);
            float e = 1f - (1f - u) * (1f - u);
            sl.position = Vector3.Lerp(start, target, e);
            yield return null;
        }
        sl.position = target;
    }

    /// <summary>
    /// Swaps the whole-mesh renderer onto a runtime instance of the cross-section shader
    /// (Chunks mode only). The original FBX-embedded material ("lambert1") is never
    /// modified — we copy its tint/albedo onto a fresh Material so the carved mesh keeps
    /// the same look until pieces are carved out of it.
    /// </summary>
    void SetupClipMaterial()
    {
        activeClips.Clear();
        // Available to both Chunks and Mince (chicken AND garlic): gradual carve of the
        // whole mesh per chop instead of the legacy hide-on-first-chop.
        if (mode == Mode.EqualSlices) return;
        if (crossSectionShader == null || wholeRenderer == null) return;

        var orig = wholeRenderer.sharedMaterial;

        // Assign a fresh instance, then READ BACK the renderer's owned instance. After
        // `renderer.material = X`, Unity may hand back a different owned copy than X, so we
        // must write carve uniforms to the instance the renderer actually renders.
        wholeRenderer.material = new Material(crossSectionShader) { name = "ChickenCrossSection (instance)" };
        clipMatInstance = wholeRenderer.material;

        if (orig != null)
        {
            if (orig.HasProperty("_Color"))   clipMatInstance.SetColor("_Color", orig.GetColor("_Color"));
            if (orig.HasProperty("_MainTex")) clipMatInstance.SetTexture("_MainTex", orig.GetTexture("_MainTex"));
        }
        clipMatInstance.SetColor("_InteriorColor", interiorColor);
        clipMatInstance.SetFloat("_ClipCount", 0f);
        for (int i = 0; i < MAX_CLIPS; i++) { clipCentersBuf[i] = Vector4.zero; clipRadiiBuf[i] = clipRadius; }
        clipMatInstance.SetVectorArray("_ClipCenters", clipCentersBuf);
        clipMatInstance.SetFloatArray("_ClipRadii", clipRadiiBuf);
    }

    void OnDestroy()
    {
        if (clipMatInstance != null) Destroy(clipMatInstance);
    }

    /// <summary>How many "reveal events" are still available (drives required-chop count).</summary>
    public int RemainingActions
    {
        get
        {
            if (mode == Mode.Mince) return Mathf.CeilToInt(queue.Count / (float)Mathf.Max(1, bitsPerChop));
            if (mode == Mode.EqualSlices) return Mathf.Max(0, orderedSlices.Count - sliceCut);
            return queue.Count;
        }
    }

    /// <summary>Called once per chop. Returns true if anything was revealed.</summary>
    public bool RevealNext()
    {
        Initialise();

        // Equal-slices: slice the solid loaf into even pieces (no carve, always solid).
        if (mode == Mode.EqualSlices) return SliceNext();

        if (queue.Count == 0) return false;

        // VR comfort: the knife (and the player's hand) visibly clip through the whole
        // ingredient mesh on a chop. Briefly hide the renderer right at chop-apex so the
        // blade appears to slice cleanly through. The actual carve (next line) and the
        // chunk fly-to-plate happen in parallel — by the time the renderer comes back,
        // there's a fresh hole exactly where the knife "cut".
        if (briefHideOnChopSec > 0f && wholeRenderer != null && wholeRenderer.enabled)
        {
            if (briefHideRoutine != null) StopCoroutine(briefHideRoutine);
            briefHideRoutine = StartCoroutine(BriefHideRoutine());
        }

        // With the cross-section shader, the whole mesh is carved gradually (one sphere
        // per chop, see AddCarveFor) instead of being hidden in one frame. Without the
        // shader, fall back to the legacy all-or-nothing hide on the first chop.
        bool useCarve = clipMatInstance != null;
        if (!useCarve)
        {
            if (wholeRenderer != null && wholeRenderer.enabled) wholeRenderer.enabled = false;
        }

        if (mode == Mode.Mince)
        {
            int n = Mathf.Min(bitsPerChop, queue.Count);
            // Track the centroid of the just-revealed bits so we can carve the whole
            // garlic mesh AT that spot — visual link between cut location and disappearance.
            Vector3 sum = Vector3.zero; int summed = 0;
            for (int i = 0; i < n; i++)
            {
                var t = queue[0]; queue.RemoveAt(0);
                if (t != null)
                {
                    t.gameObject.SetActive(true);
                    var r = t.GetComponentInChildren<Renderer>(true);
                    if (r != null) { sum += r.bounds.center; summed++; }
                }
            }
            if (useCarve && summed > 0) AddCarveAtWorld(sum / summed);
            // Once all bits are revealed, hide the now-fully-carved shell.
            if (queue.Count == 0 && wholeRenderer != null) wholeRenderer.enabled = false;
            return true;
        }
        else
        {
            // Chunks mode: reveal the NEXT chunk in list order (so the `chunks` list order
            // IS the reveal order — editable in the Inspector for wings->legs->breast L/R).
            var t = queue[0]; queue.RemoveAt(0);
            if (t != null)
            {
                t.gameObject.SetActive(true);
                // Carve the whole mesh where this piece sits, revealing the solid chunk.
                if (useCarve) AddCarveFor(t);
                // Keep the chunk in place so its solid meat fills the carved hole (no
                // see-through). Only pop it aside if explicitly requested (legacy look).
                if (!keepChunksInPlace) StartCoroutine(PopChunk(t));
            }

            // Once the last chunk is out, the whole mesh is fully carved — nothing
            // "whole" remains to show, so hide the shell as cleanup.
            if (queue.Count == 0 && wholeRenderer != null) wholeRenderer.enabled = false;
            return true;
        }
    }

    /// <summary>
    /// Pushes one object-space clip sphere centred on the just-revealed piece into the
    /// cross-section material, so the whole mesh appears carved away exactly where the
    /// chunk came from.
    /// </summary>
    /// <summary>
    /// Hide the whole-ingredient renderer for <see cref="briefHideOnChopSec"/> seconds
    /// to cover the moment the knife/hand visibly clip through it (chop apex). The
    /// carve sphere/flying chunk already happened on RevealNext, so the renderer comes
    /// back with the new state baked in. If the queue empties during the hide, the
    /// final disable in RevealNext takes precedence and the renderer stays off.
    /// </summary>
    System.Collections.IEnumerator BriefHideRoutine()
    {
        if (wholeRenderer == null) yield break;
        wholeRenderer.enabled = false;
        yield return new WaitForSeconds(briefHideOnChopSec);
        if (wholeRenderer != null && queue.Count > 0) wholeRenderer.enabled = true;
        briefHideRoutine = null;
    }

    /// <summary>
    /// Mince variant: carve a sphere at a given WORLD point (the centroid of a just-
    /// revealed batch of bits). Sphere size scales with the whole mesh so the garlic
    /// loses ~one-Nth of its volume per chop, where N is the number of waves.
    /// </summary>
    void AddCarveAtWorld(Vector3 worldPoint)
    {
        if (clipMatInstance == null || wholeRenderer == null) return;
        int idx = activeClips.Count;
        if (idx >= MAX_CLIPS) return;

        Vector3 local = wholeRenderer.transform.InverseTransformPoint(worldPoint);
        activeClips.Add(new Vector4(local.x, local.y, local.z, 0f));

        // Carve radius scales with the whole bounds. For garlic with ~6 chops total, a
        // ~0.5× bounds-radius hole per chop wipes out the shell evenly.
        Vector3 ls = wholeRenderer.transform.lossyScale;
        float avg = (Mathf.Abs(ls.x) + Mathf.Abs(ls.y) + Mathf.Abs(ls.z)) / 3f;
        float worldR = wholeRenderer.bounds.extents.magnitude * 0.55f;
        float objR = avg > 1e-5f ? worldR / avg : clipRadius;

        clipCentersBuf[idx] = activeClips[idx];
        clipRadiiBuf[idx]   = objR * clipRadius;
        clipMatInstance.SetVectorArray("_ClipCenters", clipCentersBuf);
        clipMatInstance.SetFloatArray("_ClipRadii", clipRadiiBuf);
        clipMatInstance.SetFloat("_ClipCount", activeClips.Count);
    }

    void AddCarveFor(Transform piece)
    {
        if (clipMatInstance == null || wholeRenderer == null) return;
        var rend = piece.GetComponentInChildren<Renderer>();
        if (rend == null) return;

        int idx = activeClips.Count;
        if (idx >= MAX_CLIPS) return;

        // World bounds centre of the piece, expressed in the whole mesh's OBJECT space
        // (what the shader compares vertex positions against). Going world -> object
        // directly bypasses the non-uniform/rotated _SlicedChunks container.
        Vector3 local = wholeRenderer.transform.InverseTransformPoint(rend.bounds.center);
        activeClips.Add(new Vector4(local.x, local.y, local.z, 0f));

        // Match the carve radius to THIS piece's size (in object space) so the hole in the
        // skin matches the solid chunk filling it — no oversized dark gaps. clipRadius acts
        // as a multiplier/floor.
        Vector3 ls = wholeRenderer.transform.lossyScale;
        float avgScale = (Mathf.Abs(ls.x) + Mathf.Abs(ls.y) + Mathf.Abs(ls.z)) / 3f;
        float pieceWorldRadius = rend.bounds.extents.magnitude;          // half-diagonal
        float pieceObjRadius = (avgScale > 1e-5f) ? pieceWorldRadius / avgScale : clipRadius;
        clipCentersBuf[idx] = activeClips[idx];
        clipRadiiBuf[idx]   = pieceObjRadius * clipRadius;   // clipRadius now scales the fit (~1.0)

        clipMatInstance.SetVectorArray("_ClipCenters", clipCentersBuf);
        clipMatInstance.SetFloatArray("_ClipRadii", clipRadiiBuf);
        clipMatInstance.SetFloat("_ClipCount", activeClips.Count);
    }

#if UNITY_EDITOR
    // Preview the carve zones in the Scene view (object space, exactly as the shader
    // sees them) so alignment can be checked before a VR playtest.
    void OnDrawGizmosSelected()
    {
        if (mode != Mode.Chunks || wholeRenderer == null) return;
        Gizmos.matrix = wholeRenderer.transform.localToWorldMatrix;
        Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.6f);
        foreach (var c in chunks)
        {
            if (c == null) continue;
            var r = c.GetComponentInChildren<Renderer>();
            if (r == null) continue;
            Vector3 objCenter = wholeRenderer.transform.InverseTransformPoint(r.bounds.center);
            Gizmos.DrawWireSphere(objCenter, clipRadius);
        }
    }
#endif

    int piecesFlown;

    System.Collections.IEnumerator PopChunk(Transform t)
    {
        // Fly to the serving plate (pieceTarget) and pile up, OR — with no target — just
        // drift slightly aside (legacy).
        Vector3 start = t.position;
        Vector3 end;
        if (pieceTarget != null)
        {
            int ci = chunks.IndexOf(t);
            if (ci >= 0 && ci < pieceOffsets.Count)
            {
                // Hand-authored plate layout (baked from a play-mode arrangement): each
                // piece flies to its exact captured spot relative to pieceTarget.
                end = pieceTarget.position + pieceOffsets[ci];
            }
            else
            {
                int k = piecesFlown++;
                Vector3 plateTop = pieceTarget.position;
                var pr = pieceTarget.GetComponentInChildren<Renderer>();
                if (pr != null) plateTop = new Vector3(pr.bounds.center.x, pr.bounds.max.y, pr.bounds.center.z);
                const float sp = 0.05f;                       // pile spacing
                int col = k % 3, row = (k / 3) % 3;
                end = plateTop + new Vector3((col - 1) * sp, 0.02f + (k / 9) * 0.03f, (row - 1) * sp);
            }
        }
        else
        {
            Vector2 dir = Random.insideUnitCircle;
            end = start + new Vector3(dir.x, 0.01f, dir.y) * chunkPopForce;
        }
        float u = 0f, dur = Mathf.Max(0.05f, chunkSettleTime);
        while (u < 1f)
        {
            u += Time.deltaTime / dur;
            float e = 1f - (1f - u) * (1f - u);   // ease-out
            t.position = Vector3.Lerp(start, end, e);
            yield return null;
        }
        t.position = end;
    }

    /// <summary>After dicing completes, transfer the chunks under newParent so they
    /// stay on the board even when the original ingredient GO gets disabled.</summary>
    public void DetachChunksTo(Transform newParent)
    {
        Initialise();
        // Apply the baked group transform (set by CuttingStation BEFORE this call) so the
        // whole mince pile / chunk group sits where the user authored it in play mode.
        if (dicedGroupWorldPos.sqrMagnitude > 1e-8f) newParent.position = dicedGroupWorldPos;
        if (dicedGroupScale != Vector3.one) newParent.localScale = dicedGroupScale;

        // Chunks mode uses pieceTarget + per-piece offsets (chicken-style fly-to-plate).
        // Mince mode keeps the bits' assembled FBX layout but lets the parent's BAKED
        // position+scale apply — so reparent with worldPositionStays=FALSE so the bits'
        // localPositions get interpreted under the new parent transform (spread/shift
        // with dicedGroupScale). Chunks mode just snapped world pos, so keep it (TRUE).
        bool snapByPieceOffset = mode == Mode.Chunks && pieceTarget != null;
        bool keepWorldPos = mode != Mode.Mince;
        for (int i = 0; i < chunks.Count; i++)
        {
            var c = chunks[i];
            if (c == null) continue;
            if (!c.gameObject.activeSelf) c.gameObject.SetActive(true);   // make sure mince bits are all visible at the end
            if (snapByPieceOffset && i < pieceOffsets.Count)
                c.position = pieceTarget.position + pieceOffsets[i];
            c.SetParent(newParent, keepWorldPos);
        }
        chunks.Clear();
    }
}
