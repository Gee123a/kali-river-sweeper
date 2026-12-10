"""Low-poly kampung animals that wander the two village banks (11 Dec, JC: "ayam, anjing (1 aja), kambing, dan sapi, mereka
cmn muter-muter dan lebih dari 1"): SK_Ayam, SK_Anjing, SK_Kambing, SK_Sapi. Skinned mesh, small rig, three takes each:
Idle (breathing, looking round, tail swish), Walk, Graze (cow / goat graze, the dog sniffs, the chicken pecks).

Faces -Y (Blender) like the villagers and the cat; the Root stays on the ground (KaliAnimal moves it).
Anatomy, kept to what a low-poly silhouette shows:
  * quadrupeds: the front leg hangs from the shoulder with the elbow tucked back against the chest, the hind leg from
    the hip with the stifle forward against the belly; below the body each leg runs nearly straight to the hoof / paw;
  * Walk = lateral-sequence walk (LH, LF, RH, RF a quarter cycle apart, each foot on the ground 65 % of the cycle);
  * the chicken walks on two legs, the hock (its backward "knee") behind, toes kept flat, the head nodding;
  * Graze lowers the neck until the muzzle (beak) reaches the grass, then lifts it again.
Legs are placed by a side-view two-bone IK so planted feet stay put; when a leg would over-reach at the end of its
step, the whole body dips (the walk's natural bob). Sizes from Indonesian breeds: Bali cattle (withers 1.25 m), kambing
kacang (0.55 m), anjing kampung (0.48 m), ayam kampung (0.42 m to the comb).
"""
import math

from mathutils import Vector

from . import rigging_common as rc
from .cat import _tube

X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))
TRI_BUDGET = (150, 1500)
REACH = 0.985                 # fraction of a leg's full length the IK may use (never locked straight)
QUAD_PHASE = {"HL": 0.0, "FL": 0.25, "HR": 0.5, "FR": 0.75}
BIRD_PHASE = {"L": 0.0, "R": 0.5}


def _sp(**kw):
    return kw


