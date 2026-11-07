# Monster Chef - Blender 5.1 headless: cut the whole chicken into chunky "parts"
# (like a cut-up chicken for cooking), not thin slabs. Grid-cuts along the two
# longest axes into NX x NZ chunky pieces via boolean INTERSECT (each piece closed,
# keeps full depth on the thin axis). Exports chicken_parts.fbx (pieces in place),
# and renders a top-down "scattered on the board" preview to match the reference.
#
# Run: blender --background --python cut_chicken_parts.py

import bpy, random, math, os
from mathutils import Vector

random.seed(11)
MODELS = "C:/Users/umipi/MonsterChef/Assets/Models/"
SRC = MODELS + "chicken.fbx"
OUT = MODELS + "chicken_parts.fbx"
PREVIEW = "C:/Users/umipi/MonsterChef/anim_previews/chicken_parts.png"
os.makedirs(os.path.dirname(PREVIEW), exist_ok=True)

N_LONG = 4   # cuts along the longest axis
N_WIDE = 2   # cuts along the 2nd-longest axis  -> 8 chunky pieces

# Raw-chicken pale material for the preview.
def chicken_mat():
    m = bpy.data.materials.new("RawChicken"); m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    if b:
        b.inputs["Base Color"].default_value = (0.96, 0.82, 0.78, 1.0)
        if "Roughness" in b.inputs: b.inputs["Roughness"].default_value = 0.6
    m.diffuse_color = (0.96, 0.82, 0.78, 1.0)
    return m

def import_join(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    objs = [o for o in bpy.data.objects if o not in before and o.type == 'MESH']
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    if len(objs) > 1: bpy.ops.object.join()
    src = bpy.context.view_layer.objects.active
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    return src

def cube_cutter(center, size):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=center)
    c = bpy.context.active_object
    c.scale = size * 0.5
    return c

def grid_cut(src, n_long, n_wide):
    bb = [Vector(c) for c in src.bound_box]
    lo = [min(v[i] for v in bb) for i in range(3)]
    hi = [max(v[i] for v in bb) for i in range(3)]
    dims = [hi[i] - lo[i] for i in range(3)]
    order = sorted(range(3), key=lambda i: dims[i], reverse=True)
    a_long, a_wide, a_thin = order[0], order[1], order[2]
    cen = [(lo[i] + hi[i]) * 0.5 for i in range(3)]

    pieces = []
    for li in range(n_long):
        for wi in range(n_wide):
            la, lb = lo[a_long] + dims[a_long]*li/n_long, lo[a_long] + dims[a_long]*(li+1)/n_long
            wa, wb = lo[a_wide] + dims[a_wide]*wi/n_wide, lo[a_wide] + dims[a_wide]*(wi+1)/n_wide
            size = [0, 0, 0]
            size[a_long] = (lb - la) + 0.001
            size[a_wide] = (wb - wa) + 0.001
            size[a_thin] = dims[a_thin] * 1.5 + 0.05   # keep full depth
            center = list(cen)
            center[a_long] = (la + lb) * 0.5
            center[a_wide] = (wa + wb) * 0.5
            center[a_thin] = cen[a_thin]

            dup = src.copy(); dup.data = src.data.copy()
            bpy.context.collection.objects.link(dup)
            dup.name = f"ChickenPart_{li}{wi}"
            cutter = cube_cutter(Vector(center), Vector(size))
            mod = dup.modifiers.new("cut", 'BOOLEAN')
            mod.operation = 'INTERSECT'; mod.solver = 'EXACT'; mod.object = cutter
            bpy.context.view_layer.objects.active = dup
            bpy.ops.object.modifier_apply(modifier=mod.name)
            bpy.data.objects.remove(cutter, do_unlink=True)
            if len(dup.data.vertices) == 0:
                bpy.data.objects.remove(dup, do_unlink=True); continue
            pieces.append(dup)
    bpy.data.objects.remove(src, do_unlink=True)
    return pieces, a_thin

# ── Cut ───────────────────────────────────────────────────────────────────────
bpy.ops.wm.read_factory_settings(use_empty=True)
src = import_join(SRC)
mat = chicken_mat()
pieces, a_thin = grid_cut(src, N_LONG, N_WIDE)
for p in pieces:
    p.data.materials.clear(); p.data.materials.append(mat)
print(f"[MC] chicken cut into {len(pieces)} chunky parts (thin axis {a_thin}).")

# Export pieces in place (Unity reads relative positions for the assembled chicken).
bpy.ops.object.select_all(action='DESELECT')
for p in pieces: p.select_set(True)
bpy.context.view_layer.objects.active = pieces[0]
bpy.ops.export_scene.fbx(filepath=OUT, use_selection=True, object_types={'MESH'},
                         axis_forward='-Z', axis_up='Y', path_mode='AUTO')
print(f"[MC] exported -> {OUT}")

# ── Scatter preview (top-down on a board, like the reference photo) ───────────
# Lay each piece flat with a random spot + yaw, thin axis pointing up.
allbb = []
for p in pieces: allbb += [Vector(c) for c in p.bound_box]
maxdim = max((max(v[i] for v in allbb) - min(v[i] for v in allbb)) for i in range(3))
board_r = maxdim * 1.4

up_axis = ['X', 'Y', 'Z'][a_thin]
grid_n = math.ceil(math.sqrt(len(pieces)))
for idx, p in enumerate(pieces):
    gx = idx % grid_n; gy = idx // grid_n
    px = (gx - (grid_n-1)/2) * board_r * 0.9 + random.uniform(-0.1, 0.1)*board_r
    py = (gy - (grid_n-1)/2) * board_r * 0.9 + random.uniform(-0.1, 0.1)*board_r
    p.rotation_euler = (0, 0, random.uniform(0, math.pi))
    p.location = Vector((px, py, 0))

bpy.ops.mesh.primitive_plane_add(size=board_r*grid_n*1.4, location=(0,0,-0.01))
board = bpy.context.active_object
bm = bpy.data.materials.new("Board"); bm.use_nodes = True
bs = bm.node_tree.nodes.get("Principled BSDF")
if bs: bs.inputs["Base Color"].default_value = (0.85, 0.85, 0.83, 1.0)  # white board
bm.diffuse_color = (0.85, 0.85, 0.83, 1.0)
board.data.materials.append(bm)

sc = bpy.context.scene
span = board_r * grid_n * 1.2
cam_data = bpy.data.cameras.new("Cam"); cam = bpy.data.objects.new("Cam", cam_data)
bpy.context.collection.objects.link(cam)
cam.location = Vector((0, -0.001, span*1.5)); cam.rotation_euler = (0, 0, 0)
cam_data.type = 'ORTHO'; cam_data.ortho_scale = span * 1.6
sc.camera = cam

ld = bpy.data.lights.new("Sun", 'SUN'); ld.energy = 3.0
lo = bpy.data.objects.new("Sun", ld); lo.location=(span*0.3,-span*0.4,span); lo.rotation_euler=(0.5,0.2,0)
bpy.context.collection.objects.link(lo)

sc.render.engine = 'BLENDER_WORKBENCH'
sc.render.resolution_x = 560; sc.render.resolution_y = 740
sc.render.image_settings.file_format = 'PNG'
try:
    sc.display.shading.light='STUDIO'; sc.display.shading.color_type='MATERIAL'
    sc.display.shading.show_shadows=True; sc.display.shading.show_cavity=True
except Exception as e: print(e)
sc.render.filepath = PREVIEW
bpy.ops.render.render(write_still=True)
print(f"[MC] preview -> {PREVIEW}")
