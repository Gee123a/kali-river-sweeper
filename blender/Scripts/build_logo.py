"""KALI logo: the word KALI knocked together from nailed wooden planks (kampung jetty boards), its feet in a teal
river with floating trash and a bamboo serok scooping a bottle, "PENYAPU SUNGAI" painted on a nailed plank sign.

    blender -b --factory-startup -P blender/Scripts/build_logo.py

Outputs in unity/Assets/_Project/Branding/ (transparent PNG, 2048 px wide):
    T_Logo_KALI.png        the logo (reads on light and dark backgrounds: wood and water carry their own colour)
sign() still builds the optional "PENYAPU SUNGAI" board: call build(True) to get it back.
Source: blender/Modelling/Branding/KALI_Logo.blend (kept out of Assets so Unity does not import it as a model) + this script.
Every shape is placed by hand below; the only jitter comes from a fixed seed, so a rebuild gives the same picture.
"""
import math
import os
import random

import bpy
from mathutils import Euler, Vector

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))  # blender/Scripts -> repo
FONTS = os.path.join(ROOT, "unity/Assets/_Project/UI/Fonts")
OUT = os.path.join(ROOT, "unity/Assets/_Project/Branding")
WIDTH_PX = 2048
PW, PT = 0.21, 0.07              # plank width and thickness (cap height = 1.0)
WOODS = ["#B9824B", "#A06A3A", "#C99560", "#8E5C31"]
INK = "#2A1A0E"                  # paint on the sign
WATER, FOAM = "#1B6B63", "#7FD1C4"
rnd = random.Random(7)


def srgb(h):
    h = h.lstrip("#")
    c = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return (*[x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c], 1.0)


def mat_flat(name, hexstr, rough=0.8):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = srgb(hexstr)
    b.inputs["Roughness"].default_value = rough
    return m


