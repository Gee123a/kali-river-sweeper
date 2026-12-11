"""SM_Env_LandasanEkskavator (Wesley, plan R3-W1) - excavator slipway at the river edge + truck stop.

The excavator does not move (plan.md section 5): it is boarded where it is parked and must reach the
river from there. Unity coordinates:
  SM_Env_LandasanEkskavator  concrete slipway cut down the west talud. Pivot: x = 0 on the talud top
                             edge, y = 0 = waterline (world 0), +X toward the river, width along Z.
                             Head pad x -5..0 at bank top, ramp x 0..8 falling 1.45 -> -0.70 m (15 deg),
                             anti-slip grooves, hazard-striped kerbs, two yellow bollards, a
                             "LANDASAN EKSKAVATOR" warning board. EXCAVATOR_PARK is where Ivan parks
                             PF_ExcavatorAmfibi (on the ramp, facing +X; the arm reaches the water).
  SM_Env_HalteTruk           truck stop for JC's PF_Prop_TrukSampah (forward +Z): 3.6 x 9.5 m painted
                             bay (pivot ground centre), wheel stops at +Z, "TRUK SAMPAH [E] PANGGIL TRUK"
                             sign. TRUCK_PARK is the truck origin in the bay.
"""
from wesley_env import papan_mesh as pm
from wesley_env.meshkit import MeshKit

FBX_NAME = "SM_Env_LandasanEkskavator"
NAME = "SM_Env_LandasanEkskavator"
TRI_BUDGET = (12, 900)

SEMEN, BESI, PAPAN = range(3)
MATERIALS = (
    ("M_Env_TaludBeton", (0.62, 0.62, 0.60, 1.0)),
    ("M_Env_BesiGelap", (0.16, 0.17, 0.18, 1.0)),
    ("M_Env_PapanEkskavator", (0.93, 0.93, 0.93, 1.0)),
)
R = {k: pm.px(*v) for k, v in {
    "bay": (0, 0, 512, 1024), "papan_truk": (512, 0, 1024, 200), "papan_eksk": (512, 224, 1024, 424),
    "ramp": (512, 448, 1024, 960), "kuning": (512, 976, 640, 1024), "beton": (640, 976, 768, 1024),
    "hazard": (768, 976, 1024, 1024),
}.items()}

HEAD_Y, TOE_Y, RAMP_LEN, HALF_W = 1.45, -0.70, 8.0, 2.75
EXCAVATOR_PARK = (2.6, HEAD_Y + (TOE_Y - HEAD_Y) * 2.6 / RAMP_LEN, 0.0)
TRUCK_PARK = (0.0, 0.0, -0.4)


def ramp_y(x):
    return HEAD_Y + (TOE_Y - HEAD_Y) * max(0.0, min(1.0, x / RAMP_LEN))


def sign(k, x, z, y0, y1, half_w, rect, post_h):
    """Board facing -X (the approach) on two posts; the back shows the same text, readable from behind."""
    for dz in (-half_w + 0.08, half_w - 0.08):
        k.box(x + 0.02, x + 0.1, -0.2, post_h, z + dz - 0.04, z + dz + 0.04, BESI)
    s = len(k.faces)
    pm.board(k, x - 0.03, x + 0.02, y0, y1, z - half_w, z + half_w, PAPAN, "-x", rect, R["beton"])
    u0, v0, u1, v1 = rect
    k.uvs[s + pm.FACE["+x"]] = [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]