# -------------------------------------------------------------- species (side view: y forward-negative, z up; metres)
SAPI = _sp(
    name="SK_Sapi", label="sapi", palette=[("coat", "#B5652B"), ("white", "#EDE6D6"), ("dark", "#2B2622"),
                                            ("horn", "#D8CFB8"), ("muzzle", "#3A2F2A"), ("eye", "#141414")],
    body=[((0, -0.86, 0.99), 0.12, 0.16), ((0, -0.66, 0.97), 0.24, 0.30), ((0, -0.25, 0.94), 0.27, 0.32),
          ((0, 0.25, 0.96), 0.27, 0.31), ((0, 0.60, 0.99), 0.24, 0.28), ((0, 0.80, 1.00), 0.15, 0.20)],
    body_cols=["coat", "coat", "coat", "coat", "white"], body_apex=(0, 0.86, 0.99),
    chest_y=-0.55, hip_y=0.55, body_z=0.97,
    neck=[((0, -0.62, 1.04), 0.15, 0.20), ((0, -0.86, 1.10), 0.13, 0.18), ((0, -1.02, 1.17), 0.10, 0.13)],
    head=[((0, -1.01, 1.20), 0.11, 0.12), ((0, -1.12, 1.11), 0.115, 0.11), ((0, -1.24, 0.98), 0.095, 0.09),
          ((0, -1.31, 0.90), 0.085, 0.07)],
    head_cols=["coat", "coat", "muzzle"], head_apex=(0, -1.34, 0.86), eye=(0.105, -1.10, 1.12, 0.02),
    front=_sp(x=0.15, top=(-0.55, 0.92), joint=(-0.49, 0.66), foot=(-0.55, 0.0), r=(0.10, 0.08, 0.06, 0.065),
              cols=["coat", "white", "white", "dark"]),
    hind=_sp(x=0.15, top=(0.58, 0.95), joint=(0.50, 0.66), foot=(0.60, 0.0), r=(0.12, 0.085, 0.06, 0.065),
             cols=["coat", "white", "white", "dark"]),
    tail=[(0, 0.84, 1.02), (0, 0.88, 0.70), (0, 0.89, 0.38)], tail_r=0.025, tail_cols=["coat", "coat"],
    tail_tip=((0, 0.89, 0.24), "dark"),
    ears=[((0.10, -1.03, 1.20), (0.10, -1.08, 1.17), (0.24, -1.07, 1.19), "coat")],
    horns=[[((0.07, -1.03, 1.25), 0.025, 0.025), ((0.13, -1.02, 1.30), 0.018, 0.018)], (0.17, -1.03, 1.36)],
    walk=_sp(speed=0.75, frames=30, lift=0.10), graze_reach=0.06, graze_chest=10.0,
)
KAMBING = _sp(
    name="SK_Kambing", label="kambing", palette=[("coat", "#5A4232"), ("light", "#D9C7A8"), ("dark", "#1E1A17"),
                                                  ("horn", "#8C7A62"), ("eye", "#141414")],
    body=[((0, -0.33, 0.47), 0.06, 0.08), ((0, -0.24, 0.46), 0.11, 0.13), ((0, -0.05, 0.45), 0.12, 0.14),
          ((0, 0.15, 0.46), 0.11, 0.13), ((0, 0.28, 0.48), 0.07, 0.09)],
    body_cols=["light", "coat", "coat", "coat"], body_apex=(0, 0.32, 0.49),
    chest_y=-0.2, hip_y=0.2, body_z=0.46,
    neck=[((0, -0.22, 0.50), 0.06, 0.08), ((0, -0.30, 0.60), 0.045, 0.055), ((0, -0.35, 0.68), 0.04, 0.045)],
    head=[((0, -0.35, 0.70), 0.045, 0.05), ((0, -0.42, 0.67), 0.04, 0.045), ((0, -0.50, 0.60), 0.03, 0.032)],
    head_cols=["coat", "coat"], head_apex=(0, -0.53, 0.57), eye=(0.04, -0.40, 0.69, 0.009),
    front=_sp(x=0.07, top=(-0.20, 0.44), joint=(-0.17, 0.33), foot=(-0.20, 0.0), r=(0.045, 0.032, 0.023, 0.025),
              cols=["coat", "coat", "coat", "dark"]),
    hind=_sp(x=0.07, top=(0.21, 0.46), joint=(0.17, 0.33), foot=(0.23, 0.0), r=(0.055, 0.035, 0.023, 0.025),
             cols=["coat", "coat", "coat", "dark"]),
    tail=[(0, 0.30, 0.52), (0, 0.33, 0.57), (0, 0.34, 0.60)], tail_r=0.015, tail_cols=["coat", "light"],
    tail_tip=None,
    ears=[((0.035, -0.37, 0.71), (0.035, -0.40, 0.70), (0.11, -0.39, 0.64), "coat")],
    horns=[[((0.025, -0.37, 0.74), 0.012, 0.012), ((0.035, -0.32, 0.81), 0.009, 0.009),
            ((0.045, -0.26, 0.82), 0.006, 0.006)], (0.05, -0.23, 0.80)],
    beard=[((0, -0.47, 0.60), 0.012, 0.012), ((0, -0.47, 0.54), 0.006, 0.006)],
    walk=_sp(speed=0.55, frames=24, lift=0.06), graze_reach=0.03, graze_chest=12.0,
)
ANJING = _sp(
    name="SK_Anjing", label="anjing", palette=[("coat", "#C98E4E"), ("cream", "#EAD9B8"), ("dark", "#1E1A17"),
                                                ("eye", "#141414")],
    body=[((0, -0.28, 0.39), 0.05, 0.07), ((0, -0.20, 0.38), 0.085, 0.10), ((0, 0.0, 0.37), 0.075, 0.085),
          ((0, 0.17, 0.38), 0.075, 0.085), ((0, 0.25, 0.40), 0.05, 0.06)],
    body_cols=["cream", "coat", "coat", "coat"], body_apex=(0, 0.28, 0.41),
    chest_y=-0.17, hip_y=0.18, body_z=0.38,
    neck=[((0, -0.18, 0.42), 0.05, 0.065), ((0, -0.26, 0.49), 0.045, 0.05), ((0, -0.30, 0.53), 0.04, 0.045)],
    head=[((0, -0.29, 0.55), 0.05, 0.05), ((0, -0.36, 0.54), 0.045, 0.045), ((0, -0.43, 0.50), 0.025, 0.025),
          ((0, -0.47, 0.49), 0.018, 0.018)],
    head_cols=["coat", "coat", "dark"], head_apex=(0, -0.49, 0.48), eye=(0.04, -0.35, 0.565, 0.008),
    front=_sp(x=0.06, top=(-0.17, 0.36), joint=(-0.14, 0.26), foot=(-0.17, 0.0), r=(0.042, 0.03, 0.022, 0.027),
              cols=["coat", "coat", "coat", "cream"]),
    hind=_sp(x=0.06, top=(0.19, 0.38), joint=(0.15, 0.27), foot=(0.21, 0.0), r=(0.055, 0.034, 0.022, 0.027),
             cols=["coat", "coat", "coat", "cream"]),
    tail=[(0, 0.25, 0.43), (0, 0.31, 0.52), (0, 0.27, 0.60)], tail_r=0.018, tail_cols=["coat", "cream"],
    tail_tip=((0, 0.22, 0.60), "cream"),
    ears=[((0.025, -0.29, 0.585), (0.035, -0.32, 0.58), (0.045, -0.30, 0.65), "coat")],
    walk=_sp(speed=0.6, frames=18, lift=0.05), graze_reach=0.04, graze_chest=10.0,
)
AYAM = _sp(
    name="SK_Ayam", label="ayam", palette=[("feather", "#8A3B1F"), ("dark", "#1F2A24"), ("gold", "#D08A2E"),
                                            ("comb", "#C8262A"), ("beak", "#E0B23A"), ("eye", "#141414")],
    walk=_sp(speed=0.40, frames=16, lift=0.035), graze_reach=0.01, graze_chest=0.0,
)
SPECIES = (SAPI, KAMBING, ANJING, AYAM)
TAKES = ("Idle", "Walk", "Graze")
FRAMES = {"Idle": 120, "Graze": 120}


