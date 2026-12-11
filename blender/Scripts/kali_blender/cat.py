"""SK_KucingOren - low-poly orange kampung cat (koceng oren): skinned mesh, digitigrade rig and its takes.

10 Dec (JC): roams land and bridges but never water, runs when the drawbridge rises, can be picked up (scratches and gets
away until tamed with 5 ikan teri, then licks the player and heals). Sized from a ~3.5 kg domestic short-hair: shoulder
0.23 m, body 0.40 m, tail 0.28 m. Faces -Y (Blender) like the villagers; the Root stays on the ground (KaliCat moves it).
Anatomy the takes follow:
  * digitigrade on all four: it stands on its toes, the wrist (carpus) and hock (tarsus) are off the ground;
  * the elbow points back, the knee (stifle) forward, the hock back again (a Z-folded hind leg);
  * Walk = lateral-sequence walk (LH, LF, RH, RF, each a quarter cycle apart), the tail carried up with its tip curled;
  * Run = rotary gallop: both hind paws land, then both front paws; the spine flexes (gathered) and extends (stretched);
  * Sit folds the hind legs flat under the haunches (metatarsals on the ground), front legs straight, tail round the paws;
  * Hiss arches the back with the legs straight, ears flat, mouth open, tail up in an inverted U;
  * held under the armpits the body hangs, the hind legs dangle and kick; Held_Scratch rakes a front paw at the face.
Legs are placed by a planar (side view) two-bone IK so the toes stay planted while the body moves.
"""
import math

import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree

from . import rigging_common as rc

NAME = "SK_KucingOren"
RIG_NAME = "KucingRig"
FBX_PATH = rc.FBX_DIR + "/SK_KucingOren.fbx"
BLEND_PATH = "blender/Animation/Rigs/SK_KucingOren.blend"
PALETTE_PNG = rc.TEX_DIR + "/T_KucingOren_Palette.png"
MATERIAL = "M_KucingOren_Palette"
TRI_BUDGET = (500, 1200)
TAKES = {"Idle": 90, "Sit": 120, "Walk": 30, "Run": 12, "Hiss": 30, "Eat": 60,
         "Held": 40, "Held_Scratch": 30, "Held_Lick": 40}
WALK_SPEED = 0.30           # m/s the Walk cycle is paced for (stride 0.30 m per second)
RUN_SPEED = 2.6             # m/s the Run cycle is paced for (stride 1.04 m in 0.4 s)
SCRATCH_FRAME = 16          # Held_Scratch: the claws reach the face (KaliCat takes the HP here)
PALETTE = rc.Palette([
    ("fur", "#E08A3C"), ("stripe", "#B35A22"), ("white", "#F1E9DA"), ("nose", "#C8626C"),
    ("eye", "#C9C84A"), ("pupil", "#141414"), ("ear_in", "#E3A1A0"), ("tongue", "#E27F8B"),
])
SIDES = (("L", 1.0), ("R", -1.0))
X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))
TAIL = [(0, 0.145, 0.212), (0, 0.205, 0.19), (0, 0.265, 0.172), (0, 0.325, 0.168), (0, 0.38, 0.182)]


def _bones():
    b = [("Root", (0, 0, 0), (0, -0.08, 0), None, False),
         ("Hips", (0, 0.13, 0.215), (0, 0.05, 0.222), "Root", True),
         ("Spine", (0, 0.05, 0.222), (0, -0.05, 0.224), "Hips", True),
         ("Chest", (0, -0.05, 0.224), (0, -0.125, 0.228), "Spine", True),
         ("Neck", (0, -0.125, 0.232), (0, -0.17, 0.282), "Chest", True),
         ("Head", (0, -0.17, 0.282), (0, -0.232, 0.292), "Neck", True),
         ("Jaw", (0, -0.19, 0.266), (0, -0.24, 0.262), "Head", True),
         ("Tongue", (0, -0.196, 0.268), (0, -0.224, 0.267), "Jaw", True),
         ("Socket_Hold", (0, -0.095, 0.19), (0, -0.095, 0.24), "Chest", False)]   # between the armpits
    for S, s in SIDES:
        b.append(("Ear_" + S, (s * 0.026, -0.192, 0.312), (s * 0.033, -0.197, 0.347), "Head", True))
    for i in range(4):
        b.append((f"Tail{i + 1}", TAIL[i], TAIL[i + 1], "Hips" if i == 0 else f"Tail{i}", True))
    for S, s in SIDES:
        x = s * 0.038
        b += [(f"FrontUpper_{S}", (x, -0.112, 0.198), (x, -0.086, 0.118), "Chest", True),
              (f"FrontLower_{S}", (x, -0.086, 0.118), (x, -0.094, 0.032), f"FrontUpper_{S}", True),
              (f"FrontPaw_{S}", (x, -0.094, 0.032), (x, -0.122, 0.008), f"FrontLower_{S}", True)]
        x = s * 0.042
        b += [(f"HindThigh_{S}", (x, 0.112, 0.2), (x, 0.074, 0.126), "Hips", True),
              (f"HindShin_{S}", (x, 0.074, 0.126), (x, 0.136, 0.058), f"HindThigh_{S}", True),
              (f"HindFoot_{S}", (x, 0.136, 0.058), (x, 0.118, 0.012), f"HindShin_{S}", True),
              (f"HindPaw_{S}", (x, 0.118, 0.012), (x, 0.09, 0.006), f"HindFoot_{S}", True)]
    return b


