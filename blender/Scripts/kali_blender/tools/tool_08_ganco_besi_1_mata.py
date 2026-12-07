"""Ganco kecil - short Indonesian hand gancu (porter / drum hand hook), +Z head.

Wooden grip (0.13 m x 0.035 m) held in the fist, forged steel shank (0.25 m), ONE J-shaped hook
(~190 deg curl) with a ~0.05 m throat between the sharpened point and the shank; the point is
aimed back toward the hand. Origin at the centre of the grip. Total length ~0.42 m.
"""
import bpy  # must be first
from math import cos, radians, sin
from mathutils import Vector
from kali_blender import tools_common as tc

SPEC = {
    "index": 8,
    "name": "SM_Tool_GancoBesi1Mata",
    "label": "Ganco kecil (short hand hook)",
    "head_dir": "+Z",
    "palette": [
        ("#9c6b3c", 0.0, 0.30),  # 0 wooden grip
        ("#4a3b33", 0.6, 0.25),  # 1 forged iron shank, rust-dark
        ("#6b6e72", 0.9, 0.50),  # 2 steel hook and ferrule
    ],
}

GRIP_HALF = 0.065              # grip 0.13 m long, centred on the origin
GRIP_R = 0.0175                # 0.035 m diameter
SHANK_TOP = 0.315              # shank 0.25 m long above the grip
HOOK_R = 0.032                 # centreline radius of the hook; bowl fits the 0.035 m grip
WIRE_R = 0.0085
HOOK_END = -20                 # hook sweeps 200 deg (180 -> -20), tip aimed back toward the hand
HOOK_CZ = SHANK_TOP            # hook arc centre height; arc centre sits at x = HOOK_R so its left point meets the shank


def _add(op, **kw):
    getattr(bpy.ops.mesh, "primitive_%s_add" % op)(**kw)
    return bpy.context.object


def _seg(p, q, r0, r1=None, verts=8):
    """Cone segment from p (radius r0) to q (radius r1, default r0)."""
    p, q = Vector(p), Vector(q)
    d = q - p
    obj = _add("cone", vertices=verts, radius1=r0, radius2=r0 if r1 is None else r1,
               depth=d.length, end_fill_type="NGON", location=tuple((p + q) / 2))
    obj.rotation_mode = "QUATERNION"
    obj.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(d.normalized())
    return obj


def build():
    parts = []

    # straight wooden grip held in the fist, centred on the origin
    grip = _add("cylinder", vertices=12, radius=GRIP_R, depth=2 * GRIP_HALF,
                end_fill_type="NGON", location=(0, 0, 0))
    parts.append(tc.tag(grip, 0))

    # steel ferrule where the shank leaves the grip
    parts.append(tc.tag(_add("cylinder", vertices=10, radius=0.0115, depth=0.012,
                             end_fill_type="NGON", location=(0, 0, GRIP_HALF + 0.004)), 2))

    # forged shank, straight up +Z to the hook
    parts.append(tc.tag(_seg((0, 0, GRIP_HALF + 0.01), (0, 0, SHANK_TOP), 0.0085, verts=8), 1))

    # ONE J-hook: arc in the XZ plane from the shank top (180 deg) over the top (90), down the outside
    # (0 deg) and back toward the hand, ending at -10 deg. The throat is the gap between the point and the shank.
    angles = list(range(180, HOOK_END - 1, -10))        # 180 .. -10 (20 points)
    n = len(angles) - 1
    pts = [(HOOK_R + HOOK_R * cos(radians(a)), 0.0, HOOK_CZ + HOOK_R * sin(radians(a))) for a in angles]
    for i, (p, q) in enumerate(zip(pts[:-1], pts[1:])):
        r0 = WIRE_R - (WIRE_R - 0.0045) * i / n
        r1 = WIRE_R - (WIRE_R - 0.0045) * (i + 1) / n
        parts.append(tc.tag(_seg(p, q, r0, r1, verts=8), 2))

    # sharpened point: short cone continuing the arc's tangent at the tip (heads back toward the hand)
    a = radians(angles[-1])
    tangent = Vector((sin(a), 0.0, -cos(a))).normalized()   # direction of decreasing angle
    tip = Vector(pts[-1])
    parts.append(tc.tag(_seg(tip, tip + tangent * 0.014, 0.0045, 0.0, verts=6), 2))

    return parts
