"""Anim_PlayerToolSwing: first-person tool swing clips for a ToolHolder under the Main Camera.

FBX = one armature `ToolSwingRig` with a single bone `ToolHolder`, three takes. The armature object
is rotated +90 deg about X (and the bone lies along its local +Y), which cancels the -Z forward /
Y up conversion: in Unity the rig root and ToolHolder have identity rest transforms, and the clips
animate ToolHolder's localPosition / localRotation in camera space (x right, y up, z forward).
Keys below are authored in that Unity space (metres, Unity Euler degrees).
"""
import math

import bpy  # noqa: F401
from mathutils import Matrix, Vector

from . import rigging_common as rc

NAME = "Anim_PlayerToolSwing"
RIG_NAME = "ToolSwingRig"
BONE = "ToolHolder"
FBX_PATH = rc.FBX_DIR + "/Anim_PlayerToolSwing.fbx"
BLEND_PATH = "blender/Animation/Clips/Anim_PlayerToolSwing.blend"
RIG_MATRIX = Matrix.Rotation(math.radians(90), 4, "X")
S_FLIP = Matrix(((-1, 0, 0), (0, 1, 0), (0, 0, 1)))

# (frame, (pos x, y, z), (euler x, y, z)) in Unity camera space. +X euler = pitch down.
KEYS = {
    "SerokanScoop": [          # 0.8 s: draw back, dip forward-down, drag through the water, lift out, settle
        (0, (0, 0, 0), (0, 0, 0)),
        (4, (0.01, 0.05, -0.07), (-12, 0, 1)),
        (10, (0, -0.11, 0.17), (42, 3, -3)),
        (14, (-0.02, -0.14, 0.10), (52, 4, -6)),
        (18, (-0.01, 0.00, -0.02), (6, 2, -1)),
        (21, (0, 0.05, -0.03), (-14, 0, 2)),
        (24, (0, 0, 0), (0, 0, 0)),
    ],
    "SerokTombak": [           # 0.8 s long pole scoop held mid-shaft like a spear (camera axes, about the fist): draw
        (0, (0, 0, 0), (0, 0, 0)),                  # back, stab forward with the head dipping in, keep pushing while
        (4, (0.01, 0.03, -0.10), (-4, 0, 0)),       # the handle drops so the head scoops up, lift the load, settle
        (9, (-0.02, 0.03, 0.26), (14, 0, 0)),
        (13, (-0.03, -0.10, 0.34), (-10, 0, 0)),
        (17, (-0.02, -0.06, 0.20), (-14, 0, 0)),
        (21, (0, -0.01, 0.04), (-5, 0, 0)),
        (24, (0, 0, 0), (0, 0, 0)),
    ],
    "GancoHookSwing": [        # 0.7 s: raise, strike forward-down, bite, yank back (10 Dec: a shorter raise, the fist
        (0, (0, 0, 0), (0, 0, 0)),                  # left the screen at the top right)
        (5, (0.0, 0.07, -0.08), (-30, 0, 4)),
        (9, (-0.01, -0.06, 0.18), (38, -2, -4)),
        (11, (-0.02, -0.11, 0.22), (50, -2, -6)),
        (13, (-0.02, -0.11, 0.20), (50, -2, -6)),
        (17, (0.01, -0.03, -0.12), (22, 0, 0)),
        (21, (0, 0, 0), (0, 0, 0)),
    ],
    "GergajiSweep": [          # 1.0 s petrol pole cutter (#19), held like a spear (9 Dec v3: Idle_Pole, camera axes about
        # the rear fist): dip the blade bar to the water on the right, sweep it right to left low across the surface,
        # pull the cut mat back toward the boat, settle. Searched: a wider sweep (yaw 22 -> -32) tore the front hand off
        (0, (0, 0, 0), (0, 0, 0)),
        (5, (0.048, -0.05, 0.07), (24, 19.8, 0)),
        (8, (0.04, -0.07, 0.10), (30, 18, -3)),
        (10, (0.04, -0.08, 0.10), (30, 18, -3)),
        (12, (0.012, -0.08, 0.10), (30, 9.6, -3)),
        (14, (-0.016, -0.08, 0.10), (30, 1.2, -3)),
        (16, (-0.044, -0.08, 0.10), (30, -7.2, -3)),
        (18, (-0.072, -0.08, 0.10), (30, -15.6, -3)),
        (20, (-0.10, -0.08, 0.10), (30, -24, -3)),
        (22, (-0.10, -0.08, 0.10), (30, -24, 3)),
        (25, (-0.03, -0.01, -0.06), (8, -6, 0)),
        (30, (0, 0, 0), (0, 0, 0)),
    ],
    "TombakThrust": [          # 0.6 s pike-pole ganco (#11 #13 #17), held like a spear (9 Dec v3: Idle_Pole, camera axes
        (0, (0, 0, 0), (0, 0, 0)),                  # about the rear fist): draw back, thrust forward-down along the
        (4, (0.01, 0.02, -0.08), (-6, 0, 2)),       # shaft, twist so the hook bites the rim, brief hold, pull it in
        (8, (-0.01, -0.04, 0.20), (14, -2, -3)),    # hand over hand, settle
        (10, (-0.02, -0.06, 0.26), (20, -3, -10)),
        (12, (-0.02, -0.06, 0.26), (20, -3, -10)),
        (15, (0.00, 0.03, -0.14), (-8, 0, 2)),
        (18, (0, 0, 0), (0, 0, 0)),
    ],
    # J2: one take per tool family, each copied from how the real tool is used. The tool (ToolHolder) may leave the
    # hand: player_arms.HAND_KEYS keeps the hand behind while the net or bucket flies.
    "JalaTebar": [             # 1.8 s cast net: wind up to the right, swing across, let go (net flies and spreads,
        (0, (0, 0, 0), (0, 0, 0)),                  # lands far out and sinks), haul the hand line back in two pulls
        (10, (0.10, 0.02, -0.10), (-10, 30, 12)),
        (16, (0.12, 0.03, -0.12), (-12, 36, 15)),
        (24, (-0.06, 0.09, 0.22), (-25, -18, -8)),
        (28, (-0.05, 0.30, 1.30), (-55, -10, 0)),
        (36, (0.00, 0.49, 2.60), (35, 0, 0)),      # 7 Dec: the spread net lands on the water ~3 m out, in view
        (42, (0.00, 0.40, 2.40), (40, 0, 0)),      # (was -0.55 / -0.70 / -0.35: it sank out of sight); the hand
        (47, (0.00, 0.10, 1.20), (20, 0, 0)),      # keeps the hand line, the net gathers as it is hauled in
        (51, (0.00, -0.08, 0.30), (5, 0, 0)),
        (54, (0, 0, 0), (0, 0, 0)),
    ],
    "EmberLempar": [           # 1.6 s bucket / magnet on a rope: swing it back, toss it out, it fills / sticks,
        (0, (0, 0, 0), (0, 0, 0)),                  # haul it back hand over hand
        (8, (0.03, -0.05, -0.08), (35, 0, 0)),
        (15, (0.00, 0.12, 0.40), (-55, 0, 0)),
        (22, (0.00, 0.45, 1.60), (-15, 0, 0)),     # 7 Dec: arcs up and lands on the water ~2.5 m out, in view
        (28, (0.00, 0.30, 2.10), (0, 0, 0)),       # (was -0.60 / -1.00 / -0.55: under the water); the fist keeps
        (36, (0.00, 0.15, 1.00), (10, 0, 0)),      # the rope coil, only the bucket flies
        (43, (0.00, -0.12, 0.25), (5, 0, 0)),
        (48, (0, 0, 0), (0, 0, 0)),
    ],
    "CapitJepit": [            # 1.0 s grabber / tongs: reach down to the item, squeeze, lift it out, bring it in
        (0, (0, 0, 0), (0, 0, 0)),
        (7, (-0.02, -0.08, 0.22), (35, 0, -3)),
        (13, (-0.02, -0.09, 0.23), (37, 0, -3)),
        (19, (0.00, 0.05, 0.06), (-15, 0, 0)),
        (24, (0.00, 0.02, -0.03), (-6, 0, 0)),
        (30, (0, 0, 0), (0, 0, 0)),
    ],
    "PompaSedot": [            # 1.2 s pump / siphon: point the nozzle down, three strokes, lift out
        (0, (0, 0, 0), (0, 0, 0)),
        (6, (0.00, -0.05, 0.10), (25, 0, 0)),
        (10, (0.00, 0.05, 0.10), (20, 0, 0)),
        (14, (0.00, -0.07, 0.10), (28, 0, 0)),
        (18, (0.00, 0.05, 0.10), (20, 0, 0)),
        (22, (0.00, -0.07, 0.10), (28, 0, 0)),
        (26, (0.00, 0.05, 0.10), (20, 0, 0)),
        (30, (0.00, -0.02, 0.05), (10, 0, 0)),
        (36, (0, 0, 0), (0, 0, 0)),
    ],
    # 7 Dec (JC): capit revisions. The garden fork jabs, the snake grabber thrusts and pinches (player_arms.ACTION_KEYS
    # works its jaws), the hand siphon is pumped with both hands, shaking back and forth while it sucks.
    "GarpuTusuk": [            # 1.0 s garden fork: draw back, three quick jabs forward-down into the water, settle
        (0, (0, 0, 0), (0, 0, 0)),
        (4, (0.02, 0.02, -0.10), (28, 0, 0)),
        (7, (-0.03, -0.05, 0.20), (34, -2, 0)),
        (10, (0.01, 0.00, -0.04), (28, 0, 0)),
        (13, (-0.03, -0.05, 0.20), (34, -2, 0)),
        (16, (0.01, 0.00, -0.04), (28, 0, 0)),
        (19, (-0.03, -0.05, 0.22), (35, -2, 0)),
        (24, (0.00, 0.00, -0.03), (12, 0, 0)),
        (30, (0, 0, 0), (0, 0, 0)),
    ],
    "CapitUlarJepit": [        # 1.0 s snake grabber held like the pole scoops (Idle_Pole: tip in the middle of the screen,
        (0, (0, 0, 0), (0, 0, 0)),                  # camera axes): draw back, thrust straight ahead, the jaws pinch the
        (5, (0.01, 0.02, -0.10), (-3, 0, 0)),       # item (frames 10-13), lift it out, bring it in, jaws open
        (10, (-0.01, -0.02, 0.28), (6, 0, 0)),
        (14, (-0.01, -0.02, 0.28), (6, 0, 0)),
        (20, (0.00, 0.04, 0.08), (-8, 0, 0)),
        (25, (0.00, 0.01, -0.02), (-2, 0, 0)),
        (30, (0, 0, 0), (0, 0, 0)),
    ],
    "PompaSiphon": [           # 1.2 s hand siphon, both hands: lower the foot valve into the water, shake it back and
        (0, (0, 0, 0), (0, 0, 0)),                  # forth to suck (short quick strokes), lift out
        (6, (0.00, -0.06, 0.08), (12, 0, 0)),
        (9, (0.00, -0.06, 0.13), (14, 0, 0)),
        (12, (0.00, -0.06, 0.05), (12, 0, 0)),
        (15, (0.00, -0.06, 0.13), (14, 0, 0)),
        (18, (0.00, -0.06, 0.05), (12, 0, 0)),
        (21, (0.00, -0.06, 0.13), (14, 0, 0)),
        (24, (0.00, -0.06, 0.05), (12, 0, 0)),
        (27, (0.00, -0.06, 0.12), (14, 0, 0)),
        (31, (0.00, -0.02, 0.04), (5, 0, 0)),
        (36, (0, 0, 0), (0, 0, 0)),
    ],
    "PompaMesinSedot": [       # 1.2 s engine pump (7 Dec JC v3): push it out a little, the running engine shakes the fist while
        (0, (0, 0, 0), (0, 0, 0)),                  # the left hand dips the hose nozzle into the water and sweeps it
        (6, (0.00, -0.005, 0.05), (2, 0, 0)),       # (player_arms.LOAD_SWING), straighten up
        (9, (0.004, -0.005, 0.055), (3, 0, 1)),
        (12, (-0.004, -0.01, 0.05), (2, 0, -1)),
        (15, (0.004, -0.005, 0.055), (3, 0, 1)),
        (18, (-0.004, -0.01, 0.05), (2, 0, -1)),
        (21, (0.004, -0.005, 0.055), (3, 0, 1)),
        (24, (-0.004, -0.01, 0.05), (2, 0, -1)),
        (30, (0.00, 0.00, 0.025), (1, 0, 0)),
        (36, (0, 0, 0), (0, 0, 0)),
    ],
    # J3: taking a tool up, emptying the load at a station / drop box, and the Q dump into the river.
    "AmbilAlat": [             # 0.7 s pick the tool up from below into the hold
        (0, (0.05, -0.32, -0.05), (60, 0, 15)),
        (10, (0.02, -0.06, 0.02), (14, 0, 4)),
        (21, (0, 0, 0), (0, 0, 0)),
    ],
    "SetorMuatan": [           # 1.0 s lower the load forward, tip it out, shake, back
        (0, (0, 0, 0), (0, 0, 0)),
        (8, (0.00, -0.16, 0.22), (40, 0, 0)),
        (14, (0.00, -0.18, 0.25), (58, 0, -25)),
        (18, (0.00, -0.15, 0.25), (54, 0, -32)),
        (21, (0.00, -0.18, 0.25), (58, 0, -25)),
        (25, (0.00, -0.08, 0.12), (24, 0, -8)),
        (30, (0, 0, 0), (0, 0, 0)),
    ],
    "BuangMuatan": [           # 0.9 s Q dump: swing out to the right over the water, turn it over, shake, back
        (0, (0, 0, 0), (0, 0, 0)),
        (7, (0.12, 0.04, 0.14), (-15, 25, 0)),
        (13, (0.15, 0.00, 0.26), (50, 30, -25)),
        (16, (0.15, -0.03, 0.26), (56, 30, -32)),
        (19, (0.15, 0.00, 0.26), (50, 30, -25)),
        (23, (0.06, 0.00, 0.08), (15, 10, -8)),
        (27, (0, 0, 0), (0, 0, 0)),
    ],
}
TAKES = {name: keys[-1][0] for name, keys in KEYS.items()}
# KaliPlayerController parents +Z-head tools with this localRotation (kept under ToolHolder), then turns them
# TOOL_ROLL deg about their own handle (Unity local up): the palm-out grip (player_arms GRIP roll 345, 7 Dec) turned
# the hand round the shaft, and the roll keeps every tool facing as before (tool +X data = up in the hand).
TOOL_LOCAL_EULER = (65, -8, 0)
MINUS_Z_EULER = (-18, -8, 0)             # KaliPlayerController: -Z (hanging) tools under ToolHolder
TOOL_ROLL = -90
SOCKET_IN_CAMERA = (0.30, -0.22, 0.68)      # KaliToolSwingSetup.cs


