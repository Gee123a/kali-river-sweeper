"""SM_Env_RumahVarian (Wesley, village remodel 2026-11-30) - four more kampung houses next to SM_Env_RumahPanggung.

Wesley's layout: the riverside row is all stilt houses "beda-beda model", the inner rows mix stilt houses
and ordinary ground houses, with space between houses so villagers can walk through. Same contract as
SM_Env_RumahPanggung so Ivan's kampung builder can swap them freely: pivot = bottom centre at bank top,
front (door, stair) faces +X, footprint inside x -4.4..5.8 / z -3.9..3.9, stilts start at -0.5.

  SM_Env_RumahPanggung_B  Malay-style stilt house: gable end faces the river with crossed ridge boards,
                          two windows, front veranda, stair running along the veranda (+Z).
  SM_Env_RumahPanggung_C  low wide stilt house: hipped (limasan) roof, woven bamboo walls with painted
                          lower panels, full-width veranda with a bench, centre stair.
  SM_Env_RumahBiasa_A     ground house: plastered walls on a raised plinth, gable roof, tiled front
                          terrace under a lean-to on two posts.
  SM_Env_RumahBiasa_B     ground house: hipped roof, half-walled terrace, side kitchen lean-to.

Painted materials (Ivan's importer tints them per house): M_Env_PapanTeal = wall colour (facades, trim),
M_Env_TembokRumah / M_Env_KayuAbu = lighter wall colour (plaster / plank body), M_Env_SengKarat = roof colour.
Colliders (all named Rumah_*, solid floor and stairs) are written to Environment/Data/rumah_varian.json
for EnvHouseBuilder.
"""
import json
import math
import os

from wesley_env import papan_mesh as pm
from wesley_env.meshkit import MeshKit

FBX_NAME = "SM_Env_RumahVarian"
NAME = "SM_Env_RumahVarian"
TRI_BUDGET = (600, 3000)

ABU, TEAL, TIANG, KARAT, ZINC, KACA, KAYU, PALET, TEMBOK, BAMBU, SEMEN = range(11)
MATERIALS = (
    ("M_Env_KayuAbu", (0.64, 0.61, 0.56, 1.0)),
    ("M_Env_PapanTeal", (0.25, 0.67, 0.61, 1.0)),
    ("M_Env_KayuTiang", (0.46, 0.31, 0.20, 1.0)),
    ("M_Env_SengKarat", (0.54, 0.39, 0.27, 1.0)),
    ("M_Env_SengGalvanis", (0.66, 0.68, 0.69, 1.0)),
    ("M_Env_Kaca", (0.11, 0.21, 0.31, 1.0)),
    ("M_Env_KayuPapan", (0.55, 0.40, 0.27, 1.0)),
    ("M_Env_TrashPieces", (0.70, 0.70, 0.70, 1.0)),
    ("M_Env_TembokRumah", (0.86, 0.84, 0.80, 1.0)),
    ("M_Env_Bambu", (0.80, 0.70, 0.48, 1.0)),
    ("M_Env_BetonPutih", (0.73, 0.71, 0.66, 1.0)),
)
STILT_Y = -0.5
COLLIDER_JSON = os.path.join(os.path.dirname(__file__), "..", "..", "..", "unity", "Assets", "_Project", "Environment",
                             "Data", "rumah_varian.json")


class House:
    """MeshKit + the Rumah_* collider boxes and lamp spots that go with it."""

    def __init__(self):
        self.k = MeshKit(uv_tile=2.0)
        self.cols = []
        self.lamps = []

    def col(self, name, x0, x1, y0, y1, z0, z1):
        self.cols.append({"name": name, "c": [round((x0 + x1) / 2, 3), round((y0 + y1) / 2, 3), round((z0 + z1) / 2, 3)],
                          "s": [round(x1 - x0, 3), round(y1 - y0, 3), round(z1 - z0, 3)]})

    def box(self, x0, x1, y0, y1, z0, z1, mat, col=None):
        self.k.box(x0, x1, y0, y1, z0, z1, mat)
        if col:
            self.col(col, x0, x1, y0, y1, z0, z1)

    def lamp(self, x, y, z, yaw=0.0, ground=None):
        self.lamps.append({"p": [x, y, z], "yaw": yaw, "ground": ground})


