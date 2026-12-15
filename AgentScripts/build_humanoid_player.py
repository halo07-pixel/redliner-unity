import bpy
import math
from mathutils import Vector, Euler

# Clear scene
bpy.ops.wm.read_factory_settings(use_empty=True)

# Coordinate convention for Unity FBX export:
# In Blender: X = Left (-X) / Right (+X)? Wait:
# With Blender FBX export axis_forward='-Z', axis_up='Y' (or default -Z forward, Y up):
# Blender +Y maps to Unity -Z, Blender -Y maps to Unity +Z, Blender +X maps to Unity -X, Blender +Z maps to Unity +Y.
# To make character face Unity +Z (+forward), in Blender we build facing -Y, +Z up, and Left = +X in Blender -> -X in Unity!
# Wait: let's verify against Unity's Humanoid convention:
# In Unity: +X = Character's Left? NO! In Unity world space, when character faces +Z, +X is Character's RIGHT, -X is Character's LEFT!
# Wait: in Blender when facing -Y (forward = -Y, up = +Z):
# Cross(forward, up) = Cross((0,-1,0), (0,0,1)) = (-1, 0, 0) = RIGHT! Wait:
# If you stand at origin facing -Y with head at +Z, your LEFT hand is +X and your RIGHT hand is -X.
# When exported with apply_unit_scale=True, global_scale=1.0, axis_forward='-Z', axis_up='Y',
# Blender's (x, y, z) -> Unity's (-x, z, -y).
# Wait: let's check: Blender -Y -> Unity +Z (forward). Blender +Z -> Unity +Y (up).
# Blender +X (character's Left in Blender) -> Unity -X (character's Left in Unity when facing +Z!).
# Blender -X (character's Right in Blender) -> Unity +X (character's Right in Unity when facing +Z!).
# Let's double-check: in Unity, if you face +Z and up is +Y, your RIGHT is +X?
# Unity is left-handed: Cross(Up(0,1,0), Forward(0,0,1)) = Right(+1,0,0)!
# YES! In Unity (left-handed): +Z = Forward, +Y = Up, +X = Right, -X = Left.
# And in Blender (right-handed), if character faces -Y and up is +Z:
# Character's Right is -X, Character's Left is +X.
# With FBX axis_forward='-Z', axis_up='Y' (or apply_scale_options='FBX_SCALE_UNITS'), wait:
# Blender FBX exporter default is axis_forward='-Z', axis_up='Y', bake_space_transform=True:
# Wait: with bake_space_transform=True, Blender rotates by -90 deg X so Blender +Y becomes Unity +Z?
# Let's avoid guessing: in Blender, build facing +Y with +Z up, Right = +X, Left = -X,
# and export with axis_forward='Z', axis_up='Y' (or -Z? Let's test!).
# Even simpler: build facing -Y (so Right = -X, Left = +X) OR build facing +Y (Right = +X, Left = -X) and check in Unity!
# Actually, standard Blender character faces -Y, Up = +Z, Right = -X, Left = +X.
# Standard Blender FBX export (axis_forward='-Z', axis_up='Y', use_space_transform=True, bake_space_transform=False):
# maps Blender (X, Y, Z) -> Unity (-X, Z, -Y) or (X, Z, Y)?
# In Unity's FBX importer, Blender's -Y forward becomes Unity +Z forward when bake_space_transform=True with axis_forward='-Z', axis_up='Y' — wait no, in Blender's exporter, axis_forward='-Z' means "Unity's forward is -Z in Blender? No, FBX target forward".
# We can verify the exact bone world positions in Unity immediately after export using `unity command script eval`!

arm_data = bpy.data.armatures.new("Armature")
arm_obj = bpy.data.objects.new("Armature", arm_data)
bpy.context.collection.objects.link(arm_obj)
bpy.context.view_layer.objects.active = arm_obj
bpy.ops.object.mode_set(mode='EDIT')

eb = arm_data.edit_bones

