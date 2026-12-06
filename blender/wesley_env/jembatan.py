"""SM_Env_JembatanUtama (Wesley) - low-poly wooden rope bridge, 1,200-2,200 tris.

Style from Wesley's references (stylised low-poly game bridges): jittered wooden deck
planks, chunky square timber posts with stepped caps and rope wraps, sagging rope hand
rails with vertical hangers, and guy ropes to wooden stakes on the banks. Colours follow
docs/DESIGN.md "Split River Bamboo & Weathered Teak" (weathered, not saturated orange).

Contract (MapJsonImporter / RiverMath): node "Jembatan Utama" map (551, 740) -> Unity
(3.875, 0, 2.5), rot 0, groundY 0, concave MeshCollider. Same footprint as Ivan's
greybox: walking deck top ~3.8 m (>= 3.6 boat clearance) over a 28.75 m span, 8.5 m
plank ramps down to the +1.40 banks. Timber pile bents stand at +-7.2 m, so the centre
14.4 m (>= 12 m) stays free for boats.

Drawbridge: the centre span between the piers is two leaves, Jembatan_Daun_Barat (hinge
x = -PIER_X) and Jembatan_Daun_Timur (hinge x = +PIER_X). Each leaf is a child object of the
fixed bridge whose origin is its hinge on the deck underside, so KaliDrawbridge rotates it about
its pivot.
Closed, the leaves meet at x = 0 and the bridge looks as before. The fixed deck stops
DECK_GAP short of each pier so a raised leaf's free end clears it. Nothing fixed sits over
the opening: the middle rope span is gone and each leaf carries its own rope rail.
"""
import math
import random

from wesley_env import papan_mesh as pm
from wesley_env.meshkit import MeshKit
from wesley_env.terrain import unity_to_blender

NAME = "SM_Env_JembatanUtama"
LEAF_BARAT, LEAF_TIMUR = "Jembatan_Daun_Barat", "Jembatan_Daun_Timur"
TRI_BUDGET = (1200, 2600)

WOOD, WOOD_DARK, POST, ROPE, PAPAN = range(5)
MATERIALS = (
    ("M_Env_KayuPapan", (0.55, 0.40, 0.27, 1.0)),
    ("M_Env_KayuPapanGelap", (0.42, 0.30, 0.20, 1.0)),
    ("M_Env_KayuTiang", (0.46, 0.31, 0.20, 1.0)),
    ("M_Env_Tali", (0.72, 0.60, 0.42, 1.0)),
    ("M_Env_PapanUmum", (0.45, 0.31, 0.19, 1.0)),
)
UV_NAME = pm.px(0, 176, 1024, 336)      # "JEMBATAN UTAMA" board in T_Env_PapanUmum (papan.py)
UV_EDGE = pm.px(800, 800, 1000, 1000)

BANK_Y, BED_Y = 1.40, -2.0
DECK_TOP = 3.8
PLANK_T = 0.14
HALF_SPAN, HALF_W = 14.375, 1.9        # walking deck 3.8 m wide
RAMP_LEN = 8.5
GATE_POST_H = 5.2       # tall "JEMBATAN UTAMA" gapura posts (Wesley 2026-11-30: raise the gapura, not the deck)
GATE_W = 1.3            # gapura posts/caps 30% thicker so the taller gate keeps its proportions
PIER_X = 7.2
TRUSS_END_X, TRUSS_BOT_Y = 10.6, 1.4      # truss from the pier to the bank edge, bottom chord at bank height
PLANK_W = 0.9
HINGE_Y = DECK_TOP - PLANK_T            # hinge line = deck underside
DECK_GAP = 0.2                          # fixed deck stops this far short of a pier; raised leaf tips clear it
RAIL_H = 1.15