def slab(k, poly, t, mat):
    """Closed slab from a planar (possibly sloped) polygon: extruded t straight up. Roof planes, gables."""
    area = sum(poly[i][0] * poly[(i + 1) % len(poly)][2] - poly[(i + 1) % len(poly)][0] * poly[i][2] for i in range(len(poly)))
    if area < 0:
        poly = list(reversed(poly))
    top = [(x, y + t, z) for x, y, z in poly]
    k._face(top, mat, [(x, z) for x, _, z in top])
    k._face(list(reversed(poly)), mat, [(x, z) for x, _, z in reversed(poly)])
    dist = 0.0
    for i in range(len(poly)):
        a, b = poly[i], poly[(i + 1) % len(poly)]
        seg = math.hypot(b[0] - a[0], b[2] - a[2])
        k._face([a, b, top[(i + 1) % len(poly)], top[i]], mat, [(dist, a[1]), (dist + seg, b[1]), (dist + seg, b[1] + t), (dist, a[1] + t)])
        dist += seg


def gable_roof_z(k, x0, x1, z0, z1, y_eave, y_ridge, mat, t=0.07):
    """Ridge along X (gable ends face +X/-X): two planes sloping down to z0 and z1."""
    zm = (z0 + z1) / 2
    slab(k, [(x0, y_eave, z0), (x1, y_eave, z0), (x1, y_ridge, zm), (x0, y_ridge, zm)], t, mat)
    slab(k, [(x0, y_ridge, zm), (x1, y_ridge, zm), (x1, y_eave, z1), (x0, y_eave, z1)], t, mat)


def gable_roof_x(k, x0, x1, z0, z1, y_eave, y_ridge, xr, mat, t=0.07):
    """Ridge along Z at x = xr (gables face the sides): planes slope down to x0 and x1."""
    slab(k, [(x0, y_eave, z0), (xr, y_ridge, z0), (xr, y_ridge, z1), (x0, y_eave, z1)], t, mat)
    slab(k, [(xr, y_ridge, z0), (x1, y_eave, z0), (x1, y_eave, z1), (xr, y_ridge, z1)], t, mat)


def hip_roof(k, x0, x1, z0, z1, y_eave, y_ridge, inset, mat, t=0.07):
    """Limasan: ridge along Z, inset from both gable ends; two trapezoids + two triangles."""
    xr = (x0 + x1) / 2
    r0, r1 = (xr, y_ridge, z0 + inset), (xr, y_ridge, z1 - inset)
    e = [(x0, y_eave, z0), (x1, y_eave, z0), (x1, y_eave, z1), (x0, y_eave, z1)]
    slab(k, [e[1], e[2], r1, r0], t, mat)       # front
    slab(k, [e[3], e[0], r0, r1], t, mat)       # back
    slab(k, [e[0], e[1], r0], t, mat)           # side -Z
    slab(k, [e[2], e[3], r1], t, mat)           # side +Z


def lean_to(k, x0, x1, z0, z1, y_hi, y_lo, mat, t=0.05):
    """Sloped skirt roof from x0 (high) down to x1 (low)."""
    slab(k, [(x0, y_hi, z0), (x1, y_lo, z0), (x1, y_lo, z1), (x0, y_hi, z1)], t, mat)


def stilts(h, xs, zs, floor):
    for x in xs:
        for z in zs:
            h.box(x - 0.08, x + 0.08, STILT_Y, floor - 0.15, z - 0.08, z + 0.08, TIANG, "Rumah_Tiang")
        h.k.box(x - 0.1, x + 0.1, floor - 0.33, floor - 0.15, zs[0] - 0.2, zs[-1] + 0.2, TIANG)    # bearers
    yb, yt = 0.15, floor - 0.4
    for z in (zs[0], zs[-1]):                                                                    # side braces
        for xa, xb in zip(xs, xs[1:]):
            h.k.beam((xa, yb, z), (xb, yt, z), 0.045, TIANG)


