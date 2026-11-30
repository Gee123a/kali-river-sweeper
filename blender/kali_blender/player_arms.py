"""SK_PlayerArms: first-person forearms + fists that hold the equipped tool on ToolHolder.

Rig `PlayerArmsRig` (pre-rotated +90 deg X like Anim_PlayerToolSwing, so every rest frame is identity in
Unity) placed at the camera's ToolSocket:
    PlayerArmsRig > ToolHolder            same bone + same SerokanScoop / GancoHookSwing keys as Anim_PlayerToolSwing
                    ToolHolder > R_Hand, L_Hand   fists, fixed on the tool grip (+Z-head tools: right hand at the
                                                  grip, left hand 0.42 m up the shaft)
                    R_Arm, L_Arm                  forearm + rolled sleeve, re-aimed every frame from the wrist
                                                  toward a fixed shoulder point below the camera (off screen)
Takes: Idle_Hold (2 s loop), SerokanScoop, GancoHookSwing.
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
TRI_BUDGET = (800, 1600)                 # 8-sided fingers (30 Nov) need ~1500
PALETTE = rc.Palette([
    ("skin", "#C98B5F"), ("skin_dark", "#A86F49"), ("nail", "#E2B08A"), ("sleeve", "#F97316"),
    ("sleeve_dark", "#C2410C"), ("cuff", "#FDBA74"),
])
IDLE_FRAMES = 60
TAKES = {"Idle_Hold": IDLE_FRAMES, **T.TAKES}
LEFT_ON_SHAFT = 0.42                     # metres up the tool shaft from the grip
# Elbow-side points in ToolSocket space (Unity metres): camera space minus the socket. Low and OUTWARD of each
# grip, so the right forearm enters from the bottom right and the left from the bottom left. The old points sat above
# and inward of the right grip, which wrapped the fist from the wrong side (read as a hand twisted backward).
ELBOW_IN_CAMERA = {"R": (0.85, -0.65, 0.35), "L": (-0.45, -0.75, 0.30)}
ANCHOR_U = {side: tuple(p[i] - T.SOCKET_IN_CAMERA[i] for i in range(3)) for side, p in ELBOW_IN_CAMERA.items()}
ARM_LEN = 0.90
HAND_ALIGN = 0.75                        # 0 = hand square to the shaft, 1 = hand straight in line with the forearm
X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))
IDLE_KEYS = [(0, (0, 0, 0), (0, 0, 0)), (30, (0.004, 0.010, 0.0), (-2.0, 1.0, 1.0)), (60, (0, 0, 0), (0, 0, 0))]


def _holder_world(pos, euler):
    return T.unity_bone_world(pos, euler)            # rig root = identity in Unity, at the socket


def _tool_frame():
    """Rest tool frame (Blender world): grip at origin, shaft along its +Z column."""
    return T.tool_world(_holder_world((0, 0, 0), (0, 0, 0)))


def _anchor(side):
    return rc.unity_to_blender_vec(ANCHOR_U[side])


def _hand_geom(mb, side, tool, grip_z, bone):
    """Fist wrapped around the shaft. Built in the tool frame then moved to world. Returns the wrist point."""
    m3 = tool.to_3x3()
    origin = tool.translation + m3 @ Vector((0, 0, grip_z))
    shaft = m3 @ Z
    to_sh = _anchor(side) - origin
    # Hand long axis (wrist -> knuckles) follows the forearm for HAND_ALIGN of the way: a hand square to the shaft
    # left a ~45 deg kink at the wrist (read as a broken wrist). The shaft now crosses the palm diagonally, like a
    # real power grip; `across` is the knuckle-row direction the fingers wrap round.
    par = shaft * to_sh.dot(shaft)
    wdir = -((to_sh - par) + par * HAND_ALIGN).normalized()
    across = (shaft - wdir * shaft.dot(wdir)).normalized()
    back = wdir.cross(across)
    if back.dot(_anchor(side) - origin) < 0:                      # back of the hand faces the camera side
        back = -back
    W = {bone: 1.0}

    def P(s, u, w):                     # point in the fist frame: s along the knuckle row, u to the back, w knuckles
        return origin + across * s + back * u + wdir * w

    def chain(pts, half_w, half_t, tip):
        """Faceted finger (low-poly reference look): one 6-sided box per phalanx between the joint points, two rings
        at every joint (end of one bone, start of the next) so each knuckle shows a crease. half_w / half_t: per
        joint half width (along the shaft) and half thickness."""
        rr, ww = [], []
        for k in range(len(pts) - 1):
            d = (pts[k + 1] - pts[k]).normalized()
            e1 = (across - d * across.dot(d)).normalized()
            for j in (k, k + 1):
                rr.append(rc.ring(pts[j], d, e1, half_w[j], d.cross(e1).normalized(), half_t[j], 6, 2.0, math.pi / 6))
                ww.append(W)
        mb.loft(rr, ww, ["skin"] * (len(rr) - 2) + [tip], cap0="skin", cap1=tip)

    def bent(start, lengths, bends):
        """Joint points of a finger from the knuckle: starts along +w (knuckle direction), each joint bends further
        toward the palm side (-u). Angles in degrees, lengths in metres (a power grip round the shaft)."""
        pts, a, p = [start], 0.0, start
        for L, b in zip(lengths, bends):
            a += math.radians(b)
            p = p + (wdir * math.cos(a) - back * math.sin(a)) * L
            pts.append(p)
        return pts

    # palm: back of the hand behind the shaft (+u), wrist -> knuckles along +w; flat 8-sided rings like the reference
    palm = [  # (w, half width along the shaft, half thickness, centre u)
        (-0.080, 0.029, 0.021, 0.026), (-0.056, 0.040, 0.020, 0.028), (-0.020, 0.046, 0.017, 0.029),
        (0.012, 0.047, 0.016, 0.028), (0.026, 0.044, 0.013, 0.025),
    ]
    rings = [rc.ring(P(0, cu, w), wdir, across, a, back, b, 8, 2.6) for w, a, b, cu in palm]
    mb.loft(rings, [W] * len(palm), ["skin"] * (len(palm) - 1), cap0="skin", cap1="skin_dark")
    # four fingers with real proportions (proximal : middle : distal ~ 2 : 1.2 : 1), bent 60 / 95 / 45 deg so they
    # close round the shaft, small gaps between them so each finger reads on its own. Index -> pinky.
    fingers = (  # (s, knuckle w, scale, half width, extra curl)
        (0.0285, 0.024, 0.95, 0.0082, 0),
        (0.0095, 0.028, 1.00, 0.0086, 3),
        (-0.0095, 0.025, 0.95, 0.0080, 6),
        (-0.0280, 0.018, 0.78, 0.0070, 10),
    )
    for s, kw, k, hw, curl in fingers:
        pts = bent(P(s, 0.022, kw), [0.040 * k, 0.025 * k, 0.019 * k], [58 + curl * 0.4, 95 + curl * 0.3, 45 + curl * 0.3])
        chain(pts, [hw * 1.15, hw * 1.05, hw * 0.95, hw * 0.82], [hw * 0.95, hw * 0.88, hw * 0.8, hw * 0.65], "nail")
    # thumb: two bones from the heel of the palm on the index side, across the front of the index finger
    chain([P(0.040, 0.010, -0.060), P(0.054, -0.010, -0.036), P(0.046, -0.032, -0.012), P(0.030, -0.040, 0.004)],
          [0.0125, 0.0112, 0.0100, 0.0085], [0.0105, 0.0095, 0.0085, 0.0070], "nail")
    return P(0, 0.026, -0.080), across


def _arm_geom(mb, side, wrist, bone, hand_bone, across):
    a = (_anchor(side) - wrist).normalized()
    e1 = (across - a * across.dot(a)).normalized()               # wide axis of the wrist = the knuckle row
    e2 = a.cross(e1)
    rows = [  # distance from wrist, half sizes, band colour, weights
        (-0.012, 0.029, 0.020, "skin", {hand_bone: 1.0}),           # tucked into the heel of the palm (flat wrist)
        (0.025, 0.029, 0.021, "skin", {hand_bone: 0.6, bone: 0.4}),  # wrist: spread the bend over two rings
        (0.07, 0.031, 0.024, "skin", {hand_bone: 0.15, bone: 0.85}),
        (0.16, 0.036, 0.030, "skin", {bone: 1.0}),                   # forearm swells toward the elbow
        (0.24, 0.040, 0.034, "skin", {bone: 1.0}),
        (0.29, 0.040, 0.035, "cuff", {bone: 1.0}),
        (0.295, 0.050, 0.046, "sleeve", {bone: 1.0}),
        (0.350, 0.051, 0.047, "sleeve_dark", {bone: 1.0}),
        (0.356, 0.048, 0.044, "sleeve", {bone: 1.0}),
        (ARM_LEN, 0.060, 0.055, None, {bone: 1.0}),
    ]
    rings = [rc.ring(wrist + a * t, a, e1, r1, e2, r2, 12, 2.0) for t, r1, r2, _c, _w in rows]
    mb.loft(rings, [r[4] for r in rows], [r[3] for r in rows[:-1]], cap0="skin", cap1="sleeve_dark")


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
    tool = _tool_frame()
    mb = rc.MeshBuilder(PALETTE)
    wrists = {}
    for side, gz in (("R", 0.0), ("L", LEFT_ON_SHAFT)):
        wrists[side], across = _hand_geom(mb, side, tool, gz, f"{side}_Hand")
        _arm_geom(mb, side, wrists[side], f"{side}_Arm", f"{side}_Hand", across)
    bones = [(n, rig_inv @ h, rig_inv @ t, p, True) for n, h, t, p in _bones_world()]
    for side in ("R", "L"):
        w = wrists[side]
        bones.append((f"{side}_Arm", rig_inv @ w, rig_inv @ (w + (_anchor(side) - w).normalized() * 0.3), None, True))
    rig = rc.build_armature(RIG_NAME, bones, matrix_world=T.RIG_MATRIX)
    mesh = mb.build(NAME, material, [b[0] for b in bones])
    mesh.parent = rig
    mesh.matrix_parent_inverse = rig.matrix_world.inverted()
    mod = mesh.modifiers.new("Armature", "ARMATURE")
    mod.object = rig
    return rig, mesh


def pose_at(rig, keys, f):
    """ToolHolder from Unity-space keys; hands ride on it; arms re-aimed from the moved wrists."""
    v = rc.hermite_keys([(t, tuple(p) + tuple(e)) for t, p, e in keys], f)
    hw = _holder_world(v[:3], v[3:])
    out = {}
    arm_inv = rig.matrix_world.inverted()
    b = rig.data.bones["ToolHolder"]
    basis = b.matrix_local.inverted() @ (arm_inv @ hw)
    out["ToolHolder"] = (basis.to_quaternion(), basis.translation.copy())
    rest_hw = _holder_world((0, 0, 0), (0, 0, 0))
    delta = hw @ rest_hw.inverted()
    for side in ("R", "L"):
        out[f"{side}_Hand"] = ((1, 0, 0, 0), None)           # fixed on the holder
        ab = rig.data.bones[f"{side}_Arm"]
        rest_w = rig.matrix_world @ ab.matrix_local
        wrist = delta @ rest_w.translation
        new_dir = (_anchor(side) - wrist).normalized()
        r3 = rest_w.to_3x3()
        rot = r3.col[1].rotation_difference(new_dir).to_matrix() @ r3
        m = rot.to_4x4()
        m.translation = wrist
        basis = ab.matrix_local.inverted() @ (arm_inv @ m)
        out[f"{side}_Arm"] = (basis.to_quaternion(), basis.translation.copy())
    return out


def build_actions(rig):
    rc.key_action(rig, "Idle_Hold", IDLE_FRAMES, lambda f: pose_at(rig, IDLE_KEYS, f))
    for take in T.TAKES:
        rc.key_action(rig, take, T.TAKES[take], lambda f, k=T.KEYS[take]: pose_at(rig, k, f))
