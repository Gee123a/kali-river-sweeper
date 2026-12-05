"""SK_PlayerArms: first-person arms (hand, wrist, forearm, elbow, upper arm) that hold the tool on ToolHolder.

Rig `PlayerArmsRig` (pre-rotated +90 deg X like Anim_PlayerToolSwing, so every rest frame is identity in
Unity) placed at the camera's ToolSocket:
    PlayerArmsRig > ToolHolder > R_Hand, L_Hand   hands, fixed on the tool grip (right hand at the grip, left hand
                                                  0.42 m up the shaft); same ToolHolder keys as Anim_PlayerToolSwing
                    R_Arm > R_Forearm             upper arm, elbow, forearm: two-bone IK solved on every frame from a
                    L_Arm > L_Forearm             shoulder point beside the camera, so the elbow bends and the wrist
                                                  stays on the hand. L_Arm must stay a direct child of the rig root:
                                                  KaliPlayerController scales it to hide the left arm.
Takes: Idle_Hold (2 s loop) + every take in tool_swing.KEYS.
"""
import math

import bpy  # noqa: F401
from mathutils import Matrix, Vector

from . import rigging_common as rc
from . import tool_swing as T

NAME = "SK_PlayerArms"
RIG_NAME = "PlayerArmsRig"
FBX_PATH = rc.FBX_DIR + "/SK_PlayerArms.fbx"
BLEND_PATH = "blender/SK_PlayerArms.blend"
PALETTE_PNG = rc.TEX_DIR + "/T_PlayerArms_Palette.png"
MATERIAL = "M_PlayerArms_Palette"
TRI_BUDGET = (800, 2400)
PALETTE = rc.Palette([
    ("skin", "#C98B5F"), ("skin_dark", "#A86F49"), ("nail", "#E2B08A"), ("sleeve", "#F97316"),
    ("sleeve_dark", "#C2410C"), ("cuff", "#FDBA74"),
])
IDLE_FRAMES = 60
TAKES = {"Idle_Hold": IDLE_FRAMES, **T.TAKES}
LEFT_ON_SHAFT = 0.42                     # metres up the tool shaft from the grip
# Shoulder points in camera space (Unity metres); the shoulder slides along the upper arm to keep its length.
SHOULDER_IN_CAMERA = {"R": (0.30, -0.55, 0.10), "L": (-0.30, -0.55, 0.10)}   # low, so the elbows stay under the hands
UPPER_LEN, FORE_LEN = 0.30, 0.27
WRIST_U, WRIST_W = 0.026, -0.080         # wrist point in the hand frame
# The right hand's pose is copied from a photo taken from the eyes (JC holding a spoon pointing forward-up, 5 Dec),
# in camera axes (x right, y up, z forward): the handle direction, the back of the hand (faces outward-right, toward
# the eye a little) and the forearm (elbow -> wrist, coming in from the bottom-right). The whole set is turned so the
# handle matches the tool in the game; the left hand mirrors x. Power grip: the shaft lies OBLIQUELY across the palm,
# GRIP_OBLIQUE deg from the knuckle row (index base to hypothenar), fingers flexed round it, thumb opposed over it.
PHOTO_SHAFT = (-0.20, 0.80, 0.55)
PHOTO_BACK = (0.80, 0.10, -0.60)
# Solved 5 Dec by a search over these values against the anatomy checks (wrist ext 10-40, ulnar <= 25, elbow 20-120
# deg and pointing down, thumb on top): back-of-hand roll about the shaft from the photo pose, oblique angle, which
# way the shaft runs, wrist extension and deviation (+ radial, - ulnar).
GRIP = {"R": {"roll": 165, "oblique": 20, "sign": 1, "ext": 25, "dev": 10},
        "L": {"roll": -150, "oblique": 20, "sign": -1, "ext": 25, "dev": 0}}