def windows(h, x, zs, y0, y1, shutters=True):
    """Dark glass on the facade plane x (facing +X) with painted shutters either side."""
    for z0, z1 in zs:
        h.k.box(x, x + 0.03, y0, y1, z0, z1, KACA)
        h.k.box(x, x + 0.05, y0 - 0.08, y0, z0 - 0.06, z1 + 0.06, TEAL)                      # sill
        if shutters:
            for a, b in ((z0 - 0.3, z0 - 0.02), (z1 + 0.02, z1 + 0.3)):
                h.k.box(x, x + 0.06, y0, y1, a, b, TEAL)


def stair_x(h, x0, floor, z0, z1, steps):
    """Stair down along +X from x0 (top) to the ground."""
    run = 0.4
    for i in range(steps):
        xa = x0 + run * i
        top = floor - floor / steps * (i + 1)
        h.box(xa, xa + run + 0.02, top - 0.06, top, z0, z1, KAYU, "Rumah_Tangga")
    for z in (z0 - 0.05, z1 + 0.05):
        h.k.beam((x0, floor - 0.05, z), (x0 + run * steps, -0.05, z), 0.05, TIANG)


def stair_z(h, x0, x1, floor, z0, steps):
    """Stair down along +Z from z0 (top), beside the veranda front."""
    run = 0.4
    for i in range(steps):
        za = z0 + run * i
        top = floor - floor / steps * (i + 1)
        h.box(x0, x1, top - 0.06, top, za, za + run + 0.02, KAYU, "Rumah_Tangga")
    for x in (x0 - 0.05, x1 + 0.05):
        h.k.beam((x, floor - 0.05, z0), (x, -0.05, z0 + run * steps), 0.05, TIANG)


def rails(h, x0, x1, z0, z1, y, gaps=()):
    """Veranda railing (top + mid rail) along X at z0..z1 edge, or along Z when x0 == x1."""
    if x0 == x1:                                    # front rail along Z, split at the stair gaps
        segs = [(z0, z1)]
        for g0, g1 in gaps:
            segs = [part for a, b in segs for part in ((a, min(b, g0)), (max(a, g1), b)) if part[1] - part[0] > 0.05]
        for a, b in segs:
            for yy in (y + 0.95, y + 0.48):
                h.k.box(x0 - 0.05, x0 + 0.05, yy, yy + 0.07, a, b, KAYU)
            h.col("Rumah_PagarDepan", x0 - 0.05, x0 + 0.05, y, y + 1.0, a, b)
    else:                                           # side rail along X at z0
        for yy in (y + 0.95, y + 0.48):
            h.k.box(x0, x1, yy, yy + 0.07, z0 - 0.035, z0 + 0.035, KAYU)
        h.col("Rumah_PagarSamping", x0, x1, y, y + 1.0, z0 - 0.035, z0 + 0.035)


def tank(h, x, z, y):
    s = len(h.k.faces)
    h.k.cylinder(x, z, 0.36, y, y + 0.95, PALET, seg=8)
    h.k.cylinder(x, z, 0.26, y + 0.95, y + 1.05, PALET, seg=8)
    pm.paint(h.k, s, 12)
    h.col("Rumah_Tandon", x - 0.38, x + 0.38, y, y + 1.05, z - 0.38, z + 0.38)