BONES = _bones()
DEFORM_BONES = [b[0] for b in BONES if b[4]]
REST = {b[0]: (Vector(b[1]), Vector(b[2])) for b in BONES}


# ================================================================== mesh
def _blend(t, stops):
    """Weights at t along [(t_i, bone)] (t_i descending or ascending), linear between neighbours."""
    if (stops[0][0] - t) * (stops[0][0] - stops[-1][0]) <= 0:
        return {stops[0][1]: 1.0}
    for (t0, b0), (t1, b1) in zip(stops, stops[1:]):
        if (t - t0) * (t - t1) <= 0:
            u = 0.0 if t1 == t0 else (t - t0) / (t1 - t0)
            w = {}
            w[b0] = w.get(b0, 0.0) + 1 - u
            w[b1] = w.get(b1, 0.0) + u
            return w
    return {stops[-1][1]: 1.0}


def _frame(axis):
    a = Vector(axis).normalized()
    side = X if abs(a.dot(X)) < 0.9 else Y
    e2 = a.cross(side).normalized()
    e1 = e2.cross(a).normalized()
    return e1, e2


def _tube(mb, rows, n, weights, cols, belly=None, cap0=None, apex=None, apex_col=None, p=2.0, phase=None):
    """Loft rings through rows [(centre, r_side, r_up)]; the ring axis follows the path. belly(i, k, pt) -> True paints
    that vertex's faces white when all of a face's corners are belly. apex: close the last ring to a point."""
    cs = [Vector(c) for c, _a, _b in rows]
    rings = []
    for i, (c, r1, r2) in enumerate(rows):
        ax = (cs[min(i + 1, len(cs) - 1)] - cs[max(i - 1, 0)]).normalized()
        side = X - ax * X.dot(ax)
        if side.length < 1e-6:
            side = Y - ax * Y.dot(ax)
        side.normalize()
        up = ax.cross(side).normalized()
        if up.dot(Z) < 0 and abs(ax.dot(Z)) < 0.95:
            up = -up
        rings.append(rc.ring(cs[i], ax, side, r1, up, r2, n, p, math.pi / n if phase is None else phase))
    first = len(mb.faces)
    ids = mb.loft(rings, weights, cols, cap0=cap0)
    if belly:
        flag = set()
        for i, ring in enumerate(rings):
            for k, pt in enumerate(ring):
                if belly(i, k, pt):
                    flag.add(ids[i][k])
        for fi in range(first, len(mb.faces)):
            if all(v in flag for v in mb.faces[fi]):
                mb.fcol[fi] = "white"
    if apex is not None:
        mb.fan(ids[-1], Vector(apex), weights[-1], apex_col or cols[-1])
    return ids