def add_bone(name, head, tail, parent=None, connect=False):
    b = eb.new(name)
    b.head = Vector(head)
    b.tail = Vector(tail)
    if parent:
        b.parent = parent
        b.use_connect = connect
    return b

# Build facing -Y in Blender (+Z in Unity), Up = +Z (+Y in Unity), Left = -X (-X in Unity), Right = +X (+X in Unity)
hips = add_bone("Hips", (0, 0, 0.94), (0, 0, 1.06))
spine = add_bone("Spine", (0, 0, 1.06), (0, 0, 1.22), hips, True)
chest = add_bone("Chest", (0, 0, 1.22), (0, 0, 1.38), spine, True)
upper_chest = add_bone("UpperChest", (0, 0, 1.38), (0, 0, 1.50), chest, True)
neck = add_bone("Neck", (0, 0, 1.50), (0, 0, 1.58), upper_chest, True)
head = add_bone("Head", (0, 0, 1.58), (0, 0, 1.78), neck, True)

# Left Arm (-X in Blender -> -X in Unity)
l_sh = add_bone("LeftShoulder", (-0.05, 0, 1.44), (-0.16, 0, 1.44), upper_chest, False)
l_ua = add_bone("LeftUpperArm", (-0.18, 0, 1.44), (-0.44, 0, 1.44), l_sh, True)
l_la = add_bone("LeftLowerArm", (-0.44, 0, 1.44), (-0.68, 0, 1.44), l_ua, True)
l_hd = add_bone("LeftHand", (-0.68, 0, 1.44), (-0.80, 0, 1.44), l_la, True)

# Right Arm (+X in Blender -> +X in Unity)
r_sh = add_bone("RightShoulder", (0.05, 0, 1.44), (0.16, 0, 1.44), upper_chest, False)
r_ua = add_bone("RightUpperArm", (0.18, 0, 1.44), (0.44, 0, 1.44), r_sh, True)
r_la = add_bone("RightLowerArm", (0.44, 0, 1.44), (0.68, 0, 1.44), r_ua, True)
r_hd = add_bone("RightHand", (0.68, 0, 1.44), (0.80, 0, 1.44), r_la, True)

# Left Leg (-X in Blender -> -X in Unity, Toes -Y -> +Z Front in Unity)
l_ul = add_bone("LeftUpperLeg", (-0.10, 0, 0.92), (-0.10, 0, 0.50), hips, False)
l_ll = add_bone("LeftLowerLeg", (-0.10, 0, 0.50), (-0.10, 0, 0.08), l_ul, True)
l_ft = add_bone("LeftFoot", (-0.10, 0, 0.08), (-0.10, -0.14, 0.02), l_ll, True)
l_to = add_bone("LeftToes", (-0.10, -0.14, 0.02), (-0.10, -0.22, 0.02), l_ft, True)

# Right Leg (+X in Blender -> +X in Unity, Toes -Y -> +Z Front in Unity)
r_ul = add_bone("RightUpperLeg", (0.10, 0, 0.92), (0.10, 0, 0.50), hips, False)
r_ll = add_bone("RightLowerLeg", (0.10, 0, 0.50), (0.10, 0, 0.08), r_ul, True)
r_ft = add_bone("RightFoot", (0.10, 0, 0.08), (0.10, -0.14, 0.02), r_ll, True)
r_to = add_bone("RightToes", (0.10, -0.14, 0.02), (0.10, -0.22, 0.02), r_ft, True)

# 6 Socket bones
add_bone("Socket_Head", (0, 0, 1.72), (0, -0.08, 1.72), head, False)
add_bone("Socket_Back", (0, 0.14, 1.36), (0, 0.24, 1.36), chest, False)
add_bone("Socket_HandLeft", (-0.74, 0, 1.44), (-0.74, -0.08, 1.44), l_hd, False)
add_bone("Socket_HandRight", (0.74, 0, 1.44), (0.74, -0.08, 1.44), r_hd, False)
add_bone("Socket_HipLeft", (-0.16, 0, 0.94), (-0.24, 0, 0.94), hips, False)
add_bone("Socket_HipRight", (0.16, 0, 0.94), (0.24, 0, 0.94), hips, False)