def laundry(h, x0, x1, z, y, swatches, poles=False, solid_y0=None):
    h.k.beam((x0, y, z), (x1, y, z), 0.012, ZINC)
    if poles:   # line on the ground: two wooden poles, and the whole jemuran is solid (playtest 30 Nov)
        for x in (x0, x1):
            h.k.box(x - 0.035, x + 0.035, STILT_Y + 0.2, y + 0.08, z - 0.035, z + 0.035, KAYU)
        h.col("Rumah_Jemuran", x0 - 0.08, x1 + 0.08, STILT_Y + 0.2, y + 0.08, z - 0.15, z + 0.15)
    elif solid_y0 is not None:   # line over a veranda: the hanging clothes are solid down to the floor
        h.col("Rumah_Jemuran", x0, x1, solid_y0, y + 0.02, z - 0.12, z + 0.12)
    n = len(swatches)
    for i, sw in enumerate(swatches):
        x = x0 + (x1 - x0) * (i + 0.6) / (n + 0.2)
        s = len(h.k.faces)
        h.k.box(x - 0.2, x + 0.2, y - 0.5 + 0.05 * (i % 2), y - 0.02, z - 0.02, z + 0.02, PALET)
        pm.paint(h.k, s, sw)


# ---------------------------------------------------------------- stilt house B (Malay gable)

def panggung_b():
    h = House()
    k = h.k
    floor, bx0, bx1, hz, top = 2.2, -3.6, 1.4, 2.6, 4.45
    vx1, pz = 3.3, 2.9
    stilts(h, (-3.4, -1.2, 1.0, 3.1), (-2.7, 0.0, 2.7), floor)
    h.box(bx0, vx1, floor - 0.15, floor, -pz, pz, ABU, "Rumah_Lantai")
    h.box(bx0, bx1, floor, top, -hz, hz, ABU, "Rumah_Badan")
    k.box(bx1, bx1 + 0.04, floor, top, -hz, hz, TEAL)                                  # painted river facade
    windows(h, bx1 + 0.04, ((-2.0, -0.95), (0.95, 2.0)), 2.95, 3.85)
    k.box(bx1 + 0.04, bx1 + 0.08, floor, 4.05, -0.45, 0.45, KAYU)                      # door
    k.box(bx0 - 0.03, bx0, 2.95, 3.7, -0.7, 0.7, KACA)                                 # back window
    # gable roof, ridge along X, gable triangle facing the river with crossed ridge boards
    ridge = 6.05
    gable_roof_z(k, bx0 - 0.45, bx1 + 0.55, -hz - 0.55, hz + 0.55, top - 0.1, ridge, KARAT)
    pm.tri_prism_x(k, bx1, bx1 + 0.05, ((-hz, top), (hz, top), (0.0, ridge - 0.1)), TEAL)
    pm.tri_prism_x(k, bx0 - 0.05, bx0, ((-hz, top), (hz, top), (0.0, ridge - 0.1)), ABU)
    k.box(bx1 + 0.05, bx1 + 0.09, top + 0.35, top + 0.85, -0.35, 0.35, KACA)            # attic vent
    for s in (-1, 1):                                                                   # crossed boards (sulo)
        k.beam((bx1 + 0.6, ridge - 0.35, -s * 0.05), (bx1 + 0.6, ridge + 0.55, s * 0.75), 0.06, KAYU)
    k.box(bx0 - 0.5, bx1 + 0.6, ridge + 0.02, ridge + 0.1, -0.12, 0.12, ZINC)          # ridge cap
    # veranda: lean-to, posts, railing with a gap at the stair head, stair along +Z outside the front
    # head room: the low edge is 1.95 m over the veranda floor so the player's head stays under it (30 Nov)
    lean_to(k, bx1 + 0.05, vx1 + 0.3, -pz - 0.1, pz + 0.1, 4.4, floor + 1.95, KARAT)
    for z in (-pz + 0.1, pz - 0.1):
        h.box(vx1 - 0.12, vx1 + 0.02, floor, floor + 1.95, z - 0.07, z + 0.07, TIANG, "Rumah_Tiang")
    rails(h, vx1, vx1, -pz + 0.1, pz - 0.1, floor, gaps=((-2.75, -1.75),))
    for z in (-pz + 0.07, pz - 0.07):
        rails(h, bx1, vx1, z, z, floor)
    stair_z(h, vx1 + 0.05, vx1 + 1.05, floor, -2.75, 7)
    tank(h, -2.9, 2.2, floor)
    laundry(h, bx1 + 0.15, vx1 - 0.15, 2.55, 3.3, (3, 9, 4), solid_y0=floor)
    h.lamp(bx1 + 0.08, 3.75, -1.3, 0.0, ground=floor + 0.02)
    return h