def _body(mb):
    """Rump -> back -> chest -> neck -> head -> muzzle as one loft (no seams to open when the spine bends)."""
    # 10 Dec: a lean kampung cat, the trunk 10 cm across at most (the first build was 12, too broad for two hands)
    rows = [((0, 0.168, 0.207), 0.022, 0.024), ((0, 0.150, 0.205), 0.040, 0.050), ((0, 0.118, 0.200), 0.048, 0.058),
            ((0, 0.070, 0.196), 0.050, 0.057), ((0, 0.010, 0.198), 0.051, 0.058), ((0, -0.050, 0.203), 0.049, 0.060),
            ((0, -0.100, 0.207), 0.045, 0.062), ((0, -0.132, 0.218), 0.039, 0.056), ((0, -0.152, 0.242), 0.036, 0.042),
            ((0, -0.168, 0.270), 0.035, 0.036), ((0, -0.182, 0.291), 0.044, 0.040), ((0, -0.202, 0.293), 0.047, 0.039),
            ((0, -0.221, 0.286), 0.035, 0.031), ((0, -0.236, 0.279), 0.021, 0.021)]
    stops = [(0.13, "Hips"), (0.07, "Hips"), (0.0, "Spine"), (-0.075, "Chest"), (-0.12, "Chest"), (-0.155, "Neck"),
             (-0.172, "Head")]
    weights = []
    for i, (c, _a, _b) in enumerate(rows):
        if c[1] < -0.205:                 # lower muzzle rides the jaw
            weights.append(lambda co: {"Jaw": 1.0} if co.z < 0.274 else {"Head": 1.0})
        else:
            weights.append(_blend(c[1], stops))
    cols = ["fur", "stripe", "fur", "stripe", "fur", "stripe", "fur", "fur", "fur", "stripe", "fur", "fur", "fur"]

    def belly(i, k, pt):
        c, _a, rz = rows[i]
        return pt.z < c[2] - 0.55 * rz and (i < 11 or pt.z < c[2] - 0.2 * rz)
    _tube(mb, rows, 10, weights, cols, belly=belly, cap0="fur", apex=(0, -0.246, 0.280), apex_col="white", p=2.2,
          phase=math.pi / 10)


def _ray_hit(bvh, origin, direction):
    loc, nrm, _i, _d = bvh.ray_cast(Vector(origin), Vector(direction).normalized())
    return loc, nrm


def _face_details(mb):
    """Eyes, nose and ears placed on the finished head surface (ray cast), tongue inside the muzzle."""
    bvh = BVHTree.FromPolygons([tuple(v) for v in mb.verts], mb.faces)
    head = {"Head": 1.0}
    for _S, s in SIDES:
        loc, nrm = _ray_hit(bvh, (s * 0.023, -0.30, 0.300), (0, 1, 0))
        n = nrm.normalized()
        right = Z.cross(n).normalized()
        up = n.cross(right).normalized()
        c = loc + n * 0.0008
        eye = [c + right * (-0.009), c + up * 0.0062, c + right * 0.009, c + up * (-0.0062)]
        ids = [mb.vert(q, head) for q in eye]
        mb.face(ids[::-1], "eye")   # 10 Dec (JC: "matanya 1"): both sides face out along n; flipping by side culled one in Unity
        pc = c + n * 0.0006
        pupil = [pc + right * (-0.0018), pc + up * 0.0058, pc + right * 0.0018, pc + up * (-0.0058)]
        ids = [mb.vert(q, head) for q in pupil]
        mb.face(ids[::-1], "pupil")
    # nose: a small pink triangle on the top of the muzzle tip, point down
    loc, nrm = _ray_hit(bvh, (0, -0.30, 0.2865), (0, 1, 0))
    n = nrm.normalized()
    c = loc + n * 0.0008
    ids = [mb.vert(q, head) for q in (c + X * 0.0065 + Z * 0.003, c - X * 0.0065 + Z * 0.003, c - Z * 0.0045)]
    mb.face(ids, "nose")
    # ears: a three-sided pyramid on the skull, pink inside facing forward
    for S, s in SIDES:
        h, t = REST["Ear_" + S]
        base = []
        for dx, dy in ((-0.013, -0.006), (0.013, -0.004), (0.0, 0.012)):
            loc, _n = _ray_hit(bvh, (h.x + s * dx, h.y + dy, 0.40), (0, 0, -1))
            base.append(loc - Z * 0.004)
        tip = t
        w = {"Ear_" + S: 1.0}
        ids = [mb.vert(q, w) for q in base] + [mb.vert(tip, w)]
        tris = [((0, 1, 3), "ear_in"), ((1, 2, 3), "fur"), ((2, 0, 3), "fur")]
        for (a, b, c_), col in tris:
            f = [ids[a], ids[b], ids[c_]]
            nrm = (mb.verts[f[1]] - mb.verts[f[0]]).cross(mb.verts[f[2]] - mb.verts[f[0]])
            centre = (mb.verts[f[0]] + mb.verts[f[1]] + mb.verts[f[2]]) / 3
            out = centre - (sum((mb.verts[i] for i in ids), Vector()) / 4)
            mb.face(f if nrm.dot(out) > 0 else f[::-1], col)
    # tongue: a flat pink blade inside the muzzle; Held_Lick slides it out
    h, t = REST["Tongue"]
    w = {"Tongue": 1.0}
    pts = [h + X * 0.0055, h - X * 0.0055, t - X * 0.0065 + Y * 0.0, t + X * 0.0065]
    tip = t + Vector((0, -0.009, -0.001))
    top = [mb.vert(q + Z * 0.0015, w) for q in pts] + [mb.vert(tip + Z * 0.0015, w)]
    bot = [mb.vert(q - Z * 0.0015, w) for q in pts] + [mb.vert(tip - Z * 0.0015, w)]
    mb.face([top[0], top[3], top[4], top[2], top[1]][::-1], "tongue")
    mb.face([bot[0], bot[3], bot[4], bot[2], bot[1]], "tongue")
    for a, b in ((3, 4), (4, 2), (0, 3), (2, 1), (1, 0)):
        mb.face([top[a], bot[a], bot[b], top[b]], "tongue")


