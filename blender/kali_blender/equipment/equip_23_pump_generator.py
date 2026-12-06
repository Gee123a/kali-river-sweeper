"""Pump generator (stretch, plan_jc Priority 3): a portable petrol engine water pump in a black tube frame, the
kind the kampung drags to the Pintu Air when the water rises - red engine, yellow fuel tank, alloy pump volute,
blue suction hose laid toward the river, recoil starter and muffler.

Origin = centre of the bbox bottom (base pivot): it stands on the bank or the sluice-gate deck. The hose runs to
-Y, so face -Y toward the water. Shares equipment atlas cell 2 with the warning beacon, on swatch rows 2-3
(swatch_base 8).
"""
import bpy  # must be first
import math
from mathutils import Matrix
from kali_blender import trash_shapes as ts

SPEC = {
    "index": 2,
    "swatch_base": 8,
    "name": "SM_Prop_PumpGenerator",
    "prefab": "PF_Prop_PumpGenerator",
    "label": "Portable petrol water pump in a tube frame, hose to the river",
    "head_dir": "-Z",  # not used; tools_common.assemble requires the key
    "pivot": "base",
    "tris": (150, 400),
    "palette": [
        ("#c81e1e", 0.0, 0.45),  # 0 red engine
        ("#1f1f1f", 0.3, 0.4),   # 1 black frame
        ("#a7adb4", 0.7, 0.4),   # 2 alloy pump, muffler guard
        ("#facc15", 0.0, 0.5),   # 3 yellow fuel tank
        ("#1d4ed8", 0.0, 0.4),   # 4 blue hose
    ],
}

FW, FD, FH = 0.52, 0.44, 0.46     # frame width (x), depth (y), height
T = 0.022                         # frame tube


def build():
    geo = ts.Geo()
    x0, x1, y0, y1 = -FW / 2, FW / 2, -FD / 2, FD / 2
    for y in (y0, y1 - T):                                                       # skid runners
        ts.box(geo, 1, (x0, y, 0.0), (x1, y + T, T * 1.5))
    for x in (x0, x1 - T):
        for y in (y0, y1 - T):                                                   # uprights
            ts.box(geo, 1, (x, y, T * 1.5), (x + T, y + T, FH))
        ts.box(geo, 1, (x, y0, FH - T), (x + T, y1, FH))                         # top rails (along y)
    ts.box(geo, 0, (-0.17, -0.12, 0.04), (0.11, 0.14, 0.28))                     # engine block
    ts.box(geo, 3, (-0.2, -0.15, 0.29), (0.16, 0.17, 0.4))                       # fuel tank
    geo.xform = Matrix.Translation((-0.19, 0.0, 0.17)) @ Matrix.Rotation(math.radians(-90), 4, "Y")
    ts.lathe(geo, [(0.0, 0.09, 0.09), (0.04, 0.09, 0.09)], 8, lambda k: 0, cap1=1)   # recoil starter, -X
    geo.xform = Matrix.Translation((0.11, 0.06, 0.2)) @ Matrix.Rotation(math.radians(90), 4, "Y")
    ts.lathe(geo, [(0.0, 0.045, 0.045), (0.11, 0.045, 0.045)], 6, lambda k: 2, cap1=1)  # muffler
    geo.xform = Matrix.Translation((0.17, -0.06, 0.13)) @ Matrix.Rotation(math.radians(90), 4, "Y")
    ts.lathe(geo, [(-0.06, 0.1, 0.1), (0.05, 0.1, 0.1)], 8, lambda k: 2, cap0=2, cap1=2)   # pump volute
    geo.xform = Matrix.Translation((0.2, -0.06, 0.13)) @ Matrix.Rotation(math.radians(90), 4, "X")
    ts.lathe(geo, [(0.0, 0.035, 0.035), (0.08, 0.035, 0.035)], 6, lambda k: 2)          # suction stub, -Y
    geo.xform = Matrix.Translation((0.2, -0.14, 0.13)) @ Matrix.Rotation(math.radians(90), 4, "X")
    ts.lathe(geo, [(0.0, 0.045, 0.045), (0.12, 0.045, 0.045), (0.28, 0.045, 0.045)], 6, lambda k: 4, cap1=4)
    geo.xform = None
    # the hose sags to the ground away from the pump
    geo.deform(lambda co: (co.x, co.y, max(co.z - max(-0.16 - co.y, 0.0) * 0.6, co.z - 0.085)),
               geo.select(lambda co: co.y < -0.16 and co.x > 0.14))
    geo.recentre(base=True)
    return geo.objects(SPEC["name"])
