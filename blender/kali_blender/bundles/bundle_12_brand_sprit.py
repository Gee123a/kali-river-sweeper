"""Two Sprit soda bottles (parody brand), enlarged to river-bundle size (~0.6 m).

Instanced bundle (bundles_common): under 100 tris, WATERLINE origin, M_Bundles_Atlas. The top faces carry the
same printed "sprit" label as the Props/Trash prop (labels.py), so the river shows recognisable brands.
"""
import bpy  # must be first
from kali_blender import bundles_common as bc
from kali_blender import trash_shapes as ts

SPEC = {
    "index": 12,
    "name": "SM_Trash_InstBundle_BrandSprit",
    "prefab": "PF_Trash_InstBundle_BrandSprit",
    "label": "Instanced bundle: two Sprit soda bottles (parody brand)",
    "head_dir": "-Z",  # not used; tools_common.assemble requires the key
    "label_art": {"name": "sprit", "rows": 3},
    "palette": [
        ("#5fbf6a", 0.0, 0.25),  # 0
        ("#1f8a3a", 0.0, 0.4),  # 1
    ],
}


def build():
    geo = ts.Geo()
    bc.brand_bottle(geo, (-0.02, -0.06), 0.46, 0.055, 12, ts.wrap_uv)
    bc.brand_bottle(geo, (0.05, 0.08), 0.46, 0.055, -24, ts.wrap_uv)
    geo.recentre(keep_z=True)
    return geo.objects(SPEC["name"])