def _leg(mb, S, s, front):
    x = s * (0.038 if front else 0.042)
    if front:
        up, lo, paw = f"FrontUpper_{S}", f"FrontLower_{S}", f"FrontPaw_{S}"
        rows = [((x, -0.112, 0.180), 0.026, 0.036), ((x, -0.088, 0.120), 0.020, 0.022), ((x, -0.090, 0.076), 0.016, 0.017),
                ((x, -0.094, 0.034), 0.013, 0.014), ((x, -0.108, 0.013), 0.019, 0.011)]
        weights = [{up: 0.6, "Chest": 0.4}, {up: 0.5, lo: 0.5}, {lo: 1.0}, {lo: 0.5, paw: 0.5}, {paw: 1.0}]
        cols = ["fur", "stripe", "fur", "white"]
        apex = (x, -0.125, 0.006)
    else:
        th, sh, ft, paw = f"HindThigh_{S}", f"HindShin_{S}", f"HindFoot_{S}", f"HindPaw_{S}"
        rows = [((x, 0.112, 0.180), 0.032, 0.050), ((x, 0.082, 0.128), 0.025, 0.028), ((x, 0.104, 0.093), 0.017, 0.019),
                ((x, 0.136, 0.058), 0.013, 0.014), ((x, 0.127, 0.034), 0.012, 0.012), ((x, 0.112, 0.012), 0.019, 0.011)]
        weights = [{th: 0.6, "Hips": 0.4}, {th: 0.5, sh: 0.5}, {sh: 1.0}, {sh: 0.5, ft: 0.5}, {ft: 1.0}, {ft: 0.4, paw: 0.6}]
        cols = ["fur", "stripe", "fur", "fur", "white"]
        apex = (x, 0.090, 0.006)
    _tube(mb, rows, 6, weights, cols, apex=apex, apex_col="white", phase=0.0)


def _tail(mb):
    rows = [(TAIL[0], 0.017, 0.017), (TAIL[1], 0.0135, 0.0135), (TAIL[2], 0.0115, 0.0115), (TAIL[3], 0.0095, 0.0095),
            (TAIL[4], 0.0075, 0.0075)]
    weights = [{"Hips": 0.5, "Tail1": 0.5}, {"Tail1": 0.5, "Tail2": 0.5}, {"Tail2": 0.5, "Tail3": 0.5},
               {"Tail3": 0.5, "Tail4": 0.5}, {"Tail4": 1.0}]
    _tube(mb, rows, 6, weights, ["fur", "stripe", "fur", "stripe"], apex=(0, 0.405, 0.195), apex_col="stripe")


def build_mesh(material):
    mb = rc.MeshBuilder(PALETTE)
    _body(mb)
    for S, s in SIDES:
        _leg(mb, S, s, True)
        _leg(mb, S, s, False)
    _tail(mb)
    _face_details(mb)
    return mb.build(NAME, material, DEFORM_BONES)


def build_rig():
    return rc.build_armature(RIG_NAME, BONES)


def skin(mesh_obj, arm_obj):
    mesh_obj.parent = arm_obj
    mod = mesh_obj.modifiers.new("Armature", "ARMATURE")
    mod.object = arm_obj


# ================================================================== side-view kinematics (Y forward-negative, Z up)
def _v2(p):
    return Vector((p.y, p.z)) if len(p) == 3 else Vector(p)


def _ang(v):
    return math.atan2(v[1], v[0])


def _dir(a):
    return Vector((math.cos(a), math.sin(a)))


def _rot(v, a):
    c, s = math.cos(a), math.sin(a)
    return Vector((v[0] * c - v[1] * s, v[0] * s + v[1] * c))


def _wrap(a):
    return (a + math.pi) % (2 * math.pi) - math.pi


