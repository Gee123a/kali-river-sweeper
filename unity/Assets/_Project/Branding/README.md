# Branding (JC)

KALI logo: the word KALI knocked together from nailed wooden planks (kampung jetty boards), its feet in the teal
river with floating trash (bottle, kresek, styrofoam, can) and a bamboo serok scooping a bottle beside the I.

`T_Logo_KALI.png` reads on light and dark backgrounds (wood and water carry their own colour).

It is a 2048 px wide transparent PNG. In Unity set Texture Type to **Sprite (2D and UI)** for the welcome screen.

Source: `blender/Scripts/build_logo.py` (rebuilds the PNG and the scene) and `blender/Modelling/Branding/KALI_Logo.blend`:

    blender -b --factory-startup -P blender/Scripts/build_logo.py
