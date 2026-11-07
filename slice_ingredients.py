# Monster Chef - Blender 5.1 headless: pre-score chicken + garlic into chunks.
# Each ingredient is sliced into N closed slabs (boolean INTERSECT with thin cutters)
# so each slab has a real cut face. Exported as one FBX per ingredient, with the
# slabs as separate named child objects positioned exactly where they sit in the
# whole — so Unity can reveal/separate them one per chop.
#
# Run: blender --background --python slice_ingredients.py

import bpy, bmesh, sys, math
from mathutils import Vector

MODELS = "C:/Users/umipi/MonsterChef/Assets/Models/"

# (source fbx, output fbx, base name, slice axis 0=X/1=Y/2=Z, number of slabs)
JOBS = [
    ("chicken.fbx", "chicken_chunks.fbx", "ChickenChunk", None, 6),
    ("Garlic.fbx",  "garlic_chunks.fbx",  "GarlicChunk",  None, 6),
]

def clean_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)

def import_fbx(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    return new

def join_meshes(objs):
    """Join all mesh objects into one, return it."""
    meshes = [o for o in objs if o.type == 'MESH']
    if not meshes:
        return None
    bpy.ops.object.select_all(action='DESELECT')
    for o in meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1:
        bpy.ops.object.join()
    return bpy.context.view_layer.objects.active

def longest_axis(obj):
    bb = [Vector(c) for c in obj.bound_box]
    dims = [max(v[i] for v in bb) - min(v[i] for v in bb) for i in range(3)]
    return dims.index(max(dims)), dims

def make_cutter(center, size):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=center)
    cut = bpy.context.active_object
    cut.scale = size * 0.5  # cube_add size=1 -> half-extent is 0.5
    return cut

def slice_object(src, base_name, axis, n):
    # Apply transforms so local == world (clean booleans).
    bpy.ops.object.select_all(action='DESELECT')
    src.select_set(True)
    bpy.context.view_layer.objects.active = src
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    if axis is None:
        axis, dims = longest_axis(src)
    bb = [Vector(c) for c in src.bound_box]
    lo = [min(v[i] for v in bb) for i in range(3)]
    hi = [max(v[i] for v in bb) for i in range(3)]
    span = hi[axis] - lo[axis]
    # Cutter must overshoot the other two axes so the intersect keeps full cross-section.
    other = [(hi[i] - lo[i]) * 1.5 + 0.05 for i in range(3)]
    cen = [(lo[i] + hi[i]) * 0.5 for i in range(3)]

    chunks = []
    for i in range(n):
        a = lo[axis] + span * i / n
        b = lo[axis] + span * (i + 1) / n
        thick = (b - a)
        size = Vector(other)
        size[axis] = thick + 0.001  # tiny overlap-safety
        center = Vector(cen)
        center[axis] = (a + b) * 0.5

        # Duplicate the source for this slab.
        dup = src.copy()
        dup.data = src.data.copy()
        bpy.context.collection.objects.link(dup)
        dup.name = f"{base_name}_{i}"

        cutter = make_cutter(center, size)

        mod = dup.modifiers.new("slab", 'BOOLEAN')
        mod.operation = 'INTERSECT'
        mod.solver = 'EXACT'
        mod.object = cutter
        bpy.context.view_layer.objects.active = dup
        bpy.ops.object.modifier_apply(modifier=mod.name)

        bpy.data.objects.remove(cutter, do_unlink=True)

        # Skip empty results (mesh fully outside this band).
        if len(dup.data.vertices) == 0:
            bpy.data.objects.remove(dup, do_unlink=True)
            continue
        chunks.append(dup)

    # Remove the original whole mesh; keep only chunks.
    bpy.data.objects.remove(src, do_unlink=True)
    return chunks, axis

def run_job(src_fbx, out_fbx, base, axis, n):
    clean_scene()
    objs = import_fbx(MODELS + src_fbx)
    src = join_meshes(objs)
    if src is None:
        print(f"[MC] {src_fbx}: no mesh found, skipping.")
        return
    tri_before = sum(len(p.vertices) - 2 for p in src.data.polygons)
    _, dims = longest_axis(src)
    print(f"[MC] {src_fbx}: verts={len(src.data.vertices)} tris~{tri_before} dims={tuple(round(d,3) for d in dims)}")

    chunks, used_axis = slice_object(src, base, axis, n)
    print(f"[MC] {src_fbx}: produced {len(chunks)} chunks along axis {used_axis}")

    # Export all chunks together.
    bpy.ops.object.select_all(action='DESELECT')
    for c in chunks:
        c.select_set(True)
    if chunks:
        bpy.context.view_layer.objects.active = chunks[0]
    bpy.ops.export_scene.fbx(
        filepath=MODELS + out_fbx,
        use_selection=True,
        object_types={'MESH'},
        axis_forward='-Z', axis_up='Y',
        path_mode='AUTO',
    )
    print(f"[MC] Exported -> {MODELS + out_fbx}\n")

for job in JOBS:
    run_job(*job)

print("[MC] All slicing jobs done.")