REST_ANG = {b: _ang(_v2(t) - _v2(h)) for b, (h, t) in REST.items()}
LEN = {b: (t - h).length for b, (h, t) in REST.items()}
CHAIN = {"Hips": ["Hips"], "Spine": ["Spine", "Hips"], "Chest": ["Chest", "Spine", "Hips"]}


def _posed(p, bone, pitch, off):
    """Side-view position of rest point p riding `bone` (Hips/Spine/Chest) after the body pitches (deg, + nose down)
    about each bone's head and the hips move by off (dy, dz)."""
    q = _v2(p)
    for b in CHAIN[bone]:
        piv = _v2(REST[b][0])
        q = _rot(q - piv, math.radians(pitch.get(b, 0.0))) + piv
    return q + Vector(off)


def _ik2(a, w, l1, l2, bend):
    d = w - a
    dist = min(max(d.length, abs(l1 - l2) + 1e-4), l1 + l2 - 1e-4)
    base = _ang(d)
    off = math.acos(max(-1.0, min(1.0, (l1 * l1 + dist * dist - l2 * l2) / (2 * l1 * dist))))
    a1 = base + bend * off
    e = a + _dir(a1) * l1
    return a1, _ang(w - e)


def _chest_pitch(pitch):
    return sum(pitch.get(b, 0.0) for b in CHAIN["Chest"])


def front_leg(S, toe, paw_ang, pitch, off):
    """Local X angles (deg) of a front leg whose toes reach `toe` (side view) with the paw at paw_ang (rad)."""
    up, lo, paw = f"FrontUpper_{S}", f"FrontLower_{S}", f"FrontPaw_{S}"
    a = _posed(REST[up][0], "Chest", pitch, off)
    w = Vector(toe) - _dir(paw_ang) * LEN[paw]
    a1, a2 = _ik2(a, w, LEN[up], LEN[lo], +1)          # elbow points back
    d1 = _wrap(a1 - REST_ANG[up]) - math.radians(_chest_pitch(pitch))
    d2 = _wrap(a2 - REST_ANG[lo]) - _wrap(a1 - REST_ANG[up])
    d3 = _wrap(paw_ang - REST_ANG[paw]) - _wrap(a2 - REST_ANG[lo])
    return {up: math.degrees(d1), lo: math.degrees(_wrap(d2)), paw: math.degrees(_wrap(d3))}


def hind_leg(S, toe, paw_ang, foot_ang, pitch, off):
    th, sh, ft, paw = f"HindThigh_{S}", f"HindShin_{S}", f"HindFoot_{S}", f"HindPaw_{S}"
    a = _posed(REST[th][0], "Hips", pitch, off)
    b = Vector(toe) - _dir(paw_ang) * LEN[paw]
    h = b - _dir(foot_ang) * LEN[ft]
    a1, a2 = _ik2(a, h, LEN[th], LEN[sh], -1)          # knee (stifle) points forward
    hp = math.radians(pitch.get("Hips", 0.0))
    d1 = _wrap(a1 - REST_ANG[th]) - hp
    d2 = _wrap(a2 - REST_ANG[sh]) - _wrap(a1 - REST_ANG[th])
    d3 = _wrap(foot_ang - REST_ANG[ft]) - _wrap(a2 - REST_ANG[sh])
    d4 = _wrap(paw_ang - REST_ANG[paw]) - _wrap(foot_ang - REST_ANG[ft])
    return {th: math.degrees(d1), sh: math.degrees(_wrap(d2)), ft: math.degrees(_wrap(d3)), paw: math.degrees(_wrap(d4))}


TOE = {S: {"F": _v2(REST[f"FrontPaw_{S}"][1]), "H": _v2(REST[f"HindPaw_{S}"][1])} for S, _s in SIDES}


def planted(pitch, off, toes=None, angs=None):
    """Every paw where `toes` says (default: its rest spot), paw / foot at rest angles unless `angs` says otherwise."""
    toes, angs = toes or {}, angs or {}
    r = {}
    for S, _s in SIDES:
        r.update(front_leg(S, toes.get(("F", S), TOE[S]["F"]), angs.get(("F", S), REST_ANG[f"FrontPaw_{S}"]), pitch, off))
        r.update(hind_leg(S, toes.get(("H", S), TOE[S]["H"]), angs.get(("H", S), REST_ANG[f"HindPaw_{S}"]),
                          angs.get(("HF", S), REST_ANG[f"HindFoot_{S}"]), pitch, off))
    return {k: (v, 0.0, 0.0) for k, v in r.items()}


