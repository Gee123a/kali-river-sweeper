# Readability at 20 m on turbid water (JC, 6 Dec 2026)

Closes the readability checks of plan_jc Task 6C (quest givers recognisable at 20 m) and Task 7A (bundles readable
on brown water). Editor render only: Unity 6 batch mode, not played by a person.

## Setup

- 1920 x 1080, field of view 60 deg, camera 1.5 m above the water (standing in a boat), looking 20 m across.
- `M_KaliWater` with `_WaterClarity = 0` (the dirtiest water, start of the game), sun 48 deg high.
- All 19 `PF_Trash_InstBundle_*` prefabs on the water at 20 m, 1.6 m apart.
- 15 villagers on a bank 23 m away, spawned through `KaliNpcBuilder.SpawnNpcGroups` (the same code the map bake
  uses): Pak RT Agus, Bu Siti, Pak Darto, Mbok Nah, Raka, Pak Udin, then the 6 adult and 3 kid crowd looks. Kids are
  shown at adult size here; in the game they are scaled to 0.64.
- The zoom shots use the same camera position with a 3x narrower field of view. They show what a player sees in
  a 640 x 360 part of the screen, enlarged.

| Full frame | Zoom, left | Zoom, right |
|---|---|---|
| ![](readability/read_20m.png) | ![](readability/zoom20_left.png) | ![](readability/zoom20_right.png) |

## Result

| What | At 20 m | Change |
|---|---|---|
| Pak RT Agus | peci, white shirt, green sarung: unique | none |
| Bu Siti | pink kerudung: unique | none |
| Pak Darto | caping and blue shirt; the crowd look `WargaBapakA` had the same caping and blue shirt | `WargaBapakA` shirt is now olive (`villager_variants.py`) |
| Mbok Nah | konde, orange shirt, striped sarung: unique | none |
| Raka | kid scale, yellow shirt, red shorts: unique | none |
| Crowd | 6 adult looks and 3 kid looks, all different from each other and from the quest givers | none |
| Branded and normal bundles | they read as coloured specks; flat packs are thin when seen from the side, but that is the viewing angle | none |
| `BanBekas` (new) | first version: dark grey on brown, almost invisible | lighter worn shoulder, mud-coloured bead, floats higher |
| `SandalSwallow` (new) | first version at 1.3x life size: a dot | 1.6x life size |
| `EcengGondok`, `BatangPisang`, `KasurKapuk` (new) | green star with a lilac flower, pale trunk, red-white stripes: readable | none |
| `SpillBarrierFloat`, `PumpGenerator` (new) | yellow boom with red bands; red-yellow pump in a black frame: readable | none |

## Still open

- `Main.unity` still has the old looks until Ivan re-bakes the map.
- Nobody has looked at this in a real play session, with the bundle field moving and the day-night light.
