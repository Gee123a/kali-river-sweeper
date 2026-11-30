# Branding (JC)

KALI logo: "KALI" in Barlow Condensed Bold, the lower third of each letter filled with a wavy river line (the river
being cleaned), "PENYAPU SUNGAI" in IBM Plex Mono underneath. Colours and fonts from `docs/DESIGN.md`.

| File | Use |
|---|---|
| `T_Logo_KALI_Light.png` | full logo on light backgrounds (vellum `#F4F2EC`, white): ink `#1E1F1D`, river `#1B6B63` |
| `T_Logo_KALI_Dark.png` | full logo on dark backgrounds (charcoal, night scenes): vellum `#F4F2EC`, river `#2FB5A8` |
| `T_Logo_KALI_Mark_Light.png` / `_Mark_Dark.png` | "KALI" only, for sizes under about 200 px wide (the second line stops reading there) |

All are 2048 px wide transparent PNGs. In Unity set Texture Type to **Sprite (2D and UI)** for the welcome screen.

Source: `blender/build_logo.py` (regenerates every PNG) and `blender/KALI_Logo.blend`:

    blender -b --factory-startup -P blender/build_logo.py
