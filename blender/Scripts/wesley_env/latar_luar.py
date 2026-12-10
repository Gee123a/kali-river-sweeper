"""SM_Env_LatarLuar (Wesley 2026-12-09): what the player sees past the play boundary.

The 130 x 180 m map used to end in a flat empty field with a few box houses. This pack gives the
outside a story that fits a kampung on a polluted kali: upstream, behind Gunung Sampah, the textile
dye factory whose waste pipe runs into the river (the reason the water is brown); on both sides,
terraced sawah climbing the hills; on the horizon, hazy volcanoes; downstream, the small market town
where the river passes under a road bridge (mosque, BTS tower, a row of ruko, traffic on the bridge).
The tree wall and the continuing kampung are placed in Unity from the existing tree and house prefabs
(EnvLatarLuarBuilder), so only new shapes are modelled here.

One FBX, one object per piece; each piece is authored around its own pivot at ground level, front
facing -Z (towards the map once EnvLatarLuarBuilder turns it), in Unity metres.
    SM_Env_Latar_Pabrik       factory: sawtooth weaving hall, dye house, 2 striped chimneys, tanks, wall, billboard
    SM_Env_Latar_Asap         drifting smoke column for one chimney (transparent material)
    SM_Env_Latar_PipaLimbah   70 m waste pipe on piers, falling 3 m towards its outfall at +X
    SM_Env_Latar_Sawah_A/B    terraced paddy patch 40 x 30 m (A ripe, B flooded and newly planted + gubuk)
    SM_Env_Latar_GunungApi    volcano cone, ~1 km base, crater notch, erosion ridges (haze shader)
    SM_Env_Latar_Jembatan     72 m road bridge on two piers with parapets, lamps, name signs, 2 vehicles
    SM_Env_Latar_Jalan        10 m road slab (asphalt + centre dashes), laid end to end on the ground
    SM_Env_Latar_Masjid       mosque with green dome and minaret
    SM_Env_Latar_MenaraBTS    42 m red-white lattice phone tower
    SM_Env_Latar_Ruko_A/B     row of four 2-storey shophouses with signs
"""
import math
import random

from wesley_env.meshkit import MeshKit
from wesley_env.papan_mesh import board, flat, px, rect_uv
from wesley_env.vegetasi import frustum

FBX_NAME = "SM_Env_LatarLuar"
NAME = "SM_Env_LatarLuar"
TRI_BUDGET = (3000, 40000)

(BETON, SENG, SENG_KARAT, KACA, PITA_M, PITA_P, BESI_KARAT, BESI_GELAP, TEMBOK, TEMBOK_O, DINDING_B,
 PAPAN, TANAH, PADI, AIR, ASAP, GUNUNG, ASPAL, KUBAH, EMAS, SENG_B, SENG_M, BAMBU, ATAP) = range(24)
KAYU_PINTU = ATAP   # M_Env_KayuAbu: weathered wood (doors, counters, hut roof); EMAS is M_Env_AtapKuning (yellow)
MATERIALS = (
    ("M_Env_BetonPutih", (0.80, 0.79, 0.74, 1.0)),
    ("M_Env_SengGalvanis", (0.62, 0.64, 0.64, 1.0)),
    ("M_Env_SengKarat", (0.55, 0.34, 0.20, 1.0)),
    ("M_Env_Kaca", (0.25, 0.34, 0.38, 1.0)),
    ("M_Env_PitaMerah", (0.78, 0.12, 0.10, 1.0)),
    ("M_Env_PitaPutih", (0.94, 0.94, 0.92, 1.0)),
    ("M_Env_BesiKarat", (0.45, 0.28, 0.18, 1.0)),
    ("M_Env_BesiGelap", (0.16, 0.17, 0.18, 1.0)),
    ("M_Env_TembokPutih", (0.90, 0.88, 0.82, 1.0)),
    ("M_Env_TembokOranye", (0.86, 0.52, 0.24, 1.0)),
    ("M_Env_DindingBiru", (0.40, 0.58, 0.74, 1.0)),
    ("M_Env_PapanLatar", (0.20, 0.30, 0.50, 1.0)),
    ("M_Env_TanahBantaran", (0.36, 0.27, 0.18, 1.0)),
    ("M_Env_Padi", (0.36, 0.56, 0.16, 1.0)),
    ("M_Env_SawahAir", (0.30, 0.36, 0.30, 1.0)),
    ("M_Env_Asap", (0.62, 0.60, 0.58, 0.6)),
    ("M_Env_GunungApi", (0.38, 0.46, 0.50, 1.0)),
    ("M_Env_Aspal", (0.22, 0.22, 0.23, 1.0)),
    ("M_Env_KubahHijau", (0.10, 0.48, 0.30, 1.0)),
    ("M_Env_AtapKuning", (0.86, 0.66, 0.16, 1.0)),
    ("M_Env_SengBiru", (0.20, 0.42, 0.62, 1.0)),
    ("M_Env_SengMerah", (0.66, 0.18, 0.14, 1.0)),
    ("M_Env_Bambu", (0.66, 0.58, 0.34, 1.0)),
    ("M_Env_KayuAbu", (0.48, 0.42, 0.34, 1.0)),
)