def paths(sp):
    n = sp["name"]
    return dict(fbx=rc.FBX_DIR + f"/{n}.fbx", blend=f"blender/Animation/Rigs/{n}.blend",
                png=rc.TEX_DIR + f"/T_{n[3:]}_Palette.png", material=f"M_{n[3:]}_Palette", rig=n[3:] + "Rig")


def palette(sp):
    return rc.Palette(sp["palette"])


def _v2(p):
    return Vector((p[1], p[2])) if len(p) == 3 else Vector(p)


def _ang(v):
    return math.degrees(math.atan2(v.y, v.x))


def _rot(v, deg):
    a = math.radians(deg)
    return Vector((v.x * math.cos(a) - v.y * math.sin(a), v.x * math.sin(a) + v.y * math.cos(a)))


def _s(x):
    x = min(max(x, 0.0), 1.0)
    return x * x * (3 - 2 * x)


# ================================================================== rig
def _legs(sp):
    """[(leg id, spec, x, parent)]; front legs hang from the Chest, hind legs from the Hips"""
    if sp is AYAM:
        return []
    out = []
    for kind, part, parent in (("F", "front", "Chest"), ("H", "hind", "Hips")):
        for S, s in (("L", 1.0), ("R", -1.0)):
            out.append((kind + S, sp[part], s * sp[part]["x"], parent))
    return out


def bones(sp):
    if sp is AYAM:
        return _bird_bones()
    bz = sp["body_z"]
    mid = (sp["chest_y"] + sp["hip_y"]) / 2
    b = [("Root", (0, 0, 0), (0, -0.1, 0), None, False),
         ("Hips", (0, sp["hip_y"], bz), (0, mid, bz), "Root", True),
         ("Chest", (0, mid, bz), (0, sp["chest_y"], bz), "Hips", True),
         ("Neck", sp["neck"][0][0], sp["neck"][-1][0], "Chest", True),
         ("Head", sp["neck"][-1][0], sp["head_apex"], "Neck", True),
         ("Tail1", sp["tail"][0], sp["tail"][1], "Hips", True),
         ("Tail2", sp["tail"][1], sp["tail"][2], "Tail1", True)]
    for leg, L, x, parent in _legs(sp):
        top, joint, foot = ((x,) + L["top"], (x,) + L["joint"], (x,) + L["foot"])
        b += [(f"Upper_{leg}", top, joint, parent, True), (f"Lower_{leg}", joint, foot, f"Upper_{leg}", True)]
    return b


