import bpy  # must be first
import bmesh  # noqa: F401
from math import cos, pi, radians, sin
from mathutils import Matrix, Vector
from kali_blender import tools_common as tc

SPEC = {
    "index": 18,
    "name": "SM_Tool_PompaMesinRumput49cc",
    "label": "Pompa mesin rumput 49cc (49cc brush-cutter vacuum pump)",
    "head_dir": "-Z",
    "side_handle": True,      # the machine stands along X beside the upright handle, not along Z
    "palette": [
        ("#c62828", 0.2, 0.45),   # 0 red cylinder head and fins
        ("#9aa3ab", 0.9, 0.55),   # 1 aluminium muffler, impeller housing, suction wand and nozzle
        ("#1c1c1c", 0.0, 0.30),   # 2 black side handle and starter knob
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


# 7 Dec (JC), v3: the right fist holds an upright side handle (along data X, through the grip origin) bolted to the
# crankcase, the machine standing beside it (player_arms ENGINE_REST_MOVE rolls the hold so data X points down in the
# view, engine head up). The short floppy hose is the "Load" piece, pivoted on the pump inlet: the left hand holds its
# straight suction wand and the arms' ToolLoad bone swings it, the nozzle dipping forward-down to suck up the trash.
MACHINE_AXIS = Vector((0.0, -0.03, -0.085))   # machine centre line (along X) beside the handle, on the fingers' side
MACHINE_TOP = 0.22                             # where the old upright build's z = -MACHINE_TOP lands on the axis
INLET = (0.16, -0.03, -0.085)                  # bottom of the inlet collar: hose root, Load pivot
HOSE_PATH = [INLET, (0.21, -0.027, -0.078), (0.205, -0.099, -0.06), (0.128, -0.174, -0.02), (-0.004, -0.18, 0.067),
             (0.047, -0.199, 0.043)]          # sags below the pump, rises over into the top of the wand
WAND_DIR = (0.86, -0.306, -0.409)              # down, a little forward, in view at rest (the left hand's wand, then the nozzle)
WAND_LEN, NOZZLE_LEN = 0.09, 0.11
HOSE_R, HOSE_RIB = 0.020, 0.003                # radius, corrugation depth (m)
SPEC["pivots"] = {"Load": INLET}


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


def _machine_matrix():
    """Upright build frame (machine along -Z, fuel tank toward +X) -> beside the handle: down = +X, tank side away
    from the fist."""
    down, away = Vector((1, 0, 0)), MACHINE_AXIS.normalized()
    away = (away - down * away.dot(down)).normalized()
    up = -down
    m = Matrix((away, up.cross(away), up)).transposed().to_4x4()   # columns: old X, old Y, old Z
    return Matrix.Translation(MACHINE_AXIS - down * MACHINE_TOP) @ m


def _along(d):
    return Vector((0, 0, 1)).rotation_difference(d).to_euler()


def build():
    machine = []
    # 49cc engine pod: crankcase, red finned head, fuel tank, muffler, starter knob (built upright, then laid beside
    # the handle)
    machine.append(tc.tag(_cyl(12, 0.042, 0.10, (0, 0, -0.21)), 3))
    machine.append(tc.tag(_cyl(12, 0.050, 0.06, (0, 0, -0.12)), 0))
    for z in (-0.105, -0.125, -0.145):
        machine.append(tc.tag(_cyl(12, 0.062, 0.007, (0, 0, z)), 0))         # cooling fins
    machine.append(tc.tag(_box((0.09, 0.06, 0.06), (0.075, 0, -0.14)), 4))   # fuel tank
    machine.append(tc.tag(_cyl(10, 0.028, 0.05, (-0.02, 0.06, -0.17), (radians(90), 0, 0)), 1))   # muffler
    machine.append(tc.tag(_cyl(10, 0.010, 0.02, (0, 0, -0.085)), 2))         # starter knob on top
    # volute impeller housing (snail shape): main casing, offset scroll, outlet spout, inlet collar
    machine.append(tc.tag(_cyl(14, 0.072, 0.06, (0, 0, -0.33)), 1))
    machine.append(tc.tag(_cyl(14, 0.050, 0.06, (0.022, 0.0, -0.33)), 1))
    machine.append(tc.tag(_cyl(10, 0.026, 0.05, (0, 0, -0.28)), 3))          # drive coupling, engine -> pump
    machine.append(tc.tag(_cyl(10, 0.015, 0.04, (0.04, -0.03, -0.33), (0, radians(90), 0)), 1))
    machine.append(tc.tag(_cyl(10, 0.026, 0.03, (0, 0, -0.365)), 1))         # inlet collar
    m = _machine_matrix()
    for p in machine:
        p.matrix_world = m @ p.matrix_world

    # upright side handle (the right fist, round the origin) on two standoffs into the crankcase
    parts = machine
    parts.append(tc.tag(_cyl(10, 0.015, 0.13, (0, 0, 0), (0, radians(90), 0)), 2))
    off = MACHINE_AXIS.copy()
    off.x = 0.0
    for x in (-0.055, 0.055):
        parts.append(tc.tag(_cyl(8, 0.011, off.length, tuple(Vector((x, 0, 0)) + off / 2), _along(off)), 2))

    # Load: short floppy corrugated hose from the inlet, then a straight wand (left hand) and the flared nozzle, all
    # on one line so the mouth points the way the hose ends
    path = _catmull(HOSE_PATH, 16)
    d = Vector(WAND_DIR).normalized()
    path.append(path[-1] + d * 0.02)                                       # last ring square to the wand
    parts.append(tc.tag(_tube(path, HOSE_R, HOSE_RIB), 5, "Load"))
    end = path[-1]
    rot = _along(-d)                                                       # cone radius1 (wide) end along d
    parts.append(tc.tag(_cyl(10, 0.023, WAND_LEN, tuple(end + d * (WAND_LEN / 2 - 0.01)), rot), 2, "Load"))   # rubber grip
    parts.append(tc.tag(_cone(12, 0.046, 0.022, NOZZLE_LEN, tuple(end + d * (WAND_LEN - 0.01 + NOZZLE_LEN / 2)), rot),
                        1, "Load"))
    return parts


# the left hand's grip on the wand, in tool data (player_arms: the hand's shaft axis along WAND_DIR)
def wand_grip():
    path = _catmull(HOSE_PATH, 16)
    d = Vector(WAND_DIR).normalized()
    return path[-1] + d * (0.02 + WAND_LEN / 2 - 0.01), d
