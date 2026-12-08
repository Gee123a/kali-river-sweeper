"""Ganco tombak - long pike pole (galah pengait) 2.3 m, steel spear point + recurved side hook, +Z head.

Grip at the origin (front hand). Butt ends 0.40 m behind the origin so it does not stab the camera.
The hook opens toward the tip and curls back toward the handle: it catches a drum rim or rope and pulls.
"""
import bpy  # must be first
from mathutils import Vector
from kali_blender import tools_common as tc

SPEC = {
    "index": 17,
    "name": "SM_Tool_SenapanPanahTali",
    "label": "Ganco tombak (galah pengait / pike pole)",
    "head_dir": "+Z",
    "palette": [
        ("#b58b4c", 0.0, 0.30),   # 0 bamboo petung pole and butt cap
        ("#9aa3ab", 1.0, 0.70),   # 1 forged steel spear point, hook and socket collar
        ("#1d1d1d", 0.0, 0.35),   # 2 rubber / tape grip wraps
        ("#b89968", 0.0, 0.20),   # 3 rope lashing binding the hook
    ],
}

POLE_BOT, POLE_TOP = -0.40, 1.90   # 2.30 m straight pole, head at +Z
POLE_R = 0.0175                    # 35 mm diameter
FRONT_GRIP_Z = 0.0                 # origin: front hand
REAR_GRIP_Z = -0.33                # rear hand, kept clear of the butt
SPEAR_BASE = POLE_TOP
SPEAR_LEN = 0.18


def _add(op, **kw):
    getattr(bpy.ops.mesh, "primitive_%s_add" % op)(**kw)
    return bpy.context.object


def _cyl(loc, r, depth, verts):
    return _add("cylinder", vertices=verts, radius=r, depth=depth, end_fill_type="NGON", location=loc)


def _seg(p, q, r, verts=6):
    """Cylinder segment from point p to point q (used for the hook wire)."""
    p, q = Vector(p), Vector(q)
    d = q - p
    obj = _add("cylinder", vertices=verts, radius=r, depth=d.length, end_fill_type="NGON",
               location=tuple((p + q) / 2))
    obj.rotation_mode = "QUATERNION"
    obj.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(d.normalized())
    return obj


def build():
    parts = []

    # straight bamboo pole, butt at -0.40 m, head end at +1.90 m
    parts.append(tc.tag(_cyl((0, 0, (POLE_BOT + POLE_TOP) / 2), POLE_R,
                             POLE_TOP - POLE_BOT, 12), 0))

    # front-hand wrap (origin) and rear-hand wrap
    parts.append(tc.tag(_cyl((0, 0, FRONT_GRIP_Z), POLE_R + 0.003, 0.10, 12), 2))
    parts.append(tc.tag(_cyl((0, 0, REAR_GRIP_Z), POLE_R + 0.003, 0.09, 12), 2))

    # steel socket collar sleeved over the pole tip
    parts.append(tc.tag(_cyl((0, 0, POLE_TOP - 0.015), 0.022, 0.04, 12), 1))

    # forged spear point at the very tip
    spear = _add("cone", vertices=10, radius1=0.018, radius2=0.0, depth=SPEAR_LEN,
                 end_fill_type="NGON", location=(0, 0, SPEAR_BASE + SPEAR_LEN / 2))
    parts.append(tc.tag(spear, 1))

    # recurved side hook in the XZ plane: out from the pole below the socket, round, and the tip
    # curls back toward the handle (-Z). Tip sits ~0.077 m from the pole = hook opening.
    hook = [(0.020, 0.0, 1.850), (0.060, 0.0, 1.870), (0.100, 0.0, 1.855),
            (0.108, 0.0, 1.800), (0.095, 0.0, 1.745)]
    for p, q in zip(hook[:-1], hook[1:]):
        parts.append(tc.tag(_seg(p, q, 0.0065, 8), 1))

    # rope lashing binding the hook to the pole just under its root
    for z in (1.815, 1.830, 1.845):
        parts.append(tc.tag(_cyl((0, 0, z), POLE_R + 0.0015, 0.008, 10), 3))

    return parts