# chicken: Body runs from the hips (back) to the breast; the drumstick (Thigh) hangs from the hip to the hock, the
# shank from the hock to the ankle, the Foot (toes) forward along the ground
BIRD = {"hip": (0.012, 0.235), "hock": (0.045, 0.115), "ankle": (0.0, 0.016), "toe": (-0.06, 0.012), "x": 0.04}


def _bird_bones():
    b = [("Root", (0, 0, 0), (0, -0.05, 0), None, False),
         ("Body", (0, 0.06, 0.25), (0, -0.08, 0.26), "Root", True),
         ("Neck", (0, -0.08, 0.30), (0, -0.115, 0.39), "Body", True),
         ("Head", (0, -0.115, 0.39), (0, -0.19, 0.395), "Neck", True),
         ("Tail1", (0, 0.10, 0.29), (0, 0.17, 0.42), "Body", True)]
    for S, s in (("L", 1.0), ("R", -1.0)):
        x = s * BIRD["x"]
        b += [(f"Thigh_{S}", (x,) + BIRD["hip"], (x,) + BIRD["hock"], "Body", True),
              (f"Shank_{S}", (x,) + BIRD["hock"], (x,) + BIRD["ankle"], f"Thigh_{S}", True),
              (f"Foot_{S}", (x,) + BIRD["ankle"], (x,) + BIRD["toe"], f"Shank_{S}", True)]
    return b


def build_rig(sp):
    return rc.build_armature(paths(sp)["rig"], bones(sp))


def skin(mesh_obj, arm_obj):
    mesh_obj.parent = arm_obj
    mod = mesh_obj.modifiers.new("Armature", "ARMATURE")
    mod.object = arm_obj


# ================================================================== mesh
def _quad(mb, pts, w, col, out):
    """A flat polygon facing `out` (flipped if its winding faces the other way)."""
    pts = [Vector(p) for p in pts]
    n = (pts[1] - pts[0]).cross(pts[2] - pts[0])
    if n.dot(Vector(out)) < 0:
        pts = pts[::-1]
    mb.face([mb.vert(p, w) for p in pts], col)


def _two_sided(mb, pts, w, col):
    ids = [mb.vert(Vector(p), w) for p in pts]
    mb.face(ids, col)
    mb.face(ids[::-1], col)


def _eyes(mb, e, w):
    x, y, z, r = e
    for s in (1.0, -1.0):
        _quad(mb, [(s * x, y, z - r), (s * x, y - r, z), (s * x, y, z + r), (s * x, y + r, z)], w, "eye", (s, 0, 0))


def _body_weights(sp, rows):
    ws = []
    for c, _a, _b in rows:
        y = c[1]
        t = min(max((y - sp["chest_y"]) / (sp["hip_y"] - sp["chest_y"]), 0.0), 1.0)
        t = 0.5 + (t - 0.5) * 1.6
        t = min(max(t, 0.0), 1.0)
        ws.append({"Chest": 1 - t, "Hips": t} if 0 < t < 1 else ({"Chest": 1.0} if t <= 0 else {"Hips": 1.0}))
    return ws


