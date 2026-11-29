#!/usr/bin/env python3
"""Draws the four HUD hotbar icons: what each slot picks up, as plain white line art (Unity tints it).

    python3 tools/make_hud_icons.py
"""
import math
import os

from PIL import Image, ImageDraw

SIZE, SS = 256, 4
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "unity", "Assets", "_Project", "HudArt")
W = 13  # stroke width in final pixels


class Pen:
    def __init__(self):
        self.im = Image.new("L", (SIZE * SS, SIZE * SS), 0)
        self.d = ImageDraw.Draw(self.im)

    def line(self, *pts, w=W):
        p = [(x * SS, y * SS) for x, y in pts]
        self.d.line(p, fill=255, width=w * SS, joint="curve")
        r = w * SS / 2
        for x, y in p:
            self.d.ellipse((x - r, y - r, x + r, y + r), fill=255)

    def poly(self, *pts, w=W):
        self.line(*pts, pts[0], pts[1], w=w)

    def circle(self, x, y, r, w=W, fill=False):
        box = ((x - r) * SS, (y - r) * SS, (x + r) * SS, (y + r) * SS)
        if fill:
            self.d.ellipse(box, fill=255)
        else:
            self.d.ellipse(box, outline=255, width=w * SS)

    def save(self, name):
        a = self.im.resize((SIZE, SIZE), Image.LANCZOS)
        out = Image.new("RGBA", (SIZE, SIZE), (255, 255, 255, 0))
        out.putalpha(a)
        out.save(os.path.join(OUT, name))
        return out


def normal():  # plastic bottle
    p = Pen()
    p.poly((106, 26), (150, 26), (150, 50), (106, 50))
    p.line((110, 50), (110, 66), (80, 100), (80, 216), (96, 232), (160, 232), (176, 216), (176, 100), (146, 66), (146, 50))
    p.line((80, 128), (176, 128))
    p.line((80, 178), (176, 178))
    return p.save("Icon_Pickup_Normal.png")


def medical():  # syringe, needle to the lower left
    p = Pen()
    c, s = math.cos(math.radians(45)), math.sin(math.radians(45))

    def r(u, v):  # u along the syringe (needle -> plunger), v across
        return (128 + u * c + v * s, 128 - u * s + v * c)

    p.line(r(-128, 0), r(-80, 0), w=8)
    p.poly(r(-80, -13), r(-58, -13), r(-58, 13), r(-80, 13))
    p.poly(r(-58, -34), r(58, -34), r(58, 34), r(-58, 34))
    for u in (-26, 4, 34):
        p.line(r(u, -34), r(u, -8), w=9)
    p.line(r(58, -54), r(58, 54))
    p.line(r(58, 0), r(100, 0))
    p.line(r(104, -30), r(104, 30))
    return p.save("Icon_Pickup_Medical.png")


def bio():  # sealed drum with a hazard trefoil
    p = Pen()
    p.poly((62, 34), (194, 34), (200, 50), (200, 214), (194, 230), (62, 230), (56, 214), (56, 50))
    p.line((56, 66), (200, 66))
    p.line((56, 198), (200, 198))
    cx, cy = 128, 134
    for k in range(3):
        a = math.radians(-90 + 120 * k)
        p.circle(cx + math.cos(a) * 24, cy + math.sin(a) * 24, 24, w=10)
    p.circle(cx, cy, 11, fill=True)
    return p.save("Icon_Pickup_Bio.png")


def jammed():  # rubbish piled against the sluice bars
    p = Pen()
    for x in (52, 128, 204):
        p.line((x, 30), (x, 150))
    p.line((28, 62), (228, 62))
    p.line((26, 224), (230, 224))
    p.line((30, 224), (62, 168), (96, 186), (122, 134), (160, 178), (190, 160), (226, 224))
    p.circle(90, 207, 9, fill=True)
    p.line((130, 200), (158, 210), w=11)
    p.circle(180, 198, 8, fill=True)
    return p.save("Icon_Pickup_Jammed.png")


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    icons = [normal(), medical(), bio(), jammed()]
    if os.environ.get("PREVIEW"):
        sheet = Image.new("RGBA", (SIZE * 4, SIZE), (244, 242, 236, 255))
        ink = Image.new("RGBA", (SIZE, SIZE), (30, 31, 29, 255))
        for i, icon in enumerate(icons):
            sheet.paste(ink, (i * SIZE, 0), icon.getchannel("A"))
        sheet.save(os.environ["PREVIEW"])
    print("icons written to", os.path.normpath(OUT))
