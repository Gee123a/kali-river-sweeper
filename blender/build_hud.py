"""KALI HUD kit in the style of the logo: nailed kampung planks carrying paper notes, a bamboo water gauge, signs
hanging from a rope and a tool rack. Renders each piece as a transparent PNG for Unity UI plus a full-screen mockup.

    blender -b --factory-startup -P blender/build_hud.py [-- <background.png>]

Outputs in unity/Assets/_Project/Branding/HUD/:
    T_HUD_Board.png        two nailed planks, 9-slice (see README for borders): panels (HP, cash, prompts)
    T_HUD_Paper.png        paper note with a pin, 9-slice: any text block (objective, cargo, tool names)
    T_HUD_Sign.png         small sign on a rope loop: status values (mountain, clarity, monsoon)
    T_HUD_Gauge.png        bamboo water gauge with the 1.40 / 1.85 / 2.45 m marks (Siaga colours)
    T_HUD_Rack.png         tool rack plank with three pegs: the tool bar
    T_HUD_Nail.png         loose nail head, for corners of other panels
    HUD_Mockup.png         the whole HUD over a game frame (layout proposal, not a UI file)
Units: 1 Blender unit = 100 px. Colours and fonts from docs/DESIGN.md and the logo (Barlow Condensed, IBM Plex Mono).
"""
import math
import os
import random
import sys

import bpy
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build_logo as L  # noqa: E402  (wood material, colours)

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
FONTS = os.path.join(ROOT, "unity/Assets/_Project/UI/Fonts")
OUT = os.path.join(ROOT, "unity/Assets/_Project/Branding/HUD")
PAPER, INK, CREAM = "#E6DDC8", "#2A1A0E", "#F3E6C9"
TEAL, RED, AMBER, YELLOW = "#1B6B63", "#C0392B", "#E67E22", "#E5B829"
rnd = random.Random(11)
M = {}


def mats():
    L.WOOD_MATS.clear()
    L.WOOD_MATS.extend(L.mat_wood(f"wood{i}", h, i) for i, h in enumerate(L.WOODS))
    for k, h, r in (("paper", PAPER, 0.95), ("ink", INK, 0.9), ("cream", CREAM, 0.9), ("nail", "#4A4A48", 0.35),
                    ("teal", TEAL, 0.7), ("red", RED, 0.7), ("amber", AMBER, 0.7), ("yellow", YELLOW, 0.7),
                    ("rope", "#B89B6A", 0.9), ("bamboo", "#C8B560", 0.6), ("node", "#9C8A3C", 0.6),
                    ("shadow", "#000000", 1.0)):
        M[k] = L.mat_flat(k, h, r)
    sh = M["shadow"]
    if hasattr(sh, "surface_render_method"):
        sh.surface_render_method = "BLENDED"
    sh.node_tree.nodes["Principled BSDF"].inputs["Alpha"].default_value = 0.28


def box(x0, y0, x1, y1, z, depth, mat, bevel=0.03, tilt=0.0):
    bpy.ops.mesh.primitive_cube_add(size=1)
    ob = bpy.context.active_object
    ob.scale = (x1 - x0, y1 - y0, depth)
    ob.location = ((x0 + x1) / 2, (y0 + y1) / 2, z)
    ob.rotation_euler = (0, 0, math.radians(tilt))
    bpy.ops.object.transform_apply(scale=True)
    if bevel:
        m = ob.modifiers.new("b", "BEVEL")
        m.width, m.segments = bevel, 2
    ob.data.materials.append(mat)
    return ob


def nail(x, y, z, r=0.07):
    bpy.ops.mesh.primitive_cylinder_add(radius=r, depth=0.03, vertices=14, location=(x, y, z))
    ob = bpy.context.active_object
    ob.data.materials.append(M["nail"])
    m = ob.modifiers.new("b", "BEVEL")
    m.width, m.segments = 0.01, 2


