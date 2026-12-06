"""Ban bekas: a used motorbike/car tyre floating flat, worn grey shoulder ring on top (~0.6 m).

Black rubber vanishes on brown water, so the top of the tread is a lighter worn grey and the bead ring inside is
pale: from the jetty it reads as a ring, not a hole. Instanced bundle (bundles_common): under 100 tris, WATERLINE.
"""
import bpy  # must be first
import math
from mathutils import Matrix
from kali_blender import trash_shapes as ts

SPEC = {
    "index": 18,
    "name": "SM_Trash_InstBundle_BanBekas",
    "prefab": "PF_Trash_InstBundle_BanBekas",
    "label": "Instanced bundle: used tyre",
    "head_dir": "-Z",  # not used; tools_common.assemble requires the key
    "palette": [
        ("#2e2e2c", 0.0, 0.35),  # 0 rubber
        ("#a3a39b", 0.0, 0.3),   # 1 worn shoulder (top)
        ("#cdbf9d", 0.0, 0.3),   # 2 dried mud on the bead
    ],
}

NU, NV = 10, 4
R, r = 0.26, 0.08


def build():
    geo = ts.Geo()
    geo.xform = Matrix.Rotation(math.radians(8), 4, "X")
    pts = [[geo.vert(((R + r * math.cos(2 * math.pi * j / NV)) * math.cos(2 * math.pi * i / NU),
                      (R + r * math.cos(2 * math.pi * j / NV)) * math.sin(2 * math.pi * i / NU),
                      r * 0.8 * math.sin(2 * math.pi * j / NV))) for j in range(NV)] for i in range(NU)]
    geo.xform = None
    # band j..j+1: 0 = outer-top (worn shoulder), 1 = inner-top (bead mud), 2-3 = underside
    keys = {0: 1, 1: 2, 2: 0, 3: 0}
    for i in range(NU):
        for j in range(NV):
            i1, j1 = (i + 1) % NU, (j + 1) % NV
            geo.face(keys[j], [pts[i][j], pts[i1][j], pts[i1][j1], pts[i][j1]])
    ts.crumple(geo, 0.008, 5.0, seed=118)
    geo.recentre(keep_z=True)
    zmin = min(v.z for v in geo.v)
    geo.deform(lambda co: (co.x, co.y, co.z - zmin - 0.05))   # rides high: air trapped in the casing
    return geo.objects(SPEC["name"])