bpy.ops.object.mode_set(mode='OBJECT')

# Create materials
def make_mat(name, color, metallic=0.1, roughness=0.45, emission=None):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = (*color, 1.0)
        bsdf.inputs["Metallic"].default_value = metallic
        bsdf.inputs["Roughness"].default_value = roughness
        if emission:
            bsdf.inputs["Emission Color"].default_value = (*emission, 1.0)
            bsdf.inputs["Emission Strength"].default_value = 2.5
    return m

mat_body = make_mat("MageArmorMat", (0.14, 0.16, 0.24), metallic=0.25, roughness=0.4)
mat_trim = make_mat("MageGoldMat", (0.82, 0.66, 0.28), metallic=0.7, roughness=0.3)
mat_visor = make_mat("MageArcaneMat", (0.25, 0.78, 1.0), metallic=0.0, roughness=0.2, emission=(0.25, 0.78, 1.0))

# Build clean articulated body parts and bind each to its bone
parts = []

def add_part(name, loc, scale, bone_name, mat, primitive='cube', rot=(0,0,0)):
    if primitive == 'cube':
        bpy.ops.mesh.primitive_cube_add(size=1.0, location=loc, rotation=rot)
    elif primitive == 'ico':
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=0.5, location=loc, rotation=rot)
    elif primitive == 'cyl':
        bpy.ops.mesh.primitive_cylinder_add(vertices=12, radius=0.5, depth=1.0, location=loc, rotation=rot)
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = scale
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    obj.data.materials.append(mat)
    vg = obj.vertex_groups.new(name=bone_name)
    vg.add(range(len(obj.data.vertices)), 1.0, 'REPLACE')
    parts.append(obj)
    return obj

# Torso & Pelvis
add_part("Pelvis", (0, 0, 0.96), (0.28, 0.18, 0.14), "Hips", mat_body)
add_part("Waist", (0, 0, 1.12), (0.24, 0.16, 0.18), "Spine", mat_body)
add_part("Torso", (0, 0, 1.32), (0.34, 0.22, 0.24), "Chest", mat_body)
add_part("Collar", (0, 0, 1.46), (0.36, 0.22, 0.10), "UpperChest", mat_trim)
add_part("CapeBack", (0, 0.14, 1.26), (0.28, 0.04, 0.36), "Chest", mat_trim, rot=(0.12, 0, 0))

# Head + Visor (facing -Y in Blender -> +Z in Unity)
add_part("HeadMesh", (0, 0, 1.68), (0.20, 0.22, 0.22), "Head", mat_body, 'ico')
add_part("VisorMesh", (0, -0.095, 1.69), (0.14, 0.04, 0.05), "Head", mat_visor)

# Left Arm (-X)
add_part("L_ShoulderPad", (-0.21, 0, 1.47), (0.13, 0.14, 0.11), "LeftUpperArm", mat_trim)
add_part("L_UpperArm", (-0.31, 0, 1.44), (0.24, 0.09, 0.09), "LeftUpperArm", mat_body)
add_part("L_LowerArm", (-0.56, 0, 1.44), (0.22, 0.08, 0.08), "LeftLowerArm", mat_body)
add_part("L_Hand", (-0.74, 0, 1.44), (0.12, 0.07, 0.05), "LeftHand", mat_trim)

# Right Arm (+X)
add_part("R_ShoulderPad", (0.21, 0, 1.47), (0.13, 0.14, 0.11), "RightUpperArm", mat_trim)
add_part("R_UpperArm", (0.31, 0, 1.44), (0.24, 0.09, 0.09), "RightUpperArm", mat_body)
add_part("R_LowerArm", (0.56, 0, 1.44), (0.22, 0.08, 0.08), "RightLowerArm", mat_body)
add_part("R_Hand", (0.74, 0, 1.44), (0.12, 0.07, 0.05), "RightHand", mat_trim)

