"""Four Moli detergent sachets (parody brand), enlarged to river-bundle size (~0.6 m).

Instanced bundle (bundles_common): under 100 tris, WATERLINE origin, M_Bundles_Atlas. The top faces carry the
same printed "moli" label as the Props/Trash prop (labels.py), so the river shows recognisable brands.
"""
import bpy  # must be first
from kali_blender import bundles_common as bc
from kali_blender import trash_shapes as ts

SPEC = {
    "index": 8,
    "name": "SM_Trash_InstBundle_BrandMoli",
    "prefab": "PF_Trash_InstBundle_BrandMoli",
    "label": "Instanced bundle: four Moli detergent sachets (parody brand)",
    "head_dir": "-Z",  # not used; tools_common.assemble requires the key
    "label_art": {"name": "moli", "rows": 3},
    "palette": [
        ("#e8eef7", 0.0, 0.6),  # 0
    ],
}


def build():
    geo = ts.Geo()
    for xy, yaw in (((-0.20, -0.03), 8), ((-0.04, 0.07), -25), ((0.10, -0.06), 40), ((0.24, 0.05), -5)):
        bc.brand_pack(geo, xy, (0.19, 0.12, 0.018), yaw)
    geo.recentre(keep_z=True)
    return geo.objects(SPEC["name"])
