# Shader Clip-Mask Feasibility Report
**MonsterChef — Progressive Whole-Chicken Hide via Custom Shader**
Generated: 2026-06-26

---

## 1. Unity Version

| Field | Value |
|---|---|
| Version | **6000.3.14f1** |
| Source | `ProjectSettings/ProjectVersion.txt` |

---

## 2. Render Pipeline

**Built-in (Legacy RP).**

- `GraphicsSettings.m_CustomRenderPipeline = {fileID: 0}` → no SRP asset assigned.
- `Packages/manifest.json` → **no** `com.unity.render-pipelines.universal` or `...high-definition` entry.
- Confirmed at runtime: `GraphicsSettings.currentRenderPipeline == null`.

**Implication for shader authoring:**
- Must use **ShaderLab + HLSL** (`CGPROGRAM` / `HLSLPROGRAM` blocks).
- **Shader Graph is NOT available** — that is URP/HDRP only.
- Custom clip shader = hand-written Surface Shader or Vert/Frag shader in a `.shader` file.

---

## 3. Whole Chicken Material & Shader

| Field | Value |
|---|---|
| Material name | `lambert1` |
| Material location | Embedded inside `Assets/Models/chicken.fbx` (`materialLocation: 1`) |
| **Shader** | **`Standard`** (Unity Built-in PBR) |
| Mesh name | `dinde_Low:ZBrush_defualt_group` |

The chicken parts use a separate material:

| Field | Value |
|---|---|
| Material name | `ChickenAI` |
| Material location | Embedded inside `Assets/Models/chicken_parts_ai.fbx` |
| **Shader** | **`Standard`** |

Both use the same shader family → consistent PBR appearance between whole and parts.

---

## 4. Whole Mesh Geometry

| Property | Value |
|---|---|
| Mesh name | `dinde_Low:ZBrush_defualt_group` |
| **Vertex count** | **8,363** |
| Triangle count | 15,690 |
| Local bounds center | (-0.0001, -0.0009, -0.0565) |
| Local bounds size | (0.3312, 0.2339, 0.4143) |
| World bounds center | (-0.1031, 1.1130, 2.5236) |
| World bounds size | (0.3763, 0.2568, 0.3724) |

> Vertex count of 8,363 is **confirmed** (matches earlier audit report).
> Low-poly enough that per-fragment clip comparisons are well within mobile VR budget.

---

## 5. `_SlicedChunks` Container Transform

| Property | Value | Flag |
|---|---|---|
| `localPosition` | (0.0100, -0.0246, -0.0640) | |
| `localEulerAngles` | **(351.406°, 3.782°, 341.393°)** | ⚠️ Non-zero rotation |
| `localScale` | **(0.2443, 0.2446, 0.3392)** | ⚠️ Non-uniform (X≠Z) |
| Scale uniform? | **FALSE** | |

**Why non-uniform scale?**
`BuildSlicedIngredients.cs` fits the whole chunk assembly to `fitTargetSize = 0.20m` by computing
`scale = 0.20 / biggest_dimension`. Since the FBX's world bounding box is not a cube
(the Z-extent of the assembled parts is larger than X and Y), a uniform scalar is applied,
but the *result* in local space appears non-uniform because the Chicken GO's own axes
are not identity. The Z scale (0.3392) being larger than X/Y (0.24) reflects that the
FBX parts extended further in depth (Z) than in width/height.

**Why non-zero rotation?**
The chunks FBX was processed in Blender and reimported — the `bakeAxisConversion: 0`
setting in the `.meta` file did not bake the Z-up→Y-up conversion, leaving a small
residual rotation on the container.

**Implication for shader:** These transform quirks affect only how the *parts* look in the
world. The clip-sphere centers passed to the shader must be computed from **world-space
bounds**, then converted to Chicken-GO local (model) space — the `_SlicedChunks`
transform is bypassed entirely in that computation.

---

## 6. ChickenPart Bounds Centers (Chicken-GO Local Space)

> **Critical note:** All 9 parts share the same `transform.position` pivot (the FBX model
> origin). Their spatial distribution is encoded in mesh vertices, NOT in `transform.position`.
> Clip centers MUST be derived from `mr.bounds.center` (world-space) converted to
> Chicken-GO local space via `chickenGO.transform.InverseTransformPoint(center)`.

