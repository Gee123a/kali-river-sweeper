"""Four Bingo soy-sauce sachets (parody brand), enlarged to river-bundle size (~0.6 m).

Instanced bundle (bundles_common): under 100 tris, WATERLINE origin, M_Bundles_Atlas. The top faces carry the
same printed "bingo" label as the Props/Trash prop (labels.py), so the river shows recognisable brands.
"""
import bpy  # must be first
from kali_blender import bundles_common as bc
from kali_blender import trash_shapes as ts

SPEC = {
    "index": 9,
    "name": "SM_Trash_InstBundle_BrandBingo",
    "prefab": "PF_Trash_InstBundle_BrandBingo",
    "label": "Instanced bundle: four Bingo soy-sauce sachets (parody brand)",
    "head_dir": "-Z",  # not used; tools_common.assemble requires the key
    "label_art": {"name": "bingo", "rows": 3},
    "palette": [
        ("#2b1a12", 0.0, 0.6),  # 0
    ],
}


def build():
    geo = ts.Geo()
    for xy, yaw in (((-0.19, 0.04), -12), ((-0.03, -0.06), 30), ((0.12, 0.06), -40), ((0.24, -0.04), 10)):
        bc.brand_pack(geo, xy, (0.18, 0.12, 0.018), yaw)
    geo.recentre(keep_z=True)
    return geo.objects(SPEC["name"])