def board(x0, y0, x1, y1, z=0.0, planks=2, nails=True):
    """Planks stacked top to bottom, small gaps, two nails at each plank end."""
    h = (y1 - y0) / planks
    for i in range(planks):
        a, b = y1 - (i + 1) * h + 0.02, y1 - i * h - 0.02
        box(x0 + rnd.uniform(-0.04, 0.02), a, x1 + rnd.uniform(-0.02, 0.04), b, z, 0.12,
            L.WOOD_MATS[rnd.randrange(len(L.WOODS))], tilt=rnd.uniform(-0.25, 0.25))
        if nails:
            for x in (x0 + 0.16, x1 - 0.16):
                nail(x, (a + b) / 2, z + 0.07, 0.055)


def paper(x0, y0, x1, y1, z=0.12, pin=True, tilt=0.0):
    box(x0 + 0.05, y0 - 0.05, x1 + 0.05, y1 - 0.05, z - 0.01, 0.005, M["shadow"], bevel=0, tilt=tilt)   # soft drop
    box(x0, y0, x1, y1, z, 0.01, M["paper"], bevel=0.005, tilt=tilt)
    if pin:
        nail((x0 + x1) / 2, y1 - 0.12, z + 0.02, 0.06)


def text(body, x, y, size, mat="ink", font="BarlowCondensed-Bold.ttf", align="LEFT", z=0.14, spacing=1.0):
    cu = bpy.data.curves.new("t", "FONT")
    cu.body = body
    cu.font = bpy.data.fonts.load(os.path.join(FONTS, font), check_existing=True)
    cu.size, cu.space_character = size, spacing
    cu.align_x = align
    ob = bpy.data.objects.new("t", cu)
    bpy.context.scene.collection.objects.link(ob)
    ob.location = (x, y, z)
    ob.data.materials.append(M[mat])
    return ob


def mono(body, x, y, size, mat="ink", align="LEFT", z=0.14):
    return text(body, x, y, size, mat, "IBMPlexMono-SemiBold.ttf", align, z)


def bar(x0, y0, x1, y1, frac, mat, z=0.14):
    box(x0, y0, x1, y1, z - 0.004, 0.004, M["ink"], bevel=0)
    box(x0 + 0.02, y0 + 0.02, x0 + 0.02 + (x1 - x0 - 0.04) * frac, y1 - 0.02, z, 0.006, M[mat], bevel=0)


def rope(p0, p1, sag=0.25, z=0.05):
    n = 16
    a0, a1 = Vector((*p0, 0.0)), Vector((*p1, 0.0))
    pts = [a0.lerp(a1, i / n) - Vector((0, sag * math.sin(math.pi * i / n), 0)) for i in range(n + 1)]
    for a, b in zip(pts, pts[1:]):
        d = b - a
        bpy.ops.mesh.primitive_cylinder_add(radius=0.025, depth=d.length * 1.05, vertices=8, location=(a + b) / 2 + Vector((0, 0, z)))
        ob = bpy.context.active_object
        ob.rotation_euler = (0, math.radians(90), math.atan2(d.y, d.x))
        ob.data.materials.append(M["rope"])


# ------------------------------------------------------------------ pieces (x, y = bottom-left, units of 100 px)
def hp_panel(x, y):
    board(x, y, x + 4.6, y + 1.35)
    paper(x + 0.25, y + 0.18, x + 4.35, y + 1.17, pin=False)
    text("HP", x + 0.45, y + 0.72, 0.30)
    text("100", x + 0.95, y + 0.66, 0.44)
    for i in range(10):                                   # ten health tabs
        bx = x + 1.85 + i * 0.235
        box(bx, y + 0.72, bx + 0.19, y + 0.96, 0.135, 0.006, M["red"], bevel=0)
    mono("STAMINA", x + 0.45, y + 0.30, 0.16)
    bar(x + 1.85, y + 0.30, x + 4.15, y + 0.46, 0.85, "teal")