# ---------------------------------------------------------------- stilt house C (limasan, bamboo)

def panggung_c():
    h = House()
    k = h.k
    floor, bx0, bx1, hz, top = 1.75, -3.4, 1.2, 3.0, 3.95
    vx1 = 3.2
    stilts(h, (-3.2, -1.1, 1.0, 3.0), (-3.0, 0.0, 3.0), floor)
    h.box(bx0, vx1, floor - 0.15, floor, -hz - 0.1, hz + 0.1, ABU, "Rumah_Lantai")
    h.box(bx0, bx1, floor, top, -hz, hz, BAMBU, "Rumah_Badan")                         # woven bamboo walls
    k.box(bx1, bx1 + 0.04, floor, floor + 0.85, -hz, hz, TEAL)                           # painted lower panel
    k.box(bx0 - 0.04, bx0, floor, floor + 0.85, -hz, hz, TEAL)
    for z in (-hz, hz):
        k.box(bx0, bx1, floor, floor + 0.85, z - 0.04 if z < 0 else z, z if z < 0 else z + 0.04, TEAL)
    windows(h, bx1 + 0.04, ((-2.3, -1.3), (1.3, 2.3)), 2.75, 3.5, shutters=False)
    k.box(bx1 + 0.04, bx1 + 0.08, floor, 3.6, -0.5, 0.5, KAYU)                         # door
    for x in (bx0, bx1):                                                               # corner posts
        for z in (-hz, hz):
            k.box(x - 0.09, x + 0.09, floor, top, z - 0.09, z + 0.09, TIANG)
    hip_roof(k, bx0 - 0.55, bx1 + 0.6, -hz - 0.55, hz + 0.55, top - 0.1, 5.75, 1.9, KARAT)
    k.box(-1.25, -0.75, 5.72, 5.82, -hz + 1.3, hz - 1.3, ZINC)                         # ridge cap
    # full-width veranda with its own skirt roof, bench, centre stair
    lean_to(k, bx1 + 0.1, vx1 + 0.35, -hz - 0.2, hz + 0.2, 3.85, floor + 1.95, KARAT)   # 1.95 m head room
    for z in (-hz + 0.1, -0.75, 0.75, hz - 0.1):
        h.box(vx1 - 0.12, vx1 + 0.02, floor, floor + 1.95, z - 0.07, z + 0.07, TIANG, "Rumah_Tiang")
    rails(h, vx1, vx1, -hz + 0.1, hz - 0.1, floor, gaps=((-0.6, 0.6),))
    k.box(bx1 + 0.25, bx1 + 0.7, floor + 0.42, floor + 0.48, -2.6, -0.9, KAYU)          # bench
    for z in (-2.5, -1.0):
        k.box(bx1 + 0.4, bx1 + 0.55, floor, floor + 0.42, z - 0.05, z + 0.05, KAYU)
    s = len(k.faces)
    for z in (1.5, 2.4):                                                               # potted plants
        k.cylinder(vx1 - 0.4, z, 0.18, floor, floor + 0.32, PALET, seg=6)
        h.col("Rumah_Pot", vx1 - 0.6, vx1 - 0.2, floor, floor + 0.32, z - 0.2, z + 0.2)
    pm.paint(k, s, 6)
    stair_x(h, vx1, floor, -0.55, 0.55, 5)
    laundry(h, -3.2, -1.0, hz + 0.45, 3.0, (4, 3, 12))
    h.lamp(bx1 + 0.08, 3.4, 0.85, 0.0, ground=floor + 0.02)
    return h


# ---------------------------------------------------------------- ground house A (gable, terrace)

