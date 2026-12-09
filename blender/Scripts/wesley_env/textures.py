"""Procedural, seamlessly tiling textures for Wesley's environment (no downloads).

Style follows docs/DESIGN.md: weathered, humid kampung look (faded paint with rust
specks, stained concrete, wet river-stone masonry). Albedo maps are mostly light/neutral
so the URP material Base Color tint sets the final hue (one paint map -> blue & yellow).
"""
import os

import bpy
import numpy as np

SIZE = 512


def _value_noise(rng, size, cells):
    """Tileable smooth value noise in [0,1]."""
    g = rng.random((cells, cells))
    t = np.arange(size) * cells / size
    i0 = np.floor(t).astype(int)
    f = t - i0
    f = f * f * (3 - 2 * f)
    i1 = (i0 + 1) % cells
    a, b = g[np.ix_(i0, i0)], g[np.ix_(i0, i1)]
    c, d = g[np.ix_(i1, i0)], g[np.ix_(i1, i1)]
    fy, fx = f[:, None], f[None, :]
    return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy


def _fbm(rng, size, base=4, octaves=5):
    out, amp, tot = np.zeros((size, size)), 1.0, 0.0
    for o in range(octaves):
        out += _value_noise(rng, size, base * 2 ** o) * amp
        tot += amp
        amp *= 0.5
    return out / tot


def _voronoi(rng, size, n):
    """Tileable Voronoi: returns (cell id, F2-F1 edge distance in pixels)."""
    pts = rng.random((n, 2)) * size
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    d1 = np.full((size, size), 1e9, np.float32)
    d2 = np.full((size, size), 1e9, np.float32)
    cid = np.zeros((size, size), np.int32)
    for k, (px, py) in enumerate(pts):
        dx = np.abs(xx - px)
        dy = np.abs(yy - py)
        dx = np.minimum(dx, size - dx)
        dy = np.minimum(dy, size - dy)
        d = np.sqrt(dx * dx + dy * dy)
        closer = d < d1
        d2 = np.where(closer, d1, np.minimum(d2, d))
        cid = np.where(closer, k, cid)
        d1 = np.where(closer, d, d1)
    return cid, d2 - d1


def batu_kali(seed=11):
    rng = np.random.default_rng(seed)
    cid, edge = _voronoi(rng, SIZE, 34)
    tone = rng.uniform(0.42, 0.68, 34)[cid]
    warm = rng.uniform(-0.04, 0.05, 34)[cid]
    grain = _fbm(rng, SIZE, 8, 4)
    stone = np.clip(tone + (grain - 0.5) * 0.18, 0, 1)
    t = np.clip((edge - 5.0) / 12.0, 0, 1)
    bevel = t * t * (3 - 2 * t)                          # rounded stone shoulder near the joint
    mortar = np.clip((edge - 3.0) / 2.5, 0, 1)           # 0 = thick dark mortar joint
    lum = stone * (0.62 + 0.38 * bevel)
    mortar_col = 0.24 + (grain - 0.5) * 0.08
    lum = lum * mortar + mortar_col * (1 - mortar)
    r, g, b = lum + warm, lum + warm * 0.6, lum - warm * 0.2
    return np.stack([r, g, b], -1)


def beton_kotor(seed=21):
    rng = np.random.default_rng(seed)
    base = 0.80 + (_fbm(rng, SIZE, 4, 6) - 0.5) * 0.18
    stains = np.clip((_fbm(rng, SIZE, 3, 4) - 0.55) * 3.0, 0, 1)   # damp moss/dirt patches
    pits = (rng.random((SIZE, SIZE)) > 0.996) * 0.25
    lum = np.clip(base - stains * 0.28 - pits, 0, 1)
    return np.stack([lum - stains * 0.02, lum + stains * 0.01, lum - stains * 0.06], -1)


def cat_karat(seed=31):
    """Faded paint (white, tinted by material colour) with rust specks + streaks."""
    rng = np.random.default_rng(seed)
    fade = 0.88 + (_fbm(rng, SIZE, 4, 5) - 0.5) * 0.14
    rust_mask = np.clip((_fbm(rng, SIZE, 6, 5) - 0.70) * 3.0, 0, 1) * 0.7
    specks = (rng.random((SIZE, SIZE)) > 0.996).astype(float) * 0.6
    rust_mask = np.clip(rust_mask + specks * 0.8, 0, 1)
    paint = np.stack([fade, fade, fade], -1)
    rust = np.array([0.62, 0.42, 0.30])                  # orange-brown oxidation (DESIGN 2.3)
    m = rust_mask[..., None]
    return np.clip(paint * (1 - m) + rust * m, 0, 1)


def _clutter(seed, n, palette, weights, shade=0.45, grime=0.25, cavity=1.0):
    """Packed debris: each Voronoi cell is one piece of junk in a palette colour."""
    rng = np.random.default_rng(seed)
    cid, edge = _voronoi(rng, SIZE, n)
    pick = rng.choice(len(palette), n, p=np.array(weights) / np.sum(weights))
    col = np.array(palette)[pick][cid]
    t = np.clip(edge / 5.0, 0, 1)
    rim = t * t * (3 - 2 * t)                            # crumpled edges fall into shadow
    dirt = _fbm(rng, SIZE, 6, 5)
    out = col * (1 - shade + shade * rim)[..., None]
    out *= (1 - grime * np.clip((dirt - 0.45) * 2.0, 0, 1))[..., None]
    lum = out.mean(-1, keepdims=True)
    out = out * 0.6 + lum * np.array([1.05, 0.95, 0.80]) * 0.4   # sun-faded, brown grime cast
    gloss = (rng.random(n)[cid] > 0.7) & (t > 0.6) & (_value_noise(rng, SIZE, 64) > 0.8)
    out = out * 0.92 + gloss[..., None] * 0.12
    lum2 = out.mean(-1, keepdims=True)
    return np.clip((out * 0.55 + lum2 * 0.45) * cavity, 0, 1)


def kayu_lapuk(seed=71):
    """Weathered teak/plank grain (light, tinted per material); grain runs along V."""
    rng = np.random.default_rng(seed)
    u = np.arange(SIZE)[None, :] / SIZE
    warp = (_fbm(rng, SIZE, 3, 4) - 0.5) * 0.08
    rings = np.sin((u + warp) * 2 * np.pi * 22) * 0.5 + 0.5
    fine = _fbm(rng, SIZE, 16, 3)
    lum = 0.78 + (rings - 0.5) * 0.14 + (fine - 0.5) * 0.12
    dry = np.clip((_fbm(rng, SIZE, 4, 5) - 0.55) * 3.0, 0, 1)          # sun-bleached / damp patches
    lum = lum * (1 - 0.18 * dry)
    yy, xx = np.mgrid[0:SIZE, 0:SIZE]
    for _ in range(3):                                                  # knots
        cx, cy, r = rng.integers(0, SIZE, 2).tolist() + [rng.integers(8, 16)]
        dx = np.minimum(np.abs(xx - cx), SIZE - np.abs(xx - cx))
        dy = np.minimum(np.abs(yy - cy), SIZE - np.abs(yy - cy))
        lum -= np.clip(1 - np.sqrt((dx * 1.6) ** 2 + dy ** 2) / r, 0, 1) * 0.35
    return np.clip(np.stack([lum, lum * 0.97, lum * 0.92], -1), 0, 1)


def tali(seed=81):
    """Twisted rope fibres (diagonal strands)."""
    rng = np.random.default_rng(seed)
    yy, xx = np.mgrid[0:SIZE, 0:SIZE] / SIZE
    strands = np.sin((xx + yy) * 2 * np.pi * 16) * 0.5 + 0.5
    fibres = _fbm(rng, SIZE, 32, 2)
    lum = 0.70 + (strands - 0.5) * 0.30 + (fibres - 0.5) * 0.15
    return np.clip(np.stack([lum, lum * 0.95, lum * 0.85], -1), 0, 1)