# Anatomical ranges (deg) checked by the QA: wrist extension 70 / flexion 80 / radial 25 / ulnar 40; elbow 0..145.
WRIST_LIMITS = {"ext": 70.0, "flex": 80.0, "radial": 25.0, "ulnar": 40.0}


def knuckle_dir(side, thumb_side, back):
    """Hand rule in Blender's right-handed world: for a RIGHT hand back = knuckles x thumb_side, so
    knuckles = thumb_side x back; a LEFT hand is the mirror. thumb_side = the index/thumb edge of the fist."""
    return thumb_side.cross(back) if side == "R" else back.cross(thumb_side)


# self-test on the textbook pose (x right, y forward, z up): palm down, fingers forward -> the right thumb points
# LEFT and the left thumb points RIGHT. If this ever fails the hands come out mirrored.
assert (knuckle_dir("R", Vector((-1, 0, 0)), Vector((0, 0, 1))) - Vector((0, 1, 0))).length < 1e-9
assert (knuckle_dir("L", Vector((1, 0, 0)), Vector((0, 0, 1))) - Vector((0, 1, 0))).length < 1e-9
X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))
IDLE_KEYS = [(0, (0, 0, 0), (0, 0, 0)), (30, (0.004, 0.010, 0.0), (-2.0, 1.0, 1.0)), (60, (0, 0, 0), (0, 0, 0))]


def _holder_world(pos, euler):
    return T.unity_bone_world(pos, euler)            # rig root = identity in Unity, at the socket


def _tool_frame():
    """Rest tool frame (Blender world): grip at origin, shaft along its +Z column."""
    return T.tool_world(_holder_world((0, 0, 0), (0, 0, 0)))


def _cam(v):
    """Camera-space Unity point -> Blender world (rig root = the socket)."""
    return rc.unity_to_blender_vec(tuple(v[i] - T.SOCKET_IN_CAMERA[i] for i in range(3)))


def _photo(side, v):
    """Photo-measured camera-space direction -> Blender; the left hand mirrors x."""
    x, y, z = v
    return rc.unity_to_blender_vec((x if side == "R" else -x, y, z)).normalized()


def _hand_frame(side, grip_z):
    """(origin, across, back, wdir, forearm) at rest. across = knuckle row (thumb/index end first), back = back of
    the hand, wdir = wrist -> knuckles (hand rule), forearm = elbow -> wrist direction (wrist bent within limits)."""
    g = GRIP[side]
    tool = _tool_frame()
    shaft = (tool.to_3x3() @ Z).normalized()
    origin = tool.translation + shaft * grip_z
    turn = _photo(side, PHOTO_SHAFT).rotation_difference(shaft)
    b0 = turn @ _photo(side, PHOTO_BACK)
    back = (Matrix.Rotation(math.radians(g["roll"]), 3, shaft) @ (b0 - shaft * b0.dot(shaft))).normalized()
    across = (Matrix.Rotation(math.radians(g["sign"] * g["oblique"]), 3, back) @ shaft).normalized()
    w = knuckle_dir(side, across, back)
    f = Matrix.Rotation(math.radians(g["ext"]), 3, across) @ w          # wrist extension: hand bent toward its back
    if f.dot(back) > 0:
        f = Matrix.Rotation(math.radians(-g["ext"]), 3, across) @ w
    f = (Matrix.Rotation(math.radians(g["dev"]), 3, back) @ f).normalized()
    return origin, across, back, w, f


def arm_joints(side, wrist, forearm):
    """(shoulder, elbow): the forearm continues the hand's own direction, the upper arm reaches back toward the
    shoulder point beside the camera (the shoulder slides so the upper arm keeps its length)."""
    el = wrist - forearm.normalized() * FORE_LEN
    sh_point = _cam(SHOULDER_IN_CAMERA[side])
    return el + (sh_point - el).normalized() * UPPER_LEN, el