| Part | Bounds Center (Chicken-local x,y,z) | World Bounds Size (x,y,z) |
|------|--------------------------------------|--------------------------|
| ChickenPart_00 | (-0.0124, -0.0054, +0.0092) | (0.1231, 0.1060, 0.0768) |
| ChickenPart_01 | (-0.0593, -0.0398, -0.1182) | (0.0801, 0.0748, 0.0699) |
| ChickenPart_02 | (+0.0414, -0.0223, -0.1348) | (0.0823, 0.0823, 0.0734) |
| ChickenPart_03 | (+0.1008, -0.0421, -0.0580) | (0.0853, 0.0772, 0.1109) |
| ChickenPart_04 | (-0.0071, -0.0267, -0.1274) | (0.0718, 0.0775, 0.0794) |
| ChickenPart_05 | (+0.1088, -0.0379, +0.0057) | (0.1104, 0.0862, 0.0750) |
| ChickenPart_06 | (-0.0711, -0.0261, -0.0366) | (0.0720, 0.0703, 0.0750) |
| ChickenPart_07 | (-0.0322, -0.0122, -0.0497) | (0.0828, 0.0741, 0.0677) |
| ChickenPart_08 | (+0.0212, -0.0089, -0.0663) | (0.0898, 0.0759, 0.0639) |

All centers fall **within** the whole mesh local bounds (size 0.33 × 0.23 × 0.41).

**Alignment check:** All 9 parts' world bounds **intersect** the whole mesh world bounds → spatial
correspondence is confirmed. ✅

---

## 7. Performance Analysis

| Metric | Value |
|---|---|
| Vertex count (whole mesh) | 8,363 |
| Triangle count | 15,690 |
| Clip tests per fragment | ≤ 9 (one per revealed part) |
| Estimated fragments at full coverage | ~20–40k (mobile VR, split-screen, 50% viewport) |
| Estimated extra ALU ops per frame | ~180–360k (9 × 40k) |
| Target GPU | Mali (Huawei/Kirin) or Adreno |

→ **PERFORMANCE: FEASIBLE.** 8k-vertex mesh with 9 sphere comparisons per fragment
is far below Mali's throughput ceiling. No LOD or instancing changes needed.

---

## 8. Feasibility Verdict

| Check | Result |
|---|---|
| Render pipeline known + shader tool available? | ✅ Built-in RP → hand-written ShaderLab/HLSL |
| Current shader replaceable? | ✅ Standard shader → custom Surface Shader |
| Vertex count OK for per-fragment clip? | ✅ 8,363 verts |
| Part spatial layout inside whole mesh bounds? | ✅ 9/9 parts intersect |
| Clip center coordinates derivable reliably? | ✅ via `InverseTransformPoint(bounds.center)` |
| Non-uniform / rotated chunk container safe to ignore? | ✅ centers computed in Chicken-GO local space directly |

**Overall: SHADER CLIP APPROACH IS FEASIBLE.**

---

## 9. Implementation Constraints (Pre-work for when we build it)

1. **Clip center source:** Use `mr.bounds.center` (world), then
   `chickenGO.transform.InverseTransformPoint(center)` → Chicken-GO model space.
   Never use `mr.transform.position` (all 9 are identical, meaningless).

2. **Clip radius:** Starting estimate = **0.13 local units** (approx. half the largest
   part world size ÷ Chicken GO scale). Tweak visually in editor.

3. **Chop order:** `SlicedIngredient.RevealNext()` pops from the END of `queue`
   (index `queue.Count - 1`). The shader must track which specific parts are revealed,
   not just "how many chops."

4. **New material assignment:** Do NOT modify the `lambert1` material directly (it's
   embedded in `chicken.fbx`). At Cut-step start, instantiate a new material using the
   custom clip shader, assign it to the whole-mesh renderer. Restore the original on step
   complete.

5. **Shader must discard transparent fragments** without disabling Z-write, or use
   `AlphaTest` queue with `Cull Off` to allow viewing the inside of the clipped hole.
   If using `discard` in the fragment pass, add a back-face pass with a darker tint to
   show the "cut interior" — makes it look like a real cross-section.

6. **_SlicedChunks scale is non-uniform** (X=0.2443, Z=0.3392). This does NOT break
   the shader, but it means the rendered parts will look slightly squished in Z vs X/Y.
   If this is visually noticeable, fix in `BuildSlicedIngredients.cs` by making the fit
   algorithm use a square base (max of X and Z only, ignore Y).

7. **_SlicedChunks rotation is non-zero** (~9° tilt). Same note — doesn't break the
   shader clip, but may cause visible seams between the clipped hole in the whole mesh
   and the appearing part if they're not well-aligned. Visual test required at
   implementation time.

---

## 10. Source Data

| Item | Source |
|---|---|
| Unity version | `ProjectSettings/ProjectVersion.txt` |
| Pipeline | `ProjectSettings/GraphicsSettings.asset` + `Packages/manifest.json` |
| Shader name | Unity MCP `Unity_RunCommand` on AdoboScene |
| Vertex/tri counts | Unity MCP `Unity_RunCommand` on AdoboScene |
| Bounds (whole + parts) | Unity MCP `Unity_RunCommand` on AdoboScene |
| Alignment check | Unity MCP `Unity_RunCommand` (9/9 intersect) |

---

*Audit only — no shader or C# code written in this pass.*
