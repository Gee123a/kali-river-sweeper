"""Arit sabit panjang - long pole sickle (arit galah / egrek): 1.5 m wooden pole, metal ferrule
socket at the tip, and a crescent steel blade seated on the tip. The blade swings out to +X, curves
back down toward the user, and its sharp concave edge faces the user. Blade chord ~0.30 m, band
0.04 m wide at the base tapering to a point. The pole does not pass through the blade.

Grip at the origin (black wrap) ~0.75 m above the butt cap. 10 Dec v3 (JC: "megangnya lebih dalam, gagang mundurin"):
the pole, ferrule and blade sit HELD_DEEPER m back, the wrap stays in the fist.
"""
import bpy  # must be first
import bmesh
from math import atan2, cos, degrees, radians, sin, sqrt
from mathutils import Matrix, Vector
from kali_blender import tools_common as tc

SPEC = {
    "index": 11,
    "name": "SM_Tool_AritSabitPanjang",
    "label": "Arit sabit panjang (long pole sickle)",
    "head_dir": "+Z",
    "palette": [
        ("#9a6b3a", 0.0, 0.35),   # 0 wooden pole
        ("#c8ced6", 1.0, 0.75),   # 1 polished steel blade
        ("#5a6068", 1.0, 0.45),   # 2 ferrule, rivets, butt cap
        ("#1e1e1e", 0.0, 0.30),   # 3 black grip wrap
    ],
}

POLE_BOT, POLE_TOP = -0.40, 1.10
TIP = (0.0, POLE_TOP)       # blade base sits on the pole tip
BLADE_CHORD = 0.30          # tip-to-base straight distance
BLADE_C = (0.13, 0.99)      # centre of the blade arc (x, z): below the blade so the edge faces the user
BASE_WIDTH = 0.04           # band width at the base, tapering to a point at the tip
HALF_T = 0.003              # half blade thickness along Y
HELD_DEEPER = 0.35         # m everything but the grip wrap moves down the pole axis


def _add(op, **kw):
    getattr(bpy.ops.mesh, "primitive_%s_add" % op)(**kw)
    return bpy.context.object


def _cyl(loc, r, depth, verts, rot=(0, 0, 0)):
    return _add("cylinder", vertices=verts, radius=r, depth=depth, end_fill_type="NGON",
                location=loc, rotation=rot)


def _blade_arc(n=18):
    """Blade spine: arc about BLADE_C from the pole tip, sweeping clockwise (over the top, out to +X,
    back down) until the straight tip-to-tip chord reaches BLADE_CHORD. Returns (points, radii, angles)."""
    cx, cz = BLADE_C
    rad = sqrt((TIP[0] - cx) ** 2 + (TIP[1] - cz) ** 2)
    a0 = atan2(TIP[1] - cz, TIP[0] - cx)

    def at(a):
        return (cx + rad * cos(a), cz + rad * sin(a))

    lo, hi = 0.0, radians(300)            # bisection on the sweep angle
    for _ in range(60):
        mid = (lo + hi) / 2
        p = at(a0 - mid)
        if sqrt((p[0] - TIP[0]) ** 2 + (p[1] - TIP[1]) ** 2) < BLADE_CHORD:
            lo = mid
        else:
            hi = mid
    sweep = (lo + hi) / 2
    angles = [a0 - sweep * i / n for i in range(n + 1)]
    return [at(a) for a in angles], rad, angles


def _crescent():
    """Crescent polygon in XZ: back (outer arc) from the tip to the point, then the sharp edge (inner arc,
    band narrowing from BASE_WIDTH to 0) back to the base. Tip point appears once."""
    pts, rad, angles = _blade_arc()
    cx, cz = BLADE_C
    n = len(angles) - 1
    edge = []
    for i in range(n - 1, -1, -1):
        w = BASE_WIDTH * (1 - i / n)
        a = angles[i]
        edge.append((cx + (rad - w) * cos(a), cz + (rad - w) * sin(a)))
    return pts + edge


def _prism(pts, half_t):
    """Extrude a closed XZ polygon symmetrically along Y into a solid mesh object."""
    bm = bmesh.new()
    front = [bm.verts.new((x, -half_t, z)) for x, z in pts]
    back = [bm.verts.new((x, half_t, z)) for x, z in pts]
    bm.faces.new(front)
    bm.faces.new(list(reversed(back)))
    n = len(pts)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new([front[i], front[j], back[j], back[i]])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    me = bpy.data.meshes.new("AritBlade")
    bm.to_mesh(me)
    bm.free()
    obj = bpy.data.objects.new("AritBlade", me)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def build():
    parts = []

    # wooden pole, butt at -0.4 m, grip ~0.4 m above it, top under the ferrule
    pole_len = POLE_TOP - POLE_BOT
    parts.append(tc.tag(_cyl((0, 0, (POLE_TOP + POLE_BOT) / 2), 0.017, pole_len, 12), 0))

    # black grip wrap around the origin (hand grip)
    parts.append(tc.tag(_cyl((0, 0, 0.01), 0.021, 0.12, 10), 3))

    # steel butt cap
    parts.append(tc.tag(_cyl((0, 0, POLE_BOT + 0.005), 0.019, 0.01, 10), 2))

    # metal ferrule wrapping the pole top where the blade is seated
    parts.append(tc.tag(_cyl((0, 0, 0.99), 0.024, 0.22, 10), 2))
    # two rivets through the ferrule, one each side of the blade seat
    for z in (0.94, 1.05):
        parts.append(tc.tag(_cyl((0.0, 0.0, z), 0.0045, 0.012, 6, rot=(0, radians(90), 0)), 2)
                     if False else tc.tag(_cyl((0.026, 0.0, z), 0.0045, 0.006, 6, rot=(0, radians(90), 0)), 2))
        parts.append(tc.tag(_cyl((-0.026, 0.0, z), 0.0045, 0.006, 6, rot=(0, radians(90), 0)), 2))

    # crescent steel blade, curving out from the ferrule and hooking back over the top
    blade_pts = _crescent()
    blade = _prism(blade_pts, HALF_T)
    parts.append(tc.tag(blade, 1))
    for p in parts[:1] + parts[2:]:
        p.matrix_world = Matrix.Translation((0, 0, -HELD_DEEPER)) @ p.matrix_world
    return parts
