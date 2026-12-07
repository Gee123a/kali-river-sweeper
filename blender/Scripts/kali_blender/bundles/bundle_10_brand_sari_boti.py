"""Two Sari Boti bread bags (parody brand), enlarged to river-bundle size (~0.6 m).

Instanced bundle (bundles_common): under 100 tris, WATERLINE origin, M_Bundles_Atlas. The top faces carry the
same printed "sari_boti" label as the Props/Trash prop (labels.py), so the river shows recognisable brands.
"""
import bpy  # must be first
from kali_blender import bundles_common as bc
from kali_blender import trash_shapes as ts

SPEC = {
    "index": 10,
    "name": "SM_Trash_InstBundle_BrandSariBoti",
    "prefab": "PF_Trash_InstBundle_BrandSariBoti",
    "label": "Instanced bundle: two Sari Boti bread bags (parody brand)",
    "head_dir": "-Z",  # not used; tools_common.assemble requires the key
    "label_art": {"name": "sari_boti", "rows": 3},
    "palette": [
        ("#f7f3ea", 0.0, 0.7),  # 0
    ],
}


def build():
    geo = ts.Geo()
    for xy, yaw in (((-0.12, 0.0), 10), ((0.15, 0.02), -28)):
        bc.brand_pack(geo, xy, (0.32, 0.17, 0.07), yaw)
    geo.recentre(keep_z=True)
    return geo.objects(SPEC["name"])