def trash_palette(seed=91):
    """4x4 colour swatches for SM_Env_TrashPieces (index layout matches trash_pieces.PALETTE)."""
    from wesley_env.trash_pieces import GRID, PALETTE
    rng = np.random.default_rng(seed)
    cell = SIZE // GRID
    out = np.zeros((SIZE, SIZE, 3))
    grain = 0.9 + (_fbm(rng, SIZE, 16, 3) - 0.5) * 0.2
    for idx, col in enumerate(PALETTE):
        cx, cy = idx % GRID, idx // GRID            # cy counts from the bottom (UV v)
        r0 = SIZE - (cy + 1) * cell
        out[r0:r0 + cell, cx * cell:(cx + 1) * cell] = col
    return np.clip(out * grain[..., None], 0, 1)


def seng_gelombang(seed=101):
    """Corrugated zinc sheet (light, tinted per material). Ribs vary along V so they run
    down the roof slope (MeshKit projects roof faces on XZ: u = across, v = along the ridge);
    16 ribs per tile = 12.5 cm pitch at the 2 m kit tile. Rust streaks drip along U."""
    rng = np.random.default_rng(seed)
    v = np.arange(SIZE)[:, None] / SIZE
    rib = np.sin(v * 2 * np.pi * 16)
    lum = 0.80 + rib * 0.13 + (np.abs(rib) > 0.96) * 0.04            # lit crest / shadowed valley
    lum = lum * (0.92 + (_fbm(rng, SIZE, 4, 4) - 0.5) * 0.12)
    streak = _value_noise(rng, SIZE, 32)                                # streaks: stretched along U
    streak = np.repeat(streak[:, ::8], 8, axis=1)
    rust_mask = np.clip((streak * _fbm(rng, SIZE, 3, 4) - 0.32) * 3.2, 0, 1) * 0.75
    lap = (np.arange(SIZE)[None, :] % (SIZE // 2) < 5) * 0.22           # sheet overlap seam every 1 m
    rust_mask = np.clip(rust_mask + lap * (0.4 + 0.6 * _fbm(rng, SIZE, 8, 3)), 0, 1)
    paint = np.repeat(lum[..., None], 3, -1)
    rust = np.array([0.56, 0.36, 0.24])
    m = rust_mask[..., None]
    return np.clip(paint * (1 - m) + rust * lum[..., None] * m, 0, 1)


def kawat_jaring(seed=111):
    """Welded wire mesh (RGBA, alpha-clipped): 16 cells per 2 m tile = 12.5 cm squares
    (open enough to read the sorted trash inside the Bank Sampah cage)."""
    rng = np.random.default_rng(seed)
    yy, xx = np.mgrid[0:SIZE, 0:SIZE]
    cell = SIZE // 16
    wire = ((xx % cell) < 4) | ((yy % cell) < 4)
    lum = 0.62 + (_fbm(rng, SIZE, 8, 3) - 0.5) * 0.3
    rust = np.clip((_fbm(rng, SIZE, 5, 4) - 0.6) * 3.0, 0, 1)
    rgb = np.stack([lum, lum, lum * 1.02], -1) * (1 - rust[..., None] * 0.5) + \
        np.array([0.45, 0.28, 0.17]) * rust[..., None] * 0.5
    return np.concatenate([np.clip(rgb, 0, 1), wire[..., None].astype(float)], -1)


def ponton_hdpe(seed=121):
    """Floating HDPE dock cubes (marina pontoon, blue): 4 x 4 cubes of 0.5 m per 2 m tile,
    each with a soft bevelled top, a centre boss and corner lugs; algae grime in the seams."""
    rng = np.random.default_rng(seed)
    cell = SIZE // 4
    yy, xx = np.mgrid[0:SIZE, 0:SIZE]
    lx, ly = (xx % cell) - cell / 2, (yy % cell) - cell / 2
    edge = np.maximum(np.abs(lx), np.abs(ly)) / (cell / 2)          # 0 centre .. 1 seam
    lum = 0.78 + 0.22 * np.clip((0.97 - edge) / 0.25, 0, 1)         # bevel toward the seam
    lum = np.where(edge > 0.95, 0.35, lum)                          # dark seam
    boss = np.hypot(lx, ly) < cell * 0.14
    lum = np.where(boss, lum * 1.12, lum)
    for cx, cy in ((-1, -1), (-1, 1), (1, -1), (1, 1)):             # corner lugs
        lug = np.hypot(lx - cx * cell * 0.38, ly - cy * cell * 0.38) < cell * 0.055
        lum = np.where(lug, lum * 0.8, lum)
    lum = lum * (0.94 + (_fbm(rng, SIZE, 8, 3) - 0.5) * 0.12)
    blue = np.stack([0.16 * lum, 0.40 * lum, 0.78 * lum], -1)
    algae = np.clip((edge - 0.82) * 5, 0, 1) * np.clip(_fbm(rng, SIZE, 4, 4) * 1.4 - 0.35, 0, 1)
    m = algae[..., None] * 0.7
    return np.clip(blue * (1 - m) + np.array([0.20, 0.26, 0.14]) * m, 0, 1)


HI = 1024
HEIGHTS = {}   # texture name -> height field in [0, 1], filled by the generators below


# --- ground textures v2 (Wesley 2026-12-09): grass bank and village lane, 1024 px
# The first versions painted grass as per-pixel value noise (square green static) and gave the
# lane two ruts across U although lane UVs are world-planar, so every lane showed stripes. These
# draw shapes instead and keep a height field, so the normal map follows blades and pebbles.

# --- tileable helpers ------------------------------------------------------------------------

def _noise_at(grid, x, y):
    """Smooth value noise from a random grid, sampled at float coords in grid cells (wraps)."""
    n = grid.shape[0]
    x0, y0 = np.floor(x).astype(int), np.floor(y).astype(int)
    fx, fy = x - x0, y - y0
    fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
    x0 %= n; y0 %= n
    x1, y1 = (x0 + 1) % n, (y0 + 1) % n
    a, b = grid[y0, x0], grid[y0, x1]
    c, d = grid[y1, x0], grid[y1, x1]
    return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy


def _fbm2(rng, size, base, octaves, warp=0.0):
    """Tileable fBm in [0,1]; warp > 0 bends it with a second noise so patches lose the grid look."""
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float64) / size
    if warp:
        gx, gy = rng.random((4, 4)), rng.random((4, 4))
        xx = xx + (_noise_at(gx, xx * 4, yy * 4) - 0.5) * warp
        yy = yy + (_noise_at(gy, xx * 4, yy * 4) - 0.5) * warp
    out, amp, tot = np.zeros((size, size)), 1.0, 0.0
    for o in range(octaves):
        cells = base * 2 ** o
        out += _noise_at(rng.random((cells, cells)), xx * cells, yy * cells) * amp
        tot += amp
        amp *= 0.5
    out /= tot
    lo, hi = np.percentile(out, 1), np.percentile(out, 99)
    return np.clip((out - lo) / (hi - lo), 0, 1)


def _blur(img, r):
    """Wrap-around box blur, applied twice (close to a gaussian)."""
    for _ in range(2):
        for ax in (0, 1):
            acc = img.copy()
            for k in range(1, r + 1):
                acc = acc + np.roll(img, k, ax) + np.roll(img, -k, ax)
            img = acc / (2 * r + 1)
    return img


def _window(size, cx, cy, rad):
    """Pixel window around (cx, cy) that wraps: index arrays plus local float coords."""
    xs = np.arange(int(cx - rad), int(cx + rad) + 2)
    ys = np.arange(int(cy - rad), int(cy + rad) + 2)
    lx, ly = np.meshgrid(xs + 0.5 - cx, ys + 0.5 - cy)
    return np.ix_(ys % size, xs % size), lx, ly


def _blade(col, hgt, cx, cy, ang, length, width, c_root, c_tip, h_root, h_tip):
    """One tapering grass blade seen from above, root at (cx, cy) pointing along ang."""
    size = col.shape[0]
    idx, lx, ly = _window(size, cx, cy, length + width + 1)
    dx, dy = np.cos(ang), np.sin(ang)
    t = np.clip(lx * dx + ly * dy, 0, length) / length            # 0 at the root, 1 at the tip
    px, py = lx - t * length * dx, ly - t * length * dy
    w = width * (1 - t * 0.85)
    m = np.clip(w + 0.5 - np.sqrt(px * px + py * py), 0, 1)
    h = h_root + (h_tip - h_root) * t
    m = m * (h >= hgt[idx])                                        # taller blade parts sit on top
    c = c_root * (1 - t[..., None]) + c_tip * t[..., None]
    col[idx] = col[idx] * (1 - m[..., None]) + c * m[..., None]
    hgt[idx] = np.maximum(hgt[idx], h * (m > 0.5))


def _pebble(col, hgt, cx, cy, rx, ry, ang, c, sink=0.0):
    """Rounded stone pressed into the ground: dome height, soft contact shadow around it."""
    size = col.shape[0]
    idx, lx, ly = _window(size, cx, cy, max(rx, ry) * 1.8 + 2)
    ca, sa = np.cos(ang), np.sin(ang)
    u, v = (lx * ca + ly * sa) / rx, (-lx * sa + ly * ca) / ry
    d = np.sqrt(u * u + v * v)
    ao = np.clip((1.6 - d) / 0.6, 0, 1) * (d > 1)                  # damp ring where it meets the soil
    col[idx] = col[idx] * (1 - ao[..., None] * 0.16)
    m = np.clip((1 - d) * max(rx, ry), 0, 1)
    dome = np.sqrt(np.clip(1 - d * d, 0, 1))
    shade = (0.82 + 0.18 * dome)[..., None]
    col[idx] = col[idx] * (1 - m[..., None]) + c * shade * m[..., None]
    hgt[idx] = np.maximum(hgt[idx], (0.55 + 0.4 * dome - sink) * (m > 0.3))


def _leaf(col, hgt, cx, cy, length, ang, c):
    """Small fallen leaf: pointed ellipse with a darker midrib."""
    size = col.shape[0]
    idx, lx, ly = _window(size, cx, cy, length + 2)
    ca, sa = np.cos(ang), np.sin(ang)
    u, v = (lx * ca + ly * sa) / length, (-lx * sa + ly * ca) / length
    half = 0.32 * np.sqrt(np.clip(1 - u * u, 0, 1)) * (1 - 0.35 * u)
    m = np.clip((half - np.abs(v)) * length, 0, 1) * (np.abs(u) < 1)
    rib = np.clip(1 - np.abs(v) * length * 0.9, 0, 1) * 0.25
    cc = c * (1 - rib[..., None])
    col[idx] = col[idx] * (1 - m[..., None]) + cc * m[..., None]
    hgt[idx] = np.maximum(hgt[idx], 0.5 * (m > 0.5))


# --- ground grass ----------------------------------------------------------------------------

def tanah_rumput(seed=131):
    """Bank-top ground (SM_Env_RiverValleyTerrain, 4 m tile at 1024 px = 4 mm per pixel).

    Tropical kampung lawn on damp brown soil: dense clumps of blades radiating from their roots,
    a dark under-layer between them, bare worn soil showing in irregular patches with pebbles.
    Lush green and sun-yellowed areas mix at a scale smaller than the tile so repeats stay quiet.
    """
    rng = np.random.default_rng(seed)
    s = HI
    soil_n = _fbm2(rng, s, 8, 6, warp=0.25)
    damp = _fbm2(rng, s, 5, 4, warp=0.4)
    col = np.array([0.34, 0.25, 0.16]) * (0.86 + (soil_n[..., None] - 0.5) * 0.3)
    col = col * (1 - damp[..., None] * 0.22)
    hgt = soil_n * 0.12

    # where grass grows: two warped scales so bare patches are irregular, ~80 % covered
    cover = _fbm2(rng, s, 6, 4, warp=0.5) * 0.55 + _fbm2(rng, s, 12, 3, warp=0.3) * 0.45
    cover = np.clip((cover - 0.18) * 3.4, 0, 1)
    dry = _fbm2(rng, s, 5, 3, warp=0.5)                            # 0 lush, 1 sun-yellowed

    for _ in range(160):                                           # pebbles in the bare soil
        x, y = rng.uniform(0, s, 2)
        if cover[int(y), int(x)] > 0.4:
            continue
        r = rng.uniform(2.5, 7)
        g = rng.uniform(0.38, 0.52)
        _pebble(col, hgt, x, y, r, r * rng.uniform(0.6, 0.95), rng.uniform(0, np.pi),
                np.array([g, g * 0.93, g * 0.84]), sink=0.15)

    under = np.array([0.17, 0.25, 0.09]) * (0.8 + soil_n[..., None] * 0.4)
    um = np.clip(_blur(cover, 3) * 1.25, 0, 1)[..., None]
    col = col * (1 - um) + under * um                              # shaded thatch between blades
    hgt = hgt * (1 - um[..., 0]) + 0.2 * um[..., 0]

    lush_r, lush_t = np.array([0.14, 0.27, 0.07]), np.array([0.34, 0.54, 0.16])
    dry_r, dry_t = np.array([0.22, 0.26, 0.08]), np.array([0.62, 0.58, 0.26])
    n_clumps = 5200
    for _ in range(n_clumps):
        x, y = rng.uniform(0, s, 2)
        cv = cover[int(y), int(x)]
        if rng.random() > cv:
            continue
        dz = dry[int(y), int(x)] ** 1.5
        base = rng.uniform(0, 2 * np.pi)
        for _ in range(rng.integers(5, 11)):
            a = base + rng.normal(0, 1.4)
            rx, ry = x + rng.normal(0, 2.0), y + rng.normal(0, 2.0)
            L = rng.uniform(8, 20) * (0.6 + 0.4 * cv)
            j = rng.uniform(0.82, 1.12)
            _blade(col, hgt, rx, ry, a, L, rng.uniform(1.0, 1.8),
                   (lush_r * (1 - dz) + dry_r * dz) * j, (lush_t * (1 - dz) + dry_t * dz) * j,
                   0.3, rng.uniform(0.7, 1.0))

    for _ in range(36):                                            # a few tiny weed flowers
        x, y = rng.uniform(0, s, 2)
        if cover[int(y), int(x)] < 0.6:
            continue
        c = np.array([0.92, 0.88, 0.70]) if rng.random() < 0.6 else np.array([0.88, 0.72, 0.20])
        for k in range(5):
            a = k * 2 * np.pi / 5 + rng.uniform(0, 0.3)
            _pebble(col, hgt, x + np.cos(a) * 1.6, y + np.sin(a) * 1.6, 1.3, 1.0, a, c)

    occl = np.clip((hgt - _blur(hgt, 4)) * 1.6 + 0.94, 0.72, 1.06)     # crevices between blades darker
    col = col * occl[..., None]
    HEIGHTS["T_Env_TanahRumput"] = hgt
    return np.clip(col, 0, 1)


# --- village lane ----------------------------------------------------------------------------

def jalan_tanah(seed=133):
    """Village lanes (Wesley 2026-11-30, from a kampung footpath photo; v2 2026-12-09).

    Packed, sun-dried dirt in the bank soil hue, 2 m tile at 1024 px (2 mm per pixel). Lane UVs
    are world-planar, so nothing here has a direction: soft trodden patches, a fine crust that
    cracks where it is driest, gravel pressed in, fallen leaves and the odd weed tuft.
    """
    rng = np.random.default_rng(seed)
    s = HI
    tone = _fbm2(rng, s, 6, 5, warp=0.2)
    grain = _fbm2(rng, s, 64, 3)
    trod = _fbm2(rng, s, 8, 4, warp=0.25)                           # darker compacted footfall
    dry = _fbm2(rng, s, 6, 4, warp=0.3)
    col = np.array([0.43, 0.33, 0.23]) * (0.90 + (tone[..., None] - 0.5) * 0.22)
    col = col * (0.95 + grain[..., None] * 0.1)
    col = col * (1 - np.clip((trod - 0.5) * 1.4, 0, 0.6)[..., None] * 0.18)
    hgt = 0.3 + tone * 0.08 + grain * 0.04

    # crust cracks: Voronoi cell edges, only in the driest third of the surface
    n = 140
    pts = rng.random((n, 2)) * s
    yy, xx = np.mgrid[0:s, 0:s].astype(np.float32)
    jit = (_fbm2(rng, s, 16, 2) - 0.5) * 6                         # wobble the straight edges
    xx, yy = xx + jit, yy + jit.T
    d1 = np.full((s, s), 1e9, np.float32); d2 = d1.copy()
    for px, py in pts:
        dx = np.abs(xx - px); dy = np.abs(yy - py)
        dx = np.minimum(dx, s - dx); dy = np.minimum(dy, s - dy)
        d = np.sqrt(dx * dx + dy * dy)
        d2 = np.where(d < d1, d1, np.minimum(d2, d)); d1 = np.minimum(d1, d)
    crack = np.clip(1.4 - (d2 - d1), 0, 1) * np.clip((dry - 0.6) * 4, 0, 1)
    col = col * (1 - crack[..., None] * 0.35)
    hgt = hgt - crack * 0.2
    col = col * (1 + np.clip((dry - 0.5) * 0.25, 0, 0.12))[..., None]   # dry crust a bit paler

    for _ in range(420):                                           # gravel, mostly small
        x, y = rng.uniform(0, s, 2)
        r = rng.choice([rng.uniform(2.5, 5), rng.uniform(5, 11)], p=[0.8, 0.2])
        g = rng.uniform(0.34, 0.50)
        warm = rng.uniform(0.80, 0.94)
        _pebble(col, hgt, x, y, r, r * rng.uniform(0.55, 0.95), rng.uniform(0, np.pi),
                np.array([g, g * warm, g * warm * 0.92]), sink=rng.uniform(0, 0.25))

    leaf_cols = [np.array([0.42, 0.26, 0.11]), np.array([0.55, 0.40, 0.16]), np.array([0.30, 0.20, 0.10])]
    for _ in range(34):
        x, y = rng.uniform(0, s, 2)
        _leaf(col, hgt, x, y, rng.uniform(9, 18), rng.uniform(0, 2 * np.pi),
              leaf_cols[rng.integers(0, 3)] * rng.uniform(0.85, 1.1))

    for _ in range(7):                                             # weeds pushing through
        x, y = rng.uniform(0, s, 2)
        for _ in range(rng.integers(6, 12)):
            _blade(col, hgt, x + rng.normal(0, 1.5), y + rng.normal(0, 1.5), rng.uniform(0, 2 * np.pi),
                   rng.uniform(10, 22), rng.uniform(1.2, 2.0), np.array([0.14, 0.24, 0.07]),
                   np.array([0.40, 0.52, 0.18]), 0.45, 0.9)

    occl = np.clip((hgt - _blur(hgt, 3)) * 1.8 + 0.94, 0.7, 1.05)
    col = col * occl[..., None]
    HEIGHTS["T_Env_JalanTanah"] = hgt
    return np.clip(col, 0, 1)


# --- Gunung Sampah textures v2 ------------------------------------------------------------
# Gunung Sampah textures v2 (Wesley 2026-12-09), 1024 px, read by SG_TrashTriplanar at
# _Tiling 0.12 (one tile = 8.3 m, so 1 px = 8 mm).
#
# The first versions were flat Voronoi cells in palette colours and read as stained glass. These
# stack real pieces of waste back to front, each with its own shape and shading and a contact
# shadow on what lies under it, with dark grime in the gaps: crumpled kresek bags, PET bottles,
# sachets, styrofoam, cans, cardboard, rags and leaves on top; soggy mattress and B3 bags in the
# middle band; black silt with half-buried scraps at the bottom.

def _sd_box(u, v, hx, hy, r=0.0):
    """Signed distance (px) to a rounded box centred at 0."""
    qx, qy = np.abs(u) - hx + r, np.abs(v) - hy + r
    return np.sqrt(np.maximum(qx, 0) ** 2 + np.maximum(qy, 0) ** 2) + np.minimum(np.maximum(qx, qy), 0) - r


class Pile:
    """A canvas that pieces are laid onto, back to front."""

    def __init__(self, rng, base_col):
        self.rng = rng
        self.col = np.broadcast_to(np.asarray(base_col, float), (HI, HI, 3)).copy()
        self.crumple = _fbm2(rng, HI, 48, 3)                   # shared wrinkle field for bags and rags
        self.fine = _fbm2(rng, HI, 160, 2)
        self._edge = _fbm2(rng, 128, 16, 2)

    def crumple_at(self, u, v):
        """Small tileable noise in piece-local coords, so every outline is torn differently."""
        return self._edge[(v * 0.7).astype(int) % 128, (u * 0.7).astype(int) % 128]

    def lay(self, cx, cy, rad, ang, shape, paint, shadow=5.0, alpha=1.0):
        """shape(u, v) -> signed distance in px; paint(u, v, idx) -> rgb. u runs along ang."""
        idx, lx, ly = _window(HI, cx, cy, rad + shadow + 2)
        ca, sa = np.cos(ang), np.sin(ang)
        u, v = lx * ca + ly * sa, -lx * sa + ly * ca
        sd = shape(u, v)
        ring = np.clip(1 - sd / shadow, 0, 1) * (sd > 0)
        self.col[idx] *= (1 - 0.45 * ring ** 1.5)[..., None]     # it shades what it rests on
        m = (np.clip(0.5 - sd, 0, 1) * alpha)[..., None]
        self.col[idx] = self.col[idx] * (1 - m) + paint(u, v, idx) * m

    def finish(self, grime_col, grime=0.35, fade=0.25):
        dust = _fbm2(self.rng, HI, 6, 4, warp=0.4)
        g = np.clip((dust - 0.45) * 2.2, 0, 1)[..., None] * grime
        out = self.col * (1 - g) + grime_col * g * (0.6 + self.col.mean(-1, keepdims=True))
        lum = out.mean(-1, keepdims=True)
        out = out * (1 - fade) + lum * np.array([1.06, 0.97, 0.84]) * fade   # sun-faded, brown cast
        tone = _fbm2(self.rng, HI, 3, 3, warp=0.3)                  # large-scale variation hides the tile
        return np.clip(out * (0.86 + tone[..., None] * 0.24), 0, 1)


# --- pieces ------------------------------------------------------------------------------------

def _kresek(p, x, y, col):
    """Crumpled plastic bag: lobed outline, wrinkles, a shiny fold or two."""
    r = p.rng.uniform(18, 42)
    ph = p.rng.uniform(0, 6.3, 3)
    sq = p.rng.uniform(0.55, 0.95)

    def shape(u, v):
        th = np.arctan2(v, u)
        rr = r * (1 + 0.08 * np.sin(2 * th + ph[0]) + 0.05 * np.sin(5 * th + ph[1]) + 0.03 * np.sin(11 * th + ph[2]))
        return np.sqrt(u * u + (v / sq) ** 2) - rr + (p.crumple_at(u, v) - 0.5) * r * 0.35

    def paint(u, v, idx):
        c = p.crumple[idx]
        sh = 0.62 + 0.55 * c + 0.25 * np.clip((p.fine[idx] - 0.75) * 4, 0, 1)
        knot = np.clip(1 - np.sqrt(u * u + v * v) / (r * 0.25), 0, 1) * 0.25   # pinched handles darker
        return np.asarray(col) * (sh - knot)[..., None]
    p.lay(x, y, r * 1.3, p.rng.uniform(0, 6.3), shape, paint)


def _bottle(p, x, y, body, cap, label):
    L, W = p.rng.uniform(30, 40), p.rng.uniform(9, 12)
    crushed = p.rng.uniform(0.75, 1.0)

    def shape(u, v):
        neck = np.where(u > L * 0.28, 1 - np.clip((u - L * 0.28) / (L * 0.2), 0, 1) * 0.55, 1.0)
        return _sd_box(u, v / np.maximum(neck * crushed, 0.3), L * 0.5, W * 0.5, W * 0.45)

    def paint(u, v, idx):
        cyl = 1 - (v / (W * 0.5 * crushed)) ** 2
        sh = 0.55 + 0.45 * np.sqrt(np.clip(cyl, 0, 1))
        spec = np.clip(1 - np.abs(v / (W * 0.5) + 0.35) * 6, 0, 1) * 0.35   # long highlight
        c = np.broadcast_to(np.asarray(body, float), u.shape + (3,)).copy()
        lab = (np.abs(u + L * 0.05) < L * 0.17)[..., None]
        c = np.where(lab, np.asarray(label, float), c)
        c = np.where((u > L * 0.44)[..., None], np.asarray(cap, float), c)
        return c * sh[..., None] + spec[..., None]
    p.lay(x, y, L * 0.6, p.rng.uniform(0, 6.3), shape, paint, alpha=p.rng.uniform(0.8, 0.95))


def _sachet(p, x, y, a, b):
    w, h = p.rng.uniform(9, 15), p.rng.uniform(6, 10)

    def shape(u, v):
        return _sd_box(u, v, w * 0.5, h * 0.5, 1.0)

    def paint(u, v, idx):
        c = np.where((np.abs(v) < h * 0.18)[..., None], np.asarray(b, float), np.asarray(a, float))
        crimp = (np.abs(u) > w * 0.5 - 1.6) * ((np.floor(v) % 2) * 0.18)
        foil = 0.85 + 0.3 * p.crumple[idx]
        return c * (foil - crimp)[..., None]
    p.lay(x, y, max(w, h) * 0.8, p.rng.uniform(0, 6.3), shape, paint, shadow=3)


def _styrofoam(p, x, y):
    w, h = p.rng.uniform(16, 40), p.rng.uniform(10, 24)
    ph = p.rng.uniform(0, 6.3)

    def shape(u, v):
        jag = (p.crumple_at(u + ph * 40, v) - 0.5) * 7                            # broken edges
        return _sd_box(u, v, w * 0.5, h * 0.5) + jag

    def paint(u, v, idx):
        bead = 0.9 + 0.12 * p.fine[idx]
        return np.array([0.90, 0.89, 0.84]) * bead[..., None]
    p.lay(x, y, max(w, h) * 0.75, p.rng.uniform(0, 6.3), shape, paint)


def _can(p, x, y, col):
    L, W = p.rng.uniform(13, 16), p.rng.uniform(7.5, 8.5)

    def shape(u, v):
        return _sd_box(u, v, L * 0.5, W * 0.5, 1.5)

    def paint(u, v, idx):
        cyl = np.sqrt(np.clip(1 - (v / (W * 0.5)) ** 2, 0, 1))
        rim = (np.abs(u) > L * 0.5 - 1.5)[..., None]
        c = np.where(rim, np.array([0.70, 0.70, 0.68]), np.asarray(col, float))
        return c * (0.45 + 0.6 * cyl)[..., None] + (cyl > 0.92)[..., None] * 0.2
    p.lay(x, y, L * 0.7, p.rng.uniform(0, 6.3), shape, paint, shadow=3)


def _cardboard(p, x, y):
    w, h = p.rng.uniform(20, 50), p.rng.uniform(14, 34)
    tone = p.rng.uniform(0.85, 1.1)

    def shape(u, v):
        return _sd_box(u, v, w * 0.5, h * 0.5, 2)

    def paint(u, v, idx):
        flute = 0.94 + 0.06 * np.sin(u * 1.6)
        soak = np.clip((p.crumple[idx] - 0.55) * 3, 0, 1) * 0.35
        return np.array([0.55, 0.42, 0.27]) * tone * (flute - soak)[..., None]
    p.lay(x, y, max(w, h) * 0.75, p.rng.uniform(0, 6.3), shape, paint)


def _rag(p, x, y, col, stripes=None, r=None):
    """Cloth or mattress piece: soft blob with folds; stripes for kasur ticking."""
    r = r or p.rng.uniform(22, 46)
    ph = p.rng.uniform(0, 6.3, 2)
    sq = p.rng.uniform(0.5, 0.9)

    def shape(u, v):
        th = np.arctan2(v, u)
        rr = r * (1 + 0.12 * np.sin(2 * th + ph[0]) + 0.08 * np.sin(4 * th + ph[1]))
        return np.sqrt(u * u + (v / sq) ** 2) - rr

    def paint(u, v, idx):
        fold = 0.7 + 0.45 * p.crumple[idx]
        c = np.broadcast_to(np.asarray(col, float), u.shape + (3,)).copy()
        if stripes is not None:
            vv = v + (p.crumple[idx] - 0.5) * 14                        # the cloth sags, so do the stripes
            on = np.clip(1.2 - np.abs((vv / 5.0) % 3 - 1.0) * 2, 0, 1)[..., None] * 0.55
            c = c * (1 - on) + np.asarray(stripes, float) * on
        return c * fold[..., None]
    p.lay(x, y, r * 1.25, p.rng.uniform(0, 6.3), shape, paint)


def _trash_leaf(p, x, y):
    L = p.rng.uniform(12, 30)
    col = [np.array([0.30, 0.28, 0.12]), np.array([0.40, 0.30, 0.14]), np.array([0.22, 0.26, 0.10])][p.rng.integers(0, 3)]

    def shape(u, v):
        half = 0.3 * L * np.sqrt(np.clip(1 - (u / L) ** 2, 0, 1))
        return np.maximum(np.abs(v) - half, np.abs(u) - L)

    def paint(u, v, idx):
        rib = np.clip(1 - np.abs(v) * 0.9, 0, 1) * 0.25
        return col * (0.9 - rib + 0.2 * p.fine[idx])[..., None]
    p.lay(x, y, L + 2, p.rng.uniform(0, 6.3), shape, paint, shadow=3)


def _medbag(p, x, y):
    """Yellow B3 bag (#EAB308, faded) with the red hazard band."""
    r = p.rng.uniform(16, 30)
    ph = p.rng.uniform(0, 6.3, 2)

    def shape(u, v):
        th = np.arctan2(v, u)
        return np.sqrt(u * u + (v / 0.75) ** 2) - r * (1 + 0.12 * np.sin(3 * th + ph[0]) + 0.07 * np.sin(6 * th + ph[1]))

    def paint(u, v, idx):
        band = (np.abs(v + r * 0.1 + (p.crumple[idx] - 0.5) * 8) < r * 0.07)[..., None]
        c = np.where(band, np.array([0.62, 0.22, 0.14]), np.array([0.80, 0.64, 0.14]))
        return c * (0.6 + 0.55 * p.crumple[idx])[..., None]
    p.lay(x, y, r * 1.3, p.rng.uniform(0, 6.3), shape, paint)


# --- the three bands ---------------------------------------------------------------------------

def _scatter(p, n, table):
    """Lay n pieces, picking makers by weight; positions are uniform (the texture wraps)."""
    makers, weights = zip(*table)
    w = np.array(weights, float) / sum(weights)
    for _ in range(n):
        x, y = p.rng.uniform(0, HI, 2)
        makers[p.rng.choice(len(makers), p=w)](p, x, y)


def trash_plastik(seed=61):
    """Top band (> 2.5 m): dry, sun-faded household waste, white and black kresek dominating."""
    rng = np.random.default_rng(seed)
    p = Pile(rng, (0.15, 0.11, 0.08))
    kres = [(0.84, 0.84, 0.80)] * 5 + [(0.11, 0.11, 0.12)] * 4 + [(0.55, 0.55, 0.52)] * 2 + [
            (0.64, 0.18, 0.15), (0.26, 0.40, 0.60), (0.28, 0.48, 0.30)]
    btl = [(0.72, 0.82, 0.86), (0.72, 0.82, 0.86), (0.36, 0.58, 0.40), (0.62, 0.44, 0.22)]
    caps = [(0.15, 0.32, 0.70), (0.85, 0.85, 0.82), (0.70, 0.15, 0.12), (0.15, 0.50, 0.25)]
    labels = [(0.80, 0.16, 0.12), (0.12, 0.35, 0.70), (0.90, 0.90, 0.88), (0.20, 0.55, 0.25), (0.92, 0.70, 0.10)]
    sach = [(0.92, 0.72, 0.12), (0.80, 0.18, 0.12), (0.18, 0.48, 0.22), (0.92, 0.48, 0.10), (0.72, 0.72, 0.74)]
    pick = lambda pal: pal[rng.integers(0, len(pal))]
    table = [
        (lambda p, x, y: _kresek(p, x, y, pick(kres)), 30),
        (lambda p, x, y: _bottle(p, x, y, pick(btl), pick(caps), pick(labels)), 14),
        (lambda p, x, y: _sachet(p, x, y, pick(sach), pick(sach)), 9),
        (lambda p, x, y: _styrofoam(p, x, y), 8),
        (lambda p, x, y: _can(p, x, y, pick([(0.72, 0.72, 0.74), (0.70, 0.16, 0.14), (0.20, 0.42, 0.24)])), 5),
        (lambda p, x, y: _cardboard(p, x, y), 5),
        (lambda p, x, y: _rag(p, x, y, pick([(0.32, 0.30, 0.42), (0.55, 0.30, 0.26), (0.45, 0.42, 0.36)])), 4),
        (lambda p, x, y: _trash_leaf(p, x, y), 12),
    ]
    _scatter(p, 2300, table)
    return p.finish(np.array([0.30, 0.22, 0.14]), grime=0.45, fade=0.42)


def trash_kasur_medis(seed=51):
    """Middle band (0.8-2.5 m): soggy kapuk mattresses, rags and yellow B3 bags, wet and stained."""
    rng = np.random.default_rng(seed)
    p = Pile(rng, (0.12, 0.09, 0.07))
    pick = lambda pal: pal[rng.integers(0, len(pal))]
    ticking = [((0.66, 0.60, 0.52), (0.30, 0.36, 0.50)), ((0.64, 0.58, 0.50), (0.55, 0.24, 0.22)),
               ((0.60, 0.56, 0.48), (0.36, 0.44, 0.36))]
    table = [
        (lambda p, x, y: _rag(p, x, y, *pick(ticking), r=rng.uniform(40, 70)), 10),
        (lambda p, x, y: _medbag(p, x, y), 14),
        (lambda p, x, y: _rag(p, x, y, pick([(0.28, 0.25, 0.22), (0.40, 0.34, 0.30), (0.30, 0.32, 0.36)])), 14),
        (lambda p, x, y: _kresek(p, x, y, pick([(0.12, 0.12, 0.12), (0.70, 0.70, 0.66), (0.58, 0.18, 0.14)])), 14),
        (lambda p, x, y: _bottle(p, x, y, (0.62, 0.70, 0.72), (0.80, 0.80, 0.78), (0.82, 0.62, 0.12)), 6),
        (lambda p, x, y: _sachet(p, x, y, (0.84, 0.66, 0.12), (0.66, 0.16, 0.12)), 6),   # syringe boxes
        (lambda p, x, y: _trash_leaf(p, x, y), 6),
    ]
    _scatter(p, 1900, table)
    out = p.finish(np.array([0.22, 0.16, 0.10]), grime=0.6, fade=0.38)
    wet = _fbm2(rng, HI, 5, 4, warp=0.5)
    return np.clip(out * (0.78 - np.clip((wet - 0.5) * 0.5, 0, 0.18))[..., None], 0, 1)


def trash_lumpur(seed=41):
    """Bottom band (< 0.8 m): black anaerobic silt #1C1917 swallowing the lowest scraps."""
    rng = np.random.default_rng(seed)
    p = Pile(rng, (0.10, 0.09, 0.08))
    pick = lambda pal: pal[rng.integers(0, len(pal))]
    table = [
        (lambda p, x, y: _kresek(p, x, y, pick([(0.30, 0.28, 0.24), (0.10, 0.10, 0.10), (0.36, 0.20, 0.16)])), 10),
        (lambda p, x, y: _bottle(p, x, y, (0.40, 0.44, 0.42), (0.30, 0.30, 0.30), (0.34, 0.26, 0.18)), 4),
        (lambda p, x, y: _rag(p, x, y, pick([(0.24, 0.22, 0.18), (0.30, 0.27, 0.22)])), 5),
    ]
    _scatter(p, 700, table)
    scraps = p.col
    mud_n = _fbm2(rng, HI, 6, 6, warp=0.4)
    mud = np.array([0.112, 0.100, 0.090]) * (0.75 + mud_n[..., None] * 0.5)
    sheen = np.clip((_fbm2(rng, HI, 10, 3) - 0.65) * 3, 0, 1)[..., None] * 0.05   # wet film catching sky
    cover = np.clip((_fbm2(rng, HI, 10, 4, warp=0.15) - 0.34) * 4, 0, 1)
    edge = np.clip(1 - np.abs(cover - 0.5) * 8, 0, 1)[..., None] * 0.25           # silt line on the scraps
    c = cover[..., None]
    out = scraps * 0.55 * (1 - c) + mud * c
    return np.clip(out * (1 - edge) + sheen, 0, 1)


def padi(seed=221):
    """M_Env_Padi (latar_luar sawah, 4 m tile): ripe rice seen from above, tufts in planting rows
    (25 cm apart) with dark water showing between, yellowing in patches."""
    rng = np.random.default_rng(seed)
    s = SIZE
    col = np.array([0.22, 0.28, 0.14]) * (0.85 + _fbm(rng, s, 6, 4)[..., None] * 0.3)     # wet mud and water between
    hgt = np.zeros((s, s))
    ripe = _fbm2(rng, s, 3, 3, warp=0.4)
    step = s / 16                                                                          # 16 rows per 4 m
    for iy in range(16):
        for ix in range(16):
            cx, cy = (ix + 0.5) * step + rng.normal(0, 1.5), (iy + 0.5) * step + rng.normal(0, 1.5)
            dz = ripe[int(cy) % s, int(cx) % s]
            root = np.array([0.20, 0.34, 0.10]) * (1 - dz) + np.array([0.40, 0.40, 0.14]) * dz
            tip = np.array([0.46, 0.64, 0.20]) * (1 - dz) + np.array([0.80, 0.72, 0.30]) * dz
            for _ in range(20):
                _blade(col, hgt, cx, cy, rng.uniform(0, 2 * np.pi), rng.uniform(7, 16), rng.uniform(0.9, 1.4), root, tip, 0.3, 1.0)
    return np.clip(col, 0, 1)


def sawah_air(seed=223):
    """M_Env_SawahAir: flooded paddy just planted - muddy water reflecting a pale sky, rows of seedlings."""
    rng = np.random.default_rng(seed)
    s = SIZE
    n = _fbm(rng, s, 5, 4)[..., None]
    col = np.array([0.36, 0.40, 0.40]) * (0.85 + n * 0.25) + np.array([0.06, 0.04, 0.0]) * (1 - n)
    hgt = np.zeros((s, s))
    step = s / 16
    for iy in range(16):
        for ix in range(16):
            if rng.random() < 0.08:
                continue                                                                   # a few missing seedlings
            cx, cy = (ix + 0.5) * step + rng.normal(0, 1.2), (iy + 0.5) * step + rng.normal(0, 1.2)
            for _ in range(6):
                _blade(col, hgt, cx, cy, rng.uniform(0, 2 * np.pi), rng.uniform(3, 7), rng.uniform(0.7, 1.1),
                       np.array([0.18, 0.30, 0.10]), np.array([0.42, 0.60, 0.20]), 0.3, 1.0)
    return np.clip(col, 0, 1)


def talud_beton(seed=141):
    """River revetment (talud): 1 m x 0.5 m precast concrete blocks laid in running bond,
    dark joints, damp algae/silt stains rising from the waterline. Grey, full colour."""
    rng = np.random.default_rng(seed)
    yy, xx = np.mgrid[0:SIZE, 0:SIZE]
    bw, bh = SIZE // 4, SIZE // 8                                        # 4 m tile -> 1 m x 0.5 m
    row = yy // bh
    xs = xx + (row % 2) * (bw // 2)
    lx, ly = xs % bw, yy % bh
    joint = np.minimum(np.minimum(lx, bw - lx), np.minimum(ly, bh - ly))
    block_id = row * 8 + (xs // bw) % 8
    tone = rng.uniform(0.62, 0.78, 64)[block_id % 64]
    grain = _fbm(rng, SIZE, 8, 5)
    lum = tone + (grain - 0.5) * 0.16 - (rng.random((SIZE, SIZE)) > 0.994) * 0.2
    lum = np.where(joint < 3, 0.26 + grain * 0.06, lum * (0.88 + 0.12 * np.clip(joint / 6, 0, 1)))
    stain = np.clip((_fbm(rng, SIZE, 4, 5) - 0.45) * 2.5, 0, 1)
    rgb = np.stack([lum, lum * 1.01, lum * 0.98], -1)
    algae = np.array([0.30, 0.34, 0.20]) * lum[..., None]
    m = stain[..., None] * 0.55
    return np.clip(rgb * (1 - m) + algae * m, 0, 1).transpose(1, 0, 2)   # long side along V = river (+Z)


def lumpur_dasar(seed=151):
    """Riverbed silt: dark wet brown-black mud with ripples along the flow (+Z = V),
    sunken stones and a few half-buried scraps."""
    rng = np.random.default_rng(seed)
    base = 0.62 + (_fbm(rng, SIZE, 5, 6) - 0.5) * 0.5
    v = np.arange(SIZE)[:, None] / SIZE
    warp = _fbm(rng, SIZE, 4, 3) * 3.0
    ripple = np.sin((v * 12 + warp) * 2 * np.pi) * 0.07
    lum = base + ripple
    mud = np.stack([0.24, 0.19, 0.13], -1) * lum[..., None]
    stones = np.clip((_value_noise(rng, SIZE, 48) - 0.85) * 10, 0, 1)[..., None]   # sunken stones
    mud = mud * (1 - stones * 0.7) + np.array([0.22, 0.21, 0.18]) * stones * 0.7
    scraps = _clutter(seed + 1, 50, [(0.30, 0.27, 0.22), (0.22, 0.25, 0.28), (0.40, 0.34, 0.20)], [3, 2, 1], 0.5, 0.5)
    mask = np.clip((_fbm(rng, SIZE, 8, 4) - 0.66) * 6.0, 0, 1)[..., None]
    return np.clip(mud * (1 - mask) + scraps * 0.5 * mask, 0, 1)


# ---------------- vegetation (SM_Env_Vegetasi): RGBA cards are alpha-clipped, leaf along V ----------------

def _uv_grid():
    yy, xx = np.mgrid[0:SIZE, 0:SIZE].astype(np.float32)
    return xx / SIZE, 1.0 - yy / SIZE                              # u right, v up (v = 1 is the image top)


def daun_pisang(seed=161):
    """Banana leaf card: thick pale midrib up V, parallel side veins, wind-torn edge strips,
    a dry brown margin and sun-yellowed tip. Base (v = 0) sits on the petiole."""
    rng = np.random.default_rng(seed)
    u, v = _uv_grid()
    half = 0.46 * np.sin(np.clip(v, 0, 1) * np.pi) ** 0.55          # leaf outline
    du = np.abs(u - 0.5)
    rows = _value_noise(rng, SIZE, 128)[:, :1]                      # a few thin wind tears along the veins
    tears = (rows > 0.80) & (np.abs(np.sin(np.arange(SIZE)[:, None] * 0.9)) < 0.6)
    split = np.repeat(tears, SIZE, 1) & (du > 0.16) & (v > 0.15)
    inside = (du < half) & (v > 0.02) & (v < 0.99) & ~split
    vein = 0.5 + 0.5 * np.cos((v * 110 + du * 70) * np.pi)          # angled parallel veins
    lum = 0.78 + vein * 0.08 + (_fbm(rng, SIZE, 6, 4) - 0.5) * 0.2
    col = np.stack([0.30, 0.52, 0.16], -1) * lum[..., None]
    side = np.where(u < 0.5, 1.0, 0.86)[..., None]                  # the two halves catch light differently
    col *= side
    rib = np.clip(1 - du / 0.022, 0, 1)[..., None]
    col = col * (1 - rib) + np.array([0.62, 0.72, 0.38]) * rib
    edge = np.clip((du - half + 0.05) / 0.05, 0, 1)[..., None] * (_fbm(rng, SIZE, 8, 3)[..., None] > 0.45)
    col = col * (1 - edge * 0.8) + np.array([0.52, 0.40, 0.22]) * edge * 0.8
    tip = np.clip((v - 0.8) * 4, 0, 1)[..., None] * 0.5
    col = col * (1 - tip) + np.array([0.62, 0.58, 0.24]) * tip
    return np.concatenate([np.clip(col, 0, 1), inside[..., None].astype(float)], -1)


def rumput_alang(seed=171):
    """Grass / alang-alang card: ~70 tapering blades rising from v = 0, green at the root,
    straw-tipped; a few seed plumes. Alpha = blade coverage."""
    rng = np.random.default_rng(seed)
    u, v = _uv_grid()
    a = np.zeros((SIZE, SIZE)); col = np.zeros((SIZE, SIZE, 3))
    for _ in range(70):
        x0, h, lean, w = rng.uniform(0.05, 0.95), rng.uniform(0.45, 0.98), rng.uniform(-0.25, 0.25), rng.uniform(0.006, 0.014)
        t = np.clip(v / h, 0, 1)
        cx = x0 + lean * t * t
        blade = (np.abs(u - cx) < w * (1 - t) + 0.0015) & (v < h)
        shade = rng.uniform(0.75, 1.1)
        green, straw = np.array([0.28, 0.46, 0.14]) * shade, np.array([0.70, 0.64, 0.36]) * shade
        c = green * (1 - t[..., None] ** 2) + straw * t[..., None] ** 2
        col = np.where(blade[..., None], c, col); a = np.maximum(a, blade)
    col *= (0.55 + 0.45 * np.clip(v * 2.5, 0, 1))[..., None]          # darker in the dense base
    return np.concatenate([np.clip(col, 0, 1), a[..., None]], -1)


def daun_rimbun(seed=181):
    """Dense leaf cluster (ketapang / semak / bambu crown): ~900 small overlapping ovate leaves,
    each lit from the top-left with a pale midrib; deeper layers darker. Alpha = ragged edge."""
    rng = np.random.default_rng(seed)
    u, v = _uv_grid()
    col = np.zeros((SIZE, SIZE, 3)) + np.array([0.06, 0.12, 0.04])
    alpha = np.zeros((SIZE, SIZE), bool)
    r_all = np.hypot(u - 0.5, v - 0.5)
    for i in range(900):
        cx, cy = rng.uniform(0.04, 0.96, 2)
        if np.hypot(cx - 0.5, cy - 0.5) > 0.46:
            continue
        ln, wd, ang = rng.uniform(0.035, 0.06), rng.uniform(0.014, 0.024), rng.uniform(0, np.pi)
        x0, x1 = int(max(0, (cx - ln) * SIZE)), int(min(SIZE, (cx + ln) * SIZE + 1))
        y0, y1 = int(max(0, (1 - cy - ln) * SIZE)), int(min(SIZE, (1 - cy + ln) * SIZE + 1))
        uu, vv = u[y0:y1, x0:x1] - cx, v[y0:y1, x0:x1] - cy
        a_ = uu * np.cos(ang) + vv * np.sin(ang)
        b_ = -uu * np.sin(ang) + vv * np.cos(ang)
        t = (a_ / ln) ** 2 + (b_ / (wd * (1.15 - 0.6 * (a_ / ln)))) ** 2
        m = t < 1
        depth = i / 900.0                                               # later leaves sit on top: lighter
        hue = rng.random()
        base = np.array([0.18, 0.36, 0.11]) * (1 - hue) + np.array([0.32, 0.48, 0.15]) * hue
        lit = 0.55 + 0.45 * depth + 0.25 * np.clip(-b_ / wd, -1, 1)     # one leaf half catches the sun
        c = base * lit[..., None] * (1 - 0.25 * t[..., None])
        c = np.where((np.abs(b_) < 0.0025)[..., None], c * 1.35, c)      # midrib
        col[y0:y1, x0:x1] = np.where(m[..., None], c, col[y0:y1, x0:x1])
        alpha[y0:y1, x0:x1] |= m
    col *= (0.75 + 0.5 * _fbm(rng, SIZE, 3, 3))[..., None]
    alpha &= r_all < 0.48
    return np.concatenate([np.clip(col, 0, 1), alpha[..., None].astype(float)], -1)


def kulit_pohon(seed=191):
    """Bark: vertical furrows (along V) broken into plates, lichen flecks. Light, tinted per material."""
    rng = np.random.default_rng(seed)
    u, v = _uv_grid()
    warp = _fbm(rng, SIZE, 4, 4)
    furrow = np.abs(np.sin((u * 9 + warp * 1.4) * np.pi)) ** 0.5
    plates = _value_noise(rng, SIZE, 32)
    lum = 0.42 + furrow * 0.38 + (plates - 0.5) * 0.12
    lichen = np.clip((_fbm(rng, SIZE, 8, 4) - 0.62) * 5, 0, 1)[..., None]
    col = np.repeat(lum[..., None], 3, -1) * np.array([1.0, 0.93, 0.84])
    return np.clip(col * (1 - lichen * 0.5) + np.array([0.62, 0.66, 0.50]) * lichen * 0.5, 0, 1)


def bambu(seed=201):
    """Bamboo culm: green-yellow with a node ring every 1/3 tile along V, white bloom below
    each node and dry brown streaks."""
    rng = np.random.default_rng(seed)
    u, v = _uv_grid()
    ph = (v * 3) % 1.0
    node = np.exp(-((ph - 0.02) / 0.012) ** 2) + np.exp(-((ph - 0.985) / 0.01) ** 2)
    bloom = np.clip(1 - np.abs(ph - 0.07) / 0.05, 0, 1) * 0.25
    streak = np.clip((np.repeat(_value_noise(rng, SIZE, 24)[:1, :], SIZE, 0) - 0.6) * 3, 0, 1)
    col = np.array([0.46, 0.56, 0.22]) * (0.85 + (_fbm(rng, SIZE, 6, 3) - 0.5) * 0.3)[..., None]
    col = col * (1 - streak[..., None] * 0.6) + np.array([0.58, 0.48, 0.28]) * streak[..., None] * 0.6
    col = col + bloom[..., None] * np.array([0.9, 0.9, 0.8])
    col = col * (1 - node[..., None] * 0.55)
    return np.clip(col, 0, 1)


def daun_kelapa(seed=211):
    """Coconut frond card: rachis up V with ~34 pairs of narrow drooping leaflets."""
    rng = np.random.default_rng(seed)
    u, v = _uv_grid()
    a = np.abs(u - 0.5) < 0.012
    col = np.zeros((SIZE, SIZE, 3)) + np.array([0.55, 0.52, 0.28])
    for i in range(34):
        vb = 0.03 + i * 0.028
        ln = 0.46 * np.sin(np.clip((vb - 0.0) / 1.0, 0, 1) * np.pi) ** 0.4
        for sgn in (-1, 1):
            d = (u - 0.5) * sgn
            along = np.clip(d / max(ln, 1e-3), 0, 1)
            vc = vb + along * 0.07                                      # leaflets sweep toward the tip
            leaflet = (d > 0) & (d < ln) & (np.abs(v - vc) < 0.007 * (1 - along) + 0.002)
            shade = rng.uniform(0.8, 1.1)
            c = np.array([0.30, 0.50, 0.15]) * shade * (1 - along[..., None] * 0.25) + np.array([0.12, 0.08, 0.0]) * along[..., None]
            col = np.where(leaflet[..., None], c, col); a = a | leaflet
    return np.concatenate([np.clip(col, 0, 1), a[..., None].astype(float)], -1)


GENERATORS = {
    "T_Env_BatuKali": batu_kali,
    "T_Env_BetonKotor": beton_kotor,
    "T_Env_CatKarat": cat_karat,
    "T_Trash_Lumpur": trash_lumpur,
    "T_Trash_KasurMedis": trash_kasur_medis,
    "T_Trash_Plastik": trash_plastik,
    "T_Env_Kayu": kayu_lapuk,
    "T_Env_Tali": tali,
    "T_Env_TrashPalette": trash_palette,
    "T_Env_SengGelombang": seng_gelombang,
    "T_Env_KawatJaring": kawat_jaring,
    "T_Env_PontonHDPE": ponton_hdpe,
    "T_Env_TanahRumput": tanah_rumput,
    "T_Env_JalanTanah": jalan_tanah,
    "T_Env_TaludBeton": talud_beton,
    "T_Env_LumpurDasar": lumpur_dasar,
    "T_Env_DaunPisang": daun_pisang,
    "T_Env_RumputAlang": rumput_alang,
    "T_Env_DaunRimbun": daun_rimbun,
    "T_Env_KulitPohon": kulit_pohon,
    "T_Env_Bambu": bambu,
    "T_Env_DaunKelapa": daun_kelapa,
    "T_Env_Padi": padi,
    "T_Env_SawahAir": sawah_air,
}


def normal_from_albedo(rgb, strength):
    """Tileable tangent-space normal map (OpenGL / Unity: +G = up the V axis) from albedo
    luminance used as height: dark joints, ruts and cracks sink, bright blades and stones rise."""
    h = rgb[..., :3].mean(-1)
    h = (h + np.roll(h, 1, 0) + np.roll(h, -1, 0) + np.roll(h, 1, 1) + np.roll(h, -1, 1)) / 5.0   # soften pixel noise
    du = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 0.5
    dv = (np.roll(h, 1, 0) - np.roll(h, -1, 0)) * 0.5          # image row 0 is the top (v = 1)
    n = np.stack([-du * strength, -dv * strength, np.ones_like(h)], -1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    return n * 0.5 + 0.5


NORMALS = {   # normal map name: (albedo generator, height strength)
    "T_Env_TanahRumput_N": ("T_Env_TanahRumput", 80.0),   # strengths for these two scale a height field
    "T_Env_JalanTanah_N": ("T_Env_JalanTanah", 160.0),
    "T_Env_TaludBeton_N": ("T_Env_TaludBeton", 14.0),
    "T_Env_LumpurDasar_N": ("T_Env_LumpurDasar", 22.0),
}


def normal_from_height(h, strength):
    """Tileable tangent-space normal map (OpenGL / Unity: +G up the V axis) from a height field."""
    h = (h + np.roll(h, 1, 0) + np.roll(h, -1, 0) + np.roll(h, 1, 1) + np.roll(h, -1, 1)) / 5.0
    du = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 0.5
    dv = (np.roll(h, 1, 0) - np.roll(h, -1, 0)) * 0.5            # image row 0 is the top (v = 1)
    n = np.stack([-du * strength, -dv * strength, np.ones_like(h)], -1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    return n * 0.5 + 0.5


def save_png(name, rgb, out_dir):
    os.makedirs(out_dir, exist_ok=True)
    path = os.path.join(out_dir, name + ".png")
    has_alpha = rgb.shape[-1] == 4
    n = rgb.shape[0]                                              # 512, or 1024 for the ground maps
    img = bpy.data.images.new(name, n, n, alpha=has_alpha)
    rgba = np.clip(rgb, 0, 1) if has_alpha else np.concatenate([np.clip(rgb, 0, 1), np.ones((n, n, 1))], -1)
    img.pixels.foreach_set(rgba[::-1].astype(np.float32).ravel())   # Blender rows start at the bottom
    img.filepath_raw = path
    img.file_format = "PNG"
    if has_alpha:
        img.alpha_mode = "STRAIGHT"
    img.save()
    bpy.data.images.remove(img)
    return path


def _normal(src, k):
    rgb = GENERATORS[src]()
    return normal_from_height(HEIGHTS[src], k) if src in HEIGHTS else normal_from_albedo(rgb, k)


def build_all(out_dir, only=None):
    """Write every texture, or just the names in `only` (albedo and normal names both work)."""
    pick = (lambda n: True) if not only else (lambda n: n in only)
    paths = [save_png(name, fn(), out_dir) for name, fn in GENERATORS.items() if pick(name)]
    paths += [save_png(name, _normal(src, k), out_dir) for name, (src, k) in NORMALS.items() if pick(name)]
    return paths