def gauge(x, y, h=4.2, level=0.02, live=True):
    """Bamboo pole with painted bands: safe (teal) to 1.40 m, warning (yellow) to 1.85, danger (amber) to 2.45, red."""
    marks = [(0.0, "teal"), (1.40, "yellow"), (1.85, "amber"), (2.45, "red"), (2.9, None)]
    k = h / 2.9
    box(x, y, x + 0.42, y + h, 0.0, 0.16, M["bamboo"], bevel=0.06)
    for (a, col), (b, _) in zip(marks, marks[1:]):
        box(x + 0.07, y + a * k, x + 0.35, y + b * k - 0.02, 0.09, 0.004, M[col], bevel=0)
    for m, _c in marks[1:-1]:
        box(x - 0.08, y + m * k - 0.015, x + 0.52, y + m * k + 0.015, 0.1, 0.004, M["ink"], bevel=0)
        paper(x + 0.6, y + m * k - 0.13, x + 1.25, y + m * k + 0.13, z=0.1, pin=False)
        mono(f"{m:.2f}", x + 0.66, y + m * k - 0.06, 0.14)
    for t in (0.33, 0.66):                                # bamboo nodes
        box(x - 0.02, y + h * t - 0.04, x + 0.44, y + h * t + 0.04, 0.0, 0.18, M["node"], bevel=0.02)
    box(x - 0.15, y + h + 0.05, x + 1.3, y + h + 0.5, 0.0, 0.12, L.WOOD_MATS[3])
    if not live:                                          # texture: floater and words are separate UI pieces
        return
    fy = y + (0.25 + level) * k                           # floater at the water level
    box(x - 0.12, fy - 0.08, x + 0.54, fy + 0.08, 0.13, 0.08, M["red"], bevel=0.03)
    paper(x + 0.6, fy - 0.15, x + 1.85, fy + 0.15, z=0.12, pin=False)
    mono("AIR +0,02 m", x + 0.66, fy - 0.07, 0.15)
    text("SIAGA 4", x - 0.02, y + h + 0.13, 0.28, "cream")


def objective(x, y):
    board(x, y, x + 4.6, y + 1.75, planks=3)
    paper(x + 0.22, y + 0.18, x + 4.4, y + 1.58, tilt=-0.4)
    mono("TUJUAN SAAT INI", x + 0.4, y + 1.22, 0.15)
    text("Ambil sampah di sungai - klik atau", x + 0.4, y + 0.88, 0.25)
    text("tahan kiri saat dekat", x + 0.4, y + 0.6, 0.25)
    mono("TUGAS TERDEKAT  Belajar Memilah  41 m", x + 0.4, y + 0.3, 0.14)


def status_signs(cx, y):
    rope((cx - 4.2, y + 1.5), (cx + 4.2, y + 1.5), sag=0.18)
    for i, (title, val, extra) in enumerate((("GUNUNG SAMPAH", "100%", None), ("KEJERNIHAN", "34%", ("teal", 0.34)),
                                             ("MONSUN TIBA", "02:48", None))):
        x = cx - 3.9 + i * 2.75
        tilt = (-1.2, 0.6, 1.4)[i]
        box(x, y, x + 2.4, y + 1.25, 0.0, 0.12, L.WOOD_MATS[i % 4], tilt=tilt)
        nail(x + 1.2, y + 1.12, 0.08, 0.05)
        top = 1.5 - 0.18 * math.sin(math.pi * (x + 1.2 - (cx - 4.2)) / 8.4)
        rope((x + 1.2, y + 1.12), (x + 1.2, y + top), 0.0, z=0.07)          # string up to the main rope
        mono(title, x + 0.2, y + 0.86, 0.15, "cream")
        text(val, x + 0.2, y + 0.3, 0.46, "cream")
        if extra:
            bar(x + 1.25, y + 0.38, x + 2.2, y + 0.54, extra[1], extra[0])
        if i == 2:
            mono("JAM 17:55", x + 1.25, y + 0.42, 0.14, "cream")


def cash_panel(x, y):
    board(x, y, x + 3.9, y + 2.2, planks=3)
    text("Rp 0", x + 3.65, y + 1.62, 0.42, "cream", align="RIGHT")
    mono("KAS", x + 0.3, y + 1.72, 0.15, "cream")
    paper(x + 0.22, y + 0.2, x + 3.68, y + 1.45, pin=False, tilt=0.3)
    mono("MUATAN - TANGAN      0 / 100", x + 0.4, y + 1.1, 0.14)
    bar(x + 0.4, y + 0.92, x + 3.5, y + 1.0, 0.0, "teal")
    mono("Normal 0   Medis 0   Bio 0", x + 0.4, y + 0.62, 0.14)
    mono("KEPERCAYAAN WARGA       40", x + 0.4, y + 0.32, 0.14)