def _quad_mesh(sp, mb):
    _tube(mb, sp["body"], 8, _body_weights(sp, sp["body"]), sp["body_cols"], cap0=sp["body_cols"][0],
          apex=sp["body_apex"], apex_col=sp["body_cols"][-1])
    nk = sp["neck"]
    _tube(mb, nk, 6, [{"Chest": 0.6, "Neck": 0.4}, {"Neck": 1.0}, {"Neck": 0.5, "Head": 0.5}], ["coat"] * (len(nk) - 1),
          cap0="coat")
    hd = sp["head"]
    _tube(mb, hd, 6, [{"Head": 1.0}] * len(hd), sp["head_cols"], cap0=sp["head_cols"][0], apex=sp["head_apex"],
          apex_col=sp["head_cols"][-1])
    _eyes(mb, sp["eye"], {"Head": 1.0})
    for a, b, tip, col in sp.get("ears", []):
        for s in (1.0, -1.0):
            _two_sided(mb, [(s * a[0], a[1], a[2]), (s * b[0], b[1], b[2]), (s * tip[0], tip[1], tip[2])], {"Head": 1.0},
                       col)
    if sp.get("horns"):
        rows, apex = sp["horns"]
        for s in (1.0, -1.0):
            rr = [((s * c[0], c[1], c[2]), r1, r2) for c, r1, r2 in rows]
            _tube(mb, rr, 5, [{"Head": 1.0}] * len(rr), ["horn"] * (len(rr) - 1), cap0="horn",
                  apex=(s * apex[0], apex[1], apex[2]), apex_col="horn")
    if sp.get("beard"):
        bd = sp["beard"]
        _tube(mb, bd, 4, [{"Head": 1.0}] * len(bd), ["dark"], apex=(0, bd[-1][0][1], bd[-1][0][2] - 0.03),
              apex_col="dark")
    tl, r = sp["tail"], sp["tail_r"]
    rows = [(tl[0], r, r), (tl[1], r * 0.8, r * 0.8), (tl[2], r * 0.6, r * 0.6)]
    tip = sp["tail_tip"] or (Vector(tl[2]) + (Vector(tl[2]) - Vector(tl[1])).normalized() * 0.02, sp["tail_cols"][-1])
    _tube(mb, rows, 4, [{"Hips": 0.5, "Tail1": 0.5}, {"Tail1": 0.5, "Tail2": 0.5}, {"Tail2": 1.0}], sp["tail_cols"],
          apex=tuple(tip[0]), apex_col=tip[1])
    for leg, L, x, parent in _legs(sp):
        up, lo = f"Upper_{leg}", f"Lower_{leg}"
        top, j, ft = Vector((x,) + L["top"]), Vector((x,) + L["joint"]), Vector((x,) + L["foot"])
        r0, r1, r2, r3 = L["r"]
        hoof = ft + (j - ft) * 0.12
        rows = [(top.lerp(j, 0.45), r0, r0 * 1.1), (j, r1, r1 * 1.1), (j.lerp(ft, 0.55), r2, r2),
                (hoof, r2 * 0.95, r2 * 0.95), (ft + Vector((0, 0, 0.012)), r3, r3)]
        ws = [{up: 1.0}, {up: 0.5, lo: 0.5}, {lo: 1.0}, {lo: 1.0}, {lo: 1.0}]
        _tube(mb, rows, 6, ws, L["cols"], cap0=L["cols"][0], apex=tuple(ft), apex_col=L["cols"][-1], phase=0.0)