def _plank_row(k, rng, x0, x1, y0, y1, n):
    """n planks from (x0, y0) to (x1, y1) along X, each spanning the deck width (Z)."""
    for i in range(n):
        t0, t1 = (i + 0.06) / n, (i + 0.94) / n
        xa, xb = x0 + (x1 - x0) * t0, x0 + (x1 - x0) * t1
        ya, yb = y0 + (y1 - y0) * t0, y0 + (y1 - y0) * t1
        dz = rng.uniform(-0.12, 0.12)
        dy = rng.uniform(-0.03, 0.03)
        hw = HALF_W + rng.uniform(-0.08, 0.08)
        mat = WOOD if rng.random() < 0.6 else WOOD_DARK
        top_a, top_b = ya + dy, yb - dy
        k.hexa([(xa, top_a - PLANK_T, -hw + dz), (xb, top_b - PLANK_T, -hw + dz),
                (xb, top_b - PLANK_T, hw + dz), (xa, top_a - PLANK_T, hw + dz),
                (xa, top_a, -hw + dz), (xb, top_b, -hw + dz), (xb, top_b, hw + dz), (xa, top_a, hw + dz)], mat)


def _bent(k, x, top, bottom):
    """Timber pile bent: two square piles + cap beam under the deck stringers."""
    for z in (-HALF_W + 0.35, HALF_W - 0.35):
        k.box(x - 0.18, x + 0.18, bottom, top, z - 0.18, z + 0.18, POST)
    k.box(x - 0.22, x + 0.22, top, top + 0.25, -HALF_W - 0.15, HALF_W + 0.15, POST)


def _big_post(k, x, z, base, height, fancy=True, w=1.0):
    a, c, t, r = 0.3 * w, 0.38 * w, 0.22 * w, 0.34 * w
    k.box(x - a, x + a, base, base + height, z - a, z + a, POST)
    top = base + height
    k.box(x - c, x + c, top, top + 0.18 * w, z - c, z + c, POST)                # cap
    if fancy:
        k.box(x - t, x + t, top + 0.18 * w, top + 0.42 * w, z - t, z + t, POST)   # stepped topper
        k.box(x - r, x + r, base + 1.98, base + 2.2, z - r, z + r, ROPE)            # rope wrap where the rail rope ties on


def _rope_span(k, p0, p1, sag, segs, half=0.075):
    pts = []
    for i in range(segs + 1):
        t = i / segs
        pts.append((p0[0] + (p1[0] - p0[0]) * t,
                    p0[1] + (p1[1] - p0[1]) * t - sag * 4 * t * (1 - t),
                    p0[2] + (p1[2] - p0[2]) * t))
    for a, b in zip(pts, pts[1:]):
        k.beam(a, b, half, ROPE)
    return pts


def _pivot(k, origin):
    """Shift k's vertices so `origin` becomes the object origin (the hinge)."""
    ox, oy, oz = origin
    k.verts = [(x - ox, y - oy, z - oz) for x, y, z in k.verts]


