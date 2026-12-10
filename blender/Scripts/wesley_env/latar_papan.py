"""T_Env_PapanLatar (Wesley 2026-12-09): sign boards for the outside-the-map backdrop
(latar_luar.py). Every building gets readable signage, sized to be read from the map edge.

Run with any Python that has Pillow (not Blender):
    python3 blender/Scripts/wesley_env/latar_papan.py

Atlas layout (pixels, top-left origin, 1024 x 1024) - must match latar_luar.UV_*:
    (0,0)-(1024,160)      factory rooftop billboard      PT SURYA WARNA TEKSTIL
    (0,160)-(512,272)     mosque board  | (512,160)-(1024,272) church board
    (0,272)-(512,384)     bridge sign   | (512,272)-(1024,384) vihara board
    (0,384)-(1024,944)    10 shop signs, 512 x 112 each (two columns, five rows): 8 ruko, laundry, pertamini
    (0,944)-(1024,1024)   solid board-edge grey
All names are invented; none is a real company.
"""
import os

from PIL import Image, ImageDraw

from papan import font, fit_font, grime, text_center, TEX

W = 1024
SHOPS = [  # title, sub, board colour, text colour
    ("TOKO BANGUNAN", "SEMEN • PASIR • CAT", (200, 40, 36), (250, 246, 236)),
    ("APOTEK SEHAT", "OBAT & ALAT KESEHATAN", (24, 120, 78), (250, 250, 246)),
    ("BENGKEL MOTOR", "SERVIS • TAMBAL BAN", (24, 64, 140), (250, 214, 60)),
    ("WARUNG MAKAN", "BU SRI • PECEL • RAWON", (236, 176, 30), (60, 30, 16)),
    ("KONTER PULSA", "PULSA • KUOTA • AKSESORIS", (230, 100, 24), (250, 250, 246)),
    ("PANGKAS RAMBUT", "RAPI • MURAH", (30, 30, 34), (240, 240, 236)),
    ("TOKO KELONTONG", "SEMBAKO LENGKAP", (34, 110, 170), (250, 250, 246)),
    ("FOTOKOPI", "PRINT • JILID • LAMINATING", (250, 246, 236), (190, 30, 30)),
    ("LAUNDRY KILOAN", "CUCI • SETRIKA • 1 HARI JADI", (64, 170, 220), (250, 250, 250)),
    ("PERTAMINI", "BENSIN ECERAN • BUKA 24 JAM", (210, 30, 36), (250, 250, 250)),
]
EDGE = (58, 60, 64)


def shop_rect(i):
    """Pixel box of shop sign i (0..7)."""
    col, row = i % 2, i // 2
    return (col * 512, 384 + row * 112, col * 512 + 512, 384 + row * 112 + 112)


def name_board(d, box, title, frame, fill, fg, shadow):
    x0, y0, x1, y1 = box
    d.rectangle(box, fill=frame)
    d.rectangle((x0 + 8, y0 + 8, x1 - 8, y1 - 8), fill=fill)
    text_center(d, (x0 + 8, y0 + 4, x1 - 8, y1 - 4), title, fit_font(d, title, "BarlowCondensed-Bold.ttf", x1 - x0 - 40, y1 - y0 - 30), fg, shadow=shadow)


def build():
    img = Image.new("RGB", (W, W), EDGE)
    d = ImageDraw.Draw(img)
    # factory billboard: navy steel board, white type
    d.rectangle((0, 0, 1024, 160), fill=(16, 34, 70))
    d.rectangle((10, 10, 1014, 150), fill=(28, 58, 118))
    text_center(d, (10, 6, 1014, 106), "PT SURYA WARNA TEKSTIL", fit_font(d, "PT SURYA WARNA TEKSTIL", "BarlowCondensed-Bold.ttf", 960, 90), (246, 246, 240), shadow=(16, 34, 70))
    text_center(d, (10, 100, 1014, 148), "PABRIK PENCELUPAN & PEWARNAAN KAIN", font("BarlowCondensed-SemiBold.ttf", 38), (250, 196, 40))
    name_board(d, (0, 160, 512, 272), "MASJID AL-IKHLAS", (10, 70, 44), (16, 106, 64), (246, 230, 160), (10, 70, 44))
    name_board(d, (512, 160, 1024, 272), "GEREJA KASIH", (70, 40, 24), (236, 230, 214), (90, 40, 30), None)
    name_board(d, (0, 272, 512, 384), "JEMBATAN KALI ASRI", (246, 246, 246), (0, 112, 60), (250, 250, 250), None)
    name_board(d, (512, 272, 1024, 384), "VIHARA DHARMA SANTI", (150, 24, 20), (200, 36, 28), (250, 214, 90), (110, 16, 14))
    for i, (title, sub, bg, fg) in enumerate(SHOPS):
        x0, y0, x1, y1 = shop_rect(i)
        d.rectangle((x0, y0, x1, y1), fill=EDGE)
        d.rectangle((x0 + 6, y0 + 6, x1 - 6, y1 - 6), fill=bg)
        text_center(d, (x0 + 6, y0 + 4, x1 - 6, y0 + 78), title, fit_font(d, title, "BarlowCondensed-Bold.ttf", 470, 68), fg)
        text_center(d, (x0 + 6, y0 + 74, x1 - 6, y1 - 8), sub, fit_font(d, sub, "BarlowCondensed-SemiBold.ttf", 440, 26), fg)
    out = grime(img, [(0, 0, 1024, 160), (0, 160, 512, 272), (512, 160, 1024, 272), (0, 272, 512, 384), (512, 272, 1024, 384)]
                + [shop_rect(i) for i in range(len(SHOPS))], 11)
    path = os.path.join(TEX, "T_Env_PapanLatar.png")
    out.save(path, optimize=True)
    return path


if __name__ == "__main__":
    print(build())
