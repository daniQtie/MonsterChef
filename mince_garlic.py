# Monster Chef - Blender 5.1 headless: build a "finely minced garlic" pile.
# Many tiny irregular bits scattered in a flat elliptical pile (like the reference
# photo). Each bit is a small jittered cube; bits are ordered so Unity can reveal
# them in waves (one wave per chop). Exported as garlic_minced.fbx.
#
# Run: blender --background --python mince_garlic.py

import bpy, bmesh, random, math
from mathutils import Vector

random.seed(7)
MODELS = "C:/Users/umipi/MonsterChef/Assets/Models/"
OUT = MODELS + "garlic_minced.fbx"

N_BITS      = 110          # total minced pieces (dense pile like the reference)
PILE_RX     = 0.30         # pile radius along X (half-width) — tighter = denser
PILE_RY     = 0.20         # pile radius along Y (half-depth)
PILE_H      = 0.05         # max stack height (flat pile)
BIT_MIN     = 0.010        # min bit half-size (finely chopped)
BIT_MAX     = 0.024        # max bit half-size

bpy.ops.wm.read_factory_settings(use_empty=True)

# Cream / pale-garlic material.
mat = bpy.data.materials.new("MincedGarlic")
mat.use_nodes = True
bsdf = mat.node_tree.nodes.get("Principled BSDF")
if bsdf:
    bsdf.inputs["Base Color"].default_value = (0.93, 0.91, 0.80, 1.0)
    if "Roughness" in bsdf.inputs: bsdf.inputs["Roughness"].default_value = 0.65
mat.diffuse_color = (0.93, 0.91, 0.80, 1.0)   # Workbench viewport-display color

def make_bit(name, loc, half, jitter=0.35):
    """A small irregular cube (vertices jittered) = one minced piece."""
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co.x *= half * (1.0 + random.uniform(-jitter, jitter))
        v.co.y *= half * (1.0 + random.uniform(-jitter, jitter))
        v.co.z *= half * (1.0 + random.uniform(-jitter, jitter)) * 0.7  # flatter
        v.co += Vector((random.uniform(-half, half) * jitter * 0.5,
                        random.uniform(-half, half) * jitter * 0.5,
                        random.uniform(-half, half) * jitter * 0.5))
    bm.to_mesh(me); bm.free()
    me.materials.append(mat)
    ob = bpy.data.objects.new(name, me)
    ob.location = loc
    ob.rotation_euler = (random.uniform(0, math.pi), random.uniform(0, math.pi), random.uniform(0, math.pi))
    bpy.context.collection.objects.link(ob)
    return ob

bits = []
for i in range(N_BITS):
    # Elliptical scatter biased toward the CENTER (mound), thinning at the edges.
    ang = random.uniform(0, 2 * math.pi)
    r = random.random() ** 1.4   # <1 power would ring; >1 packs the middle
    x = math.cos(ang) * PILE_RX * r
    y = math.sin(ang) * PILE_RY * r
    # Center of pile is taller; edges thinner.
    z = random.uniform(0, PILE_H) * (1.0 - 0.5 * r)
    half = random.uniform(BIT_MIN, BIT_MAX)
    # Zero-pad the index so Unity sorts reveal order naturally (Bit_000..Bit_071).
    bits.append(make_bit(f"MinceBit_{i:03d}", Vector((x, y, z)), half))

print(f"[MC] Created {len(bits)} minced bits.")

# Export the whole pile.
bpy.ops.object.select_all(action='DESELECT')
for b in bits: b.select_set(True)
bpy.context.view_layer.objects.active = bits[0]
bpy.ops.export_scene.fbx(
    filepath=OUT, use_selection=True, object_types={'MESH'},
    axis_forward='-Z', axis_up='Y', path_mode='AUTO',
)
print(f"[MC] Exported minced garlic -> {OUT}")
