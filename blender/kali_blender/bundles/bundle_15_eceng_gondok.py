"""Eceng gondok (water hyacinth) raft: three leaf rosettes on swollen stalks and one lilac flower spike (~0.6 m).

Not packaging, but it is what chokes kampung rivers: it grows over the trash and jams the Pintu Air, so the crew
clears it as Normal waste. Instanced bundle (bundles_common): under 100 tris, flat swatches, WATERLINE origin.
"""
import bpy  # must be first
import math
from mathutils import Matrix
from kali_blender import trash_shapes as ts

SPEC = {
    "index": 15,
    "name": "SM_Trash_InstBundle_EcengGondok",
    "prefab": "PF_Trash_InstBundle_EcengGondok",
    "label": "Instanced bundle: water hyacinth raft",
    "head_dir": "-Z",  # not used; tools_common.assemble requires the key
    "palette": [
        ("#4c9a2a", 0.0, 0.6),  # 0 glossy leaf
        ("#9acd4a", 0.0, 0.5),  # 1 swollen stalk (light, reads as a ring under the leaves)
        ("#a78bfa", 0.0, 0.4),  # 2 flower
        ("#2f5e1c", 0.0, 0.5),  # 3 underside
    ],
}


def _rosette(geo, x, y, s, segs, spin):
    """Cup of leaves: stalk band, leaf band, top cap; the rim alternates wide / narrow so it reads as leaves."""
    geo.xform = Matrix.Translation((x, y, 0.0)) @ Matrix.Rotation(spin, 4, "Z") @ Matrix.Scale(s, 4)
    R = ts.lathe(geo, [(-0.04, 0.05, 0.05), (0.03, 0.10, 0.10), (0.10, 0.17, 0.17)], segs,
                 lambda r: 1 if r == 0 else 0, cap0=3, cap1=0)
    geo.xform = None
    cx, cy = x, y
    for k, i in enumerate(R[-1]):
        f = 1.25 if k % 2 == 0 else 0.7
        geo.deform(lambda co, f=f: (cx + (co.x - cx) * f, cy + (co.y - cy) * f, co.z + (0.02 if f > 1 else -0.01)), [i])


def build():
    geo = ts.Geo()
    _rosette(geo, 0.0, 0.0, 1.0, 6, 0.0)
    _rosette(geo, 0.24, 0.10, 0.85, 6, 0.5)
    _rosette(geo, -0.16, 0.18, 0.7, 4, 1.1)
    geo.xform = Matrix.Translation((0.02, 0.01, 0.06))
    ts.lathe(geo, [(0.0, 0.03, 0.03), (0.16, 0.035, 0.035), (0.22, 0.0, 0.0)], 3, lambda r: 2, cap0=None)
    geo.xform = None
    ts.crumple(geo, 0.01, 7.0, seed=115)
    geo.recentre(keep_z=True)
    zmin = min(v.z for v in geo.v)
    geo.deform(lambda co: (co.x, co.y, co.z - zmin - 0.05))
    return geo.objects(SPEC["name"])
