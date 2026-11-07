# Monster Chef - render preview videos of the 3 hand actions.
# Imports the animated FBX, sets up a camera + light, renders each action
# (Chop / Stir / Pour) to its own MP4 using the fast Workbench engine.
# Run: blender --background --python preview_hand_anims.py

import bpy
import sys
import math
from mathutils import Vector

FBX = "C:/Users/umipi/MonsterChef/Assets/Models/hand/source/Player_hand_animated.fbx"
OUT_DIR = "C:/Users/umipi/MonsterChef/anim_previews/"

import os
os.makedirs(OUT_DIR, exist_ok=True)

# ── Fresh scene + import ──────────────────────────────────────────────────────
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=FBX)

arm = next((o for o in bpy.data.objects if o.type == 'ARMATURE'), None)
mesh = next((o for o in bpy.data.objects if o.type == 'MESH'), None)
if arm is None:
    sys.exit("[MC] No armature found.")

print(f"[MC] Armature: {arm.name}")
print(f"[MC] Actions available: {[a.name for a in bpy.data.actions]}")

# ── Frame the model: compute its world-space bounding box ─────────────────────
bpy.context.view_layer.update()
if mesh:
    bb = [mesh.matrix_world @ Vector(c) for c in mesh.bound_box]
else:
    bb = [arm.matrix_world @ Vector(c) for c in arm.bound_box]
center = sum(bb, Vector()) / len(bb)
size = max((max(v[i] for v in bb) - min(v[i] for v in bb)) for i in range(3))
size = max(size, 0.1)
print(f"[MC] Model center {center}, size {size:.3f}")

# ── Camera (3/4 front view) ───────────────────────────────────────────────────
cam_data = bpy.data.cameras.new("PreviewCam")
cam = bpy.data.objects.new("PreviewCam", cam_data)
bpy.context.collection.objects.link(cam)
dist = size * 2.6
cam.location = center + Vector((dist * 0.7, -dist, dist * 0.55))
# point at center
direction = center - cam.location
cam.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()
bpy.context.scene.camera = cam

# ── Lights ────────────────────────────────────────────────────────────────────
def add_light(name, loc, energy):
    ld = bpy.data.lights.new(name, 'SUN')
    ld.energy = energy
    lo = bpy.data.objects.new(name, ld)
    lo.location = loc
    d = center - Vector(loc)
    lo.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
    bpy.context.collection.objects.link(lo)

add_light("Key",  (dist, -dist, dist*1.5), 4.0)
add_light("Fill", (-dist, -dist*0.5, dist), 1.5)

# ── Render settings — Workbench is fast and needs no materials ───────────────
scene = bpy.context.scene
scene.render.engine = 'BLENDER_WORKBENCH'
scene.render.resolution_x = 640
scene.render.resolution_y = 480
scene.render.resolution_percentage = 100
scene.render.fps = 30
scene.render.image_settings.file_format = 'PNG'

# Workbench: solid shading, studio light, show the surface nicely
try:
    scene.display.shading.light = 'STUDIO'
    scene.display.shading.show_shadows = True
    scene.display.shading.show_cavity = True
except Exception as e:
    print(f"[MC] shading tweak skipped: {e}")

# ── Render each action ────────────────────────────────────────────────────────
ranges = {"Chop": (1, 34), "Stir": (1, 60), "Pour": (1, 30)}

# Action names get an FBX prefix on re-import (e.g. "m_ca01_skeleton|Chop").
def find_action(short):
    a = bpy.data.actions.get(short)
    if a:
        return a
    return next((x for x in bpy.data.actions if x.name.endswith("|" + short)), None)

arm.animation_data_create()
for name, (f0, f1) in ranges.items():
    act = find_action(name)
    if act is None:
        print(f"[MC] WARNING: action '{name}' not found, skipping.")
        continue
    arm.animation_data.action = act
    scene.frame_start = f0
    scene.frame_end = f1
    # PNG sequence into a per-action subfolder
    scene.render.filepath = f"{OUT_DIR}{name}/frame_"
    print(f"[MC] Rendering '{name}' frames {f0}-{f1} -> {name}/frame_####.png")
    bpy.ops.render.render(animation=True)

print(f"\n[MC] DONE. Previews in: {OUT_DIR}")
