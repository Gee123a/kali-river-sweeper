"""Split the combined *_Pack.blend files into one .blend per asset (Wesley 7 Dec 2026), so an asset is easy to find.

    blender -b --factory-startup -P blender/Scripts/split_packs.py                 # every pack
    blender -b --factory-startup -P blender/Scripts/split_packs.py -- env tools    # only these packs

The packs stay the source of truth (the build scripts write them); this only copies each asset out of its pack:
    Modelling/Environment/SM_Env_Pack.blend -> Modelling/Environment/Bangunan/Gudang_Pengepul.blend
    Modelling/Props/SM_Tools_Pack.blend     -> Modelling/Props/Tools/01_Sendok_Makan_Bengkok.blend  (and Trash, Bundles,
                                                Products, Equipment the same way, numbered like their build modules)
File names are for people: the prefix (SM_Env_, SM_Tool_ ...) is dropped and words get underscores. The asset INSIDE
keeps its real name (SM_Env_GudangPengepul), so FBX export and Unity are unchanged. Each folder gets a DAFTAR_ISI.md
saying which file holds which asset. Old split files are deleted first (packs are never touched).
wesley_env/build_env.py runs the env split by itself after every build; run this script after blender/Scripts/build_all.py
to refresh the props. A pack with one collection per asset (JC's packs) splits per collection; a pack without
collections (SM_Env_Pack) splits per top-level object, children included. PREVIEW_ copies and *_Preview grids are skipped.
"""
import os
import re
import sys

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
BLENDER_DIR = os.path.dirname(HERE)

PACKS = {
    "env": ("Modelling/Environment/SM_Env_Pack.blend", "Modelling/Environment"),
    "tools": ("Modelling/Props/SM_Tools_Pack.blend", "Modelling/Props/Tools"),
    "trash": ("Modelling/Props/SM_Trash_Pack.blend", "Modelling/Props/Trash"),
    "bundles": ("Modelling/Props/SM_Bundles_Pack.blend", "Modelling/Props/Bundles"),
    "products": ("Modelling/Props/SM_Products_Pack.blend", "Modelling/Props/Products"),
    "equipment": ("Modelling/Props/SM_Equipment_Pack.blend", "Modelling/Props/Equipment"),
}

# Build-module folder per prop pack: tools/tool_01_sendok_makan_bengkok.py builds SM_Tool_SendokMakanBengkok,
# so that asset's file becomes 01_Sendok_Makan_Bengkok.blend.
MODULE_DIRS = {"tools": "tools", "trash": "trash", "bundles": "bundles", "products": "products", "equipment": "equipment"}
PREFIXES = ("SM_Trash_InstBundle_", "SM_Env_TrashPiece_", "SM_Env_", "SM_Tool_", "SM_Trash_", "SM_Product_", "SM_Prop_")

# Environment sub-folders, matched on the name after "SM_Env_" (first match wins).
ENV_CATEGORIES = (
    ("Bangunan", ("BankSampah", "KoperasiDesa", "PosMedisB3", "KarantinaBiohazard", "GudangPengepul", "WarungMadura",
                  "WarungStall", "Rumah", "PosRonda", "HalteTruk", "DropOff")),
    ("Infrastruktur", ("PintuAir", "Jembatan", "Dermaga", "Jetty", "TanggaCuci", "JalanSetapak", "Pagar", "Landasan",
                       "TiangNyangkut")),
    ("Papan", ("Papan", "Panah", "TiangPapanArah", "TandaLantai")),
    ("Lampu", ("Lampu",)),
    ("Alam", ("RiverValleyTerrain", "BackdropHills", "Alang", "Bambu", "Batu", "Pohon", "Rumput", "Semak")),
    ("Landmark", ("GunungSampah", "Medali")),
    ("Sampah", ("TrashPiece",)),
)


def env_category(name):
    short = name[len("SM_Env_"):] if name.startswith("SM_Env_") else name
    for folder, keys in ENV_CATEGORIES:
        if any(short.startswith(k) for k in keys):
            return folder
    return "Lainnya"


def readable(name):
    """SM_Env_PintuAirSiaga1 -> Pintu_Air_Siaga_1, SM_Env_PosMedisB3 -> Pos_Medis_B3."""
    for p in PREFIXES:
        if name.startswith(p):
            name = name[len(p):]
            break
    name = re.sub(r"(?<=[a-z])(?=[A-Z0-9])|(?<=[0-9])(?=[A-Za-z])", "_", name)
    return re.sub(r"_+", "_", name).strip("_")


