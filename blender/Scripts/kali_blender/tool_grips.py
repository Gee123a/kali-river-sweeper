"""What each hand of SK_PlayerArms closes round, per tool (9 Dec, JC): every SM_Tool_* mesh is placed under ToolHolder the
way KaliPlayerController.EquipTool does (+Z tools Euler(65, -8, 0) * (0, -90, 0), -Z tools Euler(-18, -8, 0), short
spoon-size tools x1.5 slid 0.055 m out along the handle), the arms in the tool's idle (KaliArmsDriver family -> idle
state, KaliToolSwingBuilder), and the handle inside each fist measured: radius about the fist's grip axis of the tool
surface within GRIP_SLAB of the grip point. player_arms closes the fingers round that radius (Grip_<nn> clips) and
KaliArmsDriver lays the clip of the equipped tool over the fingers of every take.
"""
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
        **{i: "Idle_Pole" for i in (6, 7, 10, 12, 20)}, 15: "Idle_Siphon", 18: "Idle_PompaMesin"}
GRIP_SLAB, GRIP_REACH = 0.035, 0.045   # m: tool surface this far along / around the grip axis is in the fist
# a fist closes on 8 mm at the least; the palm sits where it holds a 16 mm shaft (arm_hand.GRIP_R), so past 22 mm it
# would sink into the handle: thicker barrels (siphon 30 mm) are held as 22 mm. shortcut: move the palm out too for those
RADIUS_RANGE = (0.008, 0.022)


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
    """Handle radius about the grip axis (grip frame: origin on the axis, +Z along it), or None if the fist is empty:
    where the tool surface cuts planes across the axis in the fist (low-poly shafts have no vertex there)."""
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
                rs.append(r)
    if len(rs) < 4:
        return None
    rs.sort()
    return min(max(rs[len(rs) // 2], RADIUS_RANGE[0]), RADIUS_RANGE[1])   # median: a grip wrap and its pole count half each


def measure(PA):
    """{index: {"R": radius or None, "L": radius or None}} for every tool in the catalog."""
    tf = PA._tool_frame()
    shaft = (tf.to_3x3() @ Vector((0, 0, 1))).normalized()
    left_rest = Matrix.Translation(shaft * PA.LEFT_ON_SHAFT) @ tf
    out = {}
    for idx, mesh, head in catalog():
        fr = PA.take_states(IDLE[idx])[0]
        world = _placed(idx, head, fr["H"])
        edges = [(world @ a, world @ b) for a, b in _tool_edges(mesh)]
        out[idx] = {"R": radius_in(edges, fr["R"][0] @ tf),
                    "L": radius_in(edges, fr["L"][0] @ left_rest) if left_used(idx, head) else None}
    return out
