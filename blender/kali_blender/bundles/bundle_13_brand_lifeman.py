"""Two Lifeman shampoo bottles (parody brand), enlarged to river-bundle size (~0.6 m).

Instanced bundle (bundles_common): under 100 tris, WATERLINE origin, M_Bundles_Atlas. The top faces carry the
same printed "lifeman" label as the Props/Trash prop (labels.py), so the river shows recognisable brands.
"""
import bpy  # must be first
from kali_blender import bundles_common as bc
from kali_blender import trash_shapes as ts

SPEC = {
    "index": 13,
    "name": "SM_Trash_InstBundle_BrandLifeman",
    "prefab": "PF_Trash_InstBundle_BrandLifeman",
    "label": "Instanced bundle: two Lifeman shampoo bottles (parody brand)",
    "head_dir": "-Z",  # not used; tools_common.assemble requires the key
    "label_art": {"name": "lifeman", "rows": 3},
    "palette": [
        ("#dfe4ea", 0.0, 0.5),  # 0
        ("#1c3a8c", 0.0, 0.55),  # 1
    ],
}


def build():
    geo = ts.Geo()
    bc.brand_bottle(geo, (-0.03, -0.06), 0.40, 0.06, 18, ts.pair_uv, flat=0.62)
    bc.brand_bottle(geo, (0.04, 0.08), 0.40, 0.06, -30, ts.pair_uv, flat=0.62)
    geo.recentre(keep_z=True)
    return geo.objects(SPEC["name"])
