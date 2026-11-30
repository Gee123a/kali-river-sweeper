"""KALI logo: "KALI" in Barlow Condensed Bold, the lower part of each letter filled with a wavy river line,
optional "PENYAPU SUNGAI" second line in IBM Plex Mono. Writes transparent PNGs (2048 px wide) for light and dark
backgrounds plus the .blend source.

    blender -b --factory-startup -P blender/build_logo.py

Outputs in unity/Assets/_Project/Branding/:
    T_Logo_KALI_Light.png / T_Logo_KALI_Dark.png            with "PENYAPU SUNGAI"
    T_Logo_KALI_Mark_Light.png / T_Logo_KALI_Mark_Dark.png  "KALI" only (small sizes, icons)
Source: blender/KALI_Logo.blend (kept out of Assets so Unity does not import it as a model) + this script.
Colours from docs/DESIGN.md (Lembar Kalkir): ink #1E1F1D, vellum #F4F2EC, river teal #1B6B63, caustic #06B6D4.
"""
import math
import os

import bpy

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
FONTS = os.path.join(ROOT, "unity/Assets/_Project/UI/Fonts")
OUT = os.path.join(ROOT, "unity/Assets/_Project/Branding")
WIDTH_PX = 2048
PAD = 0.06                      # margin around the artwork, in units of the word width

THEMES = {
    "Light": {"ink": "#1E1F1D", "river": "#1B6B63", "sub": "#1E1F1D"},   # on vellum / white
    "Dark": {"ink": "#F4F2EC", "river": "#2FB5A8", "sub": "#F4F2EC"},    # on charcoal / night scenes
}
WATER_LEVEL = 0.34              # river line height as a fraction of the cap height
WAVE_AMP, WAVE_LEN = 0.035, 0.62  # in cap heights


def srgb(hexstr):
    h = hexstr.lstrip("#")
    c = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    lin = [x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c]
    return (*lin, 1.0)


def material(name, hexstr):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs["Color"].default_value = srgb(hexstr)
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    nt.links.new(em.outputs[0], out.inputs[0])
    return m


def river_material(col, x0, level, cap):
    """Ink above a sine river line, river colour below it, a thin transparent gap between (pure shader, no booleans)."""
    m = bpy.data.materials.new("M_Word")
    m.use_nodes = True
    if hasattr(m, "surface_render_method"):
        m.surface_render_method = "DITHERED"
    else:
        m.blend_method = "CLIP"
    nt = m.node_tree
    nt.nodes.clear()
    N, L = nt.nodes.new, nt.links.new

    def math_node(op, a, b):
        n = N("ShaderNodeMath")
        n.operation = op
        for i, v in enumerate((a, b)):
            if isinstance(v, (int, float)):
                n.inputs[i].default_value = v
            else:
                L(v, n.inputs[i])
        return n.outputs[0]

    pos = N("ShaderNodeSeparateXYZ")
    L(N("ShaderNodeNewGeometry").outputs["Position"], pos.inputs[0])
    x, y = pos.outputs["X"], pos.outputs["Y"]
    phase = math_node("MULTIPLY", math_node("SUBTRACT", x, x0), 2 * math.pi / (WAVE_LEN * cap))
    line = math_node("ADD", math_node("MULTIPLY", math_node("SINE", phase, 0.0), WAVE_AMP * cap), level)
    d = math_node("SUBTRACT", y, line)                       # height above the river line
    below = math_node("LESS_THAN", d, 0.0)
    in_gap = math_node("MULTIPLY", math_node("GREATER_THAN", d, 0.0), math_node("LESS_THAN", d, 0.03 * cap))
    ink, river = N("ShaderNodeEmission"), N("ShaderNodeEmission")
    ink.inputs["Color"].default_value = srgb(col["ink"])
    river.inputs["Color"].default_value = srgb(col["river"])
    mix = N("ShaderNodeMixShader")
    L(below, mix.inputs[0])
    L(ink.outputs[0], mix.inputs[1])
    L(river.outputs[0], mix.inputs[2])
    cut = N("ShaderNodeMixShader")
    L(in_gap, cut.inputs[0])
    L(mix.outputs[0], cut.inputs[1])
    L(N("ShaderNodeBsdfTransparent").outputs[0], cut.inputs[2])
    L(cut.outputs[0], N("ShaderNodeOutputMaterial").inputs[0])
    return m


def text_mesh(body, font_file, size, spacing=1.0, name="txt"):
    cu = bpy.data.curves.new(name, "FONT")
    cu.body = body
    cu.font = bpy.data.fonts.load(os.path.join(FONTS, font_file), check_existing=True)
    cu.size = size
    cu.space_character = spacing
    cu.align_x = "CENTER"
    ob = bpy.data.objects.new(name, cu)
    bpy.context.scene.collection.objects.link(ob)
    bpy.context.view_layer.objects.active = ob
    for o in bpy.context.selected_objects:
        o.select_set(False)
    ob.select_set(True)
    bpy.ops.object.convert(target="MESH")
    return bpy.context.active_object


def bounds(ob):
    xs = [v.co.x for v in ob.data.vertices]
    ys = [v.co.y for v in ob.data.vertices]
    return min(xs), max(xs), min(ys), max(ys)


def build(theme, with_sub):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    col = THEMES[theme]
    word = text_mesh("KALI", "BarlowCondensed-Bold.ttf", 1.0, 0.92, "word")
    x0, x1, y0, y1 = bounds(word)
    cap = y1 - y0
    word.data.materials.append(river_material(col, x0, y0 + WATER_LEVEL * cap, cap))

    top, bottom = y1, y0
    if with_sub:
        sub = text_mesh("PENYAPU SUNGAI", "IBMPlexMono-SemiBold.ttf", 0.2, 1.0, "sub")
        sx0, sx1, sy0, sy1 = bounds(sub)
        # stretch the letter spacing until the line is as wide as the word
        cu_scale = (x1 - x0) / (sx1 - sx0)
        sub.scale = (cu_scale, cu_scale, 1)
        bpy.context.view_layer.objects.active = sub
        bpy.ops.object.transform_apply(scale=True)
        sx0, sx1, sy0, sy1 = bounds(sub)
        sub.location.y = (y0 - 0.16 * cap) - sy1
        sub.location.x = (x0 + x1) / 2 - (sx0 + sx1) / 2
        sub.data.materials.append(material("M_Sub", col["sub"]))
        bottom = sub.location.y + sy0

    # orthographic camera framing the artwork with a margin, transparent background
    w = (x1 - x0) * (1 + 2 * PAD)
    h = (top - bottom) + (x1 - x0) * 2 * PAD
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = w
    cam.location = ((x0 + x1) / 2, (top + bottom) / 2, 5)
    bpy.context.scene.collection.objects.link(cam)
    sc = bpy.context.scene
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
    for theme in THEMES:
        for with_sub, tag in ((True, ""), (False, "_Mark")):
            sc = build(theme, with_sub)
            sc.render.filepath = os.path.join(OUT, f"T_Logo_KALI{tag}_{theme}.png")
            bpy.ops.render.render(write_still=True)
            print("wrote", sc.render.filepath, sc.render.resolution_x, sc.render.resolution_y)
    build("Light", True)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(ROOT, "blender/KALI_Logo.blend"), compress=True)


main()
