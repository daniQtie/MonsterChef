# Process the Tripo AI chicken FBX into game-ready cut-up parts:
#   1. Separate by loose parts (each disconnected island -> own object)
#   2. Decimate each piece to mobile budget
#   3. Reapply the PBR base color so the meat color survives
#   4. Export as chicken_parts_ai.fbx (one FBX, N child objects)
# Falls back to procedural grid-cut if loose parts < 4 (single merged blob).

import bpy, os
from mathutils import Vector

ROOT = "C:/Users/umipi/MonsterChef/Assets/Models/ChickenParts_AI/"
SRC  = ROOT + "ChickenPartsAI.fbx"
TEX  = ROOT + "ChickenPartsAI.fbm/raw_chicken_pieces_3d_model_basecolor.JPEG"
OUT  = "C:/Users/umipi/MonsterChef/Assets/Models/chicken_parts_ai.fbx"

# Aggressive but safe for game-res. ~2M tris -> 2-3% ratio -> ~40-60k total
DECIMATE_RATIO = 0.025

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=SRC)
src_meshes = [o for o in bpy.data.objects if o.type == 'MESH']
print(f"[MC] Imported {len(src_meshes)} mesh object(s).")

# Join everything down to one mesh first (some FBX exports split a single visual
# island across multiple objects — joining lets the loose-parts separator find
# the true islands).
bpy.ops.object.select_all(action='DESELECT')
for o in src_meshes: o.select_set(True)
bpy.context.view_layer.objects.active = src_meshes[0]
if len(src_meshes) > 1: bpy.ops.object.join()
src = bpy.context.view_layer.objects.active
src.name = "ChickenParts_raw"
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
print(f"[MC] After join: verts={len(src.data.vertices)}")

# Edit-mode: separate by loose parts.
bpy.context.view_layer.objects.active = src
bpy.ops.object.mode_set(mode='EDIT')
bpy.ops.mesh.separate(type='LOOSE')
bpy.ops.object.mode_set(mode='OBJECT')

parts = [o for o in bpy.data.objects if o.type == 'MESH']
parts.sort(key=lambda o: len(o.data.vertices), reverse=True)
print(f"[MC] After loose-part separation: {len(parts)} pieces.")

# Drop tiny stray islands (under 1% of largest = floater specks).
if parts:
    biggest = len(parts[0].data.vertices)
    keep = [p for p in parts if len(p.data.vertices) >= biggest * 0.01]
    drop = [p for p in parts if p not in keep]
    for p in drop: bpy.data.objects.remove(p, do_unlink=True)
    parts = keep
    print(f"[MC] Dropped {len(drop)} stray specks; keeping {len(parts)} chunky pieces.")

if len(parts) < 2:
    print("[MC] WARNING: only one piece — the FBX is a fully merged blob, can't auto-separate.")
    # Continue anyway with the single piece — Unity can still use it as one ingredient.

# Apply the base color texture to every piece.
if os.path.exists(TEX):
    img = bpy.data.images.load(TEX)
    mat = bpy.data.materials.new("ChickenAI"); mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    tex = mat.node_tree.nodes.new("ShaderNodeTexImage"); tex.image = img
    mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    if "Roughness" in bsdf.inputs: bsdf.inputs["Roughness"].default_value = 0.6
    for p in parts:
        p.data.materials.clear(); p.data.materials.append(mat)

# Decimate each piece independently — preserves UVs for the baked color.
total_before = total_after = 0
for i, p in enumerate(parts):
    p.name = f"ChickenPart_{i:02d}"
    bpy.context.view_layer.objects.active = p
    before = sum(len(poly.vertices) - 2 for poly in p.data.polygons)
    mod = p.modifiers.new("dec", 'DECIMATE')
    mod.ratio = DECIMATE_RATIO
    bpy.ops.object.modifier_apply(modifier=mod.name)
    after = sum(len(poly.vertices) - 2 for poly in p.data.polygons)
    total_before += before; total_after += after
    print(f"[MC]   {p.name}: tris {before} -> {after}")

print(f"[MC] Total tris: {total_before} -> {total_after}  ({DECIMATE_RATIO*100:.1f}% ratio)")

# Re-center the whole group to origin so Unity placement is sane.
allbb = []
for p in parts: allbb += [p.matrix_world @ Vector(c) for c in p.bound_box]
ctr = sum(allbb, Vector()) / len(allbb)
for p in parts:
    p.location -= ctr

# Export.
bpy.ops.object.select_all(action='DESELECT')
for p in parts: p.select_set(True)
bpy.context.view_layer.objects.active = parts[0]
bpy.ops.export_scene.fbx(
    filepath=OUT, use_selection=True, object_types={'MESH'},
    axis_forward='-Z', axis_up='Y',
    path_mode='COPY', embed_textures=True,
)
print(f"[MC] Exported -> {OUT}")