def biasa_a():
    h = House()
    k = h.k
    plinth, bx0, bx1, hz, top = 0.35, -3.5, 2.0, 2.8, 3.25
    tx1 = 4.1
    h.box(bx0 - 0.15, bx1, STILT_Y, plinth, -hz - 0.15, hz + 0.15, SEMEN, "Rumah_Lantai")
    h.box(bx1, tx1, STILT_Y, plinth - 0.05, -hz - 0.15, hz + 0.15, SEMEN, "Rumah_Lantai")  # tiled terrace
    h.box(tx1, tx1 + 0.45, STILT_Y, 0.12, -1.0, 1.0, SEMEN, "Rumah_Tangga")              # front step
    h.box(bx0, bx1, plinth, top, -hz, hz, TEMBOK, "Rumah_Badan")
    k.box(bx1, bx1 + 0.04, plinth, plinth + 0.7, -hz, hz, TEAL)                         # painted dado
    k.box(bx1, bx1 + 0.04, top - 0.25, top, -hz, hz, TEAL)                               # top band
    windows(h, bx1 + 0.04, ((-2.2, -1.0), (1.0, 2.2)), 1.4, 2.5)
    k.box(bx1 + 0.04, bx1 + 0.08, plinth, 2.6, -0.5, 0.5, KAYU)                         # door
    k.box(bx1 + 0.04, bx1 + 0.09, 2.6, 2.75, -0.6, 0.6, TEAL)                           # door head
    for z in (-hz - 0.03, hz):
        k.box(-2.0, -0.6, 1.5, 2.4, z, z + 0.03, KACA)                                   # side windows
    gable_roof_x(k, bx0 - 0.5, bx1 + 0.55, -hz - 0.45, hz + 0.45, top - 0.1, 4.75, -0.75, KARAT)
    for z in (-hz, hz):
        pm.tri_prism_z(k, z - 0.02 if z < 0 else z, z if z < 0 else z + 0.02,
                       ((bx0, top - 0.02), (bx1, top - 0.02), (-0.75, 4.7)), TEMBOK)
    k.box(-0.9, -0.6, 4.72, 4.82, -hz - 0.5, hz + 0.5, ZINC)
    # terrace lean-to on two posts, potted plants, chair
    lean_to(k, bx1 + 0.05, tx1 + 0.35, -hz - 0.2, hz + 0.2, 3.05, 2.55, KARAT)
    for z in (-hz + 0.1, hz - 0.1):
        h.box(tx1 - 0.15, tx1, plinth - 0.05, 2.55, z - 0.08, z + 0.08, TEMBOK, "Rumah_Tiang")
    s = len(k.faces)
    for z in (-2.3, 2.3):
        k.cylinder(tx1 - 0.35, z, 0.2, plinth - 0.05, plinth + 0.3, PALET, seg=6)
        h.col("Rumah_Pot", tx1 - 0.57, tx1 - 0.13, plinth - 0.05, plinth + 0.3, z - 0.22, z + 0.22)
    pm.paint(k, s, 6)
    k.box(bx1 + 0.4, bx1 + 0.85, plinth + 0.38, plinth + 0.44, 1.2, 1.65, KAYU)          # chair
    k.box(bx1 + 0.4, bx1 + 0.46, plinth + 0.44, plinth + 0.9, 1.2, 1.65, KAYU)
    h.col("Rumah_Kursi", bx1 + 0.4, bx1 + 0.85, plinth, plinth + 0.9, 1.2, 1.65)
    laundry(h, bx0 + 0.3, bx0 + 2.6, -hz - 0.5, 2.3, (9, 3), poles=True)
    h.lamp(bx1 + 0.08, 2.45, 0.85, 0.0, ground=plinth)
    return h


# ---------------------------------------------------------------- ground house B (hipped, half wall)

