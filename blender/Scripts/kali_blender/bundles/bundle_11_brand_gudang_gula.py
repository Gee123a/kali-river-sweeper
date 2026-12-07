"""Three Gudang Gula cigarette packs (parody brand), enlarged to river-bundle size (~0.6 m).

Instanced bundle (bundles_common): under 100 tris, WATERLINE origin, M_Bundles_Atlas. The top faces carry the
same printed "gudang_gula" label as the Props/Trash prop (labels.py), so the river shows recognisable brands.
"""
import bpy  # must be first
from kali_blender import bundles_common as bc
from kali_blender import trash_shapes as ts

SPEC = {
    "index": 11,
    "name": "SM_Trash_InstBundle_BrandGudangGula",
    "prefab": "PF_Trash_InstBundle_BrandGudangGula",
    "label": "Instanced bundle: three Gudang Gula cigarette packs (parody brand)",
    "head_dir": "-Z",  # not used; tools_common.assemble requires the key
    "label_art": {"name": "gudang_gula", "rows": 3},
    "palette": [
        ("#efe3d3", 0.0, 0.7),  # 0
    ],
}


def build():
    geo = ts.Geo()
    for xy, yaw, tilt in (((-0.16, 0.03), 15, 0), ((0.03, -0.05), -30, 8), ((0.19, 0.05), 50, -6)):
        bc.brand_pack(geo, xy, (0.17, 0.11, 0.05), yaw, panel=("box", "front"), tilt=tilt)
    geo.recentre(keep_z=True)
    return geo.objects(SPEC["name"])