# ================================================================== takes
def _s(x):
    x = min(max(x, 0.0), 1.0)
    return x * x * (3 - 2 * x)


def _env(f, a, b, c, d):
    """0 before a, eases to 1 by b, holds, eases back to 0 from c to d."""
    return _s((f - a) / max(b - a, 1e-6)) * (1 - _s((f - c) / max(d - c, 1e-6)))


def _to_pose(arm, rots, off=(0.0, 0.0), locs=None):
    pose = {}
    for b in DEFORM_BONES + ["Root"]:
        r = rots.get(b, (0.0, 0.0, 0.0))
        loc = None
        if b == "Hips":
            loc = rc.local_offset(arm, b, (0.0, off[0], off[1]))
        if locs and b in locs:
            loc = rc.local_offset(arm, b, locs[b])
        pose[b] = (rc.local_quat(arm, b, r), loc if loc is not None else (0.0, 0.0, 0.0))
    return pose


def _trunk(pitch, yaw=None):
    yaw = yaw or {}
    return {b: (pitch.get(b, 0.0), 0.0, yaw.get(b, 0.0)) for b in set(pitch) | set(yaw)}


def _tail_curve(base_pitch, bends, yaw_amp=0.0, ph=0.0, lag=0.6):
    r = {}
    for i, bend in enumerate(bends):
        r[f"Tail{i + 1}"] = ((base_pitch if i == 0 else 0.0) + bend, 0.0, yaw_amp * math.sin(ph - lag * i))
    return r


def idle_pose(arm, f):
    ph = 2 * math.pi * f / TAKES["Idle"]
    pitch = {"Spine": 0.6 * math.sin(ph), "Chest": -0.8 * math.sin(ph)}
    off = (0.0, 0.002 * math.sin(ph))
    r = planted(pitch, off)
    r.update(_trunk(pitch, {"Neck": 6 * math.sin(ph + 0.5), "Head": 10 * math.sin(ph + 0.9)}))
    r.update(_tail_curve(22, [0, 10, 8, -6], 9, ph * 2))
    tw = _env(f, 48, 50, 52, 56)                        # one ear flicks
    r["Ear_L"] = (30 * tw, 0.0, -15 * tw)
    return _to_pose(arm, r, off)


def sit_pose(arm, f):
    ph = 2 * math.pi * f / TAKES["Sit"]
    pitch = {"Hips": -34.0, "Spine": -8.0, "Chest": -4.0 + 0.8 * math.sin(ph)}
    off = (-0.02, -0.105)
    toes = {}
    angs = {}
    for S, s in SIDES:                                   # haunches down: metatarsals flat, toes under the chest
        toes[("H", S)] = Vector((0.03, 0.006))
        angs[("H", S)] = math.pi
        angs[("HF", S)] = math.pi
        toes[("F", S)] = TOE[S]["F"] + Vector((0.035, 0.0))
    r = planted(pitch, off, toes, angs)
    r.update(_trunk(pitch, {"Neck": 4 * math.sin(ph), "Head": 14 * math.sin(ph * 2 + 0.4)}))
    r["Neck"] = (34.0, 0.0, r["Neck"][2])
    r["Head"] = (24.0, 0.0, r["Head"][2])
    r.update({"Tail1": (-28.0, 0.0, 38.0), "Tail2": (0.0, 0.0, 42.0), "Tail3": (0.0, 0.0, 38.0),
              "Tail4": (6.0 * math.sin(ph * 3), 0.0, 26.0 + 10 * math.sin(ph * 3))})
    tw = _env(f, 70, 72, 74, 78)
    r["Ear_R"] = (28 * tw, 0.0, 12 * tw)
    return _to_pose(arm, r, off)


WALK_PHASE = {("H", "L"): 0.0, ("F", "L"): 0.25, ("H", "R"): 0.5, ("F", "R"): 0.75}


def _gait(f, n, phases, duty, stride, lift, curl):
    """Toe targets and paw / foot angles for a cycle: stance sweeps the toe back under the body, swing lifts it."""
    toes, angs = {}, {}
    for (part, S), p0 in phases.items():
        p = (f / n + p0) % 1.0
        rest = TOE[S][part]
        if p < duty:
            u = p / duty
            dy = stride * (u - 0.5)
            up = 0.0
            bend = _s((u - 0.75) / 0.25) * 0.35        # heel / wrist lifts just before push-off
        else:
            u = (p - duty) / (1 - duty)
            dy = stride * (0.5 - _s(u))
            up = lift * math.sin(math.pi * u)
            bend = math.sin(math.pi * min(1.0, u * 1.3))
        toes[(part, S)] = rest + Vector((dy, up))
        key = "FrontPaw_" + S if part == "F" else "HindPaw_" + S
        angs[(part, S)] = REST_ANG[key] + math.radians(curl * bend)
        if part == "H":
            angs[("HF", S)] = REST_ANG["HindFoot_" + S] + math.radians(0.45 * curl * bend)
    return toes, angs