def biasa_b():
    h = House()
    k = h.k
    plinth, bx0, bx1, hz, top = 0.3, -3.2, 1.8, 2.6, 3.1
    tx1 = 3.7
    h.box(bx0 - 0.1, tx1, STILT_Y, plinth, -hz - 0.1, hz + 0.1, SEMEN, "Rumah_Lantai")
    h.box(tx1, tx1 + 0.45, STILT_Y, 0.1, -0.8, 0.8, SEMEN, "Rumah_Tangga")
    h.box(bx0, bx1, plinth, top, -hz, hz, TEMBOK, "Rumah_Badan")
    k.box(bx1, bx1 + 0.04, plinth, top, -hz, hz, TEAL)                                  # painted facade
    windows(h, bx1 + 0.04, ((-2.0, -0.9),), 1.35, 2.4)
    k.box(bx1 + 0.04, bx1 + 0.08, plinth, 2.5, 0.2, 1.1, KAYU)                          # door (off centre)
    k.box(bx1 + 0.04, bx1 + 0.07, 2.62, 2.85, -0.5, 1.8, KACA)                          # transom vents
    hip_roof(k, bx0 - 0.5, tx1 + 0.3, -hz - 0.5, hz + 0.5, top - 0.1, 4.7, 1.6, KARAT)
    k.box(0.0, 0.5, 4.68, 4.78, -hz + 1.1, hz - 1.1, ZINC)
    # half-walled terrace under the same roof
    for z in (-hz + 0.1, hz - 0.1):
        h.box(tx1 - 0.2, tx1, plinth, top - 0.1, z - 0.1, z + 0.1, TEMBOK, "Rumah_Tiang")
    for z0, z1 in ((-hz + 0.1, -0.8), (0.8, hz - 0.1)):
        h.box(tx1 - 0.15, tx1, plinth, plinth + 0.8, z0, z1, TEMBOK, "Rumah_PagarDepan")
        k.box(tx1 - 0.2, tx1 + 0.05, plinth + 0.8, plinth + 0.88, z0, z1, TEAL)
    # side kitchen lean-to with a water drum
    h.box(bx0 + 0.4, bx0 + 2.6, STILT_Y, plinth + 2.2, -hz - 1.15, -hz, ABU, "Rumah_Badan")
    slab(k, [(bx0 + 0.25, plinth + 2.55, -hz + 0.02), (bx0 + 2.75, plinth + 2.55, -hz + 0.02),
             (bx0 + 2.75, plinth + 2.15, -hz - 1.35), (bx0 + 0.25, plinth + 2.15, -hz - 1.35)], 0.05, ZINC)
    s = len(k.faces)
    k.cylinder(tx1 - 0.6, hz + 0.45, 0.28, STILT_Y, plinth + 0.6, PALET, seg=8)
    pm.paint(k, s, 4)
    h.col("Rumah_Drum", tx1 - 0.9, tx1 - 0.3, STILT_Y, plinth + 0.6, hz + 0.15, hz + 0.75)   # solid (playtest 30 Nov)
    laundry(h, bx0 + 0.4, bx0 + 2.6, hz + 0.5, 2.2, (3, 12, 9), poles=True)
    h.lamp(bx1 + 0.08, 2.35, -0.3, 0.0, ground=plinth)
    return h


PIECES = {
    "SM_Env_RumahPanggung_B": panggung_b,
    "SM_Env_RumahPanggung_C": panggung_c,
    "SM_Env_RumahBiasa_A": biasa_a,
    "SM_Env_RumahBiasa_B": biasa_b,
}


def build():
    obs, data = [], {"houses": []}
    for name, fn in PIECES.items():
        h = fn()
        obs.append(h.k.build(name, MATERIALS))
        data["houses"].append({"mesh": name, "colliders": h.cols, "lamps": h.lamps})
    path = os.path.normpath(COLLIDER_JSON)
    with open(path, "w") as f:
        json.dump(data, f, indent=1)
    return obs


def stats(obs):
    tris = {ob.name: sum(len(p.vertices) - 2 for p in ob.data.polygons) for ob in obs}
    lo, hi = TRI_BUDGET
    ext = {}
    for ob in obs:
        xs = [v.co for v in ob.data.vertices]
        ext[ob.name] = [round(min(c.x for c in xs), 2), round(max(c.x for c in xs), 2), round(min(c.y for c in xs), 2), round(max(c.y for c in xs), 2)]
    return {"name": FBX_NAME, "tris": tris, "in_budget": all(lo <= t <= hi for t in tris.values()), "blender_xy_extent": ext}