# Left Leg (-X, Boot -Y -> +Z Front in Unity)
add_part("L_Thigh", (-0.10, 0, 0.71), (0.12, 0.13, 0.38), "LeftUpperLeg", mat_body)
add_part("L_Shin", (-0.10, 0, 0.29), (0.10, 0.11, 0.38), "LeftLowerLeg", mat_body)
add_part("L_Boot", (-0.10, -0.05, 0.05), (0.11, 0.22, 0.09), "LeftFoot", mat_trim)

# Right Leg (+X, Boot -Y -> +Z Front in Unity)
add_part("R_Thigh", (0.10, 0, 0.71), (0.12, 0.13, 0.38), "RightUpperLeg", mat_body)
add_part("R_Shin", (0.10, 0, 0.29), (0.10, 0.11, 0.38), "RightLowerLeg", mat_body)
add_part("R_Boot", (0.10, -0.05, 0.05), (0.11, 0.22, 0.09), "RightFoot", mat_trim)

# Join all parts into one mesh
bpy.ops.object.select_all(action='DESELECT')
for p in parts:
    p.select_set(True)
bpy.context.view_layer.objects.active = parts[0]
bpy.ops.object.join()
body_mesh = bpy.context.active_object
body_mesh.name = "PlayerHumanoidMesh"

# Parent mesh to armature with Armature modifier
body_mesh.parent = arm_obj
mod = body_mesh.modifiers.new(name="Armature", type='ARMATURE')
mod.object = arm_obj

# ---------------------------------------------------------------------------
# Procedural Keyframe Animations (native +Z forward in Unity, zero Godot deps)
# ---------------------------------------------------------------------------
import math

bpy.context.view_layer.objects.active = arm_obj
bpy.ops.object.mode_set(mode='POSE')

for pb in arm_obj.pose.bones:
    pb.rotation_mode = 'XYZ'

def reset_pose():
    for pb in arm_obj.pose.bones:
        pb.location = (0.0, 0.0, 0.0)
        pb.rotation_euler = (0.0, 0.0, 0.0)

def key_pose(frame, poses):
    reset_pose()
    for bname, vals in poses.items():
        pb = arm_obj.pose.bones.get(bname)
        if not pb:
            continue
        if isinstance(vals, dict):
            if "loc" in vals:
                pb.location = vals["loc"]
            if "rot" in vals:
                pb.rotation_euler = tuple(math.radians(a) for a in vals["rot"])
        else:
            pb.rotation_euler = tuple(math.radians(a) for a in vals)
    for pb in arm_obj.pose.bones:
        pb.keyframe_insert(data_path="rotation_euler", frame=frame)
        pb.keyframe_insert(data_path="location", frame=frame)

def make_action(name, frame_end, key_fn):
    act = bpy.data.actions.new(name=name)
    arm_obj.animation_data_create()
    arm_obj.animation_data.action = act
    for f, poses in key_fn():
        key_pose(f, poses)
    act.use_fake_user = True
    # Push onto NLA track so FBX exporter exports every action cleanly
    track = arm_obj.animation_data.nla_tracks.new()
    track.name = name
    strip = track.strips.new(name, 1, act)
    strip.action_frame_start = 1
    strip.action_frame_end = frame_end
    arm_obj.animation_data.action = None
    return act

# 1. Idle (relaxed combat stance, arms down slightly)
def anim_idle():
    base = {
        "LeftUpperArm": (0, 0, -68), "LeftLowerArm": (12, 0, 0),
        "RightUpperArm": (0, 0, 68), "RightLowerArm": (12, 0, 0),
    }
    yield 1, {**base, "Spine": (2, 0, 0)}
    yield 20, {**base, "Spine": (5, 0, 0), "Hips": {"loc": (0, 0, -0.02)}}
    yield 40, {**base, "Spine": (2, 0, 0)}