def wrist_angles(side, across, back, wdir, forearm):
    """(extension, radial deviation) in degrees of the hand relative to the forearm (elbow -> wrist).
    Negative extension = flexion, negative radial = ulnar."""
    f = forearm.normalized()
    ext = math.degrees(math.atan2(-f.dot(back), f.dot(wdir)))
    rad = math.degrees(math.atan2(-f.dot(across), f.dot(wdir)))
    return ext, rad


def _hand_geom(mb, side, grip_z, bone):
    """Low-poly hand modelled open (palm splitting into four boxy fingers, thumb out of the thenar pad) and posed
    into a grip round the shaft."""
    origin, across, back, wdir, _forearm = _hand_frame(side, grip_z)
    shaft = (_tool_frame().to_3x3() @ Z).normalized()
    slope = shaft.dot(wdir) / shaft.dot(across)        # the shaft runs obliquely across the palm
    W = {bone: 1.0}

    def P(s, u, w):                     # s = toward the index finger, u = back of the hand, w = knuckle direction
        return origin + across * s + back * u + wdir * w

    def on_shaft(s, u, w):              # same, but w measured from where the shaft crosses this finger's line
        return P(s, u, w + s * slope)

    def box_chain(pts, half_w, half_t, width_dir):
        """Chamfered box (8 verts) per bone; a narrow loop on each side of every joint makes the knuckle crease."""
        rings = []
        for k in range(len(pts) - 1):
            d = (pts[k + 1] - pts[k]).normalized()
            e1 = (width_dir - d * width_dir.dot(d)).normalized()
            e2 = d.cross(e1)
            for j, inset in ((k, 0.12 if k else 0.0), (k + 1, 0.12 if k + 2 < len(pts) else 0.0)):
                c = pts[j].lerp(pts[k + 1 if j == k else k], inset)
                rings.append(rc.ring(c, d, e1, half_w[j], e2, half_t[j], 8, 4.0, math.pi / 8))
        # blunt fingertip: one smaller ring just past the end
        tip_dir = (pts[-1] - pts[-2]).normalized()
        e1 = (width_dir - tip_dir * width_dir.dot(tip_dir)).normalized()
        rings.append(rc.ring(pts[-1] + tip_dir * half_t[-1] * 0.6, tip_dir, e1, half_w[-1] * 0.7, tip_dir.cross(e1),
                             half_t[-1] * 0.6, 8, 4.0, math.pi / 8))
        mb.loft(rings, [W] * len(rings), ["skin"] * (len(rings) - 2) + ["nail"], cap0="skin", cap1="nail")

    # palm: wrist -> knuckle row; the thenar side (+s) swells toward the thumb
    palm = [  # (w, centre s, half width, half thickness, centre u)
        (-0.084, 0.000, 0.026, 0.019, 0.026), (-0.062, 0.003, 0.034, 0.020, 0.026), (-0.036, 0.004, 0.042, 0.019, 0.026),
        (-0.008, 0.001, 0.043, 0.016, 0.027), (0.016, 0.000, 0.0425, 0.0135, 0.027),
    ]
    rings = [rc.ring(P(cs, cu, w), wdir, across, hw, back, ht, 12, 3.4) for w, cs, hw, ht, cu in palm]
    mb.loft(rings, [W] * len(palm), ["skin"] * (len(palm) - 1), cap0="skin", cap1="skin")
    # fingers: widths fill the knuckle row so the palm splits into them; bones 0.46 : 0.29 : 0.25 of the length
    for s, kw, L, hw, bends in ((0.0318, 0.012, 0.074, 0.0100, (46, 84, 46)), (0.0108, 0.016, 0.082, 0.0102, (48, 86, 48)),
                                (-0.0104, 0.014, 0.077, 0.0098, (50, 88, 50)), (-0.0310, 0.007, 0.062, 0.0090, (54, 90, 52))):
        pts, ang = [on_shaft(s, 0.027, kw - 0.012), on_shaft(s, 0.027, kw)], 0.0
        for length, bend in zip((0.46 * L, 0.29 * L, 0.25 * L), bends):
            ang += math.radians(bend)
            pts.append(pts[-1] + (wdir * math.cos(ang) - back * math.sin(ang)) * length)
        box_chain(pts, [hw, hw, hw * 0.97, hw * 0.90, hw * 0.80], [0.0125, 0.0152, 0.0108, 0.0092, 0.0075], across)
    # thumb: metacarpal starts inside the thenar pad, bends round the front of the shaft over the index finger
    box_chain([P(0.004, 0.026, -0.060), P(0.037, 0.006, -0.036), on_shaft(0.045, -0.021, -0.017), on_shaft(0.031, -0.039, 0.009)],
              [0.0200, 0.0150, 0.0120, 0.0098], [0.0175, 0.0125, 0.0102, 0.0082], wdir)
    return P(0.0, WRIST_U, WRIST_W), across


