# Branding (JC)

KALI logo: the word KALI knocked together from nailed wooden planks (kampung jetty boards), its feet in the teal
river with floating trash (bottle, kresek, styrofoam, can) and a bamboo serok scooping a bottle beside the I.
"PENYAPU SUNGAI" is painted on a nailed board underneath.

| File | Use |
|---|---|
| `T_Logo_KALI.png` | full logo; reads on light and dark backgrounds (wood and water carry their own colour) |
| `T_Logo_KALI_Mark.png` | planks + river only, no sign: for sizes under about 300 px wide |

Both are 2048 px wide transparent PNGs. In Unity set Texture Type to **Sprite (2D and UI)** for the welcome screen.

Source: `blender/build_logo.py` (rebuilds both PNGs and the scene) and `blender/KALI_Logo.blend`:

    blender -b --factory-startup -P blender/build_logo.py