def mat_wood(name, hexstr, seed):
    """Plank: base colour with long grain streaks along local X."""
    m = mat_flat(name, hexstr)
    nt = m.node_tree
    N, L = nt.nodes.new, nt.links.new
    bsdf = nt.nodes["Principled BSDF"]
    tc = N("ShaderNodeTexCoord")
    mp = N("ShaderNodeMapping")
    mp.inputs["Scale"].default_value = (0.6, 9.0, 1.0)          # stretch the bands along the plank length
    mp.inputs["Location"].default_value = (seed * 3.1, seed * 1.7, 0)
    L(tc.outputs["Object"], mp.inputs["Vector"])
    wave = N("ShaderNodeTexWave")
    wave.wave_type = "BANDS"
    wave.bands_direction = "Y"
    wave.inputs["Scale"].default_value = 2.2
    wave.inputs["Distortion"].default_value = 6.0
    wave.inputs["Detail"].default_value = 3.0
    L(mp.outputs["Vector"], wave.inputs["Vector"])
    ramp = N("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position = 0.45
    ramp.color_ramp.elements[0].color = tuple(c * 0.72 for c in srgb(hexstr)[:3]) + (1,)
    ramp.color_ramp.elements[1].color = srgb(hexstr)
    L(wave.outputs["Fac"], ramp.inputs["Fac"])
    L(ramp.outputs["Color"], bsdf.inputs["Base Color"])
    return m


WOOD_MATS = []
MATS = {}


def plank(p0, p1, z, mat_i=None, width=PW):
    """Box plank from p0 to p1 (2D, cap-height units) at depth z, small hand-made wobble, bevelled edges."""
    p0, p1 = Vector((*p0, 0)), Vector((*p1, 0))
    d = p1 - p0
    bpy.ops.mesh.primitive_cube_add(size=1)
    ob = bpy.context.active_object
    ob.scale = (d.length, width, PT)
    ob.location = (*((p0 + p1) / 2).to_tuple()[:2], z)
    ob.rotation_euler = (0, 0, math.atan2(d.y, d.x) + math.radians(rnd.uniform(-1.2, 1.2)))
    bpy.ops.object.transform_apply(scale=True)
    bev = ob.modifiers.new("bev", "BEVEL")
    bev.width = 0.012
    bev.segments = 2
    ob.data.materials.append(WOOD_MATS[rnd.randrange(len(WOODS)) if mat_i is None else mat_i])
    return ob, p0, p1, z


def nail(x, y, z):
    bpy.ops.mesh.primitive_cylinder_add(radius=0.022, depth=0.012, vertices=12, location=(x, y, z + PT / 2 + 0.004))
    bpy.context.active_object.data.materials.append(MATS["nail"])


def nails_on(pl, at=(0.14, 0.86)):
    _, p0, p1, z = pl
    n = (p1 - p0).normalized()
    side = Vector((-n.y, n.x, 0)) * PW * 0.22
    for t in at:
        q = p0.lerp(p1, t)
        nail(*(q + side).to_tuple()[:2], z)
        nail(*(q - side).to_tuple()[:2], z)


def letters():
    """K A L I from planks. x offsets by hand; z layers so crossing planks overlap cleanly."""
    z0, z1, z2 = 0.0, PT, 2 * PT
    nails_on(plank((0.10, -0.02), (0.13, 1.04), z0, 0), (0.08, 0.5, 0.92))           # K
    nails_on(plank((0.17, 0.47), (0.66, 1.0), z1, 2), (0.12, 0.9))
    nails_on(plank((0.22, 0.56), (0.68, -0.01), z2, 1), (0.88,))
    ax = 0.86                                                                       # A
    plank((ax + 0.02, -0.02), (ax + 0.33, 1.02), z0, 3)
    plank((ax + 0.66, -0.02), (ax + 0.30, 1.03), z1, 0)
    nails_on(plank((ax + 0.08, 0.37), (ax + 0.60, 0.39), z2, 2, width=PW * 0.85), (0.12, 0.88))
    nail(ax + 0.32, 0.93, z1)
    lx = 1.72                                                                       # L
    nails_on(plank((lx + 0.11, 1.03), (lx + 0.09, -0.02), z0, 1), (0.1, 0.5))
    nails_on(plank((lx + 0.02, 0.21), (lx + 0.66, 0.19), z1, 3), (0.1, 0.9))
    ix = 2.55                                                                       # I, a touch crooked
    nails_on(plank((ix + 0.09, -0.02), (ix + 0.14, 1.04), z0, 2), (0.1, 0.9))
    return 0.0, ix + 0.26


def flat_shape(name, pts, z, mat):
    me = bpy.data.meshes.new(name)
    me.from_pydata([(x, y, z) for x, y in pts], [], [list(range(len(pts)))])
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    ob.data.materials.append(mat)


def water(x0, x1):
    """Teal river band across the feet of the letters with a foam line, in front of the planks."""
    n, lvl, amp = 64, 0.05, 0.022
    top = [(x0 + (x1 - x0) * i / n, lvl + amp * math.sin(i * 0.9)) for i in range(n + 1)]
    flat_shape("water", top + [(x1, -0.16), (x0, -0.16)], 0.3, MATS["water"])
    flat_shape("foam", [(x, y + 0.012) for x, y in top] + [(x, y - 0.018) for x, y in reversed(top)], 0.301,
               MATS["foam"])
    return lvl


def prop(prim, loc, scale, rot, hexstr, **kw):
    getattr(bpy.ops.mesh, prim)(location=loc, **kw)
    ob = bpy.context.active_object
    ob.scale = scale
    ob.rotation_euler = rot
    ob.data.materials.append(mat_flat("p" + hexstr, hexstr, 0.4))
    bpy.ops.object.shade_smooth()
    return ob


def trash(lvl):
    """A few readable river things bobbing on the line: bottle, kresek, styrofoam, can."""
    z, r90 = 0.32, math.radians(90)
    prop("primitive_cylinder_add", (0.55, lvl + 0.01, z), (0.035, 0.035, 0.11), (0, r90, math.radians(-12)), "#4CAF50",
         vertices=12)
    prop("primitive_cylinder_add", (0.665, lvl + 0.03, z), (0.016, 0.016, 0.02), (0, r90, math.radians(-12)), "#E53935",
         vertices=10)
    prop("primitive_uv_sphere_add", (1.48, lvl + 0.02, z), (0.07, 0.045, 0.03), (0, 0, math.radians(15)), "#D84343",
         segments=12, ring_count=8)
    prop("primitive_cube_add", (2.25, lvl + 0.015, z), (0.06, 0.03, 0.02), (0, 0, math.radians(-8)), "#F4F2EC", size=1.0)
    prop("primitive_cylinder_add", (2.42, lvl + 0.02, z), (0.025, 0.025, 0.05), (0, r90, math.radians(20)), "#1E88E5",
         vertices=10)


def serok(lvl):
    """Bamboo pole from the top right down to a net scooping a bottle in front of the I."""
    pole0, pole1 = Vector((3.25, 1.05, 0.34)), Vector((2.88, lvl + 0.02, 0.34))
    d = pole1 - pole0
    rot = d.to_track_quat("Z", "Y").to_euler()
    bpy.ops.mesh.primitive_cylinder_add(radius=0.028, depth=d.length, vertices=10, location=(pole0 + pole1) / 2)
    pole = bpy.context.active_object
    pole.rotation_euler = rot
    pole.data.materials.append(mat_flat("bamboo", "#C8B560", 0.6))
    for t in (0.25, 0.55, 0.85):
        bpy.ops.mesh.primitive_torus_add(major_radius=0.03, minor_radius=0.008, location=pole0.lerp(pole1, t))
        r = bpy.context.active_object
        r.rotation_euler = rot
        r.data.materials.append(mat_flat("node", "#9C8A3C", 0.6))
    prop("primitive_uv_sphere_add", (2.80, lvl - 0.05, 0.35), (0.13, 0.07, 0.06), (0, 0, 0), "#E8E3D3",
         segments=12, ring_count=6)                                                 # net bag
    prop("primitive_torus_add", (2.80, lvl + 0.02, 0.36), (1.0, 0.45, 1.0), (math.radians(70), 0, math.radians(8)),
         "#3C3C3C", major_radius=0.13, minor_radius=0.012)                          # rim
    prop("primitive_cylinder_add", (2.80, lvl + 0.06, 0.37), (0.03, 0.03, 0.05), (0, math.radians(90), math.radians(25)),
         "#29B6F6", vertices=10)                                                    # bottle in the net


def sign(x0, x1, y):
    """A long board nailed at both ends with PENYAPU SUNGAI painted across."""
    _, p0, p1, z = plank((x0 + 0.05, y + 0.02), (x1 - 0.05, y - 0.01), 0.0, 0, width=0.24)
    for t in (0.03, 0.97):
        q = p0.lerp(p1, t)
        nail(q.x, q.y + 0.06, z)
        nail(q.x, q.y - 0.06, z)
    cu = bpy.data.curves.new("sub", "FONT")
    cu.body = "PENYAPU SUNGAI"
    cu.font = bpy.data.fonts.load(os.path.join(FONTS, "BarlowCondensed-Bold.ttf"), check_existing=True)
    cu.size = 0.20
    cu.space_character = 1.35
    cu.align_x, cu.align_y = "CENTER", "CENTER"
    t = bpy.data.objects.new("sub", cu)
    bpy.context.scene.collection.objects.link(t)
    t.location = ((x0 + x1) / 2, y + 0.005, PT / 2 + 0.003)
    t.rotation_euler = (0, 0, math.atan2(-0.03, x1 - x0))
    t.data.materials.append(MATS["ink"])
    return y - 0.13


def build(with_sign):
    rnd.seed(7)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    WOOD_MATS.clear()
    WOOD_MATS.extend(mat_wood(f"wood{i}", h, i) for i, h in enumerate(WOODS))
    MATS.update(nail=mat_flat("nail", "#4A4A48", 0.35), ink=mat_flat("ink", INK, 0.9),
                water=mat_flat("water", WATER, 0.25), foam=mat_flat("foam", FOAM, 0.6))
    x0, _ = letters()
    lvl = water(x0 - 0.12, 3.12)
    trash(lvl)
    serok(lvl)
    bottom = sign(x0 + 0.1, 3.0, -0.36) if with_sign else -0.16
    top, left, right = 1.12, x0 - 0.15, 3.32

    sc = bpy.context.scene
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
    sun.data.energy = 3.2
    sun.data.angle = math.radians(8)
    sun.rotation_euler = Euler((math.radians(28), math.radians(-22), 0))
    sc.collection.objects.link(sun)
    sc.world = bpy.data.worlds.new("w")
    sc.world.use_nodes = True
    sc.world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.55, 0.55, 0.55, 1)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    cam.data.type = "ORTHO"
    pad = 0.06
    w, h = right - left + 2 * pad, top - bottom + 2 * pad
    cam.data.ortho_scale = w
    cam.location = ((left + right) / 2, (top + bottom) / 2, 6)
    sc.collection.objects.link(cam)
    sc.camera = cam
    sc.render.resolution_x = WIDTH_PX
    sc.render.resolution_y = int(round(WIDTH_PX * h / w))
    sc.render.film_transparent = True
    sc.render.image_settings.file_format = "PNG"
    sc.render.image_settings.color_mode = "RGBA"
    sc.view_settings.view_transform = "Standard"
    try:
        sc.render.engine = "BLENDER_EEVEE_NEXT"
    except TypeError:
        sc.render.engine = "BLENDER_EEVEE"
    return sc


def main():
    os.makedirs(OUT, exist_ok=True)
    sc = build(False)                    # KALI only (30 Nov: no "Penyapu Sungai" board)
    sc.render.filepath = os.path.join(OUT, "T_Logo_KALI.png")
    bpy.ops.render.render(write_still=True)
    print("wrote", sc.render.filepath, sc.render.resolution_x, sc.render.resolution_y)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(ROOT, "blender/Modelling/Branding/KALI_Logo.blend"), compress=True)


if __name__ == "__main__":       # build_hud.py imports the wood and paint helpers
    main()
