"""Instanced floating trash bundles for the million-piece river (plan.md, plan_jc R1-J1, plan_ivan R0-I2 / R1-I2).

The bundle field is drawn as INSTANCED data (Graphics.RenderMeshInstanced-style, thousands of copies), not one
GameObject per bundle, so these assets are deliberately tiny and uniform:
  * under 100 triangles each, one mesh per variant, flat colour swatches only;
  * ONE shared material M_Bundles_Atlas (T_Bundles_Atlas_*), built by KaliPropPrefabBuilder with
    enableInstancing = true, so every variant can be drawn in the same instanced batch family;
  * WATERLINE origin (the bundle floats on y = water), centred in x/z; ~0.6 m, loud colours for brown water;
  * prefabs PF_Trash_InstBundle_<Variant> carry only MeshFilter + MeshRenderer (no collider, Rigidbody,
    RiverFlowBuoyancy or RiverTrashItem): the field system owns position, pickup and waste class.
Variant names include the class keyword RiverTrashItem uses ("Medis" -> Medical, "Biohazard" -> Biohazard).

Output: unity/Assets/_Project/Props/Bundles/{Meshes,Textures} (kept out of Props/Trash/Meshes so the trash prefab
builder does not turn them into full floating trash), blender/Modelling/Props/SM_Bundles_Pack.blend.
"""
import importlib

import bpy  # noqa: F401

from kali_blender import tools_common as tc
from kali_blender import trash_common as trc

MATERIAL_NAME = "M_Bundles_Atlas"
ATLAS_FILES = {
    "albedo": "T_Bundles_Atlas_Albedo.png",
    "normal": "T_Bundles_Atlas_Normal.png",
    "mask": "T_Bundles_Atlas_Mask.png",
}
FBX_DIR = "unity/Assets/_Project/Props/Bundles/Meshes"
TEX_DIR = "unity/Assets/_Project/Props/Bundles/Textures"
BLEND_PATH = "blender/Modelling/Props/SM_Bundles_Pack.blend"
TRIS = (20, 100)

BUNDLE_MODULES = [
    "bundle_01_normal_kresek",
    "bundle_02_normal_botol",
    "bundle_03_normal_styrofoam",
    "bundle_04_normal_campur",
    "bundle_05_medis",
    "bundle_06_biohazard",
    # 30 Nov: branded Normal variants (same printed labels as the Props/Trash props, see labels.py), so the river
    # shows recognisable kampung trash. Still under 100 tris, waterline origin, M_Bundles_Atlas.
    "bundle_07_brand_indomy",
    "bundle_08_brand_moli",
    "bundle_09_brand_bingo",
    "bundle_10_brand_sari_boti",
    "bundle_11_brand_gudang_gula",
    "bundle_12_brand_sprit",
    "bundle_13_brand_lifeman",
    "bundle_14_brand_aquo",
    # 6 Dec stretch (plan_jc Priority 3): organic and bulky kampung waste, so the river is not only packaging.
    "bundle_15_eceng_gondok",
    "bundle_16_batang_pisang",
    "bundle_17_sandal_swallow",
    "bundle_18_ban_bekas",
    "bundle_19_kasur_kapuk",
]


def brand_pack(geo, xy, size, yaw, panel=("pack", "front"), side=0, tilt=0.0):
    """Floating flat pack / sachet / box: 6 faces, the TOP face carries the printed label (seen from the jetty)."""
    import math
    from mathutils import Matrix
    from kali_blender import trash_shapes as ts
    w, d, h = size
    geo.xform = (Matrix.Translation((xy[0], xy[1], 0.0)) @ Matrix.Rotation(math.radians(yaw), 4, "Z")
                 @ Matrix.Rotation(math.radians(tilt), 4, "X"))
    x0, y0, z0, x1, y1, z1 = -w / 2, -d / 2, -h / 2, w / 2, d / 2, h / 2
    ts.grid(geo, "label", (x0, y0, z1), (w, 0, 0), (0, d, 0), 1, 1, uv=lambda s, t: ts.panel_uv(*panel, 1 - s, 1 - t))   # label space is rotated 180 deg against this face: flip both so it reads from above
    ts.grid(geo, side, (x0, y0, z0), (0, d, 0), (w, 0, 0), 1, 1)
    ts.grid(geo, side, (x0, y0, z0), (w, 0, 0), (0, 0, h), 1, 1)
    ts.grid(geo, side, (x1, y1, z0), (-w, 0, 0), (0, 0, h), 1, 1)
    ts.grid(geo, side, (x0, y1, z0), (0, -d, 0), (0, 0, h), 1, 1)
    ts.grid(geo, side, (x1, y0, z0), (0, d, 0), (0, 0, h), 1, 1)
    geo.xform = None


def brand_bottle(geo, xy, length, radius, yaw, uv_fn, cap=1, segs=6, flat=1.0):
    """PET bottle lying on the water, label front facing up: base, printed body band, shoulder, cap disc.
    uv_fn = trash_shapes.wrap_uv or pair_uv (the label's layout)."""
    import math
    from mathutils import Matrix
    from kali_blender import trash_shapes as ts
    r, L = radius, length
    rings = [(0.0, r * 0.9, r * 0.9 * flat), (0.08 * L, r, r * flat), (0.70 * L, r, r * flat),
             (L, r * 0.38, r * 0.38 * flat)]                    # shoulder to neck in one band (tri budget)
    # lathe axis Z -> +X (Ry 90), label front -Y -> up (Rx -90), centred on its length, then placed
    geo.xform = (Matrix.Translation((xy[0], xy[1], 0.0)) @ Matrix.Rotation(math.radians(yaw), 4, "Z")
                 @ Matrix.Translation((-L / 2, 0, 0)) @ Matrix.Rotation(math.radians(-90), 4, "X")
                 @ Matrix.Rotation(math.radians(90), 4, "Y"))
    ts.lathe(geo, rings, segs, lambda k: "label" if k == 1 else 0,
             uv=uv_fn(rings[1][0], rings[2][0]), cap0=0, cap1=cap)
    geo.xform = None


def load_bundle_module(mod_name):
    return importlib.import_module(f"kali_blender.bundles.{mod_name}")


def build_bundle(mod_name, collection=None):
    mod = load_bundle_module(mod_name)
    obj = tc.assemble(mod.SPEC, mod.build(), material_name=MATERIAL_NAME)
    obj.pop("kali_tool_index", None)
    obj.pop("kali_head_dir", None)
    obj["kali_bundle_index"] = mod.SPEC["index"]
    if collection is not None:
        for c in list(obj.users_collection):
            c.objects.unlink(obj)
        collection.objects.link(obj)
    return obj


def validate_bundle(obj, spec):
    return trc.validate_trash(obj, spec, material=MATERIAL_NAME, prefab_prefix="PF_Trash_InstBundle_",
                              pivot="waterline", tris_range=TRIS, max_size=1.0)