def _arm_geom(mb, side, wrist, hand, across, forearm):
    """Forearm (flat wrist, swelling toward the elbow), elbow, upper arm in a rolled sleeve running off screen."""
    sh, el = arm_joints(side, wrist, forearm)
    fore, upper = f"{side}_Forearm", f"{side}_Arm"
    f, u = (el - wrist).normalized(), (sh - el).normalized()

    def ring(c, axis, r1, r2):
        e1 = (across - axis * across.dot(axis)).normalized()
        return rc.ring(c, axis, e1, r1, axis.cross(e1), r2, 12, 2.4)

    rows = [  # (centre, axis, half sizes, colour of the band that follows, weights)
        (wrist - f * 0.006, f, 0.0265, 0.0190, "skin", {hand: 1.0}),
        (wrist + f * 0.018, f, 0.0260, 0.0190, "skin", {hand: 0.5, fore: 0.5}),
        (wrist + f * 0.045, f, 0.0275, 0.0215, "skin", {fore: 1.0}),
        (wrist + f * 0.120, f, 0.0360, 0.0310, "skin", {fore: 1.0}),
        (wrist + f * 0.190, f, 0.0400, 0.0360, "skin", {fore: 1.0}),
        (el - f * 0.035, f, 0.0385, 0.0365, "skin", {fore: 0.85, upper: 0.15}),
        (el - f * 0.014, (f * 2 + u).normalized(), 0.0405, 0.0390, "skin", {fore: 0.65, upper: 0.35}),
        (el, (f + u).normalized(), 0.0420, 0.0405, "skin", {fore: 0.5, upper: 0.5}),        # rounded elbow
        (el + u * 0.014, (u * 2 + f).normalized(), 0.0415, 0.0400, "skin", {fore: 0.35, upper: 0.65}),
        (el + u * 0.040, u, 0.0420, 0.0400, "skin", {fore: 0.15, upper: 0.85}),
        (el + u * 0.110, u, 0.0440, 0.0420, "cuff", {upper: 1.0}),            # bare elbow and biceps, then the sleeve
        (el + u * 0.112, u, 0.0470, 0.0450, "sleeve", {upper: 1.0}),
        (el + u * 0.135, u, 0.0480, 0.0460, "sleeve_dark", {upper: 1.0}),
        (el + u * 0.140, u, 0.0470, 0.0450, "sleeve", {upper: 1.0}),
        (sh, u, 0.0500, 0.0480, "sleeve", {upper: 1.0}),
        (sh + u * 0.45, u, 0.0520, 0.0500, None, {upper: 1.0}),
    ]
    mb.loft([ring(c, ax, r1, r2) for c, ax, r1, r2, _c, _w in rows], [r[5] for r in rows], [r[4] for r in rows[:-1]],
            cap0="skin", cap1="sleeve_dark")
    return sh, el


def _bones_world():
    """Rest bones in world space: (name, head, tail, parent)."""
    tool = _tool_frame()
    shaft = tool.to_3x3() @ Z
    out = [("ToolHolder", Vector((0, 0, 0)), Vector((0, 0, 0.15)), None)]
    for side, gz in (("R", 0.0), ("L", LEFT_ON_SHAFT)):
        grip = tool.translation + shaft * gz
        out.append((f"{side}_Hand", grip, grip + shaft * 0.08, "ToolHolder"))
    return out