# 2. Walk (forward -Y Blender = +Z Unity)
def anim_walk():
    arms = {"LeftLowerArm": (18, 0, 0), "RightLowerArm": (18, 0, 0)}
    yield 1, {**arms, "Spine": (6, 0, 0), "LeftUpperLeg": (24, 0, 0), "LeftLowerLeg": (-18, 0, 0), "RightUpperLeg": (-20, 0, 0), "RightLowerLeg": (-12, 0, 0), "LeftUpperArm": (-18, 0, -68), "RightUpperArm": (18, 0, 68)}
    yield 10, {**arms, "Spine": (6, 0, 0), "Hips": {"loc": (0, 0, 0.03)}, "LeftUpperLeg": (0, 0, 0), "LeftLowerLeg": (-6, 0, 0), "RightUpperLeg": (0, 0, 0), "RightLowerLeg": (-32, 0, 0), "LeftUpperArm": (0, 0, -68), "RightUpperArm": (0, 0, 68)}
    yield 20, {**arms, "Spine": (6, 0, 0), "LeftUpperLeg": (-20, 0, 0), "LeftLowerLeg": (-12, 0, 0), "RightUpperLeg": (24, 0, 0), "RightLowerLeg": (-18, 0, 0), "LeftUpperArm": (18, 0, -68), "RightUpperArm": (-18, 0, 68)}
    yield 30, {**arms, "Spine": (6, 0, 0), "Hips": {"loc": (0, 0, 0.03)}, "LeftUpperLeg": (0, 0, 0), "LeftLowerLeg": (-32, 0, 0), "RightUpperLeg": (0, 0, 0), "RightLowerLeg": (-6, 0, 0), "LeftUpperArm": (0, 0, -68), "RightUpperArm": (0, 0, 68)}
    yield 40, {**arms, "Spine": (6, 0, 0), "LeftUpperLeg": (24, 0, 0), "LeftLowerLeg": (-18, 0, 0), "RightUpperLeg": (-20, 0, 0), "RightLowerLeg": (-12, 0, 0), "LeftUpperArm": (-18, 0, -68), "RightUpperArm": (18, 0, 68)}

# 3. Run (athletic forward lean)
def anim_run():
    arms = {"LeftLowerArm": (48, 0, 0), "RightLowerArm": (48, 0, 0)}
    yield 1, {**arms, "Spine": (18, 0, 0), "LeftUpperLeg": (45, 0, 0), "LeftLowerLeg": (-35, 0, 0), "RightUpperLeg": (-38, 0, 0), "RightLowerLeg": (-25, 0, 0), "LeftUpperArm": (-38, 0, -66), "RightUpperArm": (38, 0, 66)}
    yield 7, {**arms, "Spine": (18, 0, 0), "Hips": {"loc": (0, 0, 0.06)}, "LeftUpperLeg": (8, 0, 0), "LeftLowerLeg": (-15, 0, 0), "RightUpperLeg": (12, 0, 0), "RightLowerLeg": (-65, 0, 0), "LeftUpperArm": (0, 0, -66), "RightUpperArm": (0, 0, 66)}
    yield 14, {**arms, "Spine": (18, 0, 0), "LeftUpperLeg": (-38, 0, 0), "LeftLowerLeg": (-25, 0, 0), "RightUpperLeg": (45, 0, 0), "RightLowerLeg": (-35, 0, 0), "LeftUpperArm": (38, 0, -66), "RightUpperArm": (-38, 0, 66)}
    yield 21, {**arms, "Spine": (18, 0, 0), "Hips": {"loc": (0, 0, 0.06)}, "LeftUpperLeg": (12, 0, 0), "LeftLowerLeg": (-65, 0, 0), "RightUpperLeg": (8, 0, 0), "RightLowerLeg": (-15, 0, 0), "LeftUpperArm": (0, 0, -66), "RightUpperArm": (0, 0, 66)}
    yield 28, {**arms, "Spine": (18, 0, 0), "LeftUpperLeg": (45, 0, 0), "LeftLowerLeg": (-35, 0, 0), "RightUpperLeg": (-38, 0, 0), "RightLowerLeg": (-25, 0, 0), "LeftUpperArm": (-38, 0, -66), "RightUpperArm": (38, 0, 66)}

