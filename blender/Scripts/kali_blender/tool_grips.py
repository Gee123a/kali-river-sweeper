"""What each hand of SK_PlayerArms closes round, per tool (9 Dec, JC): every SM_Tool_* mesh is placed under ToolHolder the
way KaliPlayerController.EquipTool does (+Z tools Euler(65, -8, 0) * (0, -90, 0), -Z tools Euler(-18, -8, 0), short
spoon-size tools x1.5 slid 0.055 m out along the handle), the arms in the tool's idle (KaliArmsDriver family -> idle
state, KaliToolSwingBuilder), and the handle inside each fist measured: radius about the fist's grip axis of the tool
surface within GRIP_SLAB of the grip point. player_arms closes the fingers round that radius (Grip_<nn> clips) and
KaliArmsDriver lays the clip of the equipped tool over the fingers of every take.
"""
import math
import os
import re

import bpy
from mathutils import Matrix, Vector

from . import rigging_common as rc
from . import tool_swing as T

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
CATALOG = os.path.join(REPO, "unity/Assets/_Project/Scripts/Core/ToolCatalog.cs")
MESHES = os.path.join(REPO, "unity/Assets/_Project/Props/Tools/Meshes")
SHORT_TOOLS = (1, 2, 3, 4)             # KaliPlayerController.ReachesShaft false: one hand, enlarged and slid out
SHORT_SCALE, SHORT_LIFT = 1.5, 0.055   # KaliPlayerController.ShortToolScale / ShortToolLift
# idle state of each tool (KaliArmsDriver.FamilyOf -> KaliToolSwingBuilder Hang / Pole / Siphon / Engine families)
IDLE = {**{i: "Idle_Hold" for i in range(1, 21)}, **{i: "Idle_Hang" for i in (5, 9, 14, 16)},
        **{i: "Idle_Pole" for i in (6, 7, 10, 11, 12, 13, 17, 19, 20)}, 15: "Idle_Siphon", 18: "Idle_PompaMesin"}
GRIP_SLAB, GRIP_REACH = 0.035, 0.045   # m: tool surface this far along / around the grip axis is in the fist
# 9 Dec v3: the hand moves onto each handle (Grip_ clips key it): its palm against the handle whatever the radius
# (arm_hand.grip_shift), its grip axis on the handle's centre; a fist closes on 6 mm at the least, opens to 30 mm
RADIUS_RANGE = (0.006, 0.030)          # past 30 mm the index finds no wrap and flips straight
CENTRE_MAX = 0.025                      # m: a handle centre further off the grip axis is another part of the tool
COIL_TOOLS = (5, 9, 14, 16)             # rope coils: the coil roll was searched for the rest hand, it stays


def catalog():
    """[(index, mesh name, head dir)] from ToolCatalog.cs."""
    rx = re.compile(r'new ToolDefinition\((\d+),\s*ToolRole\.\w+,\s*"(SM_Tool_\w+)".*"([+-]Z)"')
    with open(CATALOG, encoding="utf-8") as fh:
        return [(int(m[1]), m[2], m[3]) for m in map(rx.search, fh) if m]


def left_used(idx, head):
    """KaliPlayerController hides the left arm for -Z and short tools; KaliArmsDriver shows it again on the pumps."""
    return idx in (15, 18) or not (head == "-Z" or idx in SHORT_TOOLS)