def walk_pose(arm, f):
    n = TAKES["Walk"]
    ph = 2 * math.pi * f / n
    toes, angs = _gait(f, n, WALK_PHASE, 0.62, WALK_SPEED * n / rc.FPS, 0.032, 55)
    pitch = {"Spine": 1.0 * math.sin(2 * ph)}
    off = (0.0, 0.003 * math.sin(2 * ph))
    r = planted(pitch, off, toes, angs)
    r.update(_trunk(pitch, {"Hips": 3 * math.sin(ph), "Chest": -3 * math.sin(ph), "Head": 2 * math.sin(ph)}))
    r["Neck"] = (-4.0, 0.0, 0.0)
    r.update(_tail_curve(62, [0, 22, -12, -30], 6, ph, 0.8))    # tail up, tip curled
    return _to_pose(arm, r, off)


def run_pose(arm, f):
    n = TAKES["Run"]
    ph = 2 * math.pi * f / n
    phases = {("H", "L"): 0.0, ("H", "R"): 0.09, ("F", "L"): 0.42, ("F", "R"): 0.51}
    toes, angs = _gait(f, n, phases, 0.2, 0.17, 0.05, 70)
    flex = math.sin(ph)                                 # + gathered (back rounded), - stretched
    pitch = {"Hips": 9 * flex, "Spine": -6 * flex, "Chest": -7 * flex}
    off = (0.0, 0.012 * math.cos(ph * 2) - 0.004)
    for (part, S), _p in phases.items():               # the reach follows the spine: gathered paws meet under the belly
        toes[(part, S)] = toes[(part, S)] + Vector(((0.05 if part == "F" else -0.05) * flex, 0.0))
    r = planted(pitch, off, toes, angs)
    r.update(_trunk(pitch))
    r["Neck"] = (-10.0 + 4 * flex, 0.0, 0.0)
    r["Head"] = (8.0 - 4 * flex, 0.0, 0.0)
    for S in ("L", "R"):
        r["Ear_" + S] = (30.0, 0.0, 0.0)               # ears back at speed
    r.update(_tail_curve(-8, [0, 6 * flex, 8 * flex, 4], 0))
    return _to_pose(arm, r, off)


def hiss_pose(arm, f):
    k = _s(f / 8.0)
    tremble = 0.6 * math.sin(f * 2.1) * k
    pitch = {"Hips": -14 * k, "Spine": -10 * k, "Chest": 26 * k + tremble}
    off = (0.0, 0.022 * k)
    toes = {}
    for S, s in SIDES:
        toes[("F", S)] = TOE[S]["F"] + Vector((0.01 * k, 0.0))
        toes[("H", S)] = TOE[S]["H"] + Vector((-0.012 * k, 0.0))
    r = planted(pitch, off, toes)
    r.update(_trunk(pitch))
    r["Neck"] = (12 * k, 0.0, 0.0)
    r["Head"] = (-8 * k, 0.0, 22 * k)                   # looks at the threat over the shoulder
    r["Jaw"] = (24 * _env(f, 4, 9, 24, 30), 0.0, 0.0)
    for S, s in SIDES:
        r["Ear_" + S] = (48 * k, 0.0, -s * 25 * k)
    r.update(_tail_curve(80 * k, [0, 25 * k, -45 * k, -40 * k], 3 * k, f))
    return _to_pose(arm, r, off)


def eat_pose(arm, f):
    ph = 2 * math.pi * f / TAKES["Eat"]
    k = _s(f / 10.0) * (1 - _s((f - 52) / 8.0))
    pitch = {"Spine": 8 * k, "Chest": 16 * k}
    off = (0.0, -0.02 * k)
    r = planted(pitch, off)
    r.update(_trunk(pitch))
    r["Neck"] = (38 * k, 0.0, 0.0)
    r["Head"] = (30 * k, 0.0, 4 * math.sin(ph))
    r["Jaw"] = (11 * k * (0.5 + 0.5 * math.sin(ph * 5)), 0.0, 0.0)
    r.update(_tail_curve(-10, [0, 8, 10, 6], 10, ph))
    return _to_pose(arm, r, off)


