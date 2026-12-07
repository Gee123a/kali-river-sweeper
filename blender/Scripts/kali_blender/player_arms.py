"""SK_PlayerArms: first-person arms (hand, wrist, forearm, elbow, upper arm) that hold the tool on ToolHolder.

Rig `PlayerArmsRig` (pre-rotated +90 deg X like Anim_PlayerToolSwing, so every rest frame is identity in
Unity) placed at the camera's ToolSocket:
    PlayerArmsRig > ToolHolder > R_Hand, L_Hand   hands, fixed on the tool grip (right hand at the grip, left hand
                                                  0.42 m up the shaft); same ToolHolder keys as Anim_PlayerToolSwing
                    R_Arm > R_Forearm             upper arm, elbow, forearm: two-bone IK solved on every frame from a
                    L_Arm > L_Forearm             shoulder point beside the camera, so the elbow bends and the wrist
                                                  stays on the hand. L_Arm must stay a direct child of the rig root:
                                                  KaliPlayerController scales it to hide the left arm.
                    ToolLoad                      the thrown load (bucket, magnet, cast net: the tool FBX's _Load
                                                  child, KaliArmsDriver): on ToolHolder, except in a throw, where it
                                                  flies on the take's keys while the fist keeps the grip (7 Dec).
                    ToolAction                    a tool's moving part (snake grabber jaws): its local position's
                                                  length 0..1 = how far the part is worked (KaliArmsDriver -> the
                                                  _Jaw child's "Close" blend shape), 0 in every other take.
Takes: Idle_Hold (2 s loop) + every take in tool_swing.KEYS.
"""
import math

import bpy  # noqa: F401
from mathutils import Matrix, Quaternion, Vector

from . import rigging_common as rc
from . import tool_swing as T

NAME = "SK_PlayerArms"
RIG_NAME = "PlayerArmsRig"
FBX_PATH = rc.FBX_DIR + "/SK_PlayerArms.fbx"
BLEND_PATH = "blender/Animation/Rigs/SK_PlayerArms.blend"
PALETTE_PNG = rc.TEX_DIR + "/T_PlayerArms_Palette.png"
MATERIAL = "M_PlayerArms_Palette"
TRI_BUDGET = (800, 2400)
PALETTE = rc.Palette([
    ("skin", "#C98B5F"), ("skin_dark", "#A86F49"), ("nail", "#E2B08A"), ("sleeve", "#F97316"),
    ("sleeve_dark", "#C2410C"), ("cuff", "#FDBA74"),
])
IDLE_FRAMES = 60
TAKES = {"Idle_Hold": IDLE_FRAMES, "Idle_Hang": IDLE_FRAMES, "Idle_Pole": IDLE_FRAMES, "Idle_Siphon": IDLE_FRAMES,
         "Idle_PompaMesin": IDLE_FRAMES, **T.TAKES}
LEFT_ON_SHAFT = 0.18                     # metres up the tool shaft from the grip (rest; the hand slides in takes)
# Shoulder joints in camera space (Unity metres), where a real body has them: 0.19 m either side of the chest centre,
# 0.27 m below the eyes. The chest is turned TORSO_YAW deg to the right of the view (left shoulder forward), the way
# people stand to hold a long tool on their right side; the head (camera) looks ahead.
TORSO_YAW = 55.0
CHEST_IN_CAMERA = (0.0, -0.27, -0.02)
_YAW = math.radians(TORSO_YAW)
SHOULDER_IN_CAMERA = {sd: (CHEST_IN_CAMERA[0] + sg * 0.19 * math.cos(_YAW), CHEST_IN_CAMERA[1],
                           CHEST_IN_CAMERA[2] - sg * 0.19 * math.sin(_YAW)) for sd, sg in (("R", 1), ("L", -1))}
# The tool hold is pulled this far from the ToolSocket toward the body and turned (Unity Euler deg, about the right
# grip) so the shaft runs across the body to the left hand, as people hold a pole: then real arms reach both grips.
HOLD_IN_CAMERA = (-0.10, 0.18, -0.40)
HOLD_EULER = (10.0, -35.0, 0.0)
# Hanging tools (KaliPlayerController parents -Z tools at Euler(-18, -8, 0): buckets, cast net, pumps). Rigidly in the
# shaft grip their load would reach back into the camera, so in these takes the tool is not welded to the hand: the right
# arm rests in HANG_Q (FK_NAMES, deg: fist low on the right) and ToolHolder sits in the fist at HANG_HOLDER_EULER (Unity
# camera-space Euler), the load hanging below it. Moves of the take turn both the same way.
# 7 Dec (JC): Euler(80, 0, 0) turned the load back into the camera (the bucket hung behind the view, only the rope coil
# showed). Now the fist is held out ahead on the right and the load hangs forward-down (head 32 deg below level), so the
# bucket / net bundle / pump is in view at the bottom right (searched: fist at camera (0.24, -0.14, 0.42), no violation).
HANG_Q = (90.0, -30.0, 40.0, 35.0, 1.0, 4.0, -9.0)
HANG_HOLDER_EULER = (-40.0, 0.0, 0.0)
HANG_TAKES = ("Idle_Hang", "EmberLempar", "JalaTebar", "PompaSedot", "Idle_Siphon", "PompaSiphon", "Idle_PompaMesin",
              "PompaMesinSedot")
# The hand siphon (#15, 7 Dec JC): hung the same way, but the left hand holds the barrel SIPHON_LEFT_ON_BARREL m below the
# T-handle (the right fist), so it is pumped with two hands.
SIPHON_TAKES = ("Idle_Siphon", "PompaSiphon")
# ... and held higher and further out than the other hanging tools (camera space move, deg) so its barrel slants into
# the view and the left hand on it can be seen; every siphon take's keys are on top of this.
SIPHON_REST_MOVE = ((-0.08, 0.12, 0.12), (-15.0, 0.0, 0.0))
SIPHON_LEFT_ON_BARREL = 0.15                # the left arm reaches the barrel bent only this high up
# The engine pump (#18, 7 Dec JC v3): the right fist holds its upright side handle (the hold rolled ENGINE_REST_MOVE so
# the handle stands up, the machine beside it), the left hand its suction wand on the end of the hose. The hose is the
# tool's _Load piece: ToolLoad turns it about its root on the pump inlet (LOAD_SWING, camera Euler deg) so the nozzle
# dips into the water and sweeps while it sucks, the left hand riding the wand.
ENGINE_TAKES = ("Idle_PompaMesin", "PompaMesinSedot")
ENGINE_REST_MOVE = ((-0.12, 0.15, 0.15), (-15.0, 0.0, 75.0))   # searched 7 Dec: no arm violation, forearm turn 28
ENGINE_TOOL = "tool_18_pompa_mesin_rumput_49cc"
LOAD_SWING = {"PompaMesinSedot": [(0, (0, 0, 0)), (6, (5, 0, 9)), (10, (6, -6, 10)), (14, (5, 6, 8)),
                                  (18, (6, -6, 10)), (22, (5, 6, 8)), (26, (6, -4, 9)), (30, (2, 0, 3)),
                                  (36, (0, 0, 0))]}   # roll + pitch dip the nozzle (left of the inlet), yaw sweeps