# T_Env_PapanLatar rects (latar_papan.py)
UV_PABRIK = px(0, 0, 1024, 160)
UV_MASJID = px(0, 160, 512, 272)
UV_GEREJA = px(512, 160, 1024, 272)
UV_JEMBATAN = px(0, 272, 512, 384)
UV_VIHARA = px(512, 272, 1024, 384)
UV_EDGE = px(0, 944, 1024, 1024)
LAUNDRY, PERTAMINI = 8, 9                    # shop sign slots


def uv_shop(i):
    col, row = i % 2, i // 2
    return px(col * 512, 384 + row * 112, col * 512 + 512, 496 + row * 112)


# ---------------------------------------------------------------- shared shapes

def sphere(k, c, r, mat, seg=8, rings=5, sy=1.0, rng=None, jitter=0.0, top_only=False):
    """Low-poly UV sphere (or dome with top_only); optional jitter keeps smoke puffs lumpy."""
    cx, cy, cz = c
    r0 = 0 if not top_only else rings // 2
    pts = {}
    for i in range(r0, rings + 1):
        phi = math.pi * i / rings
        for j in range(seg):
            th = 2 * math.pi * j / seg
            rr = r * (1 + (rng.uniform(-jitter, jitter) if rng and 0 < i < rings else 0))
            pts[i, j] = (cx + rr * math.sin(phi) * math.cos(th), cy - rr * math.cos(phi) * sy, cz + rr * math.sin(phi) * math.sin(th))
    for i in range(r0, rings):
        for j in range(seg):
            j1 = (j + 1) % seg
            q = [pts[i, j], pts[i, j1], pts[i + 1, j1], pts[i + 1, j]]
            k._face(q, mat, [(j, i), (j1, i), (j1, i + 1), (j, i + 1)])
    if top_only:   # close the dome's rim so the solid stays watertight
        rim = [pts[r0, j] for j in range(seg)]
        k._face(rim, mat, [(p[0], p[2]) for p in rim])


def gable_roof(k, x0, x1, z0, z1, y0, ridge, mat, over=0.4):
    """Pitched roof, ridge along X, as two slabs plus gable triangles."""
    zc = (z0 + z1) * 0.5
    t = 0.12
    for za, zb in ((z0 - over, zc), (zc, z1 + over)):
        ya = y0 - (over / (zc - z0)) * (ridge - y0) if za < zc else ridge
        yb = ridge if za < zc else y0 - (over / (zc - z0)) * (ridge - y0)
        k.hexa([(x0 - over, ya, za), (x1 + over, ya, za), (x1 + over, yb, zb), (x0 - over, yb, zb),
                (x0 - over, ya + t, za), (x1 + over, ya + t, za), (x1 + over, yb + t, zb), (x0 - over, yb + t, zb)], mat)


def gable_fill(k, x0, x1, z0, z1, y0, ridge, mat):
    zc = (z0 + z1) * 0.5
    for x in (x0, x1 - 0.1):
        k._face([(x, y0, z0), (x, y0, z1), (x, ridge, zc)], mat, [(z0, y0), (z1, y0), (zc, ridge)])
        k._face([(x + 0.1, ridge, zc), (x + 0.1, y0, z1), (x + 0.1, y0, z0)], mat, [(zc, ridge), (z1, y0), (z0, y0)])


def striped_chimney(k, cx, cz, r0, r1, h, bands=4):
    """Tapered brick-white stack, red/white aviation bands on the top third."""
    split = h * 0.62
    frustum(k, (cx, 0, cz), r0, (cx, split, cz), r0 + (r1 - r0) * 0.62, BETON, seg=12, caps=True)
    step = (h - split) / bands
    for b in range(bands):
        y0, y1 = split + b * step, split + (b + 1) * step
        ra, rb = r0 + (r1 - r0) * y0 / h, r0 + (r1 - r0) * y1 / h
        frustum(k, (cx, y0, cz), ra, (cx, y1, cz), rb, PITA_M if b % 2 == 0 else PITA_P, seg=12, caps=True)
    frustum(k, (cx, h, cz), r1 * 1.12, (cx, h + 0.6, cz), r1 * 1.12, BESI_GELAP, seg=12, caps=True)   # soot-black lip


# ---------------------------------------------------------------- upstream: the factory

