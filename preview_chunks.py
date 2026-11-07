# Render an "exploded view" preview of the sliced chunks so the cut is visible.
# Imports a chunks FBX, fans the slabs apart along their stacking axis over a few
# frames, renders a PNG sequence. Run per file via --  args.
# blender --background --python preview_chunks.py -- <chunks.fbx> <outdir>

import bpy, sys
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
FBX = argv[0]
OUT = argv[1]

import os
os.makedirs(OUT, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=FBX)
chunks = [o for o in bpy.data.objects if o.type == 'MESH']
print(f"[MC] Loaded {len(chunks)} chunks from {FBX}")

# Group center + find the axis the slabs are stacked along (max spread of centers).
def world_center(o):
    bb = [o.matrix_world @ Vector(c) for c in o.bound_box]
    return sum(bb, Vector()) / 8
centers = {o: world_center(o) for o in chunks}
group_c = sum(centers.values(), Vector()) / max(1, len(chunks))
spread = [max(centers[o][i] for o in chunks) - min(centers[o][i] for o in chunks) for i in range(3)]
axis = spread.index(max(spread))
overall = max(spread[i] for i in range(3)) or 1.0

# Keyframe: assembled at f1 -> exploded at f25 (gap proportional to slab order).
EXPLODE = overall * 0.9
for o in chunks:
    rest = o.location.copy()
    o.location = rest
    o.keyframe_insert("location", frame=1)
    offset = Vector((0, 0, 0))
    offset[axis] = (centers[o][axis] - group_c[axis])
    norm = offset[axis] / (overall * 0.5) if overall else 0
    o.location = rest + Vector(tuple(offset[i] * 1.4 for i in range(3)))
    o.keyframe_insert("location", frame=25)

scene = bpy.context.scene
scene.frame_start = 1
scene.frame_end = 25

# Frame the whole group with a camera.
all_bb = []
for o in chunks:
    all_bb += [o.matrix_world @ Vector(c) for c in o.bound_box]
ctr = sum(all_bb, Vector()) / len(all_bb)
size = max((max(v[i] for v in all_bb) - min(v[i] for v in all_bb)) for i in range(3))
size = max(size, 0.1) * 2.2  # account for explosion

cam_data = bpy.data.cameras.new("Cam"); cam = bpy.data.objects.new("Cam", cam_data)
bpy.context.collection.objects.link(cam)
dist = size * 2.4
cam.location = ctr + Vector((dist*0.6, -dist, dist*0.5))
cam.rotation_euler = (ctr - cam.location).to_track_quat('-Z', 'Y').to_euler()
scene.camera = cam

def light(name, loc, e):
    ld = bpy.data.lights.new(name, 'SUN'); ld.energy = e
    lo = bpy.data.objects.new(name, ld); lo.location = loc
    lo.rotation_euler = (ctr - Vector(loc)).to_track_quat('-Z','Y').to_euler()
    bpy.context.collection.objects.link(lo)
light("Key", (dist, -dist, dist*1.4), 4.0)
light("Fill", (-dist, -dist*0.5, dist), 1.6)

scene.render.engine = 'BLENDER_WORKBENCH'
scene.render.resolution_x = 640; scene.render.resolution_y = 480
scene.render.image_settings.file_format = 'PNG'
try:
    scene.display.shading.light = 'STUDIO'
    scene.display.shading.color_type = 'RANDOM'   # color each slab differently
    scene.display.shading.show_shadows = True
    scene.display.shading.show_cavity = True
except Exception as e:
    print(f"[MC] shading: {e}")

scene.render.filepath = OUT + "/frame_"
bpy.ops.render.render(animation=True)
print(f"[MC] Rendered exploded preview -> {OUT}")