def landasan():
    k = MeshKit(uv_tile=1.0)
    # head pad at bank top, grooved top
    s = len(k.faces)
    k.box(-5.0, 0.0, HEAD_Y - 0.35, HEAD_Y, -HALF_W - 0.25, HALF_W + 0.25, SEMEN)
    k.uvs[s + pm.FACE["top"]] = pm.rect_uv(R["ramp"])
    for f in range(s + 4, s + 6):
        k.mats[f] = PAPAN if f == s + 4 else SEMEN
    # slipway slab: sloped top (grooved, hazard edges in the texture), vertical sides down past the bed
    x0, x1, bot = 0.0, RAMP_LEN, -1.4
    top = [(x0, HEAD_Y, -HALF_W), (x1, TOE_Y, -HALF_W), (x1, TOE_Y, HALF_W), (x0, HEAD_Y, HALF_W)]
    u0, v0, u1, v1 = R["ramp"]
    k._face(top, PAPAN, [])
    k.uvs[-1] = [(u0, v1), (u0, v0), (u1, v0), (u1, v1)]                     # grooves run across the slope
    for a, b in ((0, 1), (1, 2), (2, 3), (3, 0)):
        pa, pb = top[a], top[b]
        k._face([(pa[0], bot, pa[2]), (pb[0], bot, pb[2]), pb, pa], SEMEN, [(pa[0] + pa[2], bot), (pb[0] + pb[2], bot), (pb[0] + pb[2], pb[1]), (pa[0] + pa[2], pa[1])])
    k._face([(x0, bot, -HALF_W), (x0, bot, HALF_W), (x1, bot, HALF_W), (x1, bot, -HALF_W)], SEMEN, [(0, 0), (1, 0), (1, 1), (0, 1)])
    # hazard kerbs along both edges
    for z in (-HALF_W - 0.12, HALF_W + 0.12):
        s = len(k.faces)
        k.hexa([(x0, HEAD_Y - 0.3, z - 0.12), (x1, TOE_Y - 0.3, z - 0.12), (x1, TOE_Y - 0.3, z + 0.12), (x0, HEAD_Y - 0.3, z + 0.12),
                (x0, HEAD_Y + 0.15, z - 0.12), (x1, TOE_Y + 0.15, z - 0.12), (x1, TOE_Y + 0.15, z + 0.12), (x0, HEAD_Y + 0.15, z + 0.12)], PAPAN)
        pm.stretch(k, s, R["hazard"])
    # yellow bollards at the head + warning board beside it
    for z in (-HALF_W - 0.1, HALF_W + 0.1):
        s = len(k.faces)
        k.cylinder(-4.7, z, 0.12, HEAD_Y, HEAD_Y + 0.9, PAPAN, seg=8)
        pm.flat(k, s, R["kuning"])
    sign(k, -4.4, HALF_W + 1.4, HEAD_Y + 1.0, HEAD_Y + 1.62, 0.9, R["papan_eksk"], HEAD_Y + 1.7)
    return k


def halte():
    k = MeshKit(uv_tile=1.0)
    s = len(k.faces)
    k.box(-1.8, 1.8, -0.1, 0.04, -4.75, 4.75, PAPAN)
    pm.flat(k, s, R["beton"])
    k.uvs[s + pm.FACE["top"]] = pm.rect_uv(R["bay"])
    for x in (-0.9, 0.9):                                                    # wheel stops at the front
        s = len(k.faces)
        k.box(x - 0.45, x + 0.45, 0.04, 0.16, 4.25, 4.45, PAPAN)
        pm.flat(k, s, R["kuning"])
    sign(k, -2.4, 3.6, 1.7, 2.25, 0.62, R["papan_truk"], 2.3)
    return k


PIECES = {"SM_Env_LandasanEkskavator": landasan, "SM_Env_HalteTruk": halte}


def build():
    return [fn().build(name, MATERIALS) for name, fn in PIECES.items()]


def stats(obs):
    tris = {ob.name: sum(len(p.vertices) - 2 for p in ob.data.polygons) for ob in obs}
    lo, hi = TRI_BUDGET
    return {"name": FBX_NAME, "tris": tris, "in_budget": all(lo <= t <= hi for t in tris.values()),
            "excavator_park": [round(v, 3) for v in EXCAVATOR_PARK], "truck_park": TRUCK_PARK}