# 4. JumpStart / JumpAir / Fall / JumpLand
def anim_jump():
    yield 1, {"Spine": (10, 0, 0), "LeftUpperArm": (25, 0, -45), "RightUpperArm": (25, 0, 45), "LeftUpperLeg": (35, 0, 0), "LeftLowerLeg": (-55, 0, 0), "RightUpperLeg": (10, 0, 0), "RightLowerLeg": (-25, 0, 0)}
    yield 15, {"Spine": (10, 0, 0), "LeftUpperArm": (25, 0, -45), "RightUpperArm": (25, 0, 45), "LeftUpperLeg": (35, 0, 0), "LeftLowerLeg": (-55, 0, 0), "RightUpperLeg": (10, 0, 0), "RightLowerLeg": (-25, 0, 0)}

def anim_fall():
    yield 1, {"Spine": (8, 0, 0), "LeftUpperArm": (15, 0, -35), "RightUpperArm": (15, 0, 35), "LeftUpperLeg": (22, 0, 0), "LeftLowerLeg": (-35, 0, 0), "RightUpperLeg": (-10, 0, 0), "RightLowerLeg": (-20, 0, 0)}
    yield 20, {"Spine": (10, 0, 0), "LeftUpperArm": (20, 0, -32), "RightUpperArm": (20, 0, 32), "LeftUpperLeg": (24, 0, 0), "LeftLowerLeg": (-38, 0, 0), "RightUpperLeg": (-8, 0, 0), "RightLowerLeg": (-22, 0, 0)}

# 5. Roll
def anim_roll():
    yield 1, {"Hips": {"loc": (0, 0, -0.35), "rot": (45, 0, 0)}, "Spine": (35, 0, 0), "LeftUpperLeg": (75, 0, 0), "LeftLowerLeg": (-95, 0, 0), "RightUpperLeg": (75, 0, 0), "RightLowerLeg": (-95, 0, 0), "LeftUpperArm": (40, 0, -55), "RightUpperArm": (40, 0, 55)}
    yield 10, {"Hips": {"loc": (0, 0, -0.35), "rot": (180, 0, 0)}, "Spine": (40, 0, 0), "LeftUpperLeg": (85, 0, 0), "LeftLowerLeg": (-105, 0, 0), "RightUpperLeg": (85, 0, 0), "RightLowerLeg": (-105, 0, 0), "LeftUpperArm": (40, 0, -55), "RightUpperArm": (40, 0, 55)}
    yield 20, {"Hips": {"loc": (0, 0, -0.25), "rot": (350, 0, 0)}, "Spine": (20, 0, 0), "LeftUpperLeg": (45, 0, 0), "LeftLowerLeg": (-65, 0, 0), "RightUpperLeg": (45, 0, 0), "RightLowerLeg": (-65, 0, 0), "LeftUpperArm": (15, 0, -60), "RightUpperArm": (15, 0, 60)}

# 6. CrouchIdle & CrouchWalk
def anim_crouch_idle():
    yield 1, {"Hips": {"loc": (0, 0, -0.32)}, "Spine": (18, 0, 0), "LeftUpperLeg": (55, 0, 0), "LeftLowerLeg": (-85, 0, 0), "RightUpperLeg": (45, 0, 0), "RightLowerLeg": (-75, 0, 0), "LeftUpperArm": (10, 0, -60), "RightUpperArm": (10, 0, 60)}
    yield 20, {"Hips": {"loc": (0, 0, -0.34)}, "Spine": (20, 0, 0), "LeftUpperLeg": (55, 0, 0), "LeftLowerLeg": (-85, 0, 0), "RightUpperLeg": (45, 0, 0), "RightLowerLeg": (-75, 0, 0), "LeftUpperArm": (10, 0, -60), "RightUpperArm": (10, 0, 60)}

