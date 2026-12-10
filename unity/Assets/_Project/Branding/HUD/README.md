# HUD kit (JC)

The HUD in the same hand-made style as the KALI logo: nailed kampung planks, paper notes and
signs hung on a rope. No Siaga panel (Ivan, 5 Dec). Playtest feedback was that the old HUD "looked too AI"; this replaces the flat dark boxes.

`HUD_Mockup.png` shows the whole kit over a real frame of `Main.unity` (1920 x 1080). It is a picture only, the
numbers in it are fake. The pieces below are what goes into Unity.

## Pieces

All are transparent PNGs. In Unity set **Texture Type = Sprite (2D and UI)**, **Mesh Type = Full Rect**, no mipmaps.

| File | Size | Use | Image Type / borders (L, R, T, B in px) |
|---|---|---|---|
| `T_HUD_Board.png` | 512 x 128 | one plank with a nail at each end; stack 1-3 of them behind a panel | Sliced, 40, 40, 0, 0 (stretch width only, keep height 128 or scale the RectTransform) |
| `T_HUD_Paper.png` | 512 x 256 | paper note on the planks (HP, objective, cash, minimap, tool cards) | Sliced, 16, 16, 16, 16 |
| `T_HUD_Sign.png` | 320 x 220 | one sign hanging from a rope (top status: gunung sampah, kejernihan, monsun) | Simple |
| `T_HUD_Rack.png` | 680 x 160 | tool rack plank with three pegs; tool cards are `T_HUD_Paper` hung under the pegs | Simple |
| `T_HUD_Nail.png` | 64 x 64 | spare nail / pin for anything else | Simple |

## Text and colours

- Big words and numbers: **Barlow Condensed Bold** (`UI/Fonts/BarlowCondensed-Bold SDF`).
- Small labels and numbers on paper: **IBM Plex Mono SemiBold**.
- Ink on paper `#2A1A0E`, text on wood `#F3E6C9`, paper `#E6DDC8`.
- Bars: teal `#1B6B63` (stamina, kejernihan), red for HP tabs; map pins amber / red / yellow.

## Where each game element goes (a suggestion: Niki arranges the real layout)

| Game element | Piece |
|---|---|
| HP + stamina, top left | 1 board + paper, 10 red HP tabs, teal stamina bar |
| Current objective / nearest task | 3 boards + paper with a nail |
| Gunung sampah, kejernihan, monsun timer + clock | 3 signs on one rope, top centre |
| Minimap | 4 boards + paper, river drawn in teal, stations as small coloured pins |
| Kas, muatan, Normal/Medis/Bio, kepercayaan warga | 3 boards, Rp on the top plank, the rest on paper |
| Tools 1-3 | rack plank + three paper cards; owned tool in ink, missing tools greyed and hung slightly higher |
| Interaction prompt ([E] Naik perahu) | 1 board, key letter on a small paper square |

Layout (Niki) and the code that fills the numbers (`KaliHud`, Ivan) are not changed here.

The in-game HUD is drawn in code by `KaliHud` (`Scripts/Player/KaliHud*.cs`); its colour tokens and fonts are in `docs/DESIGN.md`.

## Rebuild

Source: `blender/Scripts/build_hud.py` (uses the wood materials from `blender/Scripts/build_logo.py`).

    blender -b --factory-startup -P blender/Scripts/build_hud.py                    # pieces + transparent mockup
    blender -b --factory-startup -P blender/Scripts/build_hud.py -- <frame.png>     # mockup over a game frame
