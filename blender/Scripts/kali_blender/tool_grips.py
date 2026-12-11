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
from mathutils import Matrix, Quaternion, Vector
from mathutils.bvhtree import BVHTree

from . import arm_hand as AH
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
COIL_TOOLS = (5, 9, 14, 16)             # rope coils: the coil roll was searched for the rest hand: no turn or slide, palm push only


def catalog():
    """[(index, mesh name, head dir)] from ToolCatalog.cs."""
    rx = re.compile(r'new ToolDefinition\((\d+),\s*ToolRole\.\w+,\s*"(SM_Tool_\w+)".*"([+-]Z)"')
    with open(CATALOG, encoding="utf-8") as fh:
        return [(int(m[1]), m[2], m[3]) for m in map(rx.search, fh) if m]


def left_used(idx, head):
    """KaliPlayerController hides the left arm for -Z and short tools; KaliArmsDriver shows it again on the pumps."""
    return idx in (15, 18) or not (head == "-Z" or idx in SHORT_TOOLS)


def _tool_edges(mesh_name):
    """(edges [(a, b)] of every piece of the FBX, (verts, polys) of what renders: LOD0 pieces), in the tool's own data
    space (grip at the origin)."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=os.path.join(MESHES, mesh_name + ".fbx"))
    new = [o for o in bpy.data.objects if o not in before]
    edges, verts, polys = [], [], []
    for o in new:
        if o.type == "MESH":
            co = [o.matrix_world @ v.co for v in o.data.vertices]
            edges += [(co[e.vertices[0]], co[e.vertices[1]]) for e in o.data.edges]
            if "LOD1" not in o.name and "LOD2" not in o.name:
                polys += [tuple(len(verts) + i for i in p.vertices) for p in o.data.polygons]
                verts += co
    for o in new:
        bpy.data.objects.remove(o)
    return edges, (verts, polys)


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


_AXES = [Vector(a) for a in ((1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1))]
SKIN_TOL = 0.0005                       # m of skin allowed inside the tool (the solver's own 1 mm press is softer)
SKIN_STEP = 0.0005                      # m added on top of each measured depth per pass
PALM_MAX = 0.006                        # m a palm may push its handle out past the measured radius
CHAIN_MAX = 0.004                       # m a finger may open past the handle (more reads as a claw off the shaft)
ROOT_OPEN_MAX = 0.012                   # m when its root is on another part: the finger lifts off it (trigger finger)
FAN = (-6, 6, -12, 12, -18, 18)         # deg of sideways spread tried on a finger whose root still touches the tool
SLIDES = (0.015, -0.015, 0.03, -0.03, 0.045, -0.045, 0.06, -0.06)   # m along the handle tried when a hand will not fit
SLIDE_OK, SLIDE_GAIN = 0.001, 0.0005    # m: a fit this clean stops the slide search; a slide must clear this much more
ODD_COST = 0.003                        # m of skin a finger shut into the palm or bent back counts as (11 Dec, JC:
                                        # "jari masih distorsi": the clean fit on #13 left shut the index off the shaft)


def _odd(pose):
    """Fingers off the handle: shut into the palm (knuckle at its 90 deg stop) or bent back past 10 deg."""
    return sum(1 for c in ("Index", "Middle", "Ring", "Pinky") if pose[c][0] >= 85 or pose[c][0] < -10)


def _enclosed(bvh, p):
    """p inside the closed tool mesh: odd hit counts on at least 5 of 6 axis rays (the back of an open sheet is not)."""
    odd = 0
    for d in _AXES:
        n, o = 0, p
        while n < 40:
            hit = bvh.ray_cast(o, d, 3.0)
            if hit[0] is None:
                break
            n, o = n + 1, hit[0] + d * 1e-5
        odd += n % 2
    return odd >= 5


def _depth_fn(bvh, off):
    """depth(p): how far p lies inside the tool, the tool moved by off (0 outside)."""
    def depth(p):
        q = p - off
        loc, nrm, _i, d = bvh.find_nearest(q, 0.015)
        if loc is None or d < 1e-4 or (q - loc).dot(nrm) >= 0:
            return 0.0
        return d if d < 0.002 or _enclosed(bvh, q) else 0.0
    return depth


def _split(depths, roots=True):
    """(palm push needed, {chain: opening needed}) from skin_depth: the first bone of a finger sits in the palm crease,
    lifting the finger cannot clear it (10 Dec v2: opening for it curled the fingers into a claw off the shaft); roots
    False: the root counts for its finger (a root on another part of the tool, the engine pump's loop corner)."""
    palm, chains = depths.get("palm", 0.0), {c: 0.0 for c in AH.CHAINS}
    for bone, d in depths.items():
        if bone == "palm":
            continue
        c = bone[2:-1]
        if roots and bone.endswith("1") and c != "Thumb":
            palm = max(palm, d)
        else:
            chains[c] = max(chains[c], d)
    return palm, chains


def fit_fingers(hand, r, bvh, roots=True):
    """(shift radius, {chain: angles}, m left inside): the grip round radius r with no skin inside the tool mesh (bvh,
    in the hand's rest frame for a handle at grip_shift(GRIP_R)). 10 Dec (JC): the solver's capsules are thinner than
    the real skin, so every fist sank 3 - 9 mm into its handle. Palm or finger roots inside push the handle out of the
    palm (at most PALM_MAX); finger or thumb segments inside close on a fatter handle (open, at most CHAIN_MAX); a chain
    still inside then fans sideways off the part it touches. The pass that left least inside is kept; a fit the palm
    push cannot clear is tried again opening the fingers instead."""
    m, mp, best = {c: 0.0 for c in AH.CHAINS}, 0.0, None
    cap = CHAIN_MAX if roots else ROOT_OPEN_MAX

    def check(pose, shift_r):
        return hand.skin_depth(pose, _depth_fn(bvh, hand.grip_shift(shift_r)))

    for _i in range(8):
        pose = hand.solve_fit(r + mp, {c: r + m[c] for c in AH.CHAINS})
        d = check(pose, r + mp)
        palm, chains = _split(d, roots)
        left = max([palm] + list(chains.values()))
        if best is None or left < best[0] - 1e-4:
            best = (left, mp, pose, d)
        if left <= SKIN_TOL:
            break
        grew = False
        if palm > SKIN_TOL and mp < PALM_MAX:
            mp, grew = min(mp + palm + SKIN_STEP, PALM_MAX), True
        for c, dc in chains.items():
            if dc > SKIN_TOL and m[c] < cap:
                m[c], grew = min(m[c] + dc + SKIN_STEP, cap), True
        if not grew:
            break
    left, mp, pose, d = best
    _palm, chains = _split(d, roots)
    for c in [c for c, dc in chains.items() if dc > SKIN_TOL]:
        base = pose[c]
        for sp in FAN:
            trial = dict(pose)
            trial[c] = AH.clamp(c, (base[0], base[1] + sp, base[2], base[3]))
            dt = check(trial, r + mp)
            lt = max(dt.values())
            if _split(dt, roots)[1][c] < chains[c] - 1e-4 and lt <= max(d.values()):
                pose, d, chains = trial, dt, _split(dt, roots)[1]
    # 11 Dec (JC: "jari masih distorsi", Ganco Derek): with the winch line beside the pole the index found no clear
    # wrap and shut into the palm (90/105/80) while the others held the pole. It wraps the way its neighbour does; the
    # thin line then presses into it, as a real line under the fingers would.
    if pose["Index"][0] >= 85 and pose["Middle"][0] < 85:
        pose = dict(pose)
        pose["Index"] = AH.clamp("Index", pose["Middle"])
        d = check(pose, r + mp)
    left = max(d.values())
    if roots and left > SLIDE_OK:
        other = fit_fingers(hand, r, bvh, roots=False)
        if other[2] < left - 1e-4:
            return other
    return r + mp, pose, left


# 10 Dec (JC's photos): a spoon is not held in the fist but like a pen: the handle lies on the side of the middle
# finger's last joint, the thumb pad presses its flat from above, the index tip rests on it and its end runs out over
# the web between thumb and index; ring and little fingers curl into the palm.
PRECISION = (1,)
TRIPOD = {"Middle": (45.0, 0.0, 45.0, 20.0), "Ring": (65.0, 0.0, 80.0, 50.0), "Pinky": (70.0, 0.0, 85.0, 55.0)}
BUTT_OUT = 0.025                        # m of handle end past the thumb-index web
PINCH_SPAN = 0.06                       # m of handle from its end that the pinch can touch


def flat_half(tv, o, shaft, x):
    """Half thickness across a flat handle's face (x) over its first PINCH_SPAN from the end. 10 Dec v3 (JC: "sendok
    kayak ngawang"): the pinch closed on the round 85th-percentile radius (11.9 mm) of a 4 mm thick spoon handle, thumb,
    index and middle finger hung 9 mm off its faces."""
    x = (x - shaft * x.dot(shaft)).normalized()
    butt = min((v - o).dot(shaft) for v in tv)
    px = [(v - o).dot(x) for v in tv if (v - o).dot(shaft) < butt + PINCH_SPAN]
    return (max(px) - min(px)) / 2


def tripod(hand, r, tv, tp, tool_x):
    """({chain: angles}, Q, m left inside): the pen grip of a handle of radius r; Q moves the tool (verts tv, polys tp
    in the hand's rest frame, handle along hand.shaft through hand.o0, hollow toward tool_x) onto it."""
    pose = dict(TRIPOD)
    bones, tip = hand.fk("Middle", pose["Middle"])
    radial = (hand.open["Index"][0] - hand.open["Middle"][0]).normalized()
    b = bones[2][0].lerp(tip, 0.4) + radial * (AH.RADII["finger"][2] + r)
    a = hand.open["Index"][0].lerp(hand.open["Thumb"][1], 0.5)
    axis = (b - a).normalized()

    def off_line(p):
        d = p - a
        return (d - axis * d.dot(axis)).length

    def index_cost(m, q):
        pts = hand._points("Index", (m, 0.0, q, 0.7 * q))
        pad, rad = pts[-2]
        cost = (off_line(pad) - r - rad) ** 2
        return cost + sum(max(0.0, r + rr - off_line(p)) ** 2 * 60 for p, rr in pts)
    _c, m, q = min((index_cost(m, q), m, q) for m in range(0, 81, 4) for q in range(0, 101, 4))
    pose["Index"] = AH.clamp("Index", (m, 0.0, q, 0.7 * q))
    keep = hand.o, hand.shaft
    hand.o, hand.shaft, hand.radius, hand._index = a, axis, r, pose["Index"]
    pose["Thumb"] = hand._solve_thumb()
    hand.o, hand.shaft = keep
    # the tool: its end BUTT_OUT past the web, its hollow turned to the thumb pad
    butt = min((v - hand.o0).dot(hand.shaft) for v in tv)
    grip = a + axis * (-butt - BUTT_OUT)
    r1 = hand.shaft.rotation_difference(axis)
    x1 = r1 @ tool_x
    up = hand.fk("Thumb", pose["Thumb"])[1] - grip
    x1, up = x1 - axis * x1.dot(axis), up - axis * up.dot(axis)
    roll = math.atan2(axis.dot(x1.cross(up)), x1.dot(up))
    q_rot = (Quaternion(axis, roll) @ r1).to_matrix().to_4x4()
    Q = Matrix.Translation(grip) @ q_rot @ Matrix.Translation(-hand.o0)
    bvh = BVHTree.FromPolygons([Q @ v for v in tv], tp)
    depth = _depth_fn(bvh, Vector())
    for _i in range(10):                   # a finger segment still inside lets go a little (the web and finger roots
        d = hand.skin_depth(pose, depth)   # carry the handle end: opening cannot lift them)
        bad = {k[2:-1] for k, v in d.items() if v > SKIN_TOL and k != "palm" and not k.endswith("1")}
        if not bad:
            break
        for c in bad:
            pose[c] = AH.clamp(c, tuple(x * 0.92 for x in pose[c]))
    return pose, Q, max(d.values())


# 10 Dec v3 (JC: "tangan kanan menggenggam apa? ngawang"): the siphon's T crossbar runs 90 deg off the rest grip axis,
# past what fit_handle can tilt to (the fist slid 45 mm up the rod and closed on air). The fist turns onto the bar.
# (tool, side): (tool-data axis the fist closes round, m along it, deg of roll about it). Searched 10 Dec over side,
# slide and roll: overhand (back of the hand 0.95 up), 2 cm off the rod, wrist ext -4 / radial 18, pron 14, 0.2 mm in.
# 10 Dec v4 (JC: "telunjuknya bengkok dan patah"): at 2 cm off the rod the index sat on the rod and curled shut into the
# palm (90/105/80 deg). Centred on the T, the rod runs between the middle and ring fingers (fanned 18 deg apart), the
# way a T-handle is gripped: every finger closes round the bar, 1.5 mm in.
TURNED = {(15, "R"): ((1.0, 0.0, 0.0), 0.0, 30.0)}


def turned_move(dh, frame, world, axis, s, roll):
    """Rest-space hand move putting the grip frame (frame at rest, the hand moved by dh) on the tool's axis (tool data)
    s m along it from the origin, rolled roll deg about it from the rest grip's X."""
    z = (world.to_3x3() @ Vector(axis)).normalized()
    x = (dh @ frame).to_3x3() @ Vector((1, 0, 0))
    x = Matrix.Rotation(math.radians(roll), 3, z) @ (x - z * x.dot(z)).normalized()
    g = Matrix((x, z.cross(x), z)).transposed().to_4x4()
    g.translation = world @ (Vector(axis) * s)
    return dh.inverted() @ g @ frame.inverted()


def turned_fit(PA, side, dh, frame, world, edges, tv, tp, axis, s, roll):
    """turned_move fitted: the fit tuple grip_hand_move takes (its own move in slot 9, palm push included)."""
    m = turned_move(dh, frame, world, axis, s, roll)
    f = radius_in(edges, dh @ m @ frame)
    if not f:
        return None
    rest = (dh @ m).inverted()
    shift, pose, left = fit_fingers(PA.HANDS[side], f[0], BVHTree.FromPolygons([rest @ v for v in tv], tp))
    return (f[0], 0.0, 0.0, 0.0, 0.0, 0.0, AH.GRIP_R, pose, left,
            m @ Matrix.Translation(-PA.HANDS[side].grip_shift(shift)))


def measure(PA):
    """{index: {"R": fit_handle(...) + (slide, shift radius, {chain: angles}, m of skin left inside) or None, "L": ...}}
    for every tool in the catalog."""
    tf = PA._tool_frame()
    shaft = (tf.to_3x3() @ Vector((0, 0, 1))).normalized()
    left_rest = Matrix.Translation(shaft * PA.LEFT_ON_SHAFT) @ tf
    out = {}
    for idx, mesh, head in catalog():
        fr = PA.take_states(IDLE[idx])[0]
        world = _placed(idx, head, fr["H"])
        raw, (tv, tp) = _tool_edges(mesh)
        edges = [(world @ a, world @ b) for a, b in raw]
        tv = [world @ v for v in tv]
        out[idx] = {}
        for side, frame in (("R", tf), ("L", left_rest)):
            if side == "L" and not left_used(idx, head):
                out[idx][side] = None
                continue
            if (idx, side) in TURNED:
                out[idx][side] = t = turned_fit(PA, side, fr[side][0], frame, world, edges, tv, tp, *TURNED[(idx, side)])
                if t:
                    print(f"GRIP {idx:02d} {side} r {t[0] * 1000:.1f} turned left {t[8] * 1000:.1f} mm")
                continue
            if idx in PRECISION and side == "R":
                f = fit_handle(edges, fr[side][0] @ frame)
                fit = f[:5] + (0.0, AH.GRIP_R)
                rest = (fr[side][0] @ PA.grip_hand_move(idx, side, fit)).inverted()
                tool_x = (rest.to_3x3() @ world.to_3x3() @ Vector((1, 0, 0))).normalized()
                rv, hand = [rest @ v for v in tv], PA.HANDS[side]
                half = flat_half(rv, hand.o0, hand.shaft, tool_x)
                pose, q, left = tripod(hand, half, rv, tp, tool_x)
                out[idx][side] = fit + (pose, left, q.inverted())
                print(f"GRIP {idx:02d} {side} r {f[0] * 1000:.1f} flat {half * 1000:.1f} tripod left {left * 1000:.1f} mm")
                continue
            s0, best = SLIDE.get((idx, side), 0.0), None
            for s in (0.0,) + (() if idx in COIL_TOOLS else SLIDES):     # 10 Dec: a hand that will not fit slides
                f = fit_handle(edges, fr[side][0] @ frame @ Matrix.Translation((0, 0, s0 + s)))
                if not f:
                    continue
                fit = f[:5] + (s0 + s, AH.GRIP_R)          # the hand moved with no grip shift
                rest = (fr[side][0] @ PA.grip_hand_move(idx, side, fit)).inverted()
                bvh = BVHTree.FromPolygons([rest @ v for v in tv], tp)
                shift, pose, left = fit_fingers(PA.HANDS[side], f[0], bvh)
                score = left + ODD_COST * _odd(pose)
                if best is None or score < best[0] - SLIDE_GAIN:      # a slide shows: it has to buy a clear fit
                    best = (score, f[:5] + (s0 + s, shift, pose, left))
                if best[0] <= SLIDE_OK:
                    break
            out[idx][side] = best[1] if best else None
            if best:
                b = best[1]
                print(f"GRIP {idx:02d} {side} r {b[0] * 1000:.1f} slide {b[5] * 1000:.0f} shift {b[6] * 1000:.1f} "
                      f"left {b[8] * 1000:.1f} mm odd {_odd(b[7])}")
    return out