def _bird_mesh(mb):
    body = [((0, -0.125, 0.29), 0.035, 0.04), ((0, -0.09, 0.27), 0.07, 0.085), ((0, -0.01, 0.255), 0.08, 0.09),
            ((0, 0.07, 0.265), 0.065, 0.07), ((0, 0.11, 0.285), 0.035, 0.04)]
    _tube(mb, body, 8, [{"Body": 1.0}] * 4 + [{"Body": 0.6, "Tail1": 0.4}], ["gold", "feather", "feather", "feather"],
          cap0="gold", apex=(0, 0.125, 0.30), apex_col="feather")
    neck = [((0, -0.085, 0.29), 0.035, 0.04), ((0, -0.10, 0.34), 0.028, 0.03), ((0, -0.115, 0.38), 0.024, 0.026)]
    _tube(mb, neck, 6, [{"Body": 0.5, "Neck": 0.5}, {"Neck": 1.0}, {"Neck": 0.5, "Head": 0.5}], ["gold", "gold"],
          cap0="gold")
    head = [((0, -0.11, 0.395), 0.026, 0.028), ((0, -0.14, 0.40), 0.024, 0.026), ((0, -0.165, 0.395), 0.012, 0.012)]
    _tube(mb, head, 6, [{"Head": 1.0}] * 3, ["feather", "beak"], cap0="feather", apex=(0, -0.19, 0.39), apex_col="beak")
    comb = [((0, -0.105, 0.425), 0.005, 0.02), ((0, -0.13, 0.43), 0.005, 0.024), ((0, -0.155, 0.42), 0.004, 0.015)]
    _tube(mb, comb, 4, [{"Head": 1.0}] * 3, ["comb", "comb"], cap0="comb", apex=(0, -0.165, 0.41), apex_col="comb")
    wattle = [((0, -0.155, 0.38), 0.006, 0.01), ((0, -0.155, 0.36), 0.005, 0.008)]
    _tube(mb, wattle, 4, [{"Head": 1.0}] * 2, ["comb"], cap0="comb", apex=(0, -0.153, 0.345), apex_col="comb")
    _eyes(mb, (0.025, -0.135, 0.405, 0.006), {"Head": 1.0})
    tail = [((0, 0.10, 0.29), 0.02, 0.035), ((0, 0.14, 0.36), 0.016, 0.05), ((0, 0.165, 0.42), 0.01, 0.04)]
    _tube(mb, tail, 6, [{"Body": 0.5, "Tail1": 0.5}, {"Tail1": 1.0}, {"Tail1": 1.0}], ["dark", "dark"], cap0="dark",
          apex=(0, 0.17, 0.46), apex_col="dark")
    for s in (1.0, -1.0):
        wing = [((s * 0.072, -0.06, 0.28), 0.01, 0.03), ((s * 0.078, 0.0, 0.275), 0.014, 0.05),
                ((s * 0.07, 0.07, 0.28), 0.01, 0.035)]
        _tube(mb, wing, 6, [{"Body": 1.0}] * 3, ["feather", "dark"], cap0="feather", apex=(s * 0.06, 0.1, 0.29),
              apex_col="dark")
    for S, s in (("L", 1.0), ("R", -1.0)):
        x = s * BIRD["x"]
        hip, hock, ankle = (Vector((x,) + BIRD[k]) for k in ("hip", "hock", "ankle"))
        th, sh, ft = f"Thigh_{S}", f"Shank_{S}", f"Foot_{S}"
        rows = [(hip, 0.03, 0.035), (hip.lerp(hock, 0.6), 0.022, 0.025), (hock, 0.009, 0.009),
                (hock.lerp(ankle, 0.5), 0.007, 0.007), (ankle + Vector((0, 0, 0.006)), 0.007, 0.007)]
        _tube(mb, rows, 5, [{th: 1.0}, {th: 1.0}, {th: 0.5, sh: 0.5}, {sh: 1.0}, {sh: 0.5, ft: 0.5}],
              ["feather", "feather", "beak", "beak"], cap0="feather", apex=tuple(ankle), apex_col="beak", phase=0.0)
        for toe in ((0.0, -0.06), (0.025, -0.05), (-0.025, -0.05), (0.0, 0.035)):
            tip = Vector((x + toe[0], ankle.y + toe[1], 0.004))
            side = Vector((toe[1], -toe[0], 0)).normalized() * 0.004 if toe != (0.0, 0.0) else Vector((0.004, 0, 0))
            base = ankle + Vector((0, 0, 0.002))
            _two_sided(mb, [base + side, tip, base - side, base + Vector((0, 0, 0.008))], {ft: 1.0}, "beak")


def build_mesh(sp, material):
    mb = rc.MeshBuilder(palette(sp))
    if sp is AYAM:
        _bird_mesh(mb)
    else:
        _quad_mesh(sp, mb)
    names = [b[0] for b in bones(sp) if b[4]]
    return mb.build(sp["name"], material, names)


# ================================================================== side-view kinematics
def _ik2(a, w, l1, l2, sign):
    """Joint for a two-bone limb from a to w on the side `sign` (2D cross of a->w with a->joint) of the line."""
    d = w - a
    dist = min(d.length, (l1 + l2) * 0.9999)
    base = math.atan2(d.y, d.x)
    c = (l1 * l1 + dist * dist - l2 * l2) / (2 * l1 * dist)
    al = math.acos(min(max(c, -1.0), 1.0))
    best = None
    for k in (1, -1):
        t = base + k * al
        j = a + Vector((math.cos(t), math.sin(t))) * l1
        if best is None or (d.x * (j - a).y - d.y * (j - a).x) * sign > 0:
            best = j
    return best


class Limb:
    def __init__(self, upper, lower, top, joint, foot):
        self.upper, self.lower = upper, lower
        self.top, self.joint, self.foot = _v2(top), _v2(joint), _v2(foot)
        self.l1, self.l2 = (self.joint - self.top).length, (self.foot - self.joint).length
        d = self.foot - self.top
        self.sign = 1.0 if d.x * (self.joint - self.top).y - d.y * (self.joint - self.top).x > 0 else -1.0
        self.up0, self.lo0 = _ang(self.joint - self.top), _ang(self.foot - self.joint)

    def rots(self, top, foot, parent_pitch):
        j = _ik2(top, foot, self.l1, self.l2, self.sign)
        up = _ang(j - top) - self.up0
        lo = _ang(foot - j) - self.lo0
        return {self.upper: up - parent_pitch, self.lower: lo - up}, lo


