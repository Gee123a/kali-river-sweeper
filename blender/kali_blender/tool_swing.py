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
BLEND_PATH = "blender/Anim_PlayerToolSwing.blend"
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
    "GancoHookSwing": [        # 0.7 s: raise, strike forward-down, bite, yank back
        (0, (0, 0, 0), (0, 0, 0)),
        (5, (0.02, 0.15, -0.12), (-42, 0, 6)),
        (9, (-0.01, -0.06, 0.18), (38, -2, -4)),
        (11, (-0.02, -0.11, 0.22), (50, -2, -6)),
        (13, (-0.02, -0.11, 0.20), (50, -2, -6)),
        (17, (0.01, -0.03, -0.12), (22, 0, 0)),
        (21, (0, 0, 0), (0, 0, 0)),
    ],
    "GergajiSweep": [          # 1.0 s petrol pole cutter (#19): lower the blade bar toward the water, sweep right to left
        # low across the surface, pull the cut mat back toward the player, settle
        (0, (0, 0, 0), (0, 0, 0)),
        (5, (0.14, -0.1, 0.16), (40, 40, 0)),
        (8, (0.1, -0.14, 0.24), (46, 30, -4)),
        (10, (0.043, -0.14, 0.24), (50, 30.0, -4)),
        (12, (-0.013, -0.14, 0.24), (50, 13.0, -4)),
        (14, (-0.07, -0.14, 0.24), (50, -4.0, -4)),
        (16, (-0.127, -0.14, 0.24), (50, -21.0, -4)),
        (18, (-0.183, -0.14, 0.24), (50, -38.0, -4)),
        (20, (-0.24, -0.14, 0.24), (50, -55.0, -4)),
        (22, (-0.24, -0.14, 0.24), (50, -55, 4)),
        (25, (-0.02, -0.06, -0.08), (25, -8, 0)),
        (30, (0, 0, 0), (0, 0, 0)),
    ],
    "TombakThrust": [          # 0.6 s pike-pole pull: raise and level, reach forward-down to the water, tilt so the
        (0, (0, 0, 0), (0, 0, 0)),                  # hook bites the rim, brief hold, strong pull back, settle
        (4, (0.02, 0.06, -0.10), (-30, 0, 4)),
        (8, (0.00, -0.04, 0.22), (40, -2, -3)),
        (10, (-0.01, -0.09, 0.30), (52, -3, -5)),
        (12, (-0.01, -0.09, 0.30), (52, -3, -5)),
        (15, (0.00, 0.03, -0.20), (-8, 0, 2)),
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
        (36, (0.00, -0.55, 2.60), (35, 0, 0)),
        (42, (0.00, -0.70, 2.40), (40, 0, 0)),
        (47, (0.00, -0.35, 1.20), (20, 0, 0)),
        (51, (0.00, -0.08, 0.30), (5, 0, 0)),
        (54, (0, 0, 0), (0, 0, 0)),
    ],
    "EmberLempar": [           # 1.6 s bucket / magnet on a rope: swing it back, toss it out, it fills / sticks,
        (0, (0, 0, 0), (0, 0, 0)),                  # haul it back hand over hand
        (8, (0.03, -0.05, -0.08), (35, 0, 0)),
        (15, (0.00, 0.12, 0.40), (-55, 0, 0)),
        (22, (0.00, -0.60, 2.00), (-15, 0, 0)),
        (28, (0.00, -1.00, 2.10), (0, 0, 0)),
        (36, (0.00, -0.55, 1.00), (10, 0, 0)),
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
# KaliPlayerController parents +Z-head tools with this localRotation (kept under ToolHolder).
TOOL_LOCAL_EULER = (65, -8, 0)
SOCKET_IN_CAMERA = (0.30, -0.22, 0.68)      # KaliToolSwingSetup.cs


def unity_bone_world(pos, euler):
    """Unity local (pos, Euler) of ToolHolder -> Blender world matrix of the bone."""
    # Unity reads a bone node as F * W * S (axis map F, right->left handed flip S on the local axes).
    m = (rc._F.inverted() @ rc.unity_euler_matrix(euler) @ S_FLIP).to_4x4()
    m.translation = rc.unity_to_blender_vec(pos)
    return m


def tool_world(holder_world, euler=TOOL_LOCAL_EULER):
    """World matrix of a tool mesh (Blender data, grip at origin) parented under ToolHolder in Unity."""
    m = (holder_world.to_3x3() @ S_FLIP @ rc.unity_euler_matrix(euler) @ rc._F).to_4x4()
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