def minimap(x, y):
    board(x, y, x + 3.9, y + 3.0, planks=4)
    paper(x + 0.2, y + 0.2, x + 3.7, y + 2.8)
    cu = bpy.data.curves.new("river", "CURVE")                # river drawn as one smooth ink stroke
    cu.dimensions, cu.bevel_depth, cu.bevel_resolution = "3D", 0.05, 2
    sp = cu.splines.new("POLY")
    sp.points.add(39)
    for i, pt in enumerate(sp.points):
        t = i / 39
        pt.co = (x + 0.6 + t * 2.6, y + 0.6 + 1.9 * t + 0.25 * math.sin(t * 6), 0.135, 1)
    ob = bpy.data.objects.new("river", cu)
    ob.data.materials.append(M["teal"])
    bpy.context.scene.collection.objects.link(ob)
    for t, m in ((0.2, "amber"), (0.5, "red"), (0.8, "yellow")):   # stations as pins on the map
        px, py = x + 0.6 + t * 2.6, y + 0.6 + 1.9 * t + 0.25 * math.sin(t * 6)
        box(px + 0.12, py - 0.09, px + 0.3, py + 0.09, 0.14, 0.03, M[m], bevel=0.02)
    mono("PETA ALUR - KALI   [M]", x + 0.35, y + 0.32, 0.13)


def tool_rack(x, y):
    box(x, y + 0.9, x + 6.3, y + 1.3, 0.0, 0.14, L.WOOD_MATS[1])            # rack plank
    for xx in (x + 0.25, x + 6.05):
        nail(xx, y + 1.1, 0.08, 0.06)
    for i, (key, role, name, owned) in enumerate((("1", "Serok", "Sendok Makan Bengkok", True), ("2", "Capit", "Belum punya", False),
                                                  ("3", "Ganco", "Belum punya", False))):
        px = x + 0.25 + i * 2.05 + (0.0 if i == 0 else 0.0)
        box(px + 0.85, y + 1.0, px + 1.0, y + 1.22, 0.12, 0.08, M["node"], bevel=0.02)                     # peg
        paper(px, y - 0.1 + (0 if owned else 0.12), px + 1.85, y + 1.0 + (0.0 if owned else 0.12), z=0.13 if owned else 0.11,
              pin=False, tilt=(-1.5, 1.0, -0.8)[i])
        text(f"{key}  {role}", px + 0.15, y + 0.55 + (0 if owned else 0.12), 0.26, "ink" if owned else "nail")
        mono(name, px + 0.15, y + 0.2 + (0 if owned else 0.12), 0.12, "ink" if owned else "nail")
    box(x + 0.1, y + 1.3, x + 1.55, y + 1.72, 0.0, 0.12, L.WOOD_MATS[3])   # small name plank above the rack
    text("RAK ALAT", x + 0.25, y + 1.38, 0.24, "cream", z=0.13)


def prompt(cx, y):
    board(cx - 1.9, y, cx + 1.9, y + 0.9, planks=1)
    paper(cx - 1.75, y + 0.12, cx - 1.2, y + 0.78, pin=False)
    text("E", cx - 1.475, y + 0.25, 0.36, align="CENTER")
    text("Naik perahu", cx - 1.05, y + 0.25, 0.36, "cream")