# 7. FlyHover (Frieren-style poised aerial hover)
def anim_fly_hover():
    base = {
        "LeftUpperArm": (12, 0, -52), "LeftLowerArm": (22, 0, 0),
        "RightUpperArm": (12, 0, 52), "RightLowerArm": (22, 0, 0),
        "LeftUpperLeg": (18, 0, 0), "LeftLowerLeg": (-32, 0, 0),
        "RightUpperLeg": (-6, 0, 0), "RightLowerLeg": (-14, 0, 0),
    }
    yield 1, {**base, "Spine": (8, 0, 0), "Hips": {"loc": (0, 0, 0.02)}}
    yield 20, {**base, "Spine": (10, 0, 0), "Hips": {"loc": (0, 0, -0.04)}}
    yield 40, {**base, "Spine": (8, 0, 0), "Hips": {"loc": (0, 0, 0.02)}}

# 8. FlyBoost (Aerodynamic high-speed flight pose: body pitched forward, arms swept back, legs trailing)
def anim_fly_boost():
    pose = {
        "Hips": {"rot": (42, 0, 0)},
        "Spine": (16, 0, 0), "Chest": (8, 0, 0), "Head": (-28, 0, 0),
        "LeftUpperArm": (-38, 0, -62), "LeftLowerArm": (10, 0, 0),
        "RightUpperArm": (-38, 0, 62), "RightLowerArm": (10, 0, 0),
        "LeftUpperLeg": (-14, 0, 0), "LeftLowerLeg": (-18, 0, 0),
        "RightUpperLeg": (-22, 0, 0), "RightLowerLeg": (-28, 0, 0),
    }
    yield 1, pose
    yield 15, {**pose, "Spine": (18, 0, 0)}
    yield 30, pose

# 9. AirDash (Explosive Q snap-dash)
def anim_air_dash():
    pose = {
        "Hips": {"rot": (52, 0, 0)},
        "Spine": (20, 0, 0), "Head": (-34, 0, 0),
        "LeftUpperArm": (-48, 0, -68), "RightUpperArm": (-48, 0, 68),
        "LeftUpperLeg": (-18, 0, 0), "LeftLowerLeg": (-22, 0, 0),
        "RightUpperLeg": (16, 0, 0), "RightLowerLeg": (-45, 0, 0),
    }
    yield 1, pose
    yield 12, pose

make_action("Idle", 40, anim_idle)
make_action("Walk", 40, anim_walk)
make_action("Run", 28, anim_run)
make_action("JumpStart", 15, anim_jump)
make_action("JumpAir", 15, anim_jump)
make_action("Fall", 20, anim_fall)
make_action("JumpLand", 15, anim_jump)
make_action("Roll", 20, anim_roll)
make_action("CrouchIdle", 20, anim_crouch_idle)
make_action("CrouchWalk", 20, anim_crouch_idle)
make_action("GetUpFront", 20, anim_crouch_idle)
make_action("GetUpBack", 20, anim_crouch_idle)
make_action("FlyHover", 40, anim_fly_hover)
make_action("FlyBoost", 30, anim_fly_boost)
make_action("AirDash", 12, anim_air_dash)

bpy.ops.object.mode_set(mode='OBJECT')

# Export FBX
out_path = r"D:\nham\gugugaga\redliner-unity\Assets\_Project\Art\Characters\player_humanoid.fbx"
bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.fbx(
    filepath=out_path,
    use_selection=True,
    object_types={'ARMATURE', 'MESH'},
    use_mesh_modifiers=True,
    add_leaf_bones=False,
    primary_bone_axis='Y',
    secondary_bone_axis='X',
    armature_nodetype='NULL',
    bake_anim=True,
    bake_anim_use_all_actions=True,
    bake_anim_use_nla_strips=True,
    apply_scale_options='FBX_SCALE_ALL',
    axis_forward='-Z',
    axis_up='Y',
)
print("Exported:", out_path)