def pabrik():
    k = MeshKit(uv_tile=4.0)
    # weaving hall 48 x 26 m, 9 m walls, sawtooth roof (5 teeth, glazing faces -Z, north light)
    hx0, hx1, hz0, hz1, wall = -30.0, 18.0, -6.0, 20.0, 9.0
    k.box(hx0, hx1, 0, wall, hz0, hz1, BETON)
    k.box(hx0 - 0.05, hx1 + 0.05, 0, 1.2, hz0 - 0.05, hz1 + 0.05, SENG_KARAT)        # rust-stained skirting
    teeth = 5
    tw = (hz1 - hz0) / teeth
    for t in range(teeth):
        z0 = hz0 + t * tw
        k.box(hx0, hx1, wall, wall + 3.2, z0, z0 + 0.25, KACA)                          # north-light glazing
        k.hexa([(hx0, wall, z0 + 0.25), (hx1, wall, z0 + 0.25), (hx1, wall, z0 + tw), (hx0, wall, z0 + tw),
                (hx0, wall + 3.2, z0 + 0.25), (hx1, wall + 3.2, z0 + 0.25), (hx1, wall + 0.15, z0 + tw), (hx0, wall + 0.15, z0 + tw)],
               SENG if t % 2 else SENG_KARAT)
    for x in range(int(hx0) + 3, int(hx1) - 1, 6):                                     # tall factory windows on the front
        k.box(x, x + 2.6, 2.5, 7.0, hz0 - 0.08, hz0 + 0.1, KACA)
    k.box(-4, 2, 0, 5.2, hz0 - 0.12, hz0 + 0.1, SENG)                                   # loading door
    # dye house 18 x 14, gable seng karat, beside the hall towards the river (-X)
    k.box(-48, -32, 0, 7, 2, 16, TEMBOK)
    gable_roof(k, -48, -32, 2, 16, 7, 10.2, SENG_KARAT)
    gable_fill(k, -48, -32, 2, 16, 7, 10.2, TEMBOK)
    # chimneys behind the hall, red-white tops
    striped_chimney(k, -8, 26, 2.3, 1.5, 44)
    striped_chimney(k, 8, 28, 1.9, 1.2, 34)
    # dye tanks and a pipe rack feeding the dye house
    for i, (tx, tz) in enumerate(((-44, 24), (-36, 26), (-28, 25))):
        frustum(k, (tx, 0, tz), 3.6, (tx, 7.5, tz), 3.6, BESI_KARAT if i % 2 else BETON, seg=12, caps=True)
        frustum(k, (tx, 7.5, tz), 3.6, (tx, 9.0, tz), 1.0, BESI_KARAT if i % 2 else BETON, seg=12, caps=True)
    for x in (-44, -36, -28):
        k.beam((x, 6.0, 20.5), (x, 6.0, 16.5), 0.35, BESI_GELAP)
    k.beam((-48, 6.0, 20.5), (-26, 6.0, 20.5), 0.4, BESI_GELAP)
    # perimeter wall with a gate gap on the front
    wx0, wx1, wz0, wz1, wh = -54.0, 24.0, -14.0, 34.0, 2.4
    k.box(wx0, -8, 0, wh, wz0, wz0 + 0.3, BETON)
    k.box(2, wx1, 0, wh, wz0, wz0 + 0.3, BETON)
    k.box(wx0, wx1, 0, wh, wz1 - 0.3, wz1, BETON)
    k.box(wx0, wx0 + 0.3, 0, wh, wz0, wz1, BETON)
    k.box(wx1 - 0.3, wx1, 0, wh, wz0, wz1, BETON)
    for gx in (-8.6, 1.4):
        k.box(gx, gx + 0.6, 0, 3.4, wz0 - 0.1, wz0 + 0.5, BETON)                       # gate posts
    # rooftop billboard on the front edge of the hall, facing -Z
    for bx in (-20, -2):
        k.beam((bx, wall + 3.2, hz0 + 1), (bx, wall + 9.5, hz0 + 1), 0.25, BESI_GELAP)
    board(k, -26, 4, wall + 5.2, wall + 9.9, hz0 + 0.6, hz0 + 1.0, PAPAN, "-z", UV_PABRIK, UV_EDGE)
    return k


def asap():
    """Smoke column for the 44 m chimney: puffs grow and drift downwind (+X)."""
    k = MeshKit(uv_tile=4.0)
    rng = random.Random(7)
    x = y = 0.0
    r = 2.2
    for i in range(9):
        sphere(k, (x, y + r * 0.6, rng.uniform(-0.8, 0.8)), r, ASAP, seg=7, rings=5, sy=0.75, rng=rng, jitter=0.18)
        x += r * 0.85 + i * 0.6
        y += r * 0.9
        r *= 1.22
    return k


def pipa_limbah():
    """70 m waste pipe on piers: factory end at x = 0, outfall at x = 70 hanging over the bank."""
    k = MeshKit(uv_tile=2.0)
    length, drop, y0 = 70.0, 3.0, 1.6
    seg = 10
    for i in range(seg):
        xa, xb = length * i / seg, length * (i + 1) / seg
        ya, yb = y0 - drop * i / seg, y0 - drop * (i + 1) / seg
        frustum(k, (xa, ya, 0), 0.55, (xb, yb, 0), 0.55, BESI_KARAT, seg=8, caps=True)
        k.box(xa - 0.2, xa + 0.2, ya - 6, ya - 0.4, -0.5, 0.5, BETON)                  # pier (runs 6 m into the ground)
        frustum(k, (xa - 0.15, ya, 0), 0.68, (xa + 0.15, ya, 0), 0.68, BESI_GELAP, seg=8, caps=True)   # flange
    frustum(k, (length, y0 - drop, 0), 0.75, (length + 0.4, y0 - drop - 0.05, 0), 0.75, BESI_GELAP, seg=8, caps=True)
    return k


# ---------------------------------------------------------------- sides: sawah + volcano