def build(material):
    """Rig + skinned mesh at rest. Returns (rig, mesh)."""
    rig_inv = T.RIG_MATRIX.inverted()
    mb = rc.MeshBuilder(PALETTE)
    joints = {}
    for side, gz in (("R", 0.0), ("L", LEFT_ON_SHAFT)):
        wrist, across = _hand_geom(mb, side, gz, f"{side}_Hand")
        joints[side] = (*_arm_geom(mb, side, wrist, f"{side}_Hand", across, _hand_frame(side, gz)[4]), wrist)
    bones = [(n, rig_inv @ h, rig_inv @ t, p, True) for n, h, t, p in _bones_world()]
    for side, (sh, el, wrist) in joints.items():
        bones.append((f"{side}_Arm", rig_inv @ sh, rig_inv @ el, None, True))
        bones.append((f"{side}_Forearm", rig_inv @ el, rig_inv @ wrist, f"{side}_Arm", True))
    rig = rc.build_armature(RIG_NAME, bones, matrix_world=T.RIG_MATRIX)
    mesh = mb.build(NAME, material, [b[0] for b in bones])
    mesh.parent = rig
    mesh.matrix_parent_inverse = rig.matrix_world.inverted()
    mod = mesh.modifiers.new("Armature", "ARMATURE")
    mod.object = rig
    return rig, mesh


def _aimed(rest, head, tail):
    """Rest matrix turned by the shortest arc so its +Y runs head -> tail, placed at head."""
    r3 = rest.to_3x3()
    m = (r3.col[1].rotation_difference(tail - head).to_matrix() @ r3).to_4x4()
    m.translation = head
    return m


def pose_at(rig, keys, f):
    """ToolHolder from Unity-space keys; hands ride on it; each arm solved by two-bone IK to the moved wrist."""
    v = rc.hermite_keys([(t, tuple(p) + tuple(e)) for t, p, e in keys], f)
    hw = _holder_world(v[:3], v[3:])
    world, arm_inv, bones = rig.matrix_world, rig.matrix_world.inverted(), rig.data.bones
    basis = bones["ToolHolder"].matrix_local.inverted() @ (arm_inv @ hw)
    out = {"ToolHolder": (basis.to_quaternion(), basis.translation.copy())}
    delta = hw @ _holder_world((0, 0, 0), (0, 0, 0)).inverted()
    for side in ("R", "L"):
        out[f"{side}_Hand"] = ((1, 0, 0, 0), None)           # fixed on the holder
        ub, fb = bones[f"{side}_Arm"], bones[f"{side}_Forearm"]
        wrist = delta @ (world @ fb.tail_local)
        rest_fore = world.to_3x3() @ (fb.tail_local - fb.head_local)
        sh, el = arm_joints(side, wrist, delta.to_3x3() @ rest_fore)
        up = arm_inv @ _aimed(world @ ub.matrix_local, sh, el)
        fo = arm_inv @ _aimed(world @ fb.matrix_local, el, wrist)
        bu = ub.matrix_local.inverted() @ up
        bf = (ub.matrix_local.inverted() @ fb.matrix_local).inverted() @ up.inverted() @ fo
        out[f"{side}_Arm"] = (bu.to_quaternion(), bu.translation.copy())
        out[f"{side}_Forearm"] = (bf.to_quaternion(), bf.translation.copy())
    return out


def build_actions(rig):
    rc.key_action(rig, "Idle_Hold", IDLE_FRAMES, lambda f: pose_at(rig, IDLE_KEYS, f))
    for take in T.TAKES:
        rc.key_action(rig, take, T.TAKES[take], lambda f, k=T.KEYS[take]: pose_at(rig, k, f))