def _tool_edges(mesh_name):
    """Tool edges [(a, b)] in its own data space (grip at the origin), every piece of the FBX."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=os.path.join(MESHES, mesh_name + ".fbx"))
    new = [o for o in bpy.data.objects if o not in before]
    edges = []
    for o in new:
        if o.type == "MESH":
            co = [o.matrix_world @ v.co for v in o.data.vertices]
            edges += [(co[e.vertices[0]], co[e.vertices[1]]) for e in o.data.edges]
    for o in new:
        bpy.data.objects.remove(o)
    return edges


def _placed(idx, head, holder):
    """Tool data -> world under a ToolHolder at `holder`."""
    if head == "-Z":
        return T.tool_world(holder, T.MINUS_Z_EULER)
    m = T.tool_world(holder)
    if idx in SHORT_TOOLS:
        lift = holder.to_3x3() @ T.S_FLIP @ rc.unity_euler_matrix(T.TOOL_LOCAL_EULER) @ Vector((0, SHORT_LIFT, 0))
        m = Matrix.Translation(lift) @ m @ Matrix.Scale(SHORT_SCALE, 4)
    return m


def radius_in(edges, grip):
    """(radius, centre x, centre y) of the handle in the fist (grip frame: origin on the axis, +Z along it), or None if
    the fist is empty: where the tool surface cuts planes across the axis in the fist (low-poly shafts have no vertex
    there). 9 Dec v3: the radius is the 85th percentile about the cut points' centre, not the median about the axis:
    a flat spoon handle is wider than it is thick, the fingers close on its edges."""
    gi = grip.inverted()
    rs = []
    for a, b in edges:
        qa, qb = gi @ a, gi @ b
        for z0 in (-0.6 * GRIP_SLAB, 0.0, 0.6 * GRIP_SLAB):
            if (qa.z - z0) * (qb.z - z0) > 0 or qa.z == qb.z:
                continue
            q = qa.lerp(qb, (z0 - qa.z) / (qb.z - qa.z))
            r = (q.x * q.x + q.y * q.y) ** 0.5
            if r < GRIP_REACH:
                rs.append((q.x, q.y))
    if len(rs) < 4:
        return None
    cx, cy = sum(p[0] for p in rs) / len(rs), sum(p[1] for p in rs) / len(rs)
    if (cx * cx + cy * cy) ** 0.5 > CENTRE_MAX:
        cx = cy = 0.0
    d = sorted(((x - cx) ** 2 + (y - cy) ** 2) ** 0.5 for x, y in rs)
    return min(max(d[int(len(d) * 0.85)], RADIUS_RANGE[0]), RADIUS_RANGE[1]), cx, cy


SLIDE = {(18, "R"): -0.02}             # (tool, side): m the hand slides along the handle (searched: pump loop corner)
TILT_MIN = 8.0                          # deg: a handle that runs off the grip axis more than this turns the hand
FIT_SPAN = 0.035                        # m either side of the grip: where the handle centre line is fitted


def fit_handle(edges, grip):
    """(radius, cx, cy, sx, sy) of the handle in the fist, grip frame: centre at the grip and the slope of its centre
    line (dx/dz, dy/dz). 9 Dec v3: the siphon's T-handle and the engine pump's loop handle run ~30 deg off the grip
    axis; the hand turns onto them and the radius is measured across the turned axis."""
    zs = [FIT_SPAN * k / 3 for k in range(-3, 4)]
    cs = [(z, f) for z in zs for f in (radius_in(edges, grip @ Matrix.Translation((0, 0, z))),) if f]
    sx = sy = 0.0
    if len(cs) >= 4:
        mz = sum(z for z, _f in cs) / len(cs)
        den = sum((z - mz) ** 2 for z, _f in cs)
        sx = sum((z - mz) * f[1] for z, f in cs) / den
        sy = sum((z - mz) * f[2] for z, f in cs) / den
        if math.degrees(math.atan((sx * sx + sy * sy) ** 0.5)) < TILT_MIN:
            sx = sy = 0.0
    turn = Vector((0, 0, 1)).rotation_difference(Vector((sx, sy, 1.0)).normalized()).to_matrix().to_4x4()
    f = radius_in(edges, grip @ turn)
    return (f[0], f[1], f[2], sx, sy, 0.0) if f else None


def measure(PA):
    """{index: {"R": fit_handle(...) or None, "L": ...}} for every tool in the catalog."""
    tf = PA._tool_frame()
    shaft = (tf.to_3x3() @ Vector((0, 0, 1))).normalized()
    left_rest = Matrix.Translation(shaft * PA.LEFT_ON_SHAFT) @ tf
    out = {}
    for idx, mesh, head in catalog():
        fr = PA.take_states(IDLE[idx])[0]
        world = _placed(idx, head, fr["H"])
        edges = [(world @ a, world @ b) for a, b in _tool_edges(mesh)]
        out[idx] = {}
        for side, frame in (("R", tf), ("L", left_rest)):
            if side == "L" and not left_used(idx, head):
                out[idx][side] = None
                continue
            s = SLIDE.get((idx, side), 0.0)
            f = fit_handle(edges, fr[side][0] @ frame @ Matrix.Translation((0, 0, s)))
            out[idx][side] = f[:5] + (s,) if f else None
    return out