def sawah(ripe=True, gubuk=False, seed=3):
    """Paddy patch 40 (x) x 30 (z): terraces step down 0.9 m each towards -X; skirt 4 m deep for slopes."""
    k = MeshKit(uv_tile=4.0)
    rng = random.Random(seed)
    n = 3 if ripe else 2
    w = 40.0 / n
    top = 0.0
    for t in range(n):
        x0, x1 = 20 - (t + 1) * w, 20 - t * w
        y = top - t * 0.9
        k.box(x0, x1, y - 5.0, y - 0.15, -15, 15, TANAH)                               # the terrace body
        mat = PADI if (ripe or rng.random() < 0.35) else AIR
        k.box(x0 + 0.5, x1 - 0.5, y - 0.2, y - 0.1, -14.5, 14.5, mat)                   # field surface
        for xx in (x0, x1 - 0.5):                                                       # pematang (bunds) around it
            k.box(xx, xx + 0.5, y - 0.2, y + 0.12, -15, 15, TANAH)
        for zz in (-15, 14.5):
            k.box(x0, x1, y - 0.2, y + 0.12, zz, zz + 0.5, TANAH)
        k.box(x0 + 0.5, x1 - 0.5, y - 0.2, y + 0.1, -0.3, 0.3, TANAH)                  # middle bund
    if gubuk:   # bamboo field hut on stilts with a thatch roof
        gx, gz, gy = 14.0, -8.0, 0.1
        for dx in (-1.2, 1.2):
            for dz in (-1.0, 1.0):
                k.beam((gx + dx, gy - 0.2, gz + dz), (gx + dx, gy + 2.4, gz + dz), 0.08, BAMBU)
        k.box(gx - 1.4, gx + 1.4, gy + 0.8, gy + 0.95, gz - 1.2, gz + 1.2, BAMBU)
        gable_roof(k, gx - 1.4, gx + 1.4, gz - 1.2, gz + 1.2, gy + 2.4, gy + 3.5, ATAP, over=0.5)
    return k


def gunung_api(seed=17):
    """Volcano for the haze shader: concave cone, base radius 1, height 1 (scaled in Unity),
    crater notch, radial erosion ridges, lumpy shoulder. ~1.2 k tris."""
    k = MeshKit(uv_tile=1.0)
    rng = random.Random(seed)
    seg, rings = 40, 10
    ph = [rng.uniform(0, 6.3) for _ in range(4)]
    ring_pts = []
    for i in range(rings + 1):
        t = i / rings                                     # 0 at the base, 1 at the crater rim
        rows = []
        for j in range(seg):
            th = 2 * math.pi * j / seg
            ridge = 0.035 * math.sin(th * 13 + ph[0]) + 0.02 * math.sin(th * 7 + ph[1])
            lobe = 0.12 * math.sin(th * 2 + ph[2]) + 0.06 * math.sin(th * 3 + ph[3])
            rad = ((1 - t) ** 1.3 * 0.94 + (1 - t) * 0.06) * (1 + lobe * (1 - t)) * (1 + ridge * (0.3 + t)) + 0.05
            h = t * (1 - (0.05 if abs(math.sin(th * 0.5 + ph[1])) > 0.96 else 0) * t)   # crater notch
            rows.append((rad * math.cos(th), h, rad * math.sin(th)))
        ring_pts.append(rows)
    for i in range(rings):
        for j in range(seg):
            j1 = (j + 1) % seg
            k._face([ring_pts[i][j], ring_pts[i][j1], ring_pts[i + 1][j1], ring_pts[i + 1][j]], GUNUNG, [(j, i), (j1, i), (j1, i + 1), (j, i + 1)])
    crater = [(p[0], p[1] - 0.05, p[2]) for p in ring_pts[-1]]
    for j in range(seg):
        j1 = (j + 1) % seg
        k._face([ring_pts[-1][j], ring_pts[-1][j1], crater[j1], crater[j]], GUNUNG, [(j, 0), (j1, 0), (j1, 1), (j, 1)])
    for ring, up in ((crater, True), (ring_pts[0], False)):     # fans, not 40-gons (Unity drops wavy n-gons)
        c = (sum(p[0] for p in ring) / seg, sum(p[1] for p in ring) / seg, sum(p[2] for p in ring) / seg)
        for j in range(seg):
            a_, b_ = ring[j], ring[(j + 1) % seg]
            tri = [c, b_, a_] if up else [c, a_, b_]
            k._face(tri, GUNUNG, [(p[0], p[2]) for p in tri])
    return k


# ---------------------------------------------------------------- downstream: the town

