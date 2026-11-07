# Monster Chef - Blender 5.1 headless animation bake script.
# Creates Chop (15fr), Stir (60fr loop), Pour (30fr) on the hand rig, exports FBX.
# Run: blender --background --python bake_hand_anims.py

import bpy
import sys
import math
from mathutils import Euler

def r(deg):
    return math.radians(deg)

FBX_IN     = "C:/Users/umipi/MonsterChef/Assets/Models/hand/source/Player hand.fbx"
FBX_OUT    = "C:/Users/umipi/MonsterChef/Assets/Models/hand/source/Player_hand_animated.fbx"
KNIFE_FBX  = "C:/Users/umipi/MonsterChef/Assets/Models/KitchenKnife.fbx"
# Chef's chopping grip — knife HORIZONTAL, blade pointing forward, edge down.
# Blender-space (after FBX import): knife length is along X, height along Z.
# We yaw 90° so length runs forward (Y), then roll so the edge points down.
KNIFE_POS  = (0.03, 0.12, 0.0)          # handle sits in palm, blade extends forward
KNIFE_ROT  = (0, 0, 90)                 # roll so blade length aligns with +Y (forward)

# ── 1. Start from a completely empty scene ────────────────────────────────────
bpy.ops.wm.read_factory_settings(use_empty=True)
print("\n[MC] Scene cleared.")

# ── 2. Import hand FBX ────────────────────────────────────────────────────────
print(f"[MC] Importing: {FBX_IN}")
result = bpy.ops.import_scene.fbx(filepath=FBX_IN)
if 'FINISHED' not in result:
    sys.exit(f"[MC] FBX import failed: {result}")

# ── 3. Find the armature ──────────────────────────────────────────────────────
arm = next((o for o in bpy.data.objects if o.type == 'ARMATURE'), None)
if arm is None:
    sys.exit("[MC] ERROR: No armature found in the imported FBX.")

print(f"[MC] Armature found: '{arm.name}'")
print(f"[MC] All bones: {[b.name for b in arm.data.bones]}")

arm.animation_data_create()

# ── 4. Locate the wrist bone ──────────────────────────────────────────────────
# HandController.cs looks for "hand_R". Try that first; fallback to any "hand" bone.
WRIST = "hand_R"
bone_names = [b.name for b in arm.data.bones]
if WRIST not in bone_names:
    fallback = next((n for n in bone_names if "hand" in n.lower()), bone_names[0])
    print(f"[MC] '{WRIST}' not found — using '{fallback}' as wrist bone.")
    WRIST = fallback

wrist = arm.pose.bones[WRIST]
wrist.rotation_mode = 'XYZ'
print(f"[MC] Wrist bone: '{WRIST}'  rotation_mode: XYZ")

# ── 4b. Import KitchenKnife + parent to the wrist bone (for preview + bundling)
# Runtime Unity still attaches the knife via KnifeGrabbable.heldLocalPos/Euler
# under HandAttachPoint. Baking the knife into the same FBX makes the preview
# GIFs show hand + knife together so the slice motion can be judged with the tool.
try:
    import os
    if os.path.exists(KNIFE_FBX):
        print(f"[MC] Importing knife: {KNIFE_FBX}")
        pre_objs = set(bpy.data.objects.keys())
        bpy.ops.import_scene.fbx(filepath=KNIFE_FBX)
        new_objs = [bpy.data.objects[n] for n in bpy.data.objects.keys() if n not in pre_objs]
        knife_meshes = [o for o in new_objs if o.type == 'MESH']
        print(f"[MC] Knife meshes imported: {[o.name for o in knife_meshes]}")
        for km in knife_meshes:
            km.parent = arm
            km.parent_type = 'BONE'
            km.parent_bone = WRIST
            # Apply the runtime held-pose relative to the wrist bone.
            km.location = KNIFE_POS
            km.rotation_mode = 'XYZ'
            km.rotation_euler = Euler(
                (r(KNIFE_ROT[0]), r(KNIFE_ROT[1]), r(KNIFE_ROT[2])), 'XYZ')
    else:
        print(f"[MC] (skip) knife FBX not found: {KNIFE_FBX}")