# ToolAction per take: (frame, amount 0..1); the snake grabber's jaws pinch shut on the item and open when it is in.
ACTION_KEYS = {"CapitUlarJepit": [(0, 0.0), (10, 0.0), (13, 1.0), (22, 1.0), (26, 0.0), (30, 0.0)]}
# Long pole scoops held in the middle like a spear (7 Dec, JC: Serok Saringan): the same grip, the hold turned about the
# right fist so the head (POLE_HEAD m up the shaft) sits in the middle of the screen. Serok Jaring / Jumbo too:
# their meshes put the hoop centre POLE_HEAD m from the grip. Their take moves in camera axes.
POLE_TAKES = ("Idle_Pole", "SerokTombak", "CapitUlarJepit")   # + the snake grabber (#10), its tip centred the same way
POLE_HEAD = 1.52
# The right fist low at the side: the palm-out grip cannot turn a visible fist far enough left to aim the head at the
# middle (searched 7 Dec), so the right hand sits below the screen and the left hand holds POLE_LEFT_ON_SHAFT m up the
# shaft, in view at the bottom, like the front hand on a spear.
POLE_GRIP_IN_CAMERA = (0.24, -0.42, 0.28)
POLE_LEFT_ON_SHAFT = 0.35
SHOULDER_SLACK = 0.08                    # the shoulder blade moves this far at most (shrug / protraction), metres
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
GRIP = {"R": {"roll": 345, "oblique": 20, "sign": 1, "ext": 25, "dev": 10},
        "L": {"roll": 165, "oblique": 20, "sign": -1, "ext": 25, "dev": 0}}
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
# Where the hands go while the tool flies off on its own (cast net, bucket / magnet on a rope): blend window
# (in from, in to, out from, out to) in frames, then hand keys in the same camera space as tool_swing.KEYS.
# The hands open to let go, pull the line back in, and close on the tool again when it comes home.
HAND_KEYS = {
    "JalaTebar": ((24, 27, 48, 51), [
        (24, (-0.06, 0.09, 0.22), (-25, -18, -8)), (28, (-0.07, 0.10, 0.30), (-30, -14, -6)),
        (34, (-0.03, 0.04, 0.26), (-10, -6, 0)), (38, (0.02, -0.04, 0.06), (5, 0, 0)), (42, (0.00, 0.00, 0.22), (0, 0, 0)),
        (46, (0.02, -0.05, 0.06), (5, 0, 0)), (51, (0.00, -0.08, 0.30), (5, 0, 0))]),
    "EmberLempar": ((12, 15, 40, 43), [
        (12, (0.01, 0.06, 0.26), (-30, 0, 0)), (16, (0.00, 0.08, 0.30), (-35, 0, 0)), (22, (0.00, 0.02, 0.28), (-20, 0, 0)),
        (27, (0.02, -0.05, 0.05), (0, 0, 0)), (31, (0.00, 0.00, 0.26), (-5, 0, 0)), (35, (0.02, -0.06, 0.04), (0, 0, 0)),
        (39, (0.00, -0.03, 0.20), (0, 0, 0)), (43, (0.00, -0.12, 0.25), (5, 0, 0))]),
}
# Finger opening per take: (frame, (right, left)); 0 = grip, 1 = open hand, negative = squeeze harder.
FINGER_KEYS = {
    # 7 Dec (JC): the right fist keeps the rope coil / hand line through the throw (only the load flies)
    "JalaTebar": [(0, (0, 0)), (25, (0, 0)), (28, (0, 1)), (33, (0, 0.8)), (37, (0, 0)), (41, (0, 0.5)),
                  (45, (0, 0)), (54, (0, 0))],
    "EmberLempar": [(0, (0, 0)), (13, (0, 0)), (16, (0, 0.6)), (24, (0, 0.4)), (27, (0, 0)), (30, (0, 0.5)),
                    (34, (0, 0)), (48, (0, 0))],
    "CapitJepit": [(0, (0, 0)), (9, (0, 0)), (12, (-0.3, -0.3)), (22, (-0.3, -0.3)), (27, (0, 0)), (30, (0, 0))],
    "PompaSedot": [(0, (0, 0)), (6, (0, 0)), (10, (-0.15, -0.15)), (14, (0, 0)), (18, (-0.15, -0.15)), (22, (0, 0)),
                   (26, (-0.15, -0.15)), (30, (0, 0)), (36, (0, 0))],
    "AmbilAlat": [(0, (0.8, 0.8)), (7, (0.6, 0.6)), (12, (0, 0)), (21, (0, 0))],
}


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


def _arm_cost(side, wrist, a, b, w, sh0, ext, rad, pref):
    f = (w - b * math.tan(math.radians(ext)) - a * math.tan(math.radians(rad))).normalized()
    el = wrist - f * FORE_LEN
    to_sh = sh0 - el
    sh = el + to_sh.normalized() * UPPER_LEN
    up = el - sh
    olec = -((sh - el).normalized() + f)
    pron = pronation(side, a, up, f)
    bend = math.degrees(up.angle(f))
    cost = (abs(to_sh.length - UPPER_LEN) * 100 + max(0.0, abs(pron) - 70) + max(0.0, olec.normalized().z) * 50
            + max(0.0, 15 - bend) + max(0.0, bend - 140) + ((ext - pref[0]) ** 2 + (rad - pref[1]) ** 2) * 1e-4)
    return cost, sh, el