def vehicle(k, cx, cz, kind):
    """Angkot (blue minibus) or bak truck, length along X, on a deck at y = 0."""
    if kind == "angkot":
        L, Wd, H, body = 4.4, 1.7, 1.9, SENG_B
    else:
        L, Wd, H, body = 6.2, 2.1, 2.6, SENG_M
    x0, x1, z0, z1 = cx - L / 2, cx + L / 2, cz - Wd / 2, cz + Wd / 2
    for wx in (x0 + 0.8, x1 - 0.9):
        for wz in (z0 + 0.05, z1 - 0.05):
            frustum(k, (wx, 0.38, wz - 0.12), 0.38, (wx, 0.38, wz + 0.12), 0.38, BESI_GELAP, seg=8, caps=True)
    if kind == "angkot":
        k.box(x0, x1, 0.4, H, z0, z1, body)
        k.box(x0 + 0.3, x1 - 0.2, 1.2, H - 0.25, z0 - 0.03, z1 + 0.03, KACA)
        k.box(x0, x1, H, H + 0.12, z0 + 0.2, z1 - 0.2, PITA_P)
    else:
        k.box(x1 - 1.8, x1, 0.4, H, z0, z1, body)                                        # cab
        k.box(x1 - 1.6, x1 + 0.02, 1.5, H - 0.3, z0 + 0.15, z1 - 0.15, KACA)
        k.box(x0, x1 - 1.9, 0.4, 0.8, z0, z1, BESI_GELAP)                                # chassis
        k.box(x0, x1 - 1.9, 0.8, 2.2, z0, z0 + 0.12, ATAP)                               # bak sides, wood-yellow
        k.box(x0, x1 - 1.9, 0.8, 2.2, z1 - 0.12, z1, ATAP)
        k.box(x0, x0 + 0.12, 0.8, 2.2, z0, z1, ATAP)
        k.box(x0 + 0.3, x1 - 2.2, 0.8, 1.9, z0 + 0.3, z1 - 0.3, TANAH)                  # load of sand


def jembatan():
    """72 m road bridge along X over the river, deck top at y = 0 (placed ~5.5 m above the water)."""
    k = MeshKit(uv_tile=4.0)
    L, hw = 36.0, 4.5
    k.box(-L, L, -1.3, -0.25, -hw - 0.6, hw + 0.6, BETON)                              # deck girder
    k.box(-L, L, -0.25, 0.0, -hw, hw, ASPAL)                                           # road surface
    for x in range(-34, 35, 6):
        k.box(x, x + 3, 0.0, 0.02, -0.08, 0.08, PITA_P)                                # centre dashes
    for side in (-1, 1):                                                               # parapets with rail posts
        z0 = side * hw
        za, zb = (z0, z0 + 0.6 * side) if side > 0 else (z0 - 0.6, z0)
        k.box(-L, L, -0.25, 0.6, min(za, zb), max(za, zb), BETON)
        k.box(-L, L, 1.05, 1.2, min(za, zb) + 0.15, max(za, zb) - 0.15, BESI_GELAP)
        for x in range(-34, 35, 4):
            k.box(x, x + 0.2, 0.6, 1.1, min(za, zb) + 0.2, max(za, zb) - 0.2, BESI_GELAP)
        for x in (-24, 0, 24):                                                         # street lamps
            zz = (za + zb) / 2
            k.beam((x, 0.6, zz), (x, 7.0, zz), 0.1, BESI_GELAP)
            k.beam((x, 7.0, zz), (x, 7.0, zz - side * 1.4), 0.08, BESI_GELAP)
            k.box(x - 0.3, x + 0.3, 6.7, 6.95, zz - side * 1.4 - 0.25, zz - side * 1.4 + 0.25, PITA_P)
    for x in (-12.0, 12.0):                                                            # piers into the riverbed
        k.stadium(x, 0, 1.1, 3.4, -14, -1.3, BETON)
        k.box(x - 1.4, x + 1.4, -1.8, -1.3, -hw - 0.4, hw + 0.4, BETON)
    for x in (-L, L - 1.2):                                                            # abutments
        k.box(x, x + 1.2, -9, -0.25, -hw - 0.6, hw + 0.6, BETON)
    # name signs on both ends, green road-sign boards on two posts, facing -Z (the map)
    for sx in (-30.0, 22.0):
        for p in (sx + 0.6, sx + 7.4):
            k.beam((p, 0.6, -hw - 0.9), (p, 4.6, -hw - 0.9), 0.08, BESI_GELAP)
        board(k, sx, sx + 8, 3.0, 4.75, -hw - 1.05, -hw - 0.85, PAPAN, "-z", UV_JEMBATAN, UV_EDGE)
    vehicle(k, -10, -2.2, "angkot")
    vehicle(k, 14, 2.2, "truk")
    return k


def jalan():
    """10 m x 7 m asphalt slab, 0.8 m thick so it can sit on uneven ground, along X."""
    k = MeshKit(uv_tile=4.0)
    k.box(-5.05, 5.05, -0.8, 0.0, -3.5, 3.5, ASPAL)
    k.box(-5.05, 5.05, -0.8, -0.05, -4.3, -3.5, TANAH)                                 # dirt shoulders
    k.box(-5.05, 5.05, -0.8, -0.05, 3.5, 4.3, TANAH)
    for x in (-4.0, 1.0):
        k.box(x, x + 3, 0.0, 0.02, -0.08, 0.08, PITA_P)
    return k