def _held(f, n, squirm):
    """Hanging under the armpits: body vertical (nose up), front legs out over the holder's thumbs, relaxed and
    splayed, paws curled down; hind legs and tail hang."""
    ph = 2 * math.pi * f / n
    r = {"Root": (-78.0, 0.0, 0.0), "Spine": (4.0, 0.0, 6 * squirm * math.sin(ph)),
         "Chest": (-4.0, 0.0, -4 * squirm * math.sin(ph))}
    for S, s in SIDES:
        r["FrontUpper_" + S] = (35.0, 0.0, -s * 18.0)
        r["FrontLower_" + S] = (10.0, 0.0, 0.0)
        r["FrontPaw_" + S] = (25.0, 0.0, 0.0)
        kick = squirm * 18 * math.sin(ph * 2 + (0 if S == "L" else math.pi))
        r["HindThigh_" + S] = (62.0 + kick, 0.0, s * 4.0)
        r["HindShin_" + S] = (-22.0 - 0.6 * kick, 0.0, 0.0)
        r["HindFoot_" + S] = (14.0, 0.0, 0.0)
        r["HindPaw_" + S] = (20.0, 0.0, 0.0)
    r["Neck"] = (42.0, 0.0, 0.0)
    r["Head"] = (36.0, 0.0, 6 * squirm * math.sin(ph + 1.0))
    r.update(_tail_curve(-6, [0, 6, 6, 4], 10 * squirm + 4, ph))
    return r


def held_pose(arm, f):
    return _to_pose(arm, _held(f, TAKES["Held"], 1.0))


def held_scratch_pose(arm, f):
    r = _held(f, TAKES["Held_Scratch"], 1.0 + _env(f, 0, 6, 20, 30))
    k = _env(f, 2, 7, 22, 30)
    for S, s in SIDES:
        r["Ear_" + S] = (50 * k, 0.0, -s * 25 * k)
    r["Jaw"] = (22 * _env(f, 3, 7, 13, 18), 0.0, 0.0)
    wind, slash = _env(f, 6, 11, 11, 14), _env(f, 12, SCRATCH_FRAME, SCRATCH_FRAME + 2, 24)
    r["FrontUpper_R"] = (35.0 - 110 * wind - 50 * slash, 0.0, 18.0 - 10 * slash)   # up beside its face, then out
    r["FrontLower_R"] = (10.0 - 30 * wind - 20 * slash, 0.0, 0.0)
    r["FrontPaw_R"] = (25.0 - 35 * wind - 55 * slash, 0.0, 0.0)          # paw opens, claws out at the hand
    push = _env(f, 18, 24, 30, 31)                                         # twists free and kicks off the arms
    r["Spine"] = (4.0, 0.0, r["Spine"][2] + 24 * push)
    r["Chest"] = (-4.0, 0.0, r["Chest"][2] + 14 * push)
    for S, s in SIDES:
        r["HindThigh_" + S] = (r["HindThigh_" + S][0] - 70 * push, 0.0, r["HindThigh_" + S][2])
        r["HindShin_" + S] = (r["HindShin_" + S][0] + 40 * push, 0.0, 0.0)
    r["Root"] = (-78.0 + 30 * push, 0.0, 0.0)
    return _to_pose(arm, r)


def held_lick_pose(arm, f):
    n = TAKES["Held_Lick"]
    ph = 2 * math.pi * f / n
    r = _held(f, n, 0.15)
    r["Neck"] = (30.0, 0.0, 0.0)
    r["Head"] = (24.0 + 6 * math.sin(2 * ph), 0.0, 0.0)                    # nods into each lick
    r["Jaw"] = (15.0, 0.0, 0.0)
    out = 0.5 + 0.5 * math.sin(2 * ph - 0.6)
    r["Tongue"] = (-30 * out + 10, 0.0, 0.0)                               # tip curls up through the stroke
    for S, s in SIDES:
        r["Ear_" + S] = (-6.0, 0.0, s * 6.0)                               # relaxed, ears forward
    return _to_pose(arm, r, locs={"Tongue": (0.0, -0.028 - 0.014 * out, -0.004)})


POSES = {"Idle": idle_pose, "Sit": sit_pose, "Walk": walk_pose, "Run": run_pose, "Hiss": hiss_pose, "Eat": eat_pose,
         "Held": held_pose, "Held_Scratch": held_scratch_pose, "Held_Lick": held_lick_pose}


def build_actions(arm):
    for take, n in TAKES.items():
        rc.key_action(arm, take, n, lambda f, fn=POSES[take]: fn(arm, f))