def arm_joints(side, wrist, axes, prev=None):
    """(shoulder, elbow, (wrist ext, dev)) for a hand at `wrist` with axes (across, back, wdir): the arm a real body
    would use. The wrist bends only inside its range, the elbow hangs down and bends 15-140 deg, the forearm turns at
    most 70 deg either way, and the shoulder stays at SHOULDER_IN_CAMERA, moving at most SHOULDER_SLACK (QA checks every
    frame). prev = the wrist angles on the frame before: the search starts there and stays close (no elbow flips)."""
    a, b, w = axes
    sh0 = _cam(SHOULDER_IN_CAMERA[side])
    g = GRIP[side]
    pref = (g["ext"], g["dev"])

    def cost(e, r):
        c, sh, el = _arm_cost(side, wrist, a, b, w, sh0, e, r, pref)
        if prev is not None:
            c += ((e - prev[0]) ** 2 + (r - prev[1]) ** 2) * 2e-3
        return c, sh, el

    if prev is None:
        best = min(((*cost(e, r), e, r) for e in range(-60, 61, 6) for r in range(-36, 22, 6)), key=lambda t: t[0])
        e0, r0 = best[3], best[4]
    else:
        e0, r0 = prev
        best = (*cost(e0, r0), e0, r0)
    for step in (4.0, 2.0, 1.0, 0.5):
        moved = True
        while moved:
            moved = False
            for de, dr in ((step, 0), (-step, 0), (0, step), (0, -step)):
                e, r = min(max(e0 + de, -64), 64), min(max(r0 + dr, -38), 23)
                c = (*cost(e, r), e, r)
                if c[0] < best[0] - 1e-9:
                    best, e0, r0, moved = c, e, r, True
    return best[1], best[2], (e0, r0)


def pronation(side, thumb, upper, fore):
    """Forearm rotation (deg) of the hand: 0 = neutral (thumb up the bend plane, away from the upper arm),
    + pronation (palm turns down), - supination."""
    f = fore.normalized()
    n0 = -(upper - f * upper.dot(f))
    a = thumb - f * thumb.dot(f)
    th = math.degrees(math.atan2(f.dot(n0.cross(a)), n0.dot(a)))
    return -th if side == "R" else th


# self-test: forearm forward, upper arm down, palm down -> 90 deg pronation for both hands
assert abs(pronation("R", Vector((1, 0, 0)), Vector((0, 0, -1)), Vector((0, -1, 0))) - 90) < 1e-6
assert abs(pronation("L", Vector((-1, 0, 0)), Vector((0, 0, -1)), Vector((0, -1, 0))) - 90) < 1e-6
PRONATION_LIMITS = (-80.0, 80.0)          # supination, pronation (deg)


def wrist_angles(side, across, back, wdir, forearm):
    """(extension, radial deviation) in degrees of the hand relative to the forearm (elbow -> wrist).
    Negative extension = flexion, negative radial = ulnar."""
    f = forearm.normalized()
    ext = math.degrees(math.atan2(-f.dot(back), f.dot(wdir)))
    rad = math.degrees(math.atan2(-f.dot(across), f.dot(wdir)))
    return ext, rad


FINGERS = ("Index", "Middle", "Ring", "Pinky")
# (s across the knuckle row, knuckle w, length, half width, flexion of the 3 joints in the grip, deg)
FINGER_SPEC = ((0.0318, 0.012, 0.074, 0.0100, (46, 84, 46)), (0.0108, 0.016, 0.082, 0.0102, (48, 86, 48)),
               (-0.0104, 0.014, 0.077, 0.0098, (50, 88, 50)), (-0.0310, 0.007, 0.062, 0.0090, (54, 90, 52)))


def _hand_points(side, grip_z):
    """(P, chains): P(s, u, w) maps hand coordinates to world; chains = {finger: joint points} in the grip pose.
    Fingers: [palm stub, knuckle, PIP, DIP, tip]; thumb: [CMC, MCP, IP, tip]."""
    origin, across, back, wdir, _forearm = _hand_frame(side, grip_z)
    shaft = (_tool_frame().to_3x3() @ Z).normalized()
    slope = shaft.dot(wdir) / shaft.dot(across)        # the shaft runs obliquely across the palm

    def P(s, u, w):                     # s = toward the index finger, u = back of the hand, w = knuckle direction
        return origin + across * s + back * u + wdir * w

    def on_shaft(s, u, w):              # same, but w measured from where the shaft crosses this finger's line
        return P(s, u, w + s * slope)

    chains = {}
    for name, (s, kw, L, _hw, bends) in zip(FINGERS, FINGER_SPEC):
        pts, ang = [on_shaft(s, 0.027, kw - 0.012), on_shaft(s, 0.027, kw)], 0.0
        for length, bend in zip((0.46 * L, 0.29 * L, 0.25 * L), bends):
            ang += math.radians(bend)
            pts.append(pts[-1] + (wdir * math.cos(ang) - back * math.sin(ang)) * length)
        chains[name] = pts
    # thumb: metacarpal starts inside the thenar pad, bends round the front of the shaft over the index finger
    chains["Thumb"] = [P(0.004, 0.026, -0.060), P(0.037, 0.006, -0.036), on_shaft(0.045, -0.021, -0.017),
                       on_shaft(0.031, -0.039, 0.009)]
    return P, chains, (across, back, wdir)


def finger_bones(side, grip_z):
    """[(bone, head, tail, parent, curl axis, curl angle rad)] in world space. One bone per phalanx; the palm stub
    of each finger and the thumb metacarpal stay on the hand. A bone turns about `axis` by -open * angle to open
    (straighten) its joint, or further closed for a squeeze (open < 0)."""
    _P, chains, (across, _b, _w) = _hand_points(side, grip_z)
    out = []
    for name, pts in chains.items():
        first = 1                                   # fingers: bones from the knuckle; thumb: from the MCP
        parent = f"{side}_Hand"
        for k in range(first, len(pts) - 1):
            d0, d1 = pts[k] - pts[k - 1], pts[k + 1] - pts[k]
            axis = d0.cross(d1)
            ang = d0.angle(d1)
            axis = axis.normalized() if axis.length > 1e-9 else across
            bone = f"{side}_{name}{k}"
            out.append((bone, pts[k], pts[k + 1], parent, axis, ang))
            parent = bone
    return out


FINGER_META = {side: finger_bones(side, gz) for side, gz in (("R", 0.0), ("L", LEFT_ON_SHAFT))}


def _rest_hand(side, grip_z):
    P, _c, axes = _hand_points(side, grip_z)
    return P(0.0, WRIST_U, WRIST_W), axes


REST_HAND = {side: _rest_hand(side, gz) for side, gz in (("R", 0.0), ("L", LEFT_ON_SHAFT))}