# ------------------------------------------------------------------ scenes
def scene(w_px, h_px, cx, cy, transparent=True, background=None):
    sc = bpy.context.scene
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = max(w_px, h_px) / 100
    cam.location = (cx, cy, 10)
    sc.collection.objects.link(cam)
    sc.camera = cam
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
    sun.data.energy = 2.4
    sun.data.angle = math.radians(10)
    sun.rotation_euler = (math.radians(30), math.radians(-25), 0)
    sc.collection.objects.link(sun)
    sc.world = bpy.data.worlds.new("w")
    sc.world.use_nodes = True
    sc.world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.6, 0.6, 0.6, 1)
    sc.render.resolution_x, sc.render.resolution_y = w_px, h_px
    sc.render.film_transparent = transparent
    sc.render.image_settings.file_format = "PNG"
    sc.render.image_settings.color_mode = "RGBA"
    sc.view_settings.view_transform = "Standard"
    try:
        sc.render.engine = "BLENDER_EEVEE_NEXT"
    except TypeError:
        sc.render.engine = "BLENDER_EEVEE"
    if background:
        img = bpy.data.images.load(background)
        m = bpy.data.materials.new("bg")
        m.use_nodes = True
        nt = m.node_tree
        nt.nodes.clear()
        tex, em, out = nt.nodes.new("ShaderNodeTexImage"), nt.nodes.new("ShaderNodeEmission"), nt.nodes.new("ShaderNodeOutputMaterial")
        tex.image = img
        nt.links.new(tex.outputs[0], em.inputs[0])
        nt.links.new(em.outputs[0], out.inputs[0])
        bpy.ops.mesh.primitive_plane_add(size=1, location=(cx, cy, -2))
        p = bpy.context.active_object
        p.scale = (w_px / 100, h_px / 100, 1)
        p.data.materials.append(m)
    return sc


def render_piece(name, w_px, h_px, build_fn):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    rnd.seed(11)
    mats()
    build_fn()
    sc = scene(w_px, h_px, w_px / 200, h_px / 200)
    sc.render.filepath = os.path.join(OUT, name)
    bpy.ops.render.render(write_still=True)
    print("wrote", name, w_px, h_px)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    os.makedirs(OUT, exist_ok=True)
    render_piece("T_HUD_Board.png", 512, 128, lambda: board(0.1, 0.1, 5.02, 1.18, planks=1))   # one plank, stack them
    render_piece("T_HUD_Paper.png", 512, 256, lambda: paper(0.12, 0.18, 4.96, 2.42, z=0.0))
    render_piece("T_HUD_Sign.png", 320, 220, lambda: (box(0.2, 0.1, 3.0, 1.55, 0.0, 0.12, L.WOOD_MATS[0]),
                                                      rope((0.5, 1.55), (1.6, 2.15), 0.0), rope((1.6, 2.15), (2.7, 1.55), 0.0),
                                                      nail(1.6, 2.1, 0.08, 0.06)))
    render_piece("T_HUD_Gauge.png", 200, 560, lambda: gauge(0.5, 0.3, 4.6, live=False))
    render_piece("T_HUD_Floater.png", 96, 48, lambda: box(0.1, 0.08, 0.86, 0.4, 0.0, 0.08, M["red"], bevel=0.03))
    render_piece("T_HUD_Rack.png", 680, 160, lambda: (box(0.1, 0.3, 6.7, 0.9, 0.0, 0.14, L.WOOD_MATS[1]),
                                                      [nail(x, 0.6, 0.08, 0.06) for x in (0.35, 6.45)],
                                                      [box(x, 0.55, x + 0.15, 0.85, 0.12, 0.08, M["node"]) for x in (1.3, 3.35, 5.4)]))
    render_piece("T_HUD_Nail.png", 64, 64, lambda: nail(0.32, 0.32, 0.0, 0.2))

    bpy.ops.wm.read_factory_settings(use_empty=True)
    rnd.seed(11)
    mats()
    hp_panel(0.4, 9.15)
    objective(0.4, 7.15)
    gauge(0.55, 2.2, 4.3)
    status_signs(9.6, 9.05)
    minimap(14.95, 7.4)
    cash_panel(14.95, 5.0)
    tool_rack(0.4, 0.35)
    prompt(9.6, 1.6)
    bg = argv[0] if argv else None
    sc = scene(1920, 1080, 9.6, 5.4, transparent=bg is None, background=bg)
    sc.render.filepath = os.path.join(OUT, "HUD_Mockup.png")
    bpy.ops.render.render(write_still=True)
    print("wrote HUD_Mockup.png")


if __name__ == "__main__":
    main()
