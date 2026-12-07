"""Kasur kapuk: a waterlogged torn piece of kapok mattress, cream ticking with red stripes, kapok fluff
spilling from the torn corner (~0.9 m). Thrown out after every flood.
Instanced bundle (bundles_common): under 100 tris, flat swatches, WATERLINE origin, mostly under water.
"""
import bpy  # must be first
import math
from mathutils import Matrix
from kali_blender import trash_shapes as ts

SPEC = {
    "index": 19,
    "name": "SM_Trash_InstBundle_KasurKapuk",
    "prefab": "PF_Trash_InstBundle_KasurKapuk",
    "label": "Instanced bundle: torn kapok mattress",
    "head_dir": "-Z",  # not used; tools_common.assemble requires the key
    "palette": [
        ("#e9dfc4", 0.0, 0.3),  # 0 cream ticking
        ("#b3343a", 0.0, 0.3),  # 1 red stripe
        ("#fbfaf5", 0.0, 0.2),  # 2 kapok fluff
    ],
}

L, W, H = 0.85, 0.55, 0.1
N = 6   # stripes along X


def build():
    geo = ts.Geo()
    dx = L / N
    x0, y0, z0 = -L / 2, -W / 2, -H / 2
    for s in range(N):
        k = 1 if s % 2 else 0
        xa = x0 + s * dx
        ts.grid(geo, k, (xa, y0, z0 + H), (dx, 0, 0), (0, W, 0), 1, 2)                  # top, sags in the middle
        ts.grid(geo, k, (xa, y0, z0), (dx, 0, 0), (0, 0, H), 1, 1)                      # front (-Y)
        ts.grid(geo, k, (xa + dx, y0 + W, z0), (-dx, 0, 0), (0, 0, H), 1, 1)            # back
    ts.grid(geo, 0, (x0, y0, z0), (0, W, 0), (L, 0, 0), 1, 1)                           # bottom
    ts.grid(geo, 0, (x0, y0 + W, z0), (0, -W, 0), (0, 0, H), 2, 1)                      # left end (-X)
    ts.grid(geo, 0, (x0 + L, y0, z0), (0, W, 0), (0, 0, H), 2, 1)                       # right end
    geo.deform(lambda co: (co.x, co.y, co.z - 0.03 * (1 - (2 * co.y / W) ** 2) * (co.z > 0)))
    for (x, y, s) in ((0.36, 0.22, 1.0), (0.26, 0.27, 0.7)):                             # fluff at the torn corner
        geo.xform = Matrix.Translation((x, y, H / 2 - 0.01)) @ Matrix.Scale(s, 4)
        ts.lathe(geo, [(0.0, 0.08, 0.07), (0.05, 0.065, 0.055), (0.08, 0.0, 0.0)], 5, lambda r: 2, cap0=2)
    geo.xform = None
    ts.crumple(geo, 0.012, 5.0, seed=119)
    geo.recentre(keep_z=True)
    zmin = min(v.z for v in geo.v)
    geo.deform(lambda co: (co.x, co.y, co.z - zmin - 0.08))
    return geo.objects(SPEC["name"])
