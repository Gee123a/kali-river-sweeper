"""SM_Env_DropOffSampah (Wesley, plan R2-W1) - Bank Sampah drop-off kiosk, twin of SM_Env_DropOffB3.

Replaces Ivan's green placeholder cube "Kotak Bank Sampah Tengah" (MapJsonImporter.SpawnDropBoxes). Same
pad, canopy and FRONT = -X as the B3 kiosk so the two read as one set when Ivan stands them side by side
on the west bank (rotate 180 there, like "Kios B3 Tengah"). One big green "BANK SAMPAH" bin across the
front with a wide throw slot, rice sacks of sorted plastic behind it. Bin centre = local (0, 0, 0); a
service point at local (-2.9, 0, 0) is 2.4 m in front of the bin face.
"""
import random

from wesley_env import dropoff as B3
from wesley_env import papan_mesh as pm
from wesley_env.meshkit import MeshKit

FBX_NAME = "SM_Env_DropOffSampah"
NAME = "SM_Env_DropOffSampah"
TRI_BUDGET = (100, 900)

SEMEN, BESI, SENG, PAPAN = range(4)
MATERIALS = (
    ("M_Env_TaludBeton", (0.62, 0.62, 0.60, 1.0)),
    ("M_Env_BesiGelap", (0.16, 0.17, 0.18, 1.0)),
    ("M_Env_SengGalvanis", (0.70, 0.72, 0.74, 1.0)),
    ("M_Env_PapanDropOffSampah", (0.93, 0.93, 0.93, 1.0)),
)
R = {k: pm.px(*v) for k, v in {
    "header": (0, 0, 1024, 200), "label": (0, 224, 1024, 624),
    "hijau": (0, 648, 256, 768), "karung": (256, 648, 512, 768), "karung2": (512, 648, 768, 768),
    "slot": (768, 648, 1024, 768),
}.items()}
PAD_TOP = B3.PAD_TOP
DROP_SPOT = (-2.9, 0.0, 0.0)


def solid(k, x0, x1, y0, y1, z0, z1, swatch):
    s = len(k.faces)
    k.box(x0, x1, y0, y1, z0, z1, PAPAN)
    pm.flat(k, s, R[swatch])


def sack(k, cx, cz, rng, swatch, y0=PAD_TOP):
    """Lumpy rice sack: a box whose top ring is pinched and tilted."""
    w, d, h = rng.uniform(0.42, 0.5), rng.uniform(0.34, 0.4), rng.uniform(0.62, 0.74)
    tx, tz = rng.uniform(-0.06, 0.06), rng.uniform(-0.06, 0.06)
    bot = [(cx - w / 2, y0, cz - d / 2), (cx + w / 2, y0, cz - d / 2), (cx + w / 2, y0, cz + d / 2), (cx - w / 2, y0, cz + d / 2)]
    top = [(cx - w * 0.36 + tx, y0 + h, cz - d * 0.36 + tz), (cx + w * 0.36 + tx, y0 + h, cz - d * 0.36 + tz),
           (cx + w * 0.36 + tx, y0 + h, cz + d * 0.36 + tz), (cx - w * 0.36 + tx, y0 + h, cz + d * 0.36 + tz)]
    s = len(k.faces)
    k.hexa(bot + top, PAPAN)
    pm.flat(k, s, R[swatch])


def kiosk():
    k = MeshKit(uv_tile=1.0)
    rng = random.Random(12)
    k.box(-1.3, 1.3, -0.15, PAD_TOP, -1.65, 1.65, SEMEN)
    for x, h in ((-1.15, 2.62), (1.15, 2.36)):
        for z in (-1.48, 1.48):
            k.box(x - 0.04, x + 0.04, PAD_TOP, h, z - 0.04, z + 0.04, BESI)
    k.box(-1.2, 1.2, 2.3, 2.38, -1.52, 1.52, BESI)
    pts = [(-1.5, 2.64, -1.8), (1.5, 2.36, -1.8), (1.5, 2.36, 1.8), (-1.5, 2.64, 1.8)]
    s = len(k.faces)
    k.hexa(pts + [(x, y + 0.04, z) for x, y, z in pts], SENG)
    pm.swap_uv(k, s)
    s = len(k.faces)
    pm.board(k, -1.22, -1.17, 2.02, 2.5, -1.35, 1.35, PAPAN, "-x", R["header"], R["slot"])
    u0, v0, u1, v1 = R["header"]
    k.uvs[s + pm.FACE["+x"]] = [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]
    # big green bin: feet, body with the label on the front, lid overhang, long throw slot
    for z in (-0.85, 0.85):
        solid(k, -0.45, 0.4, PAD_TOP, PAD_TOP + 0.08, z - 0.06, z + 0.06, "slot")
    pm.board(k, -0.5, 0.45, PAD_TOP + 0.08, 1.02, -1.02, 1.02, PAPAN, "-x", R["label"], R["hijau"])
    solid(k, -0.56, 0.5, 1.02, 1.1, -1.08, 1.08, "hijau")
    solid(k, -0.57, -0.36, 1.04, 1.11, -0.8, 0.8, "slot")
    # sorted plastic in rice sacks behind the bin (one leaning on top)
    for cx, cz, sw in ((0.82, -1.05, "karung"), (0.86, -0.45, "karung2"), (0.8, 0.5, "karung"), (0.85, 1.1, "karung2")):
        sack(k, cx, cz, rng, sw)
    sack(k, 0.2, -0.55, rng, "karung2", y0=1.1)
    return k


def build():
    return kiosk().build(NAME, MATERIALS)


def stats(ob):
    tris = sum(len(p.vertices) - 2 for p in ob.data.polygons)
    lo, hi = TRI_BUDGET
    return {"name": FBX_NAME, "tris": tris, "in_budget": lo <= tris <= hi, "drop_spot": DROP_SPOT}