def _hand_geom(mb, side, grip_z, bone):
    """Low-poly hand modelled open (palm splitting into four boxy fingers, thumb out of the thenar pad) and posed
    into a grip round the shaft. Each phalanx is skinned to its own finger bone (finger_bones)."""
    P, chains, (across, back, wdir) = _hand_points(side, grip_z)
    W = {bone: 1.0}

    def box_chain(pts, half_w, half_t, width_dir, name):
        """Chamfered box (8 verts) per bone; a narrow loop on each side of every joint makes the knuckle crease."""
        rings, weights = [], []
        for k in range(len(pts) - 1):
            wk = W if k == 0 else {f"{side}_{name}{k}": 1.0}
            d = (pts[k + 1] - pts[k]).normalized()
            e1 = (width_dir - d * width_dir.dot(d)).normalized()
            e2 = d.cross(e1)
            for j, inset in ((k, 0.12 if k else 0.0), (k + 1, 0.12 if k + 2 < len(pts) else 0.0)):
                c = pts[j].lerp(pts[k + 1 if j == k else k], inset)
                rings.append(rc.ring(c, d, e1, half_w[j], e2, half_t[j], 8, 4.0, math.pi / 8))
                weights.append(wk)
        # blunt fingertip: one smaller ring just past the end
        tip_dir = (pts[-1] - pts[-2]).normalized()
        e1 = (width_dir - tip_dir * width_dir.dot(tip_dir)).normalized()
        rings.append(rc.ring(pts[-1] + tip_dir * half_t[-1] * 0.6, tip_dir, e1, half_w[-1] * 0.7, tip_dir.cross(e1),
                             half_t[-1] * 0.6, 8, 4.0, math.pi / 8))
        weights.append(weights[-1])
        mb.loft(rings, weights, ["skin"] * (len(rings) - 2) + ["nail"], cap0="skin", cap1="nail")

    # palm: wrist -> knuckle row; the thenar side (+s) swells toward the thumb
    palm = [  # (w, centre s, half width, half thickness, centre u)
        (-0.084, 0.000, 0.026, 0.019, 0.026), (-0.062, 0.003, 0.034, 0.020, 0.026), (-0.036, 0.004, 0.042, 0.019, 0.026),
        (-0.008, 0.001, 0.043, 0.016, 0.027), (0.016, 0.000, 0.0425, 0.0135, 0.027),
    ]
    rings = [rc.ring(P(cs, cu, w), wdir, across, hw, back, ht, 12, 3.4) for w, cs, hw, ht, cu in palm]
    mb.loft(rings, [W] * len(palm), ["skin"] * (len(palm) - 1), cap0="skin", cap1="skin")
    # fingers: widths fill the knuckle row so the palm splits into them; bones 0.46 : 0.29 : 0.25 of the length
    for name, (_s, _kw, _L, hw, _b) in zip(FINGERS, FINGER_SPEC):
        box_chain(chains[name], [hw, hw, hw * 0.97, hw * 0.90, hw * 0.80], [0.0125, 0.0152, 0.0108, 0.0092, 0.0075],
                  across, name)
    box_chain(chains["Thumb"], [0.0200, 0.0150, 0.0120, 0.0098], [0.0175, 0.0125, 0.0102, 0.0082], wdir, "Thumb")
    return P(0.0, WRIST_U, WRIST_W), across


def _arm_geom(mb, side, wrist, hand, across):
    """Forearm (flat wrist, swelling toward the elbow), elbow, upper arm in a rolled sleeve running off screen."""
    sh, el, _er = arm_joints(side, wrist, REST_HAND[side][1])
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
    out = [("ToolHolder", Vector((0, 0, 0)), Vector((0, 0, 0.15)), None),
           ("ToolLoad", Vector((0, 0, 0)), Vector((0, 0, 0.15)), None),
           ("ToolAction", Vector((0, 0, 0)), Vector((0, 0, 0.15)), None)]
    for side, gz in (("R", 0.0), ("L", LEFT_ON_SHAFT)):
        grip = tool.translation + shaft * gz
        out.append((f"{side}_Hand", grip, grip + shaft * 0.08, "ToolHolder"))
        out += [(b, h, t, par) for b, h, t, par, _ax, _an in finger_bones(side, gz)]
    return out


def build(material):
    """Rig + skinned mesh at rest. Returns (rig, mesh)."""
    rig_inv = T.RIG_MATRIX.inverted()
    mb = rc.MeshBuilder(PALETTE)
    joints = {}
    for side, gz in (("R", 0.0), ("L", LEFT_ON_SHAFT)):
        wrist, across = _hand_geom(mb, side, gz, f"{side}_Hand")
        joints[side] = (*_arm_geom(mb, side, wrist, f"{side}_Hand", across), wrist)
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


def _keyed(keys, f):
    v = rc.hermite_keys([(t, tuple(p) + tuple(e)) for t, p, e in keys], f)
    return _holder_world(v[:3], v[3:])


def _blend(a, b, t):
    """Matrix between a and b (t = 0..1): position lerp, rotation slerp."""
    m = a.to_quaternion().slerp(b.to_quaternion(), t).to_matrix().to_4x4()
    m.translation = a.translation.lerp(b.translation, t)
    return m


def _smooth(x):
    x = min(max(x, 0.0), 1.0)
    return x * x * (3 - 2 * x)


def hand_delta(keys, f, hand=None):
    """(ToolHolder world, how the hands moved from rest) at frame f. Inside hand[0] = (in0, in1, out0, out1) the
    hands blend to their own keys hand[1] (the thrown net / bucket leaves the hand)."""
    hw = _keyed(keys, f)
    hand_w = hw
    if hand:
        (i0, i1, o0, o1), hkeys = hand
        w = _smooth((f - i0) / (i1 - i0)) * (1.0 - _smooth((f - o0) / (o1 - o0)))
        if w > 0.0:
            hand_w = _blend(hw, _keyed(hkeys, f), w)
    return hw, hand_w @ _holder_world((0, 0, 0), (0, 0, 0)).inverted()


def arm_state(side, dh, prev=None):
    """World joints and joint angles of one arm for a hand moved by dh: bend = elbow flexion, ext / rad = wrist,
    pron = forearm rotation, reach = shoulder -> wrist before protraction (all degrees / metres)."""
    wrist0, axes = REST_HAND[side]
    r = dh.to_3x3()
    wrist = dh @ wrist0
    a, b, w = (r @ v for v in axes)
    sh, el, er = arm_joints(side, wrist, (a, b, w), prev)
    up, fo = el - sh, wrist - el
    ext, rad = wrist_angles(side, a, b, w, fo)
    return {"sh": sh, "el": el, "wrist": wrist, "thumb": a, "bend": math.degrees(up.angle(fo)), "ext": ext,
            "rad": rad, "pron": pronation(side, a, up, fo), "slack": (sh - _cam(SHOULDER_IN_CAMERA[side])).length,
            "er": er}