def limbs(sp):
    if sp is AYAM:
        out = {}
        for S, s in (("L", 1.0), ("R", -1.0)):
            out[S] = Limb(f"Thigh_{S}", f"Shank_{S}", BIRD["hip"], BIRD["hock"], BIRD["ankle"])
        return out
    return {leg: Limb(f"Upper_{leg}", f"Lower_{leg}", L["top"], L["joint"], L["foot"]) for leg, L, _x, _p in _legs(sp)}


def _rest(sp):
    return {b[0]: (_v2(b[1]), _v2(b[2])) for b in bones(sp)}


def _chain(sp, p, chain, rel):
    """Side-view position of rest point p carried by the bones in chain (root first) turned by rel (deg)."""
    rest = _rest(sp)
    q = _v2(p)
    for b in reversed(chain):
        piv = rest[b][0]
        q = _rot(q - piv, rel.get(b, 0.0)) + piv
    return q


def _gait_foot(lb, u, duty, stride, lift):
    """Foot target (side view, body frame) at cycle fraction u: planted and drifting back, then swung forward."""
    if u < duty:
        t = u / duty
        return lb.foot + Vector((stride * (t - 0.5), 0.0))
    t = (u - duty) / (1 - duty)
    return lb.foot + Vector((stride * (0.5 - _s(t)), lift * math.sin(math.pi * t)))


def _leg_chain(sp, k):
    return ["Body"] if sp is AYAM else (["Hips", "Chest"] if k.startswith("F") else ["Hips"])


def _legs_pose(sp, feet, trunk, extra=0.0):
    """Leg rotations putting every foot on its target with the trunk bones turned by trunk {bone: deg}; the body dips
    (dz < 0) when a leg would over-reach, then by extra (breathing, grazing)."""
    lbs = limbs(sp)
    tops = {k: _chain(sp, lb.top, _leg_chain(sp, k), trunk) for k, lb in lbs.items()}
    dz = 0.0
    for k, lb in lbs.items():
        h = feet[k].x - tops[k].x
        room = (lb.l1 + lb.l2) * REACH
        dz = min(dz, math.sqrt(max(room * room - h * h, 0.0)) - (tops[k].y - feet[k].y))
    dz += extra
    r = {}
    for k, lb in lbs.items():
        rr, lo = lb.rots(tops[k] + Vector((0.0, dz)), feet[k], sum(trunk.get(b, 0.0) for b in _leg_chain(sp, k)))
        r.update(rr)
        if sp is AYAM:
            r[f"Foot_{k}"] = -lo                 # toes flat on the ground
    return r, dz


def _graze_neck(sp, target_z, head_bend, trunk):
    """Smallest neck bend (deg) that brings the muzzle / beak tip down to target_z, the head bent head_bend more and
    the trunk turned by trunk, with the tip kept out in front of the front feet (11 Dec: bending on past that tucked
    the head under the chest)."""
    chain = (["Body"] if sp is AYAM else ["Hips", "Chest"]) + ["Neck", "Head"]
    tip = (0, -0.19, 0.39) if sp is AYAM else sp["head_apex"]
    front = min(lb.foot.x for lb in limbs(sp).values()) - 0.03
    best = (9.0, 0.0)
    for i in range(0, 241):
        m = i * 0.5
        q = _chain(sp, tip, chain, dict(trunk, Neck=m, Head=head_bend))
        if q.x > front:
            break
        if q.y <= target_z:
            return m
        best = min(best, (q.y, m))
    return best[1]


def _to_pose(arm, rots, off):
    pose = {}
    body = "Body" if "Body" in arm.pose.bones else "Hips"
    for pb in arm.pose.bones:
        b = pb.name
        r = rots.get(b, (0.0, 0.0, 0.0))
        if not isinstance(r, tuple):
            r = (r, 0.0, 0.0)
        loc = rc.local_offset(arm, b, (0.0, off[0], off[1])) if b == body else (0.0, 0.0, 0.0)
        pose[b] = (rc.local_quat(arm, b, r), loc)
    return pose


def walk_frames(sp):
    return sp["walk"]["frames"]


def stride(sp):
    w = sp["walk"]
    duty = 0.6 if sp is AYAM else 0.65
    return w["speed"] * duty * w["frames"] / rc.FPS, duty


