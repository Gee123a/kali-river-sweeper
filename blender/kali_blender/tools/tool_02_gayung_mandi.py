"""Gayung mandi - classic Indonesian plastic bath dipper.

Solid-walled cup (no holes) with a thick rolled rim. A straight plastic handle runs along +Z
from a hollow-looking end ring (grip at the origin) into the cup's side wall just under the
rim, like the real dipper. The cup sits at the +Z end of the handle with its axis on X and
its opening on +X, tilted CUP_TILT deg back towards the grip.
7 Dec: the hand (ToolHolder + the controller's Euler(65, -8, 0)) turns tool +X up, so the open
side now faces up and the dipper scoops and lifts water. It used to open on +Y, which faced
right in first person, with the cup beside the handle instead of at its end.
"""
import bpy  # must be first
from math import radians
from mathutils import Matrix
from kali_blender import tools_common as tc

SPEC = {
    "index": 2,
    "name": "SM_Tool_GayungMandi",
    "label": "Gayung mandi (bath dipper)",
    "head_dir": "+Z",
    "palette": [
        ("#2e6fb0", 0.0, 0.35),  # 0 blue plastic cup
        ("#1f4f8a", 0.0, 0.30),  # 1 darker handle and web
        ("#e6e3da", 0.0, 0.40),  # 2 off-white rim bead
    ],
}

CUP_R = 0.075
CUP_H = 0.13
HANDLE_R = 0.011
H_BOT, H_TOP = -0.08, 0.10              # handle from the butt ring into the cup wall (0.18 m)
CUP_Z = H_TOP + CUP_R - 0.006           # cup axis height: the handle end sinks into the side wall
CUP_X = -(CUP_H / 2 - 0.028)            # handle axis meets the wall 2.8 cm under the rim
RIM_X = CUP_X + CUP_H / 2
CUP_TILT = 15                           # handle rises from the rim towards the hand, like the real one: the
                                        # cup stays upright while the player looks down at the water (~25 deg)


def _add(op, **kw):
    getattr(bpy.ops.mesh, "primitive_%s_add" % op)(**kw)
    return bpy.context.object


def build():
    parts = []
    on_x = (0, radians(90), 0)          # cylinder / torus axis along X

    # cup wall: open tube with its axis along X (opening faces +X)
    wall = _add("cylinder", vertices=16, radius=CUP_R, depth=CUP_H, end_fill_type="NOTHING",
                location=(CUP_X, 0, CUP_Z), rotation=on_x)
    parts.append(tc.tag(wall, 0))

    # closed base of the cup (the -X end)
    base = _add("cylinder", vertices=16, radius=CUP_R, depth=0.004,
                location=(CUP_X - CUP_H / 2 + 0.002, 0, CUP_Z), rotation=on_x)
    parts.append(tc.tag(base, 0))

    # thick rolled rim around the opening
    rim = _add("torus", major_segments=16, minor_segments=4, major_radius=CUP_R,
               minor_radius=0.0085, location=(RIM_X, 0, CUP_Z), rotation=on_x)
    parts.append(tc.tag(rim, 2))

    joint = (0, 0, CUP_Z - CUP_R)       # where the handle meets the side wall
    tilt = Matrix.Translation(joint) @ Matrix.Rotation(radians(CUP_TILT), 4, "Y") @ Matrix.Translation(tuple(-c for c in joint))
    for p in parts:
        p.matrix_world = tilt @ p.matrix_world

    # straight plastic handle along Z, its top end inside the cup's side wall
    handle = _add("cylinder", vertices=10, radius=HANDLE_R, depth=H_TOP - H_BOT,
                  location=(0, 0, (H_TOP + H_BOT) / 2))
    parts.append(tc.tag(handle, 1))

    # hollow-looking end of the handle (ring)
    end_ring = _add("torus", major_segments=12, minor_segments=4, major_radius=0.0115,
                    minor_radius=0.003, location=(0, 0, H_BOT))
    parts.append(tc.tag(end_ring, 1))

    # reinforcing web under the handle joint, bridging the handle's underside and the cup wall
    web = _add("cube", size=2, location=(-0.014, 0, H_TOP - 0.004))
    web.scale = (0.014, 0.007, 0.014)
    web.rotation_euler = (0, radians(45), 0)
    parts.append(tc.tag(web, 1))

    return parts