def masjid():
    """Village mosque, 16 x 16 m prayer hall with a green dome, porch on -Z, minaret at the corner."""
    k = MeshKit(uv_tile=3.0)
    k.box(-9, 9, 0, 0.8, -12, 9, BETON)                                               # raised floor + porch
    k.box(-8, 8, 0.8, 6.0, -6, 8, TEMBOK)
    for x in (-6, -2, 2, 6):                                                           # arched-window slots
        k.box(x - 0.7, x + 0.7, 2.0, 5.0, -6.06, -5.9, KACA)
    k.box(-8.5, 8.5, 6.0, 6.6, -6.5, 8.5, BETON)                                       # parapet
    for x in (-8, -4, 0, 4, 8):                                                        # porch columns + roof
        k.box(x - 0.3, x + 0.3, 0.8, 4.6, -11.5, -10.9, TEMBOK)
    k.box(-8.6, 8.6, 4.6, 5.1, -12, -6, SENG_B)
    frustum(k, (0, 6.6, 1), 5.2, (0, 8.0, 1), 5.2, TEMBOK, seg=16, caps=True)          # drum
    sphere(k, (0, 8.0, 1), 5.4, KUBAH, seg=16, rings=8, sy=1.05, top_only=True)
    frustum(k, (0, 13.6, 1), 0.12, (0, 15.2, 1), 0.12, EMAS, seg=6, caps=True)         # finial
    sphere(k, (0, 14.4, 1), 0.45, EMAS, seg=8, rings=4)
    for sx in (-6.5, 6.5):                                                             # small corner domes
        for sz in (-4.5, 6.5):
            frustum(k, (sx, 6.6, sz), 0.9, (sx, 7.4, sz), 0.9, TEMBOK, seg=8, caps=True)
            sphere(k, (sx, 7.4, sz), 1.0, KUBAH, seg=8, rings=6, top_only=True)
    mx, mz = 11.5, -9.5                                                                 # minaret
    frustum(k, (mx, 0, mz), 1.5, (mx, 16, mz), 1.2, TEMBOK, seg=8, caps=True)
    frustum(k, (mx, 16, mz), 2.0, (mx, 16.6, mz), 2.0, BETON, seg=8, caps=True)        # balcony
    frustum(k, (mx, 16.6, mz), 1.0, (mx, 19.4, mz), 0.9, TEMBOK, seg=8, caps=True)
    sphere(k, (mx, 19.4, mz), 1.1, KUBAH, seg=8, rings=6, top_only=True)
    frustum(k, (mx, 20.4, mz), 0.08, (mx, 21.6, mz), 0.08, EMAS, seg=6, caps=True)
    board(k, -4.6, 4.6, 5.1, 7.1, -12.2, -12.0, PAPAN, "-z", UV_MASJID, UV_EDGE)    # name board over the porch
    return k


def menara_bts():
    """42 m lattice tower, 4 legs tapering from 6 m to 1.6 m, red/white sections, antenna panels."""
    k = MeshKit(uv_tile=2.0)
    H, b0, b1, sections = 42.0, 3.0, 0.8, 7
    def half(y):
        return b0 + (b1 - b0) * y / H
    for s in range(sections):
        y0, y1 = H * s / sections, H * (s + 1) / sections
        mat = PITA_M if s % 2 else PITA_P
        h0, h1 = half(y0), half(y1)
        corners0 = [(-h0, y0, -h0), (h0, y0, -h0), (h0, y0, h0), (-h0, y0, h0)]
        corners1 = [(-h1, y1, -h1), (h1, y1, -h1), (h1, y1, h1), (-h1, y1, h1)]
        for c in range(4):
            k.beam(corners0[c], corners1[c], 0.14, mat)                                  # legs
            k.beam(corners0[c], corners1[(c + 1) % 4], 0.06, mat)                        # X bracing
            k.beam(corners0[(c + 1) % 4], corners1[c], 0.06, mat)
            k.beam(corners1[c], corners1[(c + 1) % 4], 0.07, mat)                        # ring
    for c in range(3):                                                                 # antenna panels near the top
        a = 2 * math.pi * c / 3
        x, z = math.cos(a) * 1.3, math.sin(a) * 1.3
        k.box_yaw(x, z, 0.15, 0.4, -math.degrees(a), H - 5, H - 2.4, PITA_P)
    k.beam((0, H, 0), (0, H + 4, 0), 0.07, BESI_GELAP)                                 # lightning rod
    k.box(-4.5, -1.5, 0, 2.6, -6, -3, BETON)                                           # equipment hut
    k.box(-4.7, -1.3, 2.6, 2.8, -6.2, -2.8, SENG)
    return k


def ruko(first_sign, seed):
    """Four 5 m shophouse units in a row along X, 2 storeys, fronts on -Z with shutters, awnings and signs."""
    k = MeshKit(uv_tile=3.0)
    rng = random.Random(seed)
    walls = [TEMBOK, TEMBOK_O, DINDING_B, TEMBOK]
    for u in range(4):
        x0 = -10.0 + u * 5.0
        x1 = x0 + 5.0
        wm = walls[(u + seed) % 4]
        h = 7.6 + rng.choice([0.0, 0.0, 0.8])
        k.box(x0, x1, 0, h, 0, 12, wm)
        k.box(x0 + 0.3, x1 - 0.3, 0.1, 3.0, -0.08, 0.05, SENG)                          # rolling shutter
        k.box(x0 + 0.8, x1 - 0.8, 4.4, 6.4, -0.08, 0.05, KACA)                          # upper window
        k.box(x0, x1, 3.2, 3.35, -1.8, 0.0, SENG_B if u % 2 else SENG_M)               # awning
        board(k, x0 + 0.2, x1 - 0.2, 3.4, 4.41, -0.32, -0.08, PAPAN, "-z", uv_shop(first_sign + u), UV_EDGE)
        k.box(x0 - 0.02, x1 + 0.02, h, h + 0.5, -0.1, 12.1, BETON)                      # parapet
    return k