# ---------------------------------------------------------------- arms drive the tool (J2 / J3)
# The right arm is animated joint by joint (FK) inside human ranges; the tool rides the right hand. tool_swing.KEYS
# (and HAND_KEYS) are only the motion the arm tries to follow: each frame the arm takes the closest pose it can reach.
# The left hand holds the shaft wherever its arm can: it may slide along the pole and turn round it.
FK_NAMES = ("flex", "abd", "rot", "elbow", "pron", "ext", "dev")
# shoulder flexion (arm forward / up), abduction (out to the side), humeral rotation (+ internal), elbow flexion,
# forearm pronation, wrist extension (- flexion), wrist deviation (+ radial, - ulnar); deg, a margin inside the limits.
FK_LIMITS = ((-40, 150), (-30, 100), (-60, 80), (15, 140), (-70, 66), (-60, 60), (-35, 20))
U_AX = Vector((0, 0, 1))
F_AX = Matrix.Rotation(-_YAW, 3, "Z") @ Vector((0, -1, 0))       # chest forward (Blender: -Y ahead, -X right)
L_SLIDE = (0.16, 0.60)                   # where the left hand may hold the shaft, metres from the right grip
# Where the left arm rests when it lets go of the tool (FK_NAMES, deg): elbow bent, hand loose in front of the belly.
L_FREE = (20, 15, 30, 85, 0, 0, -5)
LET_GO_RAMP = 8                          # frames to let go / take hold again
END_EASE = 6                             # frames over which a take settles back onto the rest pose


def fk_hand(side, q):
    """Shoulder, elbow, wrist and hand axes (thumb side, back, knuckles) of an arm at joint angles q (FK_NAMES)."""
    flex, abd, rot, elbow, pron, ext, dev = (math.radians(x) for x in q)
    sg = 1 if side == "R" else -1
    lat = Matrix.Rotation(-_YAW, 3, "Z") @ Vector((-sg, 0, 0))
    u0 = -U_AX
    rb = Matrix.Rotation(flex, 3, u0.cross(F_AX)) @ Matrix.Rotation(abd, 3, u0.cross(lat))
    u = rb @ u0
    h = Matrix.Rotation(-sg * rot, 3, u) @ (rb @ u0.cross(F_AX))
    f = Matrix.Rotation(elbow, 3, h) @ u
    a = -(u - f * u.dot(f)).normalized()                 # neutral: thumb away from the upper arm
    b = f.cross(a) if side == "R" else a.cross(f)       # back of the hand faces out
    tw = Matrix.Rotation(-sg * pron, 3, f)
    a, b, w = tw @ a, tw @ b, f.copy()
    e = Matrix.Rotation(ext, 3, w.cross(b))
    w, b = e @ w, e @ b
    d = Matrix.Rotation(dev, 3, w.cross(a))
    w, a = d @ w, d @ a
    sh = _cam(SHOULDER_IN_CAMERA[side])
    el = sh + u * UPPER_LEN
    return sh, el, el + f * FORE_LEN, (a.normalized(), b.normalized(), w.normalized())


def _dh_of(side, wrist, axes):
    """Rigid move of the hand from its rest grip to (wrist, axes)."""
    w0, a0 = REST_HAND[side]
    m = Matrix((axes[0], axes[1], axes[2])).transposed() @ Matrix((a0[0], a0[1], a0[2])).transposed().inverted()
    m4 = m.to_4x4()
    m4.translation = wrist - m @ w0
    return m4


def _fk_cost(side, q, wt, at, wdt, qreg, qprev=None):
    sh, el, wr, (a, _b, w) = fk_hand(side, q)
    olec = (-((sh - el).normalized() + (wr - el).normalized())).normalized().z
    smooth = sum((x - y) ** 2 for x, y in zip(q, qprev)) * 2e-2 if qprev else 0.0     # no jumps between frames
    return ((wr - wt).length * 100 + math.degrees(a.angle(at)) * 0.5 + math.degrees(w.angle(wdt)) * 0.15
            + sum((x - y) ** 2 for x, y in zip(q, qreg)) * 4e-4 + max(0.0, olec + 0.02) * 500 + smooth)


def solve_fk(side, target_dh, q0, qreg, steps=(2.0, 1.0, 0.5, 0.25), smooth=True):
    """Joint angles inside FK_LIMITS whose hand comes closest to the hand moved by target_dh (coordinate descent)."""
    w0, (a0, _b0, wd0) = REST_HAND[side]
    r = target_dh.to_3x3()
    wt, at, wdt = target_dh @ w0, r @ a0, r @ wd0
    q, qprev = list(q0), (list(q0) if smooth else None)
    best = _fk_cost(side, q, wt, at, wdt, qreg, qprev)
    for step in steps:
        moved = True
        while moved:
            moved = False
            for i, (lo, hi) in enumerate(FK_LIMITS):
                for dv in (step, -step):
                    t = list(q)
                    t[i] = min(max(t[i] + dv, lo), hi)
                    c = _fk_cost(side, t, wt, at, wdt, qreg, qprev)
                    if c < best - 1e-9:
                        best, q, moved = c, t, True
    return q


def _hold(hang=False, pole=False):
    if hang:                                             # the hanging rest is an arm pose, the hand goes where it lands
        return _dh_of("R", *fk_hand("R", HANG_Q)[2:])
    rot = (rc._F.inverted() @ rc.unity_euler_matrix(HOLD_EULER) @ rc._F).to_4x4()
    hold = Matrix.Translation(rc.unity_to_blender_vec(HOLD_IN_CAMERA)) @ rot
    return _pole_hold(hold) if pole else hold


def _pole_hold(base):
    """The shaft hold moved down to POLE_GRIP_IN_CAMERA and turned about the fist so the head lands on the view axis."""
    hold = Matrix.Translation(_cam(POLE_GRIP_IN_CAMERA)) @ base.to_3x3().to_4x4()
    tool = T.tool_world(hold @ _holder_world((0, 0, 0), (0, 0, 0)))
    g, shaft = tool.translation, (tool.to_3x3() @ Z).normalized()
    eye, fwd = _cam((0, 0, 0)), (_cam((0, 0, 1)) - _cam((0, 0, 0))).normalized()
    e = g - eye                                          # head on the view axis: |eye + fwd * d - g| = POLE_HEAD
    d = e.dot(fwd) + math.sqrt(max(0.0, e.dot(fwd) ** 2 - e.length_squared + POLE_HEAD ** 2))
    turn = shaft.rotation_difference((eye + fwd * d - g).normalized()).to_matrix().to_4x4()
    return Matrix.Translation(g) @ turn @ Matrix.Translation(-g) @ hold