except Exception as e:
    print(f"[MC] Knife import skipped due to: {e}")

# ── 4c. Close the fingers around the knife handle (grip pose) ─────────────────
# The runtime curls each finger joint by curlPerJoint * grab (~60°/joint) around
# curlAxis = (-1,0,0). We do the same here as a STATIC pose baked into every
# frame of every action, so the preview shows the hand actually gripping the
# knife instead of splayed open (the FBX default T-pose).
FINGER_CURL_DEG = 55.0                              # base finger curl
GRIP_FINGERS = [
    # Chef's grip — thumb rests nearly STRAIGHT along the blade spine (light curl).
    ("thumb01_R", 12.0), ("thumb02_R", 10.0), ("thumb03_R",  5.0),
    # Index — pinches near the bolster: light base curl, moderate mid, tighter tip.
    ("index00_R", 10.0), ("index01_R", 40.0), ("index02_R", 55.0), ("index03_R", 55.0),
    # Middle/Ring/Pinky — wrapped around the handle firmly.
    ("middle00_R", 15.0), ("middle01_R", FINGER_CURL_DEG), ("middle02_R", FINGER_CURL_DEG), ("middle03_R", FINGER_CURL_DEG),
    ("ring00_R",   18.0), ("ring01_R",   FINGER_CURL_DEG), ("ring02_R",   FINGER_CURL_DEG), ("ring03_R",   FINGER_CURL_DEG),
    ("pinky00_R",  22.0), ("pinky01_R",  FINGER_CURL_DEG), ("pinky02_R",  FINGER_CURL_DEG), ("pinky03_R",  FINGER_CURL_DEG),
]
for bname, curl_deg in GRIP_FINGERS:
    if bname in arm.pose.bones:
        pb = arm.pose.bones[bname]
        pb.rotation_mode = 'XYZ'
        # Runtime curls around (-1,0,0). In pose-bone local space that's a negative X
        # rotation. Try negative X; if the fingers curl BACKWARDS in the preview, flip
        # the sign here (this rig's bone axes can be non-standard).
        pb.rotation_euler = Euler((r(-curl_deg), 0, 0), 'XYZ')

print(f"[MC] Fingers curled around handle ({len(GRIP_FINGERS)} joints).")

# ── 5. Keyframe helper ────────────────────────────────────────────────────────
def kf(pose_bone, frame, xd, yd, zd):
    """Insert a rotation_euler keyframe (degrees) on pose_bone at frame."""
    pose_bone.rotation_euler = Euler((r(xd), r(yd), r(zd)), 'XYZ')
    pose_bone.keyframe_insert(data_path="rotation_euler", frame=frame)

def make_action(name):
    act = bpy.data.actions.new(name)
    act.use_fake_user = True          # keep alive even when not assigned
    arm.animation_data.action = act
    return act

def keyframe_fingers(frame):
    """Bake the (static) closed-fist grip into this frame on every finger joint."""
    for bname, curl_deg in GRIP_FINGERS:
        if bname in arm.pose.bones:
            pb = arm.pose.bones[bname]
            pb.rotation_mode = 'XYZ'
            pb.rotation_euler = Euler((r(-curl_deg), 0, 0), 'XYZ')
            pb.keyframe_insert(data_path="rotation_euler", frame=frame)