def gereja():
    """Village church: 10 x 20 m nave with a steep roof, bell tower on the -Z front with a spire and cross."""
    k = MeshKit(uv_tile=3.0)
    k.box(-6, 6, 0, 0.6, -4, 20, BETON)
    k.box(-5, 5, 0.6, 6.5, 0, 19, TEMBOK)
    for z in (3, 7, 11, 15):                                                           # tall side windows
        for x in (-5.06, 4.9):
            k.box(x, x + 0.16, 2.2, 5.4, z, z + 1.2, KACA)
    # roof ridge along Z: build along X with gable_roof on a rotated frame is awkward, so slabs by hand
    for side in (-1, 1):
        k.hexa([(side * 5.6, 6.2, -0.5), (0, 11.0, -0.5), (0, 11.0, 19.5), (side * 5.6, 6.2, 19.5),
                (side * 5.6, 6.35, -0.5), (0, 11.15, -0.5), (0, 11.15, 19.5), (side * 5.6, 6.35, 19.5)], SENG_M)
    for z in (0.0, 18.9):
        k._face([(-5, 6.5, z), (5, 6.5, z), (0, 10.9, z)], TEMBOK, [(-5, 6.5), (5, 6.5), (0, 10.9)])
        k._face([(0, 10.9, z + 0.1), (5, 6.5, z + 0.1), (-5, 6.5, z + 0.1)], TEMBOK, [(0, 10.9), (5, 6.5), (-5, 6.5)])
    k.box(-2.2, 2.2, 0, 13, -4, 0.2, TEMBOK)                                            # bell tower
    k.box(-1.0, 1.0, 0.6, 3.6, -4.08, -3.9, KAYU_PINTU)                                # door
    k.box(-0.8, 0.8, 9.5, 11.8, -4.08, -3.9, BESI_GELAP)                               # belfry opening
    k.hexa([(-2.4, 13, -4.2), (2.4, 13, -4.2), (2.4, 13, 0.4), (-2.4, 13, 0.4),
            (-0.05, 19, -1.95), (0.05, 19, -1.95), (0.05, 19, -1.85), (-0.05, 19, -1.85)], SENG_M)   # spire
    k.box(-0.1, 0.1, 19, 21.4, -2.0, -1.8, PITA_P)                                     # cross
    k.box(-0.7, 0.7, 20.4, 20.6, -2.0, -1.8, PITA_P)
    board(k, -2.4, 2.4, 3.9, 4.95, -4.22, -4.02, PAPAN, "-z", UV_GEREJA, UV_EDGE)
    return k


def vihara():
    """Small vihara: red-pillared hall on a plinth, two-tier red roof with gold ridges, gate in front.
    Ornament stays architectural (ridges, upturned eaves, lanterns), no emblems."""
    k = MeshKit(uv_tile=3.0)
    k.box(-8, 8, 0, 1.0, -10, 9, BETON)                                                # plinth + forecourt
    k.box(-2, 2, 1.0, 1.2, -10.5, -8, BETON)
    k.box(-6, 6, 1.0, 6.0, -3, 7, EMAS)                                               # yellow walls
    k.box(-2.0, 2.0, 1.0, 4.6, -3.08, -2.9, SENG_M)                                    # red doors
    for x in (-5.5, -2.8, 2.8, 5.5):                                                   # porch pillars
        frustum(k, (x, 1.0, -5.2), 0.3, (x, 6.0, -5.2), 0.3, PITA_M, seg=8, caps=True)
    def tier(y0, hx, hz, rise, z_c):
        for side in (-1, 1):                                                           # slopes fall to +-Z
            za, zb = z_c + side * hz, z_c
            k.hexa([(-hx, y0, za), (hx, y0, za), (hx, y0 + rise, zb), (-hx, y0 + rise, zb),
                    (-hx, y0 + 0.2, za), (hx, y0 + 0.2, za), (hx, y0 + rise + 0.2, zb), (-hx, y0 + rise + 0.2, zb)], SENG_M)
        k.box(-hx - 0.3, hx + 0.3, y0 + rise + 0.1, y0 + rise + 0.45, z_c - 0.2, z_c + 0.2, EMAS)   # gold ridge
        for x in (-hx - 0.3, hx + 0.1):                                                # upturned ridge ends
            k.box(x, x + 0.2, y0 + rise + 0.1, y0 + rise + 1.0, z_c - 0.2, z_c + 0.2, EMAS)
    k.box(-6.5, 6.5, 6.0, 6.3, -5.8, 7.6, PITA_M)                                      # eave beam
    tier(6.3, 7.4, 7.2, 2.0, 1.0)
    k.box(-4, 4, 8.3, 10.0, -2, 4, EMAS)
    tier(10.0, 5.0, 4.4, 1.8, 1.0)
    for x in (-4.0, 4.0):                                                              # gate (gapura) posts + beam
        k.box(x - 0.4, x + 0.4, 1.0, 5.8, -9.6, -8.8, PITA_M)
    k.box(-4.8, 4.8, 5.8, 6.4, -9.8, -8.6, SENG_M)
    k.box(-5.2, 5.2, 6.4, 6.6, -9.9, -8.5, EMAS)
    for x in (-3.0, 3.0):                                                              # hanging red lanterns
        sphere(k, (x, 5.0, -5.2), 0.35, PITA_M, seg=8, rings=4, sy=1.2)
    board(k, -3.2, 3.2, 6.6, 8.0, -9.95, -9.75, PAPAN, "-z", UV_VIHARA, UV_EDGE)       # name board on the gate
    return k


