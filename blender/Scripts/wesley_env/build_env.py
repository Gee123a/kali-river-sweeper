"""Build Wesley's environment meshes headlessly (Blender 5.3 / bpy wheel).

    blender -b -P blender/Scripts/wesley_env/build_env.py                      # everything
    blender -b -P blender/Scripts/wesley_env/build_env.py -- pintu_air         # only re-export these FBX
    blender -b -P blender/Scripts/wesley_env/build_env.py -- textures          # only regenerate textures
    blender -b -P blender/Scripts/wesley_env/build_env.py -- dressing          # only re-layout lamps + plants (env_dressing.json)

Every mesh is always rebuilt into blender/Modelling/Environment/SM_Env_Pack.blend; only the selected assets are
re-exported (FBX files embed a timestamp, so untouched assets keep a clean git diff).

Outputs (repo-relative):
    unity/Assets/_Project/Environment/Meshes/SM_Env_*.fbx
    unity/Assets/_Project/Environment/Textures/T_Env_*.png
    blender/Modelling/Environment/SM_Env_Pack.blend
"""
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
SCRIPTS_DIR = os.path.dirname(HERE)            # blender/Scripts (holds kali_blender + wesley_env)
BLENDER_DIR = os.path.dirname(SCRIPTS_DIR)     # blender/
ROOT = os.path.dirname(BLENDER_DIR)
sys.path.insert(0, SCRIPTS_DIR)

import bpy  # noqa: E402  (must be imported before bmesh / mathutils)
from kali_blender.export_fbx import FBX_SETTINGS  # noqa: E402  same settings as JC's exports
from wesley_env import bank_sampah, bukit, medali, dropoff, dropoff_sampah, ekskavator, kampung_kit, dermaga, dressing, lampu, landmark, layanan, vegetasi, gudang_pengepul, gunung_sampah, karantina_biohazard, koperasi_desa, latar_luar, pos_medis_b3, rumah_panggung, rumah_varian, jembatan, pintu_air, terrain, textures, trash_pieces, warung_madura  # noqa: E402

ENV_DIR = os.path.join(ROOT, "unity", "Assets", "_Project", "Environment")
MESH_DIR = os.path.join(ENV_DIR, "Meshes")
TEX_DIR = os.path.join(ENV_DIR, "Textures")
BLEND_PATH = os.path.join(BLENDER_DIR, "Modelling", "Environment", "SM_Env_Pack.blend")

ASSETS = {
    "terrain": terrain,
    "pintu_air": pintu_air,
    "gunung_sampah": gunung_sampah,
    "jembatan": jembatan,
    "trash_pieces": trash_pieces,
    "bank_sampah": bank_sampah,
    "koperasi_desa": koperasi_desa,
    "pos_medis_b3": pos_medis_b3,
    "karantina_biohazard": karantina_biohazard,
    "warung_madura": warung_madura,
    "gudang_pengepul": gudang_pengepul,
    "dermaga": dermaga,
    "rumah_panggung": rumah_panggung,
    "rumah_varian": rumah_varian,
    "lampu": lampu,
    "vegetasi": vegetasi,
    "landmark": landmark,
    "layanan": layanan,
    "bukit": bukit,
    "kampung_kit": kampung_kit,
    "dropoff": dropoff,
    "dropoff_sampah": dropoff_sampah,
    "ekskavator": ekskavator,
    "medali": medali,
    "latar_luar": latar_luar,
}


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system = "METRIC"
    bpy.context.scene.unit_settings.scale_length = 1.0


def export(obs, name):
    """Export one object (or a list of objects) into <name>.fbx.

    Ctrl+A > All Transforms, except that a child keeps its location: its origin is a pivot
    (the drawbridge leaves turn about their hinge)."""
    obs = obs if isinstance(obs, list) else [obs]
    for ob in obs:
        bpy.ops.object.select_all(action="DESELECT")
        ob.select_set(True)
        bpy.context.view_layer.objects.active = ob
        bpy.ops.object.transform_apply(location=ob.parent is None, rotation=True, scale=True)
    bpy.ops.object.select_all(action="DESELECT")
    for ob in obs:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]
    os.makedirs(MESH_DIR, exist_ok=True)
    path = os.path.join(MESH_DIR, name + ".fbx")
    bpy.ops.export_scene.fbx(filepath=path, **FBX_SETTINGS)
    return os.path.relpath(path, ROOT)


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    selected = set(args) or set(ASSETS) | {"textures"}
    reset_scene()
    report = []
    if "textures" in selected:
        report.append({"textures": [os.path.relpath(p, ROOT) for p in textures.build_all(TEX_DIR)]})
    if "dressing" in selected:
        report.append({"dressing": dressing.build()})
    for key, module in ASSETS.items():
        ob = module.build()
        info = module.stats(ob)
        if key in selected:
            info["fbx"] = export(ob, getattr(module, "FBX_NAME", module.NAME))
        report.append(info)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH)
    # One .blend per asset next to the pack (Modelling/Environment/<Kategori>/SM_Env_*.blend), refreshed every build.
    import split_packs
    report.append({"per_asset_blends": split_packs.split_loaded("env", os.path.dirname(BLEND_PATH))})
    report[-1]["per_asset_blends"] = len(report[-1]["per_asset_blends"])
    print(json.dumps(report, indent=2))


if __name__ == "__main__":
    main()
