"""Batang pisang: two chunks of a felled banana trunk drifting side by side (~0.9 m), pale cut ends up-river.

Kampung gardens dump felled trunks in the river after the harvest; they float high and catch kresek.
Instanced bundle (bundles_common): under 100 tris, flat swatches, WATERLINE origin.
"""
import bpy  # must be first
import math
from mathutils import Matrix
from kali_blender import trash_shapes as ts

SPEC = {
    "index": 16,
    "name": "SM_Trash_InstBundle_BatangPisang",
    "prefab": "PF_Trash_InstBundle_BatangPisang",
    "label": "Instanced bundle: banana trunk chunks",
    "head_dir": "-Z",  # not used; tools_common.assemble requires the key
    "palette": [
        ("#a7b86a", 0.0, 0.45),  # 0 sheath, green-cream
        ("#6b5a33", 0.0, 0.4),   # 1 dry brown streak
        ("#f1ead0", 0.0, 0.35),  # 2 cut face
    ],
}


def _trunk(geo, x, y, yaw, length, r, segs):
    """Trunk lying along +X: lathe axis Z -> X, brown streak in the middle band, pale cut caps."""
    geo.xform = (Matrix.Translation((x, y, 0.0)) @ Matrix.Rotation(yaw, 4, "Z")
                 @ Matrix.Translation((-length / 2, 0, 0)) @ Matrix.Rotation(math.radians(90), 4, "Y"))
    ts.lathe(geo, [(0.0, r * 0.92, r * 0.92), (0.3 * length, r, r), (0.62 * length, r * 0.97, r * 0.97),
                   (length, r * 0.9, r * 0.9)], segs, lambda k: 1 if k == 1 else 0, cap0=2, cap1=2)
    geo.xform = None


def build():
    geo = ts.Geo()
    _trunk(geo, 0.0, -0.05, 0.12, 0.9, 0.1, 6)
    _trunk(geo, 0.08, 0.17, -0.2, 0.5, 0.085, 5)
    ts.crumple(geo, 0.008, 6.0, seed=116)
    geo.recentre(keep_z=True)
    zmin = min(v.z for v in geo.v)
    geo.deform(lambda co: (co.x, co.y, co.z - zmin - 0.08))
    return geo.objects(SPEC["name"])