def _hang_holder(grip, move):
    """ToolHolder world for a hanging tool: at the grip point, turned by the take's move (camera axes) from the rest."""
    rot = rc._F.inverted() @ rc.unity_euler_matrix(HANG_HOLDER_EULER) @ rc._F
    m = (move.to_3x3() @ rot).to_4x4() @ _holder_world((0, 0, 0), (0, 0, 0))
    m.translation = grip
    return m


def _target(hold, dh, hang):
    """Where the hand should go: the take's move dh on top of the rest hold. A hanging hold is pitched far down, so
    its moves stay in camera axes (toss forward is still forward); the shaft hold keeps them in its own frame."""
    if not hang:
        return hold @ dh
    return Matrix.Translation(hold.translation + dh.translation) @ (dh.to_3x3() @ hold.to_3x3()).to_4x4()


_CACHE = {}


def rest_fk(hang=False, pole=False):
    """The right arm's rest angles: closest real pose to the (pulled-in) tool hold, tried from a few starts."""
    key = "rest_pole" if pole else "rest"
    if hang:
        return list(HANG_Q)
    if key not in _CACHE:
        hold = _hold(hang, pole)
        mid = [(lo + hi) / 2 for lo, hi in FK_LIMITS]
        starts = [(fl, ab, ro, el, 0, 10, -10) for fl in (20, 50) for ab in (0, 30) for ro in (0, 40) for el in (80, 120)]
        best = min((solve_fk("R", hold, s0, mid, (8.0, 4.0, 2.0, 1.0, 0.5), False) for s0 in starts),
                   key=lambda q: _fk_cost("R", q, *_targets("R", hold), mid))
        _CACHE[key] = solve_fk("R", hold, best, best, smooth=False)
    return _CACHE[key]


def _targets(side, dh):
    w0, (a0, _b0, wd0) = REST_HAND[side]
    r = dh.to_3x3()
    return dh @ w0, r @ a0, r @ wd0


def fk_state(side, q):
    """Same keys as arm_state; the wrist and forearm angles are the joint angles themselves (measuring them back from
    the thumb vector would mix ulnar deviation into the forearm turn)."""
    sh, el, wr, (a, _b, _w) = fk_hand(side, q)
    return {"sh": sh, "el": el, "wrist": wr, "thumb": a, "bend": math.degrees((el - sh).angle(wr - el)), "ext": q[5],
            "rad": q[6], "pron": q[4], "slack": 0.0}


def arm_violation(st):
    """How far an arm pose is outside human range (0 = fine): shoulder slack, forearm turn, elbow up, elbow bend."""
    olec = (-((st["sh"] - st["el"]).normalized() + (st["wrist"] - st["el"]).normalized())).normalized().z
    return (max(0.0, st["slack"] - SHOULDER_SLACK) * 100 + max(0.0, abs(st["pron"]) - PRONATION_LIMITS[1])
            + max(0.0, olec + 0.02) * 50 + max(0.0, 12 - st["bend"]) + max(0.0, st["bend"] - 145))


def _left_dh(tool_move, s, theta):
    """Left hand moved with the tool, then slid to s metres up the shaft and turned theta deg round it."""
    tool = _tool_frame()
    shaft = (tool.to_3x3() @ Z).normalized()
    g0 = tool.translation + shaft * LEFT_ON_SHAFT
    m = Matrix.Translation(shaft * (s - LEFT_ON_SHAFT)) @ Matrix.Translation(g0) \
        @ Matrix.Rotation(math.radians(theta), 4, shaft) @ Matrix.Translation(-g0)
    return tool_move @ m


def _left_cost(tool_move, s, th, prev, er):
    st = arm_state("L", _left_dh(tool_move, s, th), er)
    return (arm_violation(st) * 10 + abs(s - prev[0]) * 20 + abs(th - prev[1]) * 0.03
            + abs(s - LEFT_ON_SHAFT) * 2 + abs(th) * 0.01), st


def solve_left(tool_move, prev, er, wide=False):
    """(s, theta, state) for the left hand: the grip on the shaft its arm holds best, near the previous one."""
    if wide:
        cands = [(s, th) for s in (0.18, 0.25, 0.32, 0.4, 0.5) for th in range(-90, 91, 30)]
    else:
        cands = [(prev[0] + ds, prev[1] + dt) for ds in (-0.03, 0.0, 0.03) for dt in (-12, 0, 12)]
    cands = [(min(max(s, L_SLIDE[0]), L_SLIDE[1]), max(-120, min(120, th))) for s, th in cands]
    best = min(((*_left_cost(tool_move, s, th, prev, er), s, th) for s, th in cands), key=lambda t: t[0])
    if not wide and arm_violation(best[1]) > 0:
        return solve_left(tool_move, prev, er, wide=True)
    return best[2], best[3], best[1]


def _barrel_left(holder, s, th, flip):
    """Left hand moved from its rest grip (LEFT_ON_SHAFT up the rest shaft) onto a hanging tool's barrel: s m down it
    from the grip, turned th deg round it, flip = the hand turned end for end."""
    tool = T.tool_world(holder, (-18, -8, 0))           # KaliPlayerController: -Z tools at Euler(-18, -8, 0)
    turn = Matrix.Rotation(math.radians(th), 4, "Z") @ (Matrix.Rotation(math.pi, 4, "X") if flip else Matrix())
    return tool @ Matrix.Translation((0, 0, -s)) @ turn @ Matrix.Translation((0, 0, -LEFT_ON_SHAFT)) \
        @ _tool_frame().inverted()


def _siphon_left(holder):
    """(s, theta, flip) of the left grip on the siphon barrel its arm holds best at rest."""
    if "siphon_left" not in _CACHE:
        def cost(s_, th, fl):
            st = arm_state("L", _barrel_left(holder, s_, th, fl))
            return (arm_violation(st) * 10 + abs(s_ - SIPHON_LEFT_ON_BARREL) * 2 + abs(st["bend"] - 70) * 0.02
                    + abs(st["pron"]) * 0.01)                # elbow bent: room for the take's strokes
        _CACHE["siphon_left"] = min((cost(s_, th, fl), s_, th, fl) for s_ in (0.12, 0.15, 0.18, 0.2)
                                    for th in range(-180, 180, 15) for fl in (False, True))[1:]
    return _CACHE["siphon_left"]


