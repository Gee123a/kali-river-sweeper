import bpy  # must be first
import bmesh  # noqa: F401
from math import cos, pi, radians, sin
from mathutils import Vector
from kali_blender import tools_common as tc

SPEC = {
    "index": 18,
    "name": "SM_Tool_PompaMesinRumput49cc",
    "label": "Pompa mesin rumput 49cc (49cc brush-cutter vacuum pump)",
    "head_dir": "-Z",
    "palette": [
        ("#c62828", 0.2, 0.45),   # 0 red cylinder head and fins
        ("#9aa3ab", 0.9, 0.55),   # 1 aluminium muffler, impeller housing, nozzle
        ("#1c1c1c", 0.0, 0.30),   # 2 black D-handle, trigger and starter knob
        ("#2b2f33", 0.5, 0.35),   # 3 dark crankcase and impeller
        ("#e8b400", 0.0, 0.40),   # 4 yellow fuel tank
        ("#2a2a2a", 0.0, 0.60),   # 5 corrugated rubber suction hose
    ],
}


def _cyl(verts, radius, depth, loc, rot=(0.0, 0.0, 0.0)):
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=radius, depth=depth,
                                        location=loc, rotation=rot)
    return bpy.context.object


def _box(size, loc, rot=(0.0, 0.0, 0.0)):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=loc, rotation=rot)
    obj = bpy.context.object
    obj.scale = size
    obj.rotation_euler = rot
    return obj


def _cone(verts, r1, r2, depth, loc, rot=(0.0, 0.0, 0.0)):
    bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=r1, radius2=r2, depth=depth,
                                    location=loc, rotation=rot)
    return bpy.context.object


# 7 Dec (JC): one joined machine (handle frame bolted onto the head, drive coupling into the pump) and a short, floppy
# corrugated hose instead of floating rings. The hose leaves the pump, sags and curls to the tool's +X (the player's
# left when it hangs from the right fist) so the left hand can hold it just behind the nozzle, which points down.
HOSE_PATH = [(0.0, 0.0, -0.36), (0.0, 0.0, -0.44), (0.04, 0.05, -0.53), (0.13, 0.10, -0.58),
             (0.23, 0.11, -0.56), (0.30, 0.09, -0.50)]
HOSE_R, HOSE_RIB = 0.020, 0.003        # radius, corrugation depth (m)
NOZZLE_DIR = (0.0, 0.84, -0.53)        # straight down in view when the tool hangs from the fist (Idle_Hang)
NOZZLE_LEN = 0.13


def _catmull(pts, n):
    """n + 1 points on a Catmull-Rom curve through pts (ends clamped)."""
    p = [Vector(pts[0])] + [Vector(q) for q in pts] + [Vector(pts[-1])]
    out = []
    for k in range(n + 1):
        t = k / n * (len(pts) - 1)
        i = min(int(t), len(pts) - 2)
        u = t - i
        a, b, c, d = p[i], p[i + 1], p[i + 2], p[i + 3]
        out.append(0.5 * (2 * b + (c - a) * u + (2 * a - 5 * b + 4 * c - d) * u * u + (3 * b - a - 3 * c + d) * u ** 3))
    return out


def _tube(pts, radius, rib, sides=8, name="Hose"):
    """A closed corrugated tube swept along pts (parallel-transport frames), ribs alternating every ring."""
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    t0 = (pts[1] - pts[0]).normalized()
    nrm = t0.orthogonal().normalized()
    rings = []
    for k, c in enumerate(pts):
        t = (pts[min(k + 1, len(pts) - 1)] - pts[max(k - 1, 0)]).normalized()
        nrm = (nrm - t * nrm.dot(t)).normalized()
        bi = t.cross(nrm)
        r = radius + (rib if k % 2 else -rib) * (0 < k < len(pts) - 1)
        rings.append([bm.verts.new(c + (nrm * cos(2 * pi * s / sides) + bi * sin(2 * pi * s / sides)) * r)
                      for s in range(sides)])
    for a, b in zip(rings, rings[1:]):
        for s in range(sides):
            bm.faces.new((a[s], a[(s + 1) % sides], b[(s + 1) % sides], b[s]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    bm.to_mesh(me)
    bm.free()
    obj = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(obj)
    return obj


def build():
    parts = []
    # D-shaped top grip: bar through the origin, two stubs down onto a plate bolted to the engine head
    parts.append(tc.tag(_cyl(10, 0.014, 0.24, (0, 0, 0), (0, radians(90), 0)), 2))
    for x in (-0.12, 0.12):
        parts.append(tc.tag(_cyl(10, 0.013, 0.09, (x, 0, -0.045)), 2))
    parts.append(tc.tag(_box((0.27, 0.05, 0.012), (0, 0, -0.088)), 2))        # handle frame plate on the head
    parts.append(tc.tag(_box((0.03, 0.03, 0.05), (0, -0.03, -0.03)), 2))      # throttle trigger

    # 49cc engine pod: crankcase, red finned head, fuel tank, muffler, starter knob
    parts.append(tc.tag(_cyl(12, 0.042, 0.10, (0, 0, -0.21)), 3))
    parts.append(tc.tag(_cyl(12, 0.050, 0.06, (0, 0, -0.12)), 0))
    for z in (-0.105, -0.125, -0.145):
        parts.append(tc.tag(_cyl(12, 0.062, 0.007, (0, 0, z)), 0))           # cooling fins
    parts.append(tc.tag(_box((0.09, 0.06, 0.06), (0.075, 0, -0.14)), 4))     # fuel tank
    parts.append(tc.tag(_cyl(10, 0.028, 0.05, (-0.06, 0.02, -0.17), (0, radians(90), 0)), 1))
    parts.append(tc.tag(_cyl(10, 0.010, 0.02, (0, -0.055, -0.23), (radians(90), 0, 0)), 2))

    # volute impeller housing (snail shape): main casing, offset scroll, outlet spout
    parts.append(tc.tag(_cyl(14, 0.072, 0.06, (0, 0, -0.33)), 1))
    parts.append(tc.tag(_cyl(14, 0.050, 0.06, (0.022, 0.0, -0.33)), 1))
    parts.append(tc.tag(_cyl(10, 0.026, 0.05, (0, 0, -0.28)), 3))            # drive coupling, engine -> pump
    parts.append(tc.tag(_cyl(10, 0.015, 0.04, (0.04, -0.03, -0.33), (0, radians(90), 0)), 1))

    # short floppy corrugated suction hose from the pump's inlet collar
    parts.append(tc.tag(_cyl(10, 0.026, 0.03, (0, 0, -0.365)), 1))           # inlet collar
    path = _catmull(HOSE_PATH, 16)
    parts.append(tc.tag(_tube(path, HOSE_R, HOSE_RIB), 5))

    # suction nozzle on the hose end: grip ferrule (left hand) then a flared mouth pointing down
    d = Vector(NOZZLE_DIR).normalized()
    rot = Vector((0, 0, 1)).rotation_difference(-d).to_euler()             # cone radius1 (wide) end along d
    end = path[-1]
    parts.append(tc.tag(_cyl(10, 0.024, 0.04, tuple(end + d * 0.01), rot), 1))
    parts.append(tc.tag(_cone(12, 0.045, 0.020, NOZZLE_LEN, tuple(end + d * (0.03 + NOZZLE_LEN / 2)), rot), 1))
    return parts
