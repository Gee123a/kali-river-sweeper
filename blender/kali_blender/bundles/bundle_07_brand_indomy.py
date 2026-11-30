"""Three Indomy Mi Goreng packs (parody brand) floating flat, enlarged to river-bundle size (~0.6 m).

Instanced bundle (bundles_common): under 100 tris, WATERLINE origin, M_Bundles_Atlas. The top faces carry the
same printed "indomy" label as the Props/Trash prop (labels.py), so the river shows recognisable brands.
"""
import bpy  # must be first
from kali_blender import bundles_common as bc
from kali_blender import trash_shapes as ts

SPEC = {
    "index": 7,
    "name": "SM_Trash_InstBundle_BrandIndomy",
    "prefab": "PF_Trash_InstBundle_BrandIndomy",
    "label": "Instanced bundle: three Indomy Mi Goreng packs (parody brand) floating flat",
    "head_dir": "-Z",  # not used; tools_common.assemble requires the key
    "label_art": {"name": "indomy", "rows": 3},
    "palette": [
        ("#f4f1e8", 0.0, 0.6),  # 0
    ],
}


def build():
    geo = ts.Geo()
    for xy, yaw in (((-0.16, 0.02), 12), ((0.06, -0.05), -20), ((0.20, 0.08), 35)):
        bc.brand_pack(geo, xy, (0.24, 0.19, 0.03), yaw)
    geo.recentre(keep_z=True)
    return geo.objects(SPEC["name"])
