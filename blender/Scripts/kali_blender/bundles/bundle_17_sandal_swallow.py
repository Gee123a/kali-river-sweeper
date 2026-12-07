"""Sandal jepit: a lost pair of Indonesian rubber flip-flops, blue on white, one floating upside down (~0.5 m).

Generic kampung sandal (no brand print). Drawn 1.6x life size so the pair still reads from the jetty.
Instanced bundle (bundles_common): under 100 tris, flat swatches, WATERLINE origin.
"""
import bpy  # must be first
import math
from mathutils import Matrix
from kali_blender import trash_shapes as ts

SPEC = {
    "index": 17,
    "name": "SM_Trash_InstBundle_SandalSwallow",
    "prefab": "PF_Trash_InstBundle_SandalSwallow",
    "label": "Instanced bundle: pair of rubber flip-flops",
    "head_dir": "-Z",  # not used; tools_common.assemble requires the key
    "palette": [
        ("#f2f2ee", 0.0, 0.5),  # 0 white sole
        ("#1d4ed8", 0.0, 0.55),  # 1 blue top layer and strap
    ],
}

S = 1.6  # readability scale (1.3 was a speck at 20 m on turbid water)


def _sandal(geo, x, y, yaw, flipped):
    """White rubber sole with a blue top sheet; the upright one gets its strap arch over the front half."""
    L, W, H = 0.26 * S, 0.1 * S, 0.025 * S
    base = Matrix.Translation((x, y, 0.0)) @ Matrix.Rotation(yaw, 4, "Z")
    if flipped:
        base = base @ Matrix.Rotation(math.pi, 4, "X")
    geo.xform = base
    ts.box(geo, 0, (-L / 2, -W / 2, -H / 2), (L / 2, W / 2, H / 2), n=(2, 1, 1))
    ts.grid(geo, 1, (-L / 2, -W / 2, H / 2 + 0.002), (L, 0, 0), (0, W, 0), 2, 1)
    if not flipped:  # half ring across the sole, -Y side over the top to +Y
        geo.xform = (base @ Matrix.Translation((L * 0.12, 0, H / 2)) @ Matrix.Rotation(math.radians(-90), 4, "Y")
                     @ Matrix.Rotation(math.radians(-90), 4, "Z"))
        ts.torus(geo, 1, W * 0.42, 0.008 * S, nu=3, nv=3, arc=0.5)
    geo.xform = None


def build():
    geo = ts.Geo()
    _sandal(geo, -0.04, -0.07, 0.25, False)
    _sandal(geo, 0.06, 0.1, -0.5, True)
    ts.crumple(geo, 0.004, 9.0, seed=117)
    geo.recentre(keep_z=True)
    zmin = min(v.z for v in geo.v)
    geo.deform(lambda co: (co.x, co.y, co.z - zmin - 0.015))
    return geo.objects(SPEC["name"])
