# Top-down render of the minced garlic pile to compare against the reference photo.
import bpy, os
from mathutils import Vector

FBX = "C:/Users/umipi/MonsterChef/Assets/Models/garlic_minced.fbx"
OUT = "C:/Users/umipi/MonsterChef/anim_previews/garlic_mince.png"
os.makedirs(os.path.dirname(OUT), exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=FBX)
bits = [o for o in bpy.data.objects if o.type == 'MESH']

# A wooden board plane underneath.
bpy.ops.mesh.primitive_plane_add(size=2.0, location=(0, 0, -0.01))
board = bpy.context.active_object
bm = bpy.data.materials.new("Board"); bm.use_nodes = True
bs = bm.node_tree.nodes.get("Principled BSDF")
if bs: bs.inputs["Base Color"].default_value = (0.42, 0.27, 0.15, 1.0)
board.data.materials.append(bm)

# Frame top-down.
allbb = []
for o in bits: allbb += [o.matrix_world @ Vector(c) for c in o.bound_box]
ctr = sum(allbb, Vector()) / len(allbb)

cam_data = bpy.data.cameras.new("Cam"); cam = bpy.data.objects.new("Cam", cam_data)
bpy.context.collection.objects.link(cam)
cam.location = ctr + Vector((0, -0.05, 1.4))
cam.rotation_euler = (Vector((ctr.x, ctr.y, 0)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
cam_data.type = 'ORTHO'; cam_data.ortho_scale = 1.1
bpy.context.scene.camera = cam

ld = bpy.data.lights.new("Sun", 'SUN'); ld.energy = 3.0
lo = bpy.data.objects.new("Sun", ld); lo.location = (0.3, -0.4, 1.5)
lo.rotation_euler = (Vector((0,0,0)) - Vector(lo.location)).to_track_quat('-Z','Y').to_euler()
bpy.context.collection.objects.link(lo)

sc = bpy.context.scene
sc.render.engine = 'BLENDER_WORKBENCH'
sc.render.resolution_x = 640; sc.render.resolution_y = 440
sc.render.image_settings.file_format = 'PNG'
try:
    sc.display.shading.light = 'STUDIO'
    sc.display.shading.color_type = 'MATERIAL'
    sc.display.shading.show_shadows = True
    sc.display.shading.show_cavity = True
except Exception as e: print(e)
sc.render.filepath = OUT
bpy.ops.render.render(write_still=True)
print(f"[MC] wrote {OUT}")