def _engine():
    from . import tools_common as tc
    return tc.load_tool_module(ENGINE_TOOL)


def _hose_load(holder, take, f):
    """ToolLoad world: the hose (_Load) turned about its root on the pump inlet by the take's LOAD_SWING, camera axes."""
    keys = LOAD_SWING.get(take)
    if not keys:
        return holder
    e = rc.hermite_keys([(k, tuple(v)) for k, v in keys], f)
    r = (_holder_world((0, 0, 0), e) @ _holder_world((0, 0, 0), (0, 0, 0)).inverted()).to_3x3().to_4x4()
    pw = T.tool_world(holder, (-18, -8, 0)) @ Vector(_engine().SPEC["pivots"]["Load"])
    return Matrix.Translation(pw) @ r @ Matrix.Translation(-pw) @ holder


def _wand_left(holder, ds, th, flip):
    """Left hand moved from its rest grip onto the engine pump's suction wand: ds m along it from its middle, turned th
    deg round it, flip = end for end."""
    p, d = _engine().wand_grip()
    g = Matrix.Translation(p + d * ds) @ Vector((0, 0, 1)).rotation_difference(d).to_matrix().to_4x4()
    turn = Matrix.Rotation(math.radians(th), 4, "Z") @ (Matrix.Rotation(math.pi, 4, "X") if flip else Matrix())
    return T.tool_world(holder, (-18, -8, 0)) @ g @ turn @ Matrix.Translation((0, 0, -LEFT_ON_SHAFT))         @ _tool_frame().inverted()


def _engine_left(holder):
    """(ds, theta, flip) of the left grip on the wand its arm holds best at rest."""
    if "engine_left" not in _CACHE:
        def cost(ds, th, fl):
            st = arm_state("L", _wand_left(holder, ds, th, fl))
            return arm_violation(st) * 10 + abs(ds) * 2 + abs(st["bend"] - 80) * 0.02 + abs(st["pron"]) * 0.01
        _CACHE["engine_left"] = min((cost(ds, th, fl), ds, th, fl) for ds in (-0.02, 0.0, 0.02)
                                    for th in range(-180, 180, 15) for fl in (False, True))[1:]
    return _CACHE["engine_left"]


def take_states(take):
    """Per frame of a take: {"H": ToolHolder world, "R"/"L": (hand move dh, arm state), "q": right arm angles}."""
    if take in _CACHE:
        return _CACHE[take]
    keys = IDLE_KEYS if take.startswith("Idle_") else T.KEYS[take]
    hand = HAND_KEYS.get(take)
    n = TAKES[take]
    hang, pole, engine = take in HANG_TAKES, take in POLE_TAKES, take in ENGINE_TAKES
    siphon = take in SIPHON_TAKES or engine          # both hung with the left hand on the tool, held on a rest move
    q_rest = rest_fk(hang, pole)
    base = Matrix()                                      # the rest move under the take's keys (siphon only)
    if siphon:
        (bp, be) = ENGINE_REST_MOVE if engine else SIPHON_REST_MOVE
        keys = [(k, tuple(a + b for a, b in zip(p_, bp)), tuple(a + b for a, b in zip(e_, be))) for k, p_, e_ in keys]
        base = hand_delta([(0, bp, be)], 0)[1]
        rk = "rest_engine" if engine else "rest_siphon"
        if rk not in _CACHE:
            tgt = _target(_hold(True, False), base, True)  # from a few starts: HANG_Q alone sits in a local minimum
            starts = [(fl, -30, ro, el, 1, 4, -9) for fl in (70, 90, 110) for ro in (20, 40, 60) for el in (35, 60, 90)]
            sols = [solve_fk("R", tgt, s0, HANG_Q, smooth=False) for s0 in starts]
            _CACHE[rk] = min(sols, key=lambda q_: _fk_cost("R", q_, *_targets("R", tgt), HANG_Q))
        q_rest = list(_CACHE[rk])
    rest_er_key = "rest_er_hang" if hang else "rest_er_pole" if pole else "rest_er"
    h0inv = _holder_world((0, 0, 0), (0, 0, 0)).inverted()
    hold = _hold(hang, pole)
    rest_dh = _dh_of("R", *fk_hand("R", q_rest)[2:])
    # right arm angles per frame, then eased onto the rest angles over the last frames so every take ends exactly home
    qs, q = [], list(q_rest)
    for f in range(n + 1):
        hw, dh = hand_delta(keys, f, hand)
        rel = dh @ base.inverted()
        at_rest = (rel.to_translation().length < 1e-6 and rel.to_quaternion().angle < 1e-6)
        q = list(q_rest) if (at_rest and f == 0) else solve_fk("R", _target(hold, dh, hang or pole), q, q_rest)
        qs.append(q)
    for f in range(max(1, n - END_EASE), n + 1):
        t = _smooth((f - (n - END_EASE)) / END_EASE)
        qs[f] = [x + (y - x) * t for x, y in zip(qs[f], q_rest)]
    home_left = (LEFT_ON_SHAFT, 0.0)
    if pole:                                             # the turned hold: the left hand takes the shaft where it can
        def cost(s_, th):                                # in reach, forearm turned least (room for the take's moves)
            st = arm_state("L", _left_dh(rest_dh, s_, th))
            return arm_violation(st) * 10 + abs(s_ - POLE_LEFT_ON_SHAFT) * 2 + abs(st["pron"]) * 0.01
        home_left = min((cost(s_, th), s_, th) for s_ in (0.3, 0.35) for th in range(-120, 121, 6))[1:]
    out, left, er = [], home_left, None
    for f in range(n + 1):
        hw, dh = hand_delta(keys, f, hand)
        q = qs[f]
        at_rest = all(abs(x - y) < 1e-9 for x, y in zip(q, q_rest))
        dh_r = rest_dh if at_rest else _dh_of("R", *fk_hand("R", q)[2:])
        if hang:                                         # in the fist, hanging, turned with the take
            holder = _hang_holder((dh_r @ h0inv.inverted()).translation, dh)
        else:
            holder = dh_r @ h0inv.inverted()
        tool_move = holder @ h0inv                       # the left hand holds the tool in hand, not the thrown one
        load = holder
        if hand:                                         # the thrown net / bucket flies on its own keys (ToolLoad);
                                                         # the fist keeps the grip, the rope stretches after it
            (i0, i1, o0, o1), _hk = hand
            wfly = _smooth((f - i0) / (i1 - i0)) * (1.0 - _smooth((f - o0) / (o1 - o0)))
            if wfly > 0.0:
                move = hw @ h0inv
                fly = (_hang_holder((rest_dh @ h0inv.inverted()).translation + move.translation, move) if hang
                       else rest_dh @ hw)
                load = _blend(holder, fly, wfly)
        if siphon:                                       # the left hand rides the barrel with the tool
            rest_holder = _hang_holder((rest_dh @ h0inv.inverted()).translation, base)
            if engine:                                   # ... or the wand on the swinging hose
                load = _hose_load(holder, take, f)
                dh_l = load @ rest_holder.inverted() @ _wand_left(rest_holder, *_engine_left(rest_holder))
            else:
                dh_l = holder @ rest_holder.inverted() @ _barrel_left(rest_holder, *_siphon_left(rest_holder))
            st_l = arm_state("L", dh_l, er)
            er = st_l["er"]
            out.append({"H": holder, "Load": load, "q": q, "R": (dh_r, fk_state("R", q)), "L": (dh_l, st_l),
                        "grip": left, "hold": arm_violation(st_l) == 0})
            continue
        if at_rest:
            left = home_left
            if rest_er_key not in _CACHE:
                _CACHE[rest_er_key] = arm_state("L", _left_dh(rest_dh, *left))["er"]
            st_l = arm_state("L", _left_dh(tool_move, *left), _CACHE[rest_er_key])
        else:
            s_, th, st_l = solve_left(tool_move, left, er, wide=(f == 1))
            left = (s_, th)
            if f > n - END_EASE:                         # settle back onto the rest grip with the right arm
                t = _smooth((f - (n - END_EASE)) / END_EASE)
                left = (s_ + (home_left[0] - s_) * t, th + (home_left[1] - th) * t)
                home = _CACHE.get(rest_er_key) or st_l["er"]
                er_mix = tuple(x + (y - x) * t for x, y in zip(st_l["er"], home))
                st_l = arm_state("L", _left_dh(tool_move, *left), er_mix)
        er = st_l["er"]
        out.append({"H": holder, "Load": load, "q": q, "R": (dh_r, fk_state("R", q)), "L": (_left_dh(tool_move, *left), st_l),
                    "grip": left, "hold": arm_violation(st_l) == 0})
    # the left hand lets go where its arm cannot hold the shaft, and takes hold again after: ease to L_FREE and back
    free_dh = _dh_of("L", *fk_hand("L", L_FREE)[2:])
    away = [not fr["hold"] for fr in out]
    if hang and not siphon:                              # nothing for the left hand to hold: it stays free
        away = [True] * len(out)
    er = None
    for f, fr in enumerate(out):
        d = min((abs(f - g) for g, a in enumerate(away) if a), default=None)
        w = 0.0 if d is None else 1.0 - _smooth(d / LET_GO_RAMP)
        if w > 0.0:
            dh_l = _blend(fr["L"][0], free_dh, w)
            fr["L"] = (dh_l, arm_state("L", dh_l, er))
        er = fr["L"][1]["er"]
        fr["let_go"] = w
    _CACHE[take] = out
    return out


