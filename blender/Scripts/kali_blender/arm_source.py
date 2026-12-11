"""Source skin for SK_PlayerArms: a realistic right forearm + hand (Blender Studio "Human Base Meshes" v1.4.1, CC0,
GEO-body_male_realistic at multires level 1), cut below the shoulder and stored in SRC_BLEND as object SRC_ARM.

Its finger joints (JOINTS, source metres, z up, the arm hanging at the side, palm toward the thigh) were measured
9 Dec (JC) from the mesh: fingertips = farthest points from the wrist, a geodesic band walked from each tip gives the
finger's centre line, the web is where the band widens past 1.45x the finger width, the MCP joint 17-22 mm on into
the palm along the finger's own axis, PIP / DIP at 0.46 : 0.29 : 0.25 of MCP -> tip. Thumb: IP 28 mm and MCP 60 mm
from the tip along its centre line, CMC 46 mm on toward the radial side of the wrist. Checked on renders.
The left arm is this one mirrored in x.
"""
import os

import bpy  # noqa: F401
from mathutils import Vector

SRC_BLEND = os.path.join(os.path.dirname(__file__), "..", "..", "Modelling", "Characters", "SRC_HumanBase_ArmR.blend")
SRC_ARM = "SRC_Arm_R"
# [first joint, ..., tip]: fingers MCP, PIP, DIP, tip; thumb CMC, MCP, IP, tip
JOINTS = {
    "Thumb": ((-0.3688, -0.1013, 0.8677), (-0.3693, -0.1354, 0.8368), (-0.3695, -0.1590, 0.8173), (-0.3692, -0.1790, 0.8061)),
    "Index": ((-0.4087, -0.1204, 0.8216), (-0.4181, -0.1462, 0.7848), (-0.4198, -0.1600, 0.7601), (-0.4192, -0.1692, 0.7411)),
    "Middle": ((-0.4132, -0.0979, 0.8099), (-0.4293, -0.1236, 0.7684), (-0.4321, -0.1362, 0.7390), (-0.4348, -0.1452, 0.7182)),
    "Ring": ((-0.4173, -0.0852, 0.8050), (-0.4294, -0.0981, 0.7602), (-0.4280, -0.1065, 0.7324), (-0.4290, -0.1142, 0.7128)),
    "Pinky": ((-0.4112, -0.0660, 0.7984), (-0.4201, -0.0637, 0.7615), (-0.4234, -0.0623, 0.7377), (-0.4268, -0.0644, 0.7210)),
}
CHAINS = ("Thumb", "Index", "Middle", "Ring", "Pinky")
# wrist and elbow joint centres: centroids of the skin in these height bands (narrowest wrist, elbow crease)
WRIST_BAND, ELBOW_BAND = (0.884, 0.894), (1.075, 1.090)
_CACHE = {}


def _mirror(v, side):
    return Vector((-v[0], v[1], v[2])) if side == "L" else Vector(v)


def load(side):
    """(verts, faces, joints, wrist, elbow) of the source arm in source space, mirrored for the left arm (faces
    flipped so they still face out)."""
    if side in _CACHE:
        return _CACHE[side]
    if "R" not in _CACHE:
        with bpy.data.libraries.load(SRC_BLEND) as (src, dst):
            dst.meshes = [n for n in src.meshes if n == SRC_ARM]
        me = dst.meshes[0]
        verts = [v.co.copy() for v in me.vertices]
        faces = [tuple(p.vertices) for p in me.polygons]
        bpy.data.meshes.remove(me)

        def band(z0, z1):
            sel = [v for v in verts if z0 <= v.z < z1]
            return sum(sel, Vector()) / len(sel)
        _CACHE["R"] = (verts, faces, {k: [Vector(p) for p in v] for k, v in JOINTS.items()}, band(*WRIST_BAND),
                       band(*ELBOW_BAND))
    if side == "L":
        verts, faces, joints, wrist, elbow = _CACHE["R"]
        _CACHE["L"] = ([_mirror(v, "L") for v in verts], [f[::-1] for f in faces],
                       {k: [_mirror(p, "L") for p in v] for k, v in joints.items()}, _mirror(wrist, "L"),
                       _mirror(elbow, "L"))
    return _CACHE[side]
