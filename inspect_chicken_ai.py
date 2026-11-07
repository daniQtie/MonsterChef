# Inspect the Tripo-generated chicken FBX: how many separate mesh objects, total
# verts/tris, dimensions, and (importantly) whether it's ONE merged blob or
# already-separated parts that we can use directly. Renders 3 views + writes
# a stats text file for review.
import bpy, sys, os
from mathutils import Vector

FBX = "C:/Users/umipi/MonsterChef/Assets/Models/ChickenParts_AI/ChickenPartsAI.fbx"
OUTDIR = "C:/Users/umipi/MonsterChef/anim_previews/chicken_ai_inspect"
STATS = os.path.join(OUTDIR, "stats.txt")
os.makedirs(OUTDIR, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=FBX)
meshes = [o for o in bpy.data.objects if o.type == 'MESH']

lines = []
total_v = total_t = 0
for o in meshes:
    v = len(o.data.vertices)
    t = sum(len(p.vertices) - 2 for p in o.data.polygons)
    total_v += v; total_t += t
    bb = [o.matrix_world @ Vector(c) for c in o.bound_box]
    dims = [round(max(v[i] for v in bb) - min(v[i] for v in bb), 3) for i in range(3)]
    lines.append(f"  {o.name}  verts={v}  tris~{t}  dims={dims}")

header = f"[MC] Tripo chicken FBX inspection\n  mesh objects: {len(meshes)}\n  total verts: {total_v}\n  total tris ~ {total_t}\n"
print(header)
for ln in lines: print(ln)

with open(STATS, "w", encoding="utf-8") as f:
    f.write(header + "\n".join(lines) + "\n")

# Try to use embedded texture if present.
fbm = "C:/Users/umipi/MonsterChef/Assets/Models/ChickenParts_AI/ChickenPartsAI.fbm/raw_chicken_pieces_3d_model_basecolor.JPEG"
if os.path.exists(fbm):
    img = bpy.data.images.load(fbm)
    mat = bpy.data.materials.new("ChickenAI"); mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    tex = mat.node_tree.nodes.new("ShaderNodeTexImage"); tex.image = img
    mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    for m in meshes:
        m.data.materials.clear(); m.data.materials.append(mat)

# Frame the whole group.
allbb = []
for o in meshes: allbb += [o.matrix_world @ Vector(c) for c in o.bound_box]
ctr = sum(allbb, Vector()) / max(1, len(allbb))
size = max((max(v[i] for v in allbb) - min(v[i] for v in allbb)) for i in range(3)) or 1.0

def make_cam(name, loc):
    cd = bpy.data.cameras.new(name); c = bpy.data.objects.new(name, cd)
    bpy.context.collection.objects.link(c)
    c.location = loc; c.rotation_euler = (ctr - c.location).to_track_quat('-Z','Y').to_euler()
    return c

def make_light(name, loc, e=4):
    ld = bpy.data.lights.new(name,'SUN'); ld.energy=e
    lo = bpy.data.objects.new(name,ld); lo.location=loc
    lo.rotation_euler=(ctr-Vector(loc)).to_track_quat('-Z','Y').to_euler()
    bpy.context.collection.objects.link(lo); return lo

make_light("K",(size*2,-size*2,size*2.5))
make_light("F",(-size*2,-size,size),1.5)

cams = {
    "top":  ctr + Vector((0.01, -0.01, size*2.5)),
    "front":ctr + Vector((0, -size*2.5, size*0.5)),
    "iso":  ctr + Vector((size*1.4, -size*1.8, size*1.3)),
}
sc = bpy.context.scene
sc.render.engine = 'BLENDER_WORKBENCH'
sc.render.resolution_x=640; sc.render.resolution_y=480
sc.render.image_settings.file_format='PNG'
try:
    sc.display.shading.light='STUDIO'
    sc.display.shading.color_type='TEXTURE' if os.path.exists(fbm) else 'RANDOM'
    sc.display.shading.show_shadows=True; sc.display.shading.show_cavity=True
except Exception as e: print(e)

for n, loc in cams.items():
    cam = make_cam(f"cam_{n}", loc)
    sc.camera = cam
    sc.render.filepath = os.path.join(OUTDIR, f"{n}.png")
    bpy.ops.render.render(write_still=True)
    print(f"[MC] wrote {sc.render.filepath}")

print("[MC] inspect done.")