def pose_at(rig, take, f, fingers=None):
    """Bones at frame f of a take (take_states). fingers = [(frame, (R open, L open))]: 0 = grip, 1 = fully open,
    < 0 = squeeze."""
    fr = take_states(take)[f]
    hw = fr["H"]
    world, arm_inv, bones = rig.matrix_world, rig.matrix_world.inverted(), rig.data.bones
    basis = bones["ToolHolder"].matrix_local.inverted() @ (arm_inv @ hw)
    lb = bones["ToolLoad"].matrix_local.inverted() @ (arm_inv @ fr["Load"])
    act = rc.hermite_keys([(k, (a,)) for k, a in ACTION_KEYS[take]], f)[0] if take in ACTION_KEYS else 0.0
    out = {"ToolHolder": (basis.to_quaternion(), basis.translation.copy()),
           "ToolLoad": (lb.to_quaternion(), lb.translation.copy()),
           "ToolAction": (Quaternion(), Vector((0.0, min(max(act, 0.0), 1.0), 0.0)))}
    opened = rc.hermite_keys(fingers, f) if fingers else (0.0, 0.0)
    for side, op in zip(("R", "L"), opened):
        dh, st = fr[side]
        hb = bones[f"{side}_Hand"]
        posed = arm_inv @ dh @ world @ hb.matrix_local
        rel = bones["ToolHolder"].matrix_local.inverted() @ hb.matrix_local
        hbasis = rel.inverted() @ (arm_inv @ hw).inverted() @ posed
        out[f"{side}_Hand"] = (hbasis.to_quaternion(), hbasis.translation.copy())
        for bname, _h, _t, _p, axis, ang in FINGER_META[side]:
            r3 = bones[bname].matrix_local.to_3x3()
            ax_local = r3.inverted() @ (arm_inv.to_3x3() @ axis)
            out[bname] = (Matrix.Rotation(-op * ang, 3, ax_local.normalized()).to_quaternion(), None)
        ub, fb = bones[f"{side}_Arm"], bones[f"{side}_Forearm"]
        sh, el, wrist = st["sh"], st["el"], st["wrist"]
        fo_w = _aimed(world @ fb.matrix_local, el, wrist)
        # the radius turns the far half of the forearm with the hand: give the forearm bone half the hand's twist
        f1 = (wrist - el).normalized()
        f0 = world.to_3x3() @ (fb.tail_local - fb.head_local)
        a0 = f0.rotation_difference(f1) @ REST_HAND[side][1][0]
        a0, a1 = a0 - f1 * a0.dot(f1), st["thumb"] - f1 * st["thumb"].dot(f1)
        tw = math.atan2(f1.dot(a0.cross(a1)), a0.dot(a1))
        fo_w = (Matrix.Rotation(0.5 * tw, 3, f1) @ fo_w.to_3x3()).to_4x4()
        fo_w.translation = el
        up = arm_inv @ _aimed(world @ ub.matrix_local, sh, el)
        fo = arm_inv @ fo_w
        bu = ub.matrix_local.inverted() @ up
        bf = (ub.matrix_local.inverted() @ fb.matrix_local).inverted() @ up.inverted() @ fo
        out[f"{side}_Arm"] = (bu.to_quaternion(), bu.translation.copy())
        out[f"{side}_Forearm"] = (bf.to_quaternion(), bf.translation.copy())
    return out


def build_actions(rig):
    for take in TAKES:
        rc.key_action(rig, take, TAKES[take], lambda f, t=take: pose_at(rig, t, f, FINGER_KEYS.get(t)))