# ── 6. CHOP action (34 frames) — SLOW-MO SLICE ────────────────────────────────
# Slower, wider vertical slicing motion. Baseline rest is slightly bent forward
# (X≈10°) so the pose reads as "leaning into the board". Wind-up rises above rest
# (knife raised), then slams DOWN in one clean pitch, holds briefly, returns.
# Pure X-axis so the slice reads as straight up-and-down, not a swing.
chop = make_action("Chop")
kf(wrist,  1,  10,  0,   0)   # rest — slight forward bend
kf(wrist, 10, -22,  0,   0)   # WIND-UP: knife raised straight up
kf(wrist, 23,  68,  0,   0)   # SLAM DOWN: deep slice through
kf(wrist, 28,  62,  0,   0)   # hold briefly at bottom (slow-mo bite)
kf(wrist, 34,  10,  0,   0)   # ease back to rest
# Fingers hold the grip throughout — keyframe start + end.
keyframe_fingers(1)
keyframe_fingers(34)
chop.frame_range = (1, 34)
print("[MC] 'Chop' action done  (frames 1-34, ~1.13s @30fps — slow-mo slice).")

# ── 7. STIR action (60 frames, cyclic) ────────────────────────────────────────
# Y-axis (forearm roll / supination-pronation) cycles through 80 degrees while
# X tilts ±12 degrees, tracing an ellipse — mimics holding a spoon in a pot.
# Frame 1 == Frame 60 for a seamless loop.
stir = make_action("Stir")
kf(wrist,  1,   0,   0,  0)
kf(wrist, 15,  12,  40,  8)
kf(wrist, 30,   0,  80,  0)
kf(wrist, 45, -12,  40, -8)
kf(wrist, 60,   0,   0,  0)   # must equal frame 1 exactly
keyframe_fingers(1); keyframe_fingers(60)
stir.frame_range = (1, 60)
# Loop is set via Unity's "Loop Time" checkbox on the imported clip — no CYCLES modifier needed.
print("[MC] 'Stir' action done  (frames 1-60, set Loop Time=ON in Unity import).")

# ── 8. POUR action (30 frames) ────────────────────────────────────────────────
# Z-axis rolls 75° (bottle tips to pour) → holds → returns upright.
# X adds -10° pitch so the tip looks natural, not just a flat roll.
pour = make_action("Pour")
kf(wrist,  1,   0,  0,   0)
kf(wrist, 10, -10,  0,  75)   # tip the bottle
kf(wrist, 20, -10,  0,  75)   # hold while pouring
kf(wrist, 30,   0,  0,   0)   # return upright
keyframe_fingers(1); keyframe_fingers(30)
pour.frame_range = (1, 30)
print("[MC] 'Pour' action done  (frames 1-30).")

# ── 9. Push all actions into NLA for reliable multi-take FBX export ───────────
arm.animation_data.action = None   # detach active action before NLA push
nla_tracks = arm.animation_data.nla_tracks

for act in [chop, stir, pour]:
    track = nla_tracks.new()
    track.name = act.name
    track.strips.new(act.name, int(act.frame_range[0]), act)

print("[MC] NLA tracks created for Chop / Stir / Pour.")

# ── 10. Export FBX ────────────────────────────────────────────────────────────
print(f"\n[MC] Exporting to: {FBX_OUT}")
result = bpy.ops.export_scene.fbx(
    filepath                  = FBX_OUT,
    use_selection             = False,
    object_types              = {'ARMATURE', 'MESH', 'EMPTY'},
    add_leaf_bones            = False,          # Unity doesn't need leaf bones
    axis_forward              = '-Z',           # Unity coordinate system
    axis_up                   = 'Y',
    bake_anim                 = True,
    bake_anim_use_nla_strips  = True,           # one FBX take per NLA strip
    bake_anim_use_all_actions = False,
    bake_anim_step            = 1.0,
    bake_anim_simplify_factor = 0.0,            # no curve reduction — keep all keys
    path_mode                 = 'AUTO',
)

if 'FINISHED' in result:
    print(f"\n[MC] SUCCESS — exported to:\n      {FBX_OUT}")
    print("[MC] Unity import steps:")
    print("      1. Project window → select Player_hand_animated.fbx")
    print("      2. Inspector → Rig → Animation Type: Generic")
    print("      3. Inspector → Animation → extract clips: Chop / Stir / Pour")
    print("      4. Set 'Stir' clip as Loop Time = ON")
else:
    sys.exit(f"[MC] FBX export failed: {result}")