def module_names(key):
    """{asset name: '01_Sendok_Makan_Bengkok'} read from the build modules' SPEC names (plain text, no import)."""
    folder = os.path.join(HERE, "kali_blender", MODULE_DIRS.get(key, "-"))
    out = {}
    if not os.path.isdir(folder):
        return out
    for fn in sorted(os.listdir(folder)):
        m = re.match(r"[a-z]+_(\d\d)_(.+)\.py$", fn)
        if not m:
            continue
        with open(os.path.join(folder, fn), encoding="utf-8") as f:
            spec = re.search(r'"name":\s*"([^"]+)"', f.read())
        if spec:
            words = "_".join(w if w[:1].isdigit() else w.capitalize() for w in m.group(2).split("_"))
            out[spec.group(1)] = m.group(1) + "_" + words
    return out


def _clean(folder):
    """Delete the split files a previous run left in folder (one file at a time; *_Pack.blend is never touched)."""
    if not os.path.isdir(folder):
        return
    for fn in os.listdir(folder):
        if (fn.endswith(".blend") or fn.endswith(".blend1")) and "_Pack." not in fn:
            os.remove(os.path.join(folder, fn))
    if not os.listdir(folder):
        os.rmdir(folder)


def _index(folder, rows):
    """DAFTAR_ISI.md: which readable file holds which asset."""
    lines = ["# Daftar isi " + os.path.basename(os.path.normpath(folder)), "",
             "Dibuat otomatis oleh `blender/Scripts/split_packs.py`. Nama file untuk dibaca orang; nama aset di dalamnya",
             "tetap nama aslinya (dipakai FBX dan Unity).", "", "| File | Aset di dalamnya |", "|---|---|"]
    lines += ["| `%s` | `%s` |" % (f, a) for f, a in sorted(rows)]
    with open(os.path.join(folder, "DAFTAR_ISI.md"), "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")


def _descendants(ob):
    out = [ob]
    for child in ob.children:
        out.extend(_descendants(child))
    return out


def _write(path, name, objects=None, collection=None):
    """Write one asset into its own .blend: a scene holding just that asset (and what it needs: meshes, materials,
    images). Nothing else from the pack comes along."""
    scene = bpy.data.scenes.new(name)
    if collection is not None:
        scene.collection.children.link(collection)
    for ob in objects or ():
        scene.collection.objects.link(ob)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.data.libraries.write(path, {scene}, fake_user=True, compress=True)
    bpy.data.scenes.remove(scene)


def split_loaded(key, out_dir):
    """Split the pack that is open right now. Returns the repo-relative paths written."""
    if key == "env":
        for folder, _ in ENV_CATEGORIES + (("Lainnya", ()),):
            _clean(os.path.join(out_dir, folder))
    else:
        _clean(out_dir)
    numbered = module_names(key)
    written, rows = [], {}
    asset_colls = [c for c in bpy.data.collections if not c.name.endswith("_Preview")]
    if asset_colls:
        items = [(c.name, "", dict(collection=c)) for c in asset_colls]
    else:
        items = [(ob.name, env_category(ob.name) if key == "env" else "", dict(objects=_descendants(ob)))
                 for ob in bpy.data.objects if ob.parent is None and not ob.name.startswith("PREVIEW_")]
    for name, sub, what in items:
        fname = numbered.get(name) or readable(name)
        path = os.path.join(out_dir, sub, fname + ".blend")
        _write(path, name, **what)
        written.append(path)
        rows.setdefault(os.path.join(out_dir, sub), []).append((fname + ".blend", name))
    for folder, r in rows.items():
        _index(folder, r)
    return written


def split(keys):
    report = {}
    for key in keys:
        pack, out = PACKS[key]
        pack_path = os.path.join(BLENDER_DIR, pack)
        if not os.path.exists(pack_path):
            report[key] = "missing " + pack
            continue
        bpy.ops.wm.open_mainfile(filepath=pack_path)
        report[key] = len(split_loaded(key, os.path.join(BLENDER_DIR, out)))
    return report


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    print("SPLIT", split([a for a in args if a in PACKS] or list(PACKS)))
