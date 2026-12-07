"""Ember cat 20 L - weighted 20 L paint bucket on a rope, lead rim sinkers, -Z body."""
import bpy  # must be first
from math import cos, pi, radians, sin
from mathutils import Vector
from kali_blender import tools_common as tc

SPEC = {
    "index": 9,
    "name": "SM_Tool_EmberCat20L",
    "label": "Ember cat 20 L (weighted paint bucket on rope)",
    "head_dir": "-Z",
    "palette": [
        ("#2e6fb5", 0.0, 0.35),  # 0 blue plastic bucket and rim bead
        ("#4b4f56", 0.6, 0.25),  # 1 lead rim sinker blocks
        ("#9aa0a6", 0.9, 0.50),  # 2 wire bail
        ("#c9a46a", 0.0, 0.30),  # 3 rope
        ("#222222", 0.0, 0.30),  # 4 hand grip
    ],
}

BUCKET_TOP = -0.28    # rim height (z) before the load is moved under the coil
BUCKET_H = 0.36
BAIL_R = 0.15
# 7 Dec (JC): the fist grips the rope coil itself (it sat inside the coil, holding air). The coil stands in the XZ plane
# beside the grip axis, its rim through the origin; the rope runs from the coil's bottom to the bail, and in a throw only
# the bucket flies (piece "Load"), the rope (piece "Rope") stretching after it while the hand keeps the coil.
COIL_R = 0.06
LOAD_X, LOAD_DZ = COIL_R, -0.03                  # the bucket hangs straight under the coil's bottom
ROPE_TOP = (COIL_R, 0.0, -COIL_R)
BAIL_TOP = (LOAD_X, 0.0, BUCKET_TOP + BAIL_R + LOAD_DZ)
SPEC["pivots"] = {"Rope": ROPE_TOP, "Load": BAIL_TOP}


def _add(op, **kw):
    getattr(bpy.ops.mesh, "primitive_%s_add" % op)(**kw)
    return bpy.context.object


def _seg(p, q, r, verts=8):
    p, q = Vector(p), Vector(q)
    d = q - p
    obj = _add("cylinder", vertices=verts, radius=r, depth=d.length, end_fill_type="NGON",
               location=tuple((p + q) / 2))
    obj.rotation_mode = "QUATERNION"
    obj.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(d.normalized())
    return obj


def build():
    parts, load = [], []

    # coiled rope: two turns side by side, gripped on their rim at the origin
    for y in (-0.011, 0.011):
        ring = _add("torus", major_segments=14, minor_segments=5, major_radius=COIL_R,
                    minor_radius=0.010, location=(COIL_R, y, 0.0), rotation=(radians(90), 0, 0))
        parts.append(tc.tag(ring, 3))

    # rope from the coil down to the bail apex (stretches in a throw)
    parts.append(tc.tag(_seg(ROPE_TOP, BAIL_TOP, 0.006), 3, "Rope"))

    # wire bail: arc over the rim in the XZ plane, ends on the rim at +X and -X
    pts = [(BAIL_R * cos(radians(a)), 0.0, BUCKET_TOP + BAIL_R * sin(radians(a)))
           for a in range(0, 181, 30)]
    for p, q in zip(pts[:-1], pts[1:]):
        load.append(tc.tag(_seg(p, q, 0.0035, 6), 2))

    # 20 L bucket: tapered cone, narrow bottom, top diameter 0.30 m, body hangs to -Z. Open top (7 Dec: it was capped
    # like a lid), closed bottom, and an inner wall so the open one-sided body shows no hole from inside.
    bucket = _add("cone", vertices=16, radius1=0.13, radius2=0.15, depth=BUCKET_H,
                  end_fill_type="NOTHING", location=(0, 0, BUCKET_TOP - BUCKET_H / 2))
    load.append(tc.tag(bucket, 0))
    load.append(tc.tag(_add("cylinder", vertices=16, radius=0.13, depth=0.004, end_fill_type="NGON",
                            location=(0, 0, BUCKET_TOP - BUCKET_H + 0.002)), 0))
    inner = _add("cone", vertices=16, radius1=0.126, radius2=0.146, depth=BUCKET_H - 0.004,
                 end_fill_type="NOTHING", location=(0, 0, BUCKET_TOP - BUCKET_H / 2 + 0.002))
    inner.data.flip_normals()
    load.append(tc.tag(inner, 0))

    # rolled rim bead
    rim = _add("torus", major_segments=16, minor_segments=4, major_radius=0.15,
               minor_radius=0.008, location=(0, 0, BUCKET_TOP))
    load.append(tc.tag(rim, 0))

    # five lead sinker blocks clamped around the rim
    for ang in (60, 120, 210, 270, 330):
        box = _add("cube", size=1.0, location=(0.158 * cos(radians(ang)),
                                               0.158 * sin(radians(ang)), BUCKET_TOP - 0.005),
                   rotation=(0, 0, radians(ang)))
        box.scale = (0.035, 0.05, 0.045)
        load.append(tc.tag(box, 1))

    for o in load:                                   # under the coil, thrown on its own
        o.location += Vector((LOAD_X, 0.0, LOAD_DZ))
        o["kali_piece"] = "Load"
    return parts + load
