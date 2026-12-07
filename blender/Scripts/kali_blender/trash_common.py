"""Shared helpers for floating trash props (docs/PRD.md section 4, AGENTS.md budgets).

Same atlas scheme as tools_common (5x4 cells, 4x4 colour swatches per cell) but its own
material / textures: M_Trash_Atlas + T_Trash_Atlas_{Albedo,Normal,Mask}.png (2048x2048).

Rules checked by validate_trash:
  * 150 - 400 triangles.
  * Object origin (0,0,0) = centre of the bounding box (rigidbody / buoyancy pivot), within 0.02 m.
  * Transforms applied, one material M_Trash_Atlas, UVs inside the prop's atlas cell.

Trash module contract (blender/Scripts/kali_blender/trash/trash_XX_name.py):
    SPEC = {"index": 1, "name": "SM_Trash_MedicalBag", "prefab": "PF_Trash_MedicalBag",
            "label": "...", "palette": [("#eab308", 0.0, 0.4), ...]}
    def build():  -> [part objects tagged with tools_common.tag(obj, swatch)]

Branded props add SPEC["label_art"] = {"name": "indomy", "rows": 3}: the bottom `rows` swatch rows of the
cell hold that printed label (labels.render_label, dirty by default), the palette keeps the rows above it
(max 4 * (4 - rows) swatches). Their printed parts come from trash_shapes.Geo.objects() (UVs in label space).
"""
import importlib

import bpy  # noqa: F401
from mathutils import Vector

from kali_blender import tools_common as tc

TRI_MIN, TRI_MAX = 150, 400
PIVOT_TOLERANCE = 0.02
MATERIAL_NAME = "M_Trash_Atlas"
ATLAS_FILES = {
    "albedo": "T_Trash_Atlas_Albedo.png",
    "normal": "T_Trash_Atlas_Normal.png",
    "mask": "T_Trash_Atlas_Mask.png",
}
FBX_DIR = "unity/Assets/_Project/Props/Trash/Meshes"
TEX_DIR = "unity/Assets/_Project/Props/Trash/Textures"
BLEND_PATH = "blender/Modelling/Props/SM_Trash_Pack.blend"

TRASH_MODULES = [
    "trash_01_medical_bag",
    "trash_02_syringe_box",
    "trash_03_bungkus_indomy",
    "trash_04_sachet_kecap_bingo",
    "trash_05_sachet_moli",
    "trash_06_botol_lifeman",
    "trash_07_bungkus_sari_boti",
    "trash_08_bungkus_risol",
    "trash_09_styrofoam_makanan",
    "trash_10_botol_sprit",
    "trash_11_kotak_rokok",
    "trash_12_aqua_bottle_600ml",
    "trash_13_aqua_galon_19l",
    "trash_14_biohazard_drum",
    "trash_15_bundle_kresek",
    "trash_16_raft_botol",
    "trash_17_slab_styrofoam",
    "trash_18_bundle_medis",
    "trash_19_drum_biohazard",
]


def load_trash_module(mod_name):
    return importlib.import_module(f"kali_blender.trash.{mod_name}")


def build_trash(mod_name, collection=None):
    mod = load_trash_module(mod_name)
    obj = tc.assemble(mod.SPEC, mod.build(), material_name=MATERIAL_NAME)
    obj.pop("kali_tool_index", None)
    obj.pop("kali_head_dir", None)
    obj["kali_trash_index"] = mod.SPEC["index"]
    obj["kali_prefab"] = mod.SPEC["prefab"]
    if collection is not None:
        for c in list(obj.users_collection):
            c.objects.unlink(obj)
        collection.objects.link(obj)
    return obj


def validate_trash(obj, spec, material=MATERIAL_NAME, prefab_prefix="PF_Trash_", pivot=None,
                   tris_range=None, max_size=None):
    """Shared prop checks (products / equipment reuse them with their own material, prefix, pivot, budget, size).
    pivot: "centre" bbox centre, "base" centre of the bbox bottom, "floor" a mount point on the floor plane,
    "waterline" bbox centre in x/y with the origin height ON the water surface (mesh crosses z = 0)."""
    # per-asset overrides from SPEC (trash bundles float on a waterline pivot with a bigger budget)
    pivot = pivot or spec.get("pivot", "centre")
    tris_range = tris_range or spec.get("tris", (TRI_MIN, TRI_MAX))
    max_size = max_size or spec.get("max_size", 1.5)
    issues = []
    me = obj.data
    tris = tc.tri_count(obj)
    if not tris_range[0] <= tris <= tris_range[1]:
        issues.append(f"tris {tris} outside {tris_range[0]}-{tris_range[1]}")
    if obj.name != spec["name"]:
        issues.append(f"name {obj.name} != {spec['name']}")
    if not spec.get("prefab", "").startswith(prefab_prefix):
        issues.append(f"SPEC['prefab'] must start with {prefab_prefix}")
    if any(abs(v) > 1e-6 for v in obj.location) or any(abs(v) > 1e-6 for v in obj.rotation_euler) \
            or any(abs(v - 1) > 1e-6 for v in obj.scale):
        issues.append("transforms not applied")
    if len(me.materials) != 1 or me.materials[0] is None or me.materials[0].name != material:
        issues.append(f"materials {[m.name if m else None for m in me.materials]} != [{material}]")
    art = spec.get("label_art")
    if art:
        if not 1 <= art.get("rows", 0) <= 3:
            issues.append("label_art rows must be 1-3")
        elif len(spec["palette"]) > 4 * (4 - art["rows"]):
            issues.append(f"palette has {len(spec['palette'])} swatches, label leaves room for {4 * (4 - art['rows'])}")
    if not me.uv_layers:
        issues.append("no UV layer")
    else:
        u0, v0, u1, v1 = tc.cell_rect(spec["index"])
        eps = 1e-5
        bad = sum(1 for d in me.uv_layers.active.data
                  if not (u0 - eps <= d.uv.x <= u1 + eps and v0 - eps <= d.uv.y <= v1 + eps))
        if bad:
            issues.append(f"{bad} UVs outside atlas cell {spec['index']}")
    if not me.vertices:
        return issues + ["empty mesh"]
    lo = Vector((min(v.co[i] for v in me.vertices) for i in range(3)))
    hi = Vector((max(v.co[i] for v in me.vertices) for i in range(3)))
    centre = (lo + hi) / 2
    if pivot == "base":
        centre.z = lo.z            # standing prop: origin at the middle of its footprint, on the ground
    elif pivot == "floor":
        centre = Vector((0.0, 0.0, lo.z))   # origin on the floor plane at a named point (post base, spin axis)
    elif pivot == "grip":
        centre = Vector((0.0, 0.0, 0.0))    # held prop: origin at the hand grip (checked by the caller)
    elif pivot == "waterline":
        centre.z = 0.0                      # floats: origin on the water surface, part above and part below
        if not lo.z < 0.0 < hi.z:
            issues.append(f"waterline z=0 is not inside the mesh height ({lo.z:.3f} .. {hi.z:.3f})")
    if centre.length > PIVOT_TOLERANCE:
        issues.append(f"origin not at bbox {pivot} (offset {tuple(round(c, 3) for c in centre)})")
    size = max(hi - lo)
    if not 0.05 <= size <= max_size:
        issues.append(f"implausible size {size:.2f} m")
    return issues
