"""Two Aquo mineral-water bottles (parody brand), enlarged to river-bundle size (~0.6 m).

Instanced bundle (bundles_common): under 100 tris, WATERLINE origin, M_Bundles_Atlas. The top faces carry the
same printed "aquo" label as the Props/Trash prop (labels.py), so the river shows recognisable brands.
"""
import bpy  # must be first
from kali_blender import bundles_common as bc
from kali_blender import trash_shapes as ts

SPEC = {
    "index": 14,
    "name": "SM_Trash_InstBundle_BrandAquo",
    "prefab": "PF_Trash_InstBundle_BrandAquo",
    "label": "Instanced bundle: two Aquo mineral-water bottles (parody brand)",
    "head_dir": "-Z",  # not used; tools_common.assemble requires the key
    "label_art": {"name": "aquo", "rows": 3},
    "palette": [
        ("#cfe8f5", 0.0, 0.2),  # 0
        ("#1e5bb8", 0.0, 0.4),  # 1
    ],
}


def build():
    geo = ts.Geo()
    bc.brand_bottle(geo, (-0.02, -0.06), 0.44, 0.05, -8, ts.wrap_uv)
    bc.brand_bottle(geo, (0.03, 0.07), 0.44, 0.05, 28, ts.wrap_uv)
    geo.recentre(keep_z=True)
    return geo.objects(SPEC["name"])