def laundry():
    """Laundry kiloan: one-storey shop, wide glass front, sign, and a jemuran of drying clothes beside it."""
    k = MeshKit(uv_tile=3.0)
    rng = random.Random(9)
    k.box(-4, 4, 0, 4.2, 0, 9, DINDING_B)
    k.box(-3.4, 3.4, 0.3, 3.0, -0.08, 0.05, KACA)
    k.box(-4.2, 4.2, 3.1, 3.25, -1.4, 0.0, SENG)
    board(k, -3.0, 3.0, 3.35, 4.66, -0.3, -0.08, PAPAN, "-z", uv_shop(LAUNDRY), UV_EDGE)
    gable_roof(k, -4, 4, 0, 9, 4.2, 6.0, SENG_B)
    gable_fill(k, -4, 4, 0, 9, 4.2, 6.0, DINDING_B)
    for x in (5.0, 11.0):                                                              # jemuran poles + line
        k.beam((x, 0, 2.0), (x, 2.3, 2.0), 0.06, BAMBU)
    k.beam((5.0, 2.2, 2.0), (11.0, 2.2, 2.0), 0.02, BESI_GELAP)
    cloth = [PITA_M, PITA_P, SENG_B, ATAP, KUBAH, TEMBOK_O]
    x = 5.4
    while x < 10.4:
        w = rng.uniform(0.5, 0.9)
        k.box(x, x + w, 2.2 - rng.uniform(0.6, 1.0), 2.2, 1.98, 2.02, cloth[rng.randrange(len(cloth))])
        x += w + 0.15
    return k


def pertamini():
    """Roadside Pertamini: two red fuel dispensers with glass measuring tubes, counter, seng canopy, sign."""
    k = MeshKit(uv_tile=2.0)
    k.box(-2.6, 2.6, 0, 0.15, -1.6, 1.6, BETON)
    for x in (-1.2, 1.2):
        k.box(x - 0.4, x + 0.4, 0.15, 1.5, -0.35, 0.35, PITA_M)                        # cabinet
        k.box(x - 0.3, x + 0.3, 1.5, 2.3, -0.25, 0.25, KACA)                           # measuring tube
        k.box(x - 0.35, x + 0.35, 2.3, 2.45, -0.3, 0.3, PITA_M)
        k.beam((x + 0.4, 1.1, 0), (x + 0.7, 0.5, -0.4), 0.04, BESI_GELAP)              # hose
    k.box(-2.4, -1.8, 0.15, 1.0, 0.6, 1.4, KAYU_PINTU)                                 # bottle counter
    for x in (-2.5, 2.3):
        k.beam((x, 0.15, 1.4), (x, 2.9, 1.4), 0.06, BESI_GELAP)
        k.beam((x, 0.15, -1.4), (x, 2.9, -1.4), 0.06, BESI_GELAP)
    k.box(-2.8, 2.8, 2.9, 3.0, -1.8, 1.8, SENG_M)
    board(k, -2.3, 2.3, 3.0, 4.0, -1.85, -1.65, PAPAN, "-z", uv_shop(PERTAMINI), UV_EDGE)
    return k


# ---------------------------------------------------------------- build

PIECES = {
    "SM_Env_Latar_Pabrik": pabrik,
    "SM_Env_Latar_Asap": asap,
    "SM_Env_Latar_PipaLimbah": pipa_limbah,
    "SM_Env_Latar_Sawah_A": lambda: sawah(True, False, 3),
    "SM_Env_Latar_Sawah_B": lambda: sawah(False, True, 5),
    "SM_Env_Latar_GunungApi": gunung_api,
    "SM_Env_Latar_Jembatan": jembatan,
    "SM_Env_Latar_Jalan": jalan,
    "SM_Env_Latar_Masjid": masjid,
    "SM_Env_Latar_MenaraBTS": menara_bts,
    "SM_Env_Latar_Ruko_A": lambda: ruko(0, 1),
    "SM_Env_Latar_Ruko_B": lambda: ruko(4, 2),
    "SM_Env_Latar_Gereja": gereja,
    "SM_Env_Latar_Vihara": vihara,
    "SM_Env_Latar_Laundry": laundry,
    "SM_Env_Latar_Pertamini": pertamini,
}


def build():
    obs = []
    for name, fn in PIECES.items():
        obs.append(fn().build(name, MATERIALS))
    return obs


def stats(obs):
    out = {}
    for ob in obs:
        me = ob.data
        out[ob.name] = sum(len(p.vertices) - 2 for p in me.polygons)
    total = sum(out.values())
    lo, hi = TRI_BUDGET
    return {"name": NAME, "tris": out, "total": total, "in_budget": lo <= total <= hi}
