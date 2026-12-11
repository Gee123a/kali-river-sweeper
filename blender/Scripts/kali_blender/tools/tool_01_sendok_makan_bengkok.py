"""Sendok makan bengkok - bent stainless dining spoon used to flick caps and sachets.

Grip on the flat handle at the origin; the oval bowl sits at +Z after a ~25 deg bend about Y.
5 Dec: one lofted body shaped like a real spoon instead of a cylinder + lens: flat handle widening to its end, thin
neck, egg-shaped bowl, rounded underneath (cembung).
7 Dec: the hollow (cekung) faces +X and the bend tips the bowl towards it. The hand (ToolHolder + the
controller's Euler(65, -8, 0) and -90 deg handle roll) turns tool +X up, so the spoon digs and lifts with its hollow, like a ladle.
On +Y it faced right in first person and scooped with its back.
"""
import bpy  # must be first
from math import radians, sin, cos
from kali_blender import tools_common as tc

SPEC = {
    "index": 1,
    "name": "SM_Tool_SendokMakanBengkok",
    "label": "Sendok makan bengkok (bent dining spoon)",
    "head_dir": "+Z",
    "palette": [
        ("#c9ced3", 1.0, 0.80),  # 0 stainless steel
        ("#c8402a", 0.0, 0.40),  # 1 red electrical tape
    ],
}

BEND = radians(25)
D = (sin(BEND), 0.0, cos(BEND))   # direction of the bent section (rotation about Y)
J = (0.0, 0.0, 0.01)              # bend joint, on the handle axis
BOWL_S = 0.065                    # distance from the joint to the bowl centre along D


def _add(op, **kw):
    getattr(bpy.ops.mesh, "primitive_%s_add" % op)(**kw)
    return bpy.context.object


def _flat_cyl(loc, rx, ry, depth, rot=(0, 0, 0), verts=8):
    """Cylinder with a flattened (elliptical) cross-section along local X/Y."""
    o = _add("cylinder", vertices=verts, radius=1.0, depth=depth, location=loc, rotation=rot)
    o.scale = (rx, ry, 1.0)
    return o


HANDLE_L = 0.085      # handle end (z -0.075) to the bend at J
BOWL_L = 0.090        # bend to the bowl tip (bowl centre ~0.065 along the bent direction, as before)


def _profile(u):
    """(half width, dish depth, thickness) at distance u along the spoon from the handle end (metres)."""
    import math
    if u <= HANDLE_L:                                   # handle: widest at the end, narrowing into the neck
        t = u / HANDLE_L
        return 0.0105 - 0.0068 * t ** 1.3, 0.0008, 0.0026
    v = (u - HANDLE_L) / BOWL_L                         # short neck, then an oval bowl rounded at both ends
    neck = 0.22
    if v < neck:
        w = 0.0034 + 0.0016 * (v / neck) ** 2
        return w, 0.0006, 0.0022
    e = (v - 0.61) / 0.39                               # -1 at the bowl's back edge, +1 at its tip
    w = 0.0195 * math.sqrt(max(1.0 - e * e, 0.0)) ** 0.85
    return max(w, 0.0050 if e < 0 else 0.0012), 0.0080 * max(1.0 - e * e, 0.0) ** 0.7, 0.0018


def _spoon_body():
    """Loft of curved cross-sections: hollow (concave) top, rounded (convex) underside, turned to +X, bent at J."""
    from mathutils import Matrix, Vector
    n, count = 8, 24
    total = HANDLE_L + BOWL_L
    verts, faces = [], []
    for k in range(count):
        u = total * k / (count - 1)
        w, d, th = _profile(u)
        z = -0.075 + u
        sag = 0.0015 if u > HANDLE_L else 0.0
        for i in range(n + 1):                          # top surface, left -> right
            x = -1 + 2 * i / n
            verts.append((x * w, -d * (1 - x * x), z))
        for i in range(n, -1, -1):                      # underside, right -> left: follows the dish (convex)
            x = -1 + 2 * i / n
            verts.append((x * w * 0.97, -d * (1 - x * x) - th - sag * (1 - x * x), z))
    m = 2 * (n + 1)
    for k in range(count - 1):
        for i in range(m):
            a, b = k * m + i, k * m + (i + 1) % m
            faces.append((a, b, b + m, a + m))
    faces.append(tuple(range(m))[::-1])
    faces.append(tuple((count - 1) * m + i for i in range(m)))
    faces = [f[::-1] for f in faces]    # 9 Dec (JC): the loft wound inward (signed volume < 0): back faces showed in Unity
    verts = [(y, -x, z) for x, y, z in verts]           # hollow +Y -> +X (-90 deg about Z): it faces up in the hand
    bend = Matrix.Translation(J) @ Matrix.Rotation(BEND, 4, "Y") @ Matrix.Translation(tuple(-c for c in J))
    verts = [tuple(bend @ Vector(v)) if v[2] > J[2] else v for v in verts]
    me = bpy.data.meshes.new("SpoonBody")
    me.from_pydata(verts, [], faces)
    me.validate()
    me.update()
    ob = bpy.data.objects.new("SpoonBody", me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def build():
    parts = [tc.tag(_spoon_body(), 0)]

    # small hanging eyelet at the butt end of the handle
    parts.append(tc.tag(_add("torus", major_segments=16, minor_segments=4, major_radius=0.008,
                             minor_radius=0.0022, location=(0, 0, -0.075),
                             rotation=(0, radians(90), 0)), 0))

    # red electrical tape wrap on the straight handle
    parts.append(tc.tag(_flat_cyl((0, 0, -0.02), 0.0036, 0.0085, 0.03, verts=10), 1))
    return parts
