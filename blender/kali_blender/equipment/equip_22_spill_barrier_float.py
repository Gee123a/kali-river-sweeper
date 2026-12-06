"""Spill barrier float (stretch, plan_jc Priority 3): a 2 m section of yellow containment boom for the Pos Medis B3
spill corner - round yellow float with two red-white reflective bands, orange skirt below, steel end plates and
tow rings. Brighter and thinner than the orange Trash Boom, so the two read apart on the water.

Origin = WATERLINE (float axis on the water surface, centred), like PF_Prop_TrashBoomSegment: chain copies end to
end along x (2.12 m pitch). Shares equipment atlas cell 4 with the Trash Boom, on swatch rows 2-3 (swatch_base 8).
"""
import bpy  # must be first
import math
from mathutils import Matrix
from kali_blender import trash_shapes as ts

SPEC = {
    "index": 4,
    "swatch_base": 8,
    "name": "SM_Prop_SpillBarrierFloat",
    "prefab": "PF_Prop_SpillBarrierFloat",
    "label": "Yellow spill containment boom section: float, reflective bands, skirt, tow rings",
    "head_dir": "-Z",  # not used; tools_common.assemble requires the key
    "pivot": "waterline",
    "tris": (150, 400),
    "max_size": 2.5,
    "palette": [
        ("#facc15", 0.0, 0.5),   # 0 yellow float
        ("#e11d2a", 0.0, 0.5),   # 1 red reflective band
        ("#f97316", 0.0, 0.35),  # 2 orange skirt
        ("#8d949b", 0.8, 0.45),  # 3 steel end plate, rings
    ],
}

HALF = 1.0
R = 0.11


def build():
    geo = ts.Geo()
    geo.xform = Matrix.Rotation(math.radians(90), 4, "Y")          # lathe axis Z -> X
    rings = [(-HALF, 0.06), (-0.95, R), (-0.42, R), (-0.36, R), (0.36, R), (0.42, R), (0.95, R), (HALF, 0.06)]
    ts.lathe(geo, [(z, r, r) for z, r in rings], 8, lambda k: 1 if k in (2, 4) else 0, cap0=0, cap1=0)
    geo.xform = None
    ts.grid(geo, 2, (-0.95, 0.0, -0.36), (1.9, 0, 0), (0, 0, 0.27), 2, 1)       # skirt, both faces
    ts.grid(geo, 2, (0.95, 0.0, -0.36), (-1.9, 0, 0), (0, 0, 0.27), 2, 1)
    for s in (-1, 1):
        xa, xb = sorted((s * (HALF - 0.02), s * (HALF + 0.02)))
        ts.box(geo, 3, (xa, -0.05, -0.30), (xb, 0.05, 0.08))                           # end plate down the skirt
        geo.xform = Matrix.Translation((s * (HALF + 0.06), 0, 0.02)) @ Matrix.Rotation(math.radians(90), 4, "X")
        ts.torus(geo, 3, 0.035, 0.01, 6, 3)                                      # tow ring
        geo.xform = None
    geo.recentre(keep_z=True)                                  # waterline stays at z = 0
    return geo.objects(SPEC["name"])