def build():
    """Returns [fixed object, leaf west, leaf east]. The fixed object is at the origin; the
    leaves sit at their hinges (object location), so the FBX keeps each leaf's pivot."""
    rng = random.Random(740)
    k = MeshKit(uv_tile=1.5)
    hinges = ((-PIER_X, LEAF_BARAT), (PIER_X, LEAF_TIMUR))
    leaves = {name: MeshKit(uv_tile=1.5) for _, name in hinges}
    west, east = leaves[LEAF_BARAT], leaves[LEAF_TIMUR]
    end = PIER_X + DECK_GAP

    # ---- fixed deck: end spans outside the piers, ramps ----
    for s in (-1, 1):
        x0, x1 = sorted((s * end, s * HALF_SPAN))
        _plank_row(k, rng, x0, x1, DECK_TOP, DECK_TOP, int(round((HALF_SPAN - end) / PLANK_W)))
        _plank_row(k, rng, s * HALF_SPAN, s * (HALF_SPAN + RAMP_LEN), DECK_TOP, BANK_Y, int(round(RAMP_LEN / PLANK_W)))

    # ---- leaf planks: hinge to x = 0 ----
    n_leaf = int(round(PIER_X / PLANK_W))
    _plank_row(west, rng, -PIER_X, 0.0, DECK_TOP, DECK_TOP, n_leaf)
    _plank_row(east, rng, 0.0, PIER_X, DECK_TOP, DECK_TOP, n_leaf)

    # ---- stringers under the planks ----
    deck_under = HINGE_Y
    for z in (-HALF_W + 0.35, HALF_W - 0.35):
        for s in (-1, 1):
            x0, x1 = sorted((s * end, s * HALF_SPAN))
            k.box(x0, x1, deck_under - 0.3, deck_under, z - 0.15, z + 0.15, POST)
            a = (s * HALF_SPAN, deck_under, z)
            b = (s * (HALF_SPAN + RAMP_LEN), BANK_Y - PLANK_T, z)
            k.beam((a[0], a[1] - 0.15, z), (b[0], b[1] - 0.15, z), 0.15, POST)
        west.box(-PIER_X, 0.0, deck_under - 0.3, deck_under, z - 0.15, z + 0.15, POST)
        east.box(0.0, PIER_X, deck_under - 0.3, deck_under, z - 0.15, z + 0.15, POST)

    # ---- pile bents: in the river (+-7.2) and under the ramps ----
    # (Wesley 6 Dec: the bank bent at +-12 is gone, it stood in the walkway under the deck)
    for s in (-1, 1):
        _bent(k, s * PIER_X, deck_under - 0.55, BED_Y)
        rx = s * (HALF_SPAN + RAMP_LEN * 0.5)
        _bent(k, rx, (DECK_TOP + BANK_Y) * 0.5 - PLANK_T - 0.55, 0.6)

    # ---- gapura foundations: the tall gate posts now reach the ground (footing + post + sill beam) ----
    gz = HALF_W + 0.25
    a = 0.3 * GATE_W
    for s in (-1, 1):
        x = s * HALF_SPAN
        for zs in (-1, 1):
            z = zs * gz
            k.box(x - a, x + a, BANK_Y - 0.4, DECK_TOP - 0.6, z - a, z + a, POST)
            k.box(x - a - 0.18, x + a + 0.18, BANK_Y - 0.4, BANK_Y + 0.35, z - a - 0.18, z + a + 0.18, WOOD_DARK)
        k.box(x - 0.22, x + 0.22, deck_under - 0.3 - 0.25, deck_under - 0.3, -gz - 0.2, gz + 0.2, POST)

    # ---- deck truss between the river pier and the bank edge (Warren web, triangles) ----
    # Reference: timber deck truss / knee-braced trestle. It stops at the pier: the drawbridge opening stays clear.
    for s in (-1, 1):
        xa, xb = PIER_X, TRUSS_END_X
        bays = 3
        xs = [xa + (xb - xa) * i / bays for i in range(bays + 1)]
        top, bot = deck_under - 0.3, TRUSS_BOT_Y
        for z in (-HALF_W + 0.35, HALF_W - 0.35):
            k.box(s * xa if s > 0 else -xb, xb if s > 0 else -xa, bot - 0.15, bot + 0.15, z - 0.13, z + 0.13, POST)
            k.box(s * xb - 0.15, s * xb + 0.15, BANK_Y - 0.4, top, z - 0.15, z + 0.15, POST)     # end post on the bank
            for i in range(bays):
                y0, y1 = (bot, top) if i % 2 == 0 else (top, bot)
                k.beam((s * xs[i], y0, z), (s * xs[i + 1], y1, z), 0.11, POST)

    # ---- posts, rope rails and hangers ----
    rope_y = DECK_TOP + RAIL_H
    for zs in (-1, 1):
        z = zs * (HALF_W + 0.25)
        for x in (-HALF_SPAN, HALF_SPAN):
            _big_post(k, x, z, DECK_TOP - 0.6, GATE_POST_H, fancy=True, w=GATE_W)
        for x in (-PIER_X, PIER_X):
            _big_post(k, x, z, DECK_TOP - 0.4, 1.6, fancy=False)
        # fixed rails: end posts to the river pier posts (the opening has no rope)
        for xa, xb in ((-HALF_SPAN, -PIER_X), (PIER_X, HALF_SPAN)):
            top_a = DECK_TOP + (RAIL_H + 0.35 if abs(xa) == HALF_SPAN else RAIL_H)
            top_b = DECK_TOP + (RAIL_H + 0.35 if abs(xb) == HALF_SPAN else RAIL_H)
            pts = _rope_span(k, (xa, top_a, z), (xb, top_b, z), 0.25, 4)
            for p in pts[1:-1]:                               # vertical hangers down to the deck edge
                k.beam(p, (p[0], DECK_TOP - 0.05, z * 0.97), 0.045, ROPE)
        # leaf rails: rope from the hinge to the free end, rigid with its leaf
        for hx, name in hinges:
            leaf = leaves[name]
            pts = _rope_span(leaf, (hx, rope_y, z), (0.0, rope_y, z), 0.55, 4)
            for p in pts[1:-1]:
                leaf.beam(p, (p[0], DECK_TOP - 0.05, z * 0.97), 0.045, ROPE)
        # guy ropes from the end posts down to stakes on the banks
        for s in (-1, 1):
            stake = (s * (HALF_SPAN + RAMP_LEN + 1.2), BANK_Y, z * 1.6)
            k.beam((s * HALF_SPAN, DECK_TOP + 1.7, z), (stake[0], stake[1] + 0.35, stake[2]), 0.06, ROPE)
            k.box(stake[0] - 0.12, stake[0] + 0.12, stake[1] - 0.3, stake[1] + 0.45, stake[2] - 0.12, stake[2] + 0.12, POST)

    # "JEMBATAN UTAMA" gapura: tie beam + knee braces between the tall end posts, big board resting on top
    # (4.1 m head room under the beam, board bottom at deck + 5.2 m)
    post_top = DECK_TOP - 0.6 + GATE_POST_H
    top = post_top + 0.42 * GATE_W
    gz = HALF_W + 0.25
    beam_lo = post_top - 0.42
    for s, face in ((-1, "-x"), (1, "+x")):
        x = s * HALF_SPAN
        k.box(x - 0.2, x + 0.2, beam_lo, post_top - 0.06, -gz, gz, POST)
        for zs in (-1, 1):                                    # knee braces from post to beam
            k.beam((x, beam_lo - 0.9, zs * (gz - 0.32)), (x, beam_lo + 0.05, zs * (gz - 1.2)), 0.09, POST)
        s0 = len(k.faces)
        pm.board(k, x - 0.1, x + 0.1, top + 0.02, top + 1.07, -gz - 1.0, gz + 1.0, PAPAN, face, UV_NAME, UV_EDGE)
        u0, v0, u1, v1 = UV_NAME                              # name on the back face too: readable from the deck
        k.uvs[s0 + pm.FACE["+x" if face == "-x" else "-x"]] = [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]

    objs = [k.build(NAME, MATERIALS)]
    for hx, name in hinges:
        leaf = leaves[name]
        _pivot(leaf, (hx, HINGE_Y, 0.0))
        ob = leaf.build(name, MATERIALS)
        ob.parent = objs[0]   # one root node in the FBX, so the scene's bridge object, collider and transform stay valid
        ob.location = unity_to_blender(hx, HINGE_Y, 0.0)
        objs.append(ob)
    return objs


def stats(obs):
    obs = obs if isinstance(obs, list) else [obs]
    verts = sum(len(ob.data.vertices) for ob in obs)
    tris = sum(len(p.vertices) - 2 for ob in obs for p in ob.data.polygons)
    lo, hi = TRI_BUDGET
    return {"name": NAME, "verts": verts, "tris": tris, "in_budget": lo <= tris <= hi}
