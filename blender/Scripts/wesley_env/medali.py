"""SM_Env_MedaliPahlawan (Wesley) - the medal Pak RT hands over in the victory cutscene.

Low-poly gold medal: a 16-sided disc with a raised rim and a five-point star on both faces, a small
gold bar on top and two short Merah Putih ribbon stubs; the cutscene draws the neck ribbon on from there.
Medal disc ~10 cm across, scaled up a little so it reads in the close-up.
Pivot = disc centre, the face looks along +Z / -Z, the ribbon points up (+Y).
"""
import math

from wesley_env.meshkit import MeshKit

FBX_NAME = "SM_Env_MedaliPahlawan"
NAME = "SM_Env_MedaliPahlawan"
TRI_BUDGET = (150, 700)

EMAS, EMAS_GELAP, MERAH, PUTIH = range(4)
MATERIALS = (
    ("M_Env_MedaliEmas", (0.93, 0.70, 0.22, 1.0)),
    ("M_Env_MedaliEmasGelap", (0.66, 0.45, 0.12, 1.0)),
    ("M_Env_PitaMerah", (0.78, 0.10, 0.12, 1.0)),
    ("M_Env_PitaPutih", (0.95, 0.94, 0.90, 1.0)),
)

R = 0.055          # disc radius
T = 0.006          # half thickness of the disc
RIM_IN = 0.044     # rim inner radius
SEG = 16


class Face(MeshKit):
    """MeshKit that builds in its usual Y-up frame and turns everything so the old +Y points along +Z."""

    def _face(self, pts, mat, uv):
        super()._face([(x, -z, y) for x, y, z in pts], mat, uv)


def ring(cx, cz, r, seg=SEG, rot=0.0):
    return [(cx + r * math.cos(rot + 2 * math.pi * i / seg), cz + r * math.sin(rot + 2 * math.pi * i / seg)) for i in range(seg)]


def star_kites(r_out, r_in):
    """Five convex kites (centre, inner, tip, inner) making a five-point star, tip up."""
    kites = []
    for i in range(5):
        a = math.pi / 2 + 2 * math.pi * i / 5          # tip angle (tip toward +Y after the turn)
        tip = (r_out * math.cos(a), -r_out * math.sin(a))
        l = (r_in * math.cos(a - math.pi / 5), -r_in * math.sin(a - math.pi / 5))
        rr = (r_in * math.cos(a + math.pi / 5), -r_in * math.sin(a + math.pi / 5))
        kites.append([(0.0, 0.0), rr, tip, l])
    return kites


def _ccw(poly):
    area = sum(x0 * z1 - x1 * z0 for (x0, z0), (x1, z1) in zip(poly, poly[1:] + poly[:1]))
    return poly if area > 0 else list(reversed(poly))


def build():
    k = Face(uv_tile=0.1)
    # disc, then a raised rim ring (as 16 small blocks) and a star on both faces
    k.prism(_ccw(ring(0.0, 0.0, R)), -T, T, EMAS)
    outer, inner = ring(0.0, 0.0, R), ring(0.0, 0.0, RIM_IN)
    for i in range(SEG):
        quad = _ccw([inner[i], outer[i], outer[(i + 1) % SEG], inner[(i + 1) % SEG]])
        k.prism(quad, T, T + 0.003, EMAS)
        k.prism(quad, -T - 0.003, -T, EMAS)
    for kite in star_kites(0.034, 0.014):
        kite = _ccw(kite)
        k.prism(kite, T, T + 0.004, EMAS_GELAP)
        k.prism(kite, -T - 0.004, -T, EMAS_GELAP)

    # gold bar and loop on top (after the turn: local -Z of the build frame = up)
    k.box(-0.016, 0.016, -0.004, 0.004, -(R + 0.016), -(R - 0.004), EMAS)

    # Merah Putih ribbon stubs: where the neck ribbon leaves the bar. The cutscene draws the rest of the ribbon at
    # runtime (KaliVictoryCutscene.Ribbon), so it can hang from Pak RT's hands and then lie round the hero's neck.
    # Two strips, each half red (inner) and half white (outer), 2.5 cm tall above the bar.
    y0, y1 = -(R + 0.010), -(R + 0.034)
    for side in (-1, 1):
        xc = side * 0.012
        for x0, x1, mat in ((xc - 0.011, xc, MERAH if side > 0 else PUTIH), (xc, xc + 0.011, PUTIH if side > 0 else MERAH)):
            k.box(x0, x1, -0.0025, 0.0025, y1, y0, mat)
    return k.build(NAME, MATERIALS)


def stats(ob):
    me = ob.data
    tris = sum(len(p.vertices) - 2 for p in me.polygons)
    lo, hi = TRI_BUDGET
    return {"name": NAME, "tris": tris, "in_budget": lo <= tris <= hi}