def pose(sp, arm, take, f):
    lbs = limbs(sp)
    rest_feet = {k: lb.foot for k, lb in lbs.items()}
    bird = sp is AYAM
    root = "Body" if bird else "Hips"
    if take == "Walk":
        n = walk_frames(sp)
        st, duty = stride(sp)
        ph = BIRD_PHASE if bird else QUAD_PHASE
        feet = {k: _gait_foot(lbs[k], (f / n + ph[k]) % 1.0, duty, st, sp["walk"]["lift"]) for k in lbs}
        w = 2 * math.pi * f / n
        r, dz = _legs_pose(sp, feet, {})
        if bird:
            r["Neck"] = (8 * math.sin(2 * w), 0.0, 0.0)          # the head nods with every step
            r["Head"] = (-8 * math.sin(2 * w), 0.0, 0.0)
            r["Body"] = (0.0, 0.0, 4 * math.sin(w))
            r["Tail1"] = (4 * math.sin(2 * w), 0.0, 0.0)
        else:
            r["Neck"] = (3 * math.sin(2 * w), 0.0, 2 * math.sin(w))
            r["Head"] = (-2 * math.sin(2 * w), 0.0, 0.0)
            r["Hips"] = (0.0, 0.0, 2 * math.sin(w))
            r["Chest"] = (0.0, 0.0, -3 * math.sin(w))
            r["Tail1"] = (6.0, 0.0, 10 * math.sin(w))
            r["Tail2"] = (0.0, 0.0, 8 * math.sin(w - 0.7))
        return _to_pose(arm, r, (0.0, dz))
    n = FRAMES[take]
    w = 2 * math.pi * f / n
    if take == "Idle":
        dz = -0.004 * (0.5 + 0.5 * math.sin(2 * w)) * (2.5 if not bird else 1.0)
        r, dz = _legs_pose(sp, rest_feet, {}, dz)
        look = 25 * math.sin(w) * _s(abs(math.sin(w)) * 3)
        r["Neck"] = (4 * math.sin(w * 2), 0.0, look * 0.5)
        r["Head"] = (0.0, 0.0, look * 0.6)
        r["Tail1"] = ((15.0 if bird else 4.0), 0.0, (3 if bird else 18) * math.sin(3 * w))
        r["Tail2"] = (0.0, 0.0, 14 * math.sin(3 * w - 0.8))
        return _to_pose(arm, r, (0.0, dz))
    # Graze: down over 0.6 s, graze / sniff / peck, up again in the last 0.6 s
    k = _s(f / 18.0) * (1 - _s((f - (n - 18)) / 18.0))
    pitch = 22.0 * k if bird else 0.0
    trunk = {"Body": pitch} if bird else {"Chest": sp["graze_chest"] * k}
    head_bend = (10.0 if bird else 30.0) * k
    reach = _graze_neck(sp, sp["graze_reach"], head_bend, trunk) if k > 1e-4 else 0.0
    if bird:
        peck = 0.5 - 0.5 * math.cos(w * 8)               # eight pecks
        neck = reach * k * (0.75 + 0.25 * peck)
    else:
        neck = reach * k
    dz = -0.01 * k * (0.03 if bird else 1.0)
    r, dz = _legs_pose(sp, rest_feet, trunk, dz)
    r["Neck"] = (neck, 0.0, (0 if bird else 6) * math.sin(w))
    r["Head"] = (head_bend + (0 if bird else 4 * math.sin(w * 6)) * k, 0.0, 0.0)
    if bird:
        r["Body"] = (pitch, 0.0, 0.0)
        r["Tail1"] = (-pitch * 0.6, 0.0, 0.0)
    else:
        r["Chest"] = (trunk["Chest"], 0.0, 0.0)
        r["Tail1"] = (4.0, 0.0, 20 * math.sin(2 * w))
        r["Tail2"] = (0.0, 0.0, 14 * math.sin(2 * w - 0.8))
    return _to_pose(arm, r, (0.0, dz))


def build_actions(sp, arm):
    for take in TAKES:
        n = walk_frames(sp) if take == "Walk" else FRAMES[take]
        rc.key_action(arm, take, n, lambda f, t=take: pose(sp, arm, t, f))


def walk_speed(sp):
    return sp["walk"]["speed"]