def unity_bone_world(pos, euler):
    """Unity local (pos, Euler) of ToolHolder -> Blender world matrix of the bone."""
    # Unity reads a bone node as F * W * S (axis map F, right->left handed flip S on the local axes).
    m = (rc._F.inverted() @ rc.unity_euler_matrix(euler) @ S_FLIP).to_4x4()
    m.translation = rc.unity_to_blender_vec(pos)
    return m


def tool_world(holder_world, euler=TOOL_LOCAL_EULER):
    """World matrix of a tool mesh (Blender data, grip at origin) parented under ToolHolder in Unity."""
    roll = rc.unity_euler_matrix((0, TOOL_ROLL, 0)) if euler == TOOL_LOCAL_EULER else rc.unity_euler_matrix((0, 0, 0))
    m = (holder_world.to_3x3() @ S_FLIP @ rc.unity_euler_matrix(euler) @ roll @ rc._F).to_4x4()
    m.translation = holder_world.translation
    return m


def build_rig():
    return rc.build_armature(RIG_NAME, [(BONE, (0, 0, 0), (0, 0.15, 0), None, True)], matrix_world=RIG_MATRIX)


def pose_at(arm, take, f):
    """ToolHolder as the arms move it (player_arms.take_states): KEYS are what the arm follows, within its reach."""
    from . import player_arms as PA
    m = arm.matrix_world.inverted() @ PA.take_states(take)[f]["H"]
    basis = arm.data.bones[BONE].matrix_local.inverted() @ m
    return {BONE: (basis.to_quaternion(), basis.translation.copy())}


def build_actions(arm):
    for take, frames in TAKES.items():
        rc.key_action(arm, take, frames, lambda f, t=take: pose_at(arm, t, f))
