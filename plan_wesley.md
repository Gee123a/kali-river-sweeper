# AI Implementation Plan: Wesley (Environment Architecture & Water Shaders Lead)

> **Instructions for AI**: You are the dedicated AI 3D Environment Artist & Technical Shader Mentor for **Wesley Goeinawan**. Wesley is starting from scratch and does not yet know this project's codebase - always explain Unity `2022.3.46f1 LTS (URP)` and Blender `5.3.0` steps click-by-click in beginner-friendly language while strictly enforcing every C# contract below. Never edit Ivan's `Scripts/`, JC's `Props/`/`Rigging/`/`Lighting/`, or Niki's `VFX/`/`UI/`/`Audio/`.

---

## Update 6 December 2026: read this first

The build state, the open pull requests and the test results are in [plan.md](./plan.md) section 1; where this file conflicts with `plan.md`, `plan.md` wins. Below is Wesley's status as of 6 December, copied from `plan.md`. "not reported" means nothing in the repository says it was done, so the owner should say.

**Pull `main`, let Unity re-import, and play once before you build on it.**

| ID | Task | Status 6 Dec | What is left |
|---|---|---|---|
| W1 | Excavator landing, ramp and collision (X4) | ramp and pad exist from earlier; nothing new reported | check with the driving excavator that banks and jetties do not snag it |
| W2 | Drop-box officers at Utara Timur walk over the water | not reported | say if done |
| W3 | Place the merged hills, jetties, trees, fences and paths | in progress: 6 Dec bridge structure redone (deck truss, gapura on footings), riverside lanes run under the deck, sea sheet past the map edge | say what is left |
| W4 | Karantina marker readable from far; final look at pos ronda | Karantina now faces the river (6 Dec); readability from far and pos ronda not reported | say if done |
| W5 | Scene check: seller behind the counter, B3 kiosk zones, drum order | not reported | say if done |
| W6 | River and jam readability when very full | the sea sheet hides the riverbed past Pintu Air (6 Dec); the rest not reported | check with 8,000 bundles |
| W7 | Transforms, lightmap UVs, `.meta` check for every environment prefab | not reported | say if done |
| W8 | Report: environment and shaders | not reported | write it |
| W9 | Play check, and the three bridge model points (X7) | not done by a person | walk it once; fix the overlaps in the X7 row (leaves into pier posts and caps, rope rails) |

Also done by Wesley since 1 Dec: price boards now show the game's own numbers and Gudang Pengepul pays a flat Rp 100 (specs and QA test updated), walkway under Jembatan Utama kept open (Niki got wedged there; 0 blocked spots, all 26 villager routes still clear), minimap legend only with the big map, save v2 (clock, position and view, boat or excavator ride, excavator pose; his branch reports QA 48/48).
New work from the trash fix, for Wesley: the kampung jetty prefab `PF_Env_JettyKayu` has a collider only on its deck (about 1.3 m above the water), so the posts standing in the water have none and the trash passes through them; `PF_Env_KampungDressing` has no colliders at all.
Note: save v2 changed Ivan's files (`KaliSave.cs`, `RiverGameManager.Save.cs`, `KaliPlayerController.cs` and the save tests); Ivan reviews. PR 27 (merged) also added a `doneQuestIds` field to `KaliSave` next to save v2.

<details>
<summary>Update 1 December 2026 (old, kept for reference)</summary>

`main` on GitHub is at `677ae9f` and holds everything built so far (materials, Regu Warga crew, excavator driving, drawbridge, re-baked `Main.unity`). It compiles and passes 59/59 test groups, but **nobody has played it yet**. **Pull `main`, let Unity re-import, and play once before you build on it.** The master plan [plan.md](./plan.md) wins over anything older below; the tasks here are copied from it (everyone carries 13 points, **[open]** until you confirm).

**Your files were edited, please review:** for the drawbridge, `blender/Scripts/wesley_env/jembatan.py` and `build_env.py` and `SM_Env_JembatanUtama.fbx` changed (the centre span is now two leaves, `Jembatan_Daun_Barat` and `_Timur`, children of the fixed bridge, hinged at x = ±7.2 m on the deck underside; the fixed deck stops 0.2 m short of each pier; `export()` in `build_env.py` keeps a child's location because its origin is a pivot). `SM_Env_Pack.blend` was not re-saved: re-run `build_env` when you want it refreshed. **Open model points (X7):** loose rope rails when the leaves are up, the river pier posts overlapping the leaves' edges, and the 0.2 m gap at each hinge. Change anything you like; the code finds the leaves by name.

| ID | Task | Size |
|---|---|---|
| W1 | Excavator landing, ramp and collision (X4) | M |
| W2 | Drop-box officers at Utara Timur walk over the water | S |
| W3 | Place the merged hills, jetties, trees, fences and paths in the map | M |
| W4 | Karantina marker readable from far; final look at pos ronda | M |
| W5 | Check in the scene: seller behind the counter, B3 kiosk zones, drum order | S |
| W6 | River and jam readability when very full (water, foam, jam art) | S |
| W7 | Transforms, lightmap UVs and `.meta` check for every environment prefab | S |
| W8 | Report: environment and shaders | M |
| W9 | Play check: walk every jetty, stilt house and the bridge; open the drawbridge and report the three model points under X7 | S |

</details>


---

## Fourth playtest list (30 Nov evening): Wesley's items

- [x] **Pos Ronda remodel** (Wesley's reference): four dark wooden posts, a grey zinc gable roof whose gable carries the POS RONDA board, plank half walls on the back and both sides, a raised floor with a woven mat, an open front, and a kentongan hanging from the tie beam past the front-right post (`landmark.py`, 566 tris). It is solid: floor, walls, posts and kentongan (`EnvSolidColliders.PosRondaBoxes`, also used by `EnvDressingBuilder`). The RT notice board stays beside it.
- [x] **Every character can be hit, with a stagger instead of a ragdoll** (Wesley chose the stagger). A left click aimed at anyone within the tool reach (4.2 m, about 45 degrees of aim) works from the bank or the boat. That covers villagers, the kids in the water and the drop-box petugas. The whole body tips 22 degrees away from the player and sways back upright within 0.5 s (`KaliHitStagger`, Hips bone over the animation). It shifts at most 12 cm, and the offset is undone before every animation frame, so nobody is thrown off their spot or stays face down. Kids in the water spin over two and a half turns in 0.7 s (Wesley: "lucu"), keep playing and circling upside down for 1 s, then roll back upright in 0.35 s. Each new hit starts it again. They say a line; kids and the petugas have their own lines.
- [x] **Shop labels:** "DIPAKAI" is now "SEDANG DIPAKAI", and "PAKAI"/"PILIH" for an owned tool in another slot is now "GANTI KE INI" (`KaliShop.cs`, `KaliShopController.cs`, shop QA).
- [x] **Bin order:** the drop-box trio reads Normal, Medis, Biohazard from left to right for a player facing it (`KaliDropBoxSetup.cs`). The B3 kiosks now have Medis on the left and Biohazard on the right (`dropoff.py`).
- [x] **Warung, open 24 hours:** each es teh seller stands inside the warung, behind the etalase, instead of outside (`KaliNpcBuilder.cs`). They stay open day and night and only close up (step inside) during a flood (`KaliAmbientNpc.WantsHome`). The warung sells two things:
  - [E] Es Teh: Rp 5.000, +30 HP (unchanged).
  - [R] Extra Joss: Rp 4.000. The swim stamina ceiling jumps to 150 and you start full. The extra 50 fades linearly over 3 minutes, 10 every 36 s: 125 with 1:30 left, 100 at the end (ceiling = 100 + 50 × time left / 180 s). The HUD shows "x / ceiling · Extra Joss m:ss" (`RiverGameManager.SwimStaminaMax`, `TryBuyExtraJoss`).
  - The seller prompt card has the warung name as its title and two equal rows below it: "[E] Es Teh · Rp 5.000 · +30 HP" and "[R] Extra Joss · Rp 4.000 · stamina 150 selama 3 menit" (`KaliHud` second key row).
- [x] **Quest "!" readable from every side:** the flat marker turns its front (+Z, checked by render) to the player's camera each frame, yaw only (`KaliQuestManager.ShowMarker`, JC's script, a small edit). The first version turned its back to the player.
- [x] **Karantina easier to find:** a 7 m pylon beside the bunker, with the KARANTINA BIOHAZARD board above the roof line and a purple lamp on top. It reads from the river and from the lane (`karantina_biohazard.py`).
- [x] **B3 kiosk name and service area:**
  - The sign "DROP-OFF B3" now says "SETOR LIMBAH B3, [E] MEDIS (KIRI), BIOHAZARD (KANAN)". The trash kiosk now says "SETOR BANK SAMPAH" (`papan.py`).
  - The selling zones of both B3 kiosks sat off to the side of the bins. Each zone is now centred 2.7 m straight in front of its own bin, with a 1.3 m reach (`MapJsonImporter` `AddKioskDropPoints` and `ServiceZones`).
- [x] **NPCs do not walk through buildings:** the new Pos Ronda colliders and the Karantina decon arch posts count in the route check. No villager stands inside a collider (26 checked), and all 26 routes home are clear.
- Ivan's files edited with Wesley's permission: `KaliHud.cs` (second key row, stamina text), `KaliQuestManager.cs` (JC's, marker turn), `KaliNpcInteractable.cs`, `KaliPlayerController.cs`, `KaliDropBoxManager.cs`, `KaliDropBoxSetup.cs`, `KaliNpcBuilder.cs`, `RiverGameManager.cs`, `KaliShop.cs`, `KaliShopController.cs`, `MapJsonImporter.cs`, `KaliCoreQaTests.Shop.cs`, plus the new `Scripts/Core/KaliHitStagger.cs`. `Main.unity` was re-baked and saved.
- Checked: QA 42/42 (4,913 asserts); the walk-in test is clean for all 48 buildings; all 8 kids can be hit from 3 m; the sellers' spots inside the warungs are free.
- **For Ivan:** the drop-box petugas at Utara Timur walk in from 6 m out on the river side, which is over the water.

## Revisions from the 30 Nov team review (Wesley took items 2, 3 and 5)

- [x] **2. Assets are solid.** Only grass, alang-alang and bushes can be walked through. Trees, houses, signposts and lamps already had solid colliders (checked in `Main.unity`). The open gap was under the rumah panggung: the new `Rumah_Kolong` box fills the space between the stilts, from the ground up to the floor, so nobody can walk or swim under a stilt house. It sits in `PF_Env_RumahPanggung`, `_B` and `_C`, so the 18 stilt houses in the scene got it straight away. To redo it, use **KALI > Environment > Make Kampung Solid**; `Build Kampung House Variants` also runs it.
- [x] **3. A villager you hit talks back.** A left-click swing at a villager you face within 2.5 m gets a line over their head, picked at random and never the same twice in a row. Examples: "Aduh! Aku bukan sampah, Nak!", "Eh, eh! Yang diserok itu sampahnya, bukan orangnya!", "Aku bukan sampah, aku tetanggamu!". Es teh sellers have their own two lines. The scoop still happens. A hit does not count as talking, so it never starts a quest.
- [x] **5. Villagers walk home at night instead of shrinking.** From 18:36 (staggered up to half an hour), each villager walks from their spot to the foot of the nearest house stair whose route is not blocked by another building. They climb the stair and go inside. Villagers with a long way home leave earlier, so everyone is in by 20:09. From 05:36 they come out of the door and walk back. Fishing rods and tubs stay at the spot while they walk. During a monsoon, kids and washers hurry home the same way. They no longer change size at any time. While inside they cannot be talked to or hit. All 26 villagers found a house; the longest walk is 34 m (about 27 s).
- Files edited with Wesley's permission (Ivan's): `Scripts/Core/KaliAmbientNpc.cs` (walk home), `Scripts/Core/KaliNpcInteractable.cs` (hit lines, skip villagers who are inside), `Scripts/Player/KaliPlayerController.cs` (one line in `TryScoop`), `Scripts/Editor/KaliCoreQaTests.cs` (the night test now waits for the walk and checks the size stays the same).
- Checked: **KALI > QA > Run Core Verification** passes 42/42 (4,671 asserts). `Main.unity` was not saved.
- [x] **Second playtest round (30 Nov, Wesley's screenshots):**
  - *Arrow boards on the wayfinding posts* (Pos Medis, Karantina, Bank Sampah) had no collider. They hang 1.4 to 2.3 m up the post, at eye height. The player could walk into or under them, and the camera cut the board, which is why the boards looked chopped off. Each board now has a `Panah_Collider` that reaches down to the ground. In a test, a player capsule pushed at the 9 boards from 8 directions never got through.
  - *Speech bubble* sat at a fixed 2.1 m above the feet, about 0.6 m over an adult's head, and that gap looked big up close. It now follows the head bone and sits just above the head or hat, lower still for kids.
- [x] **Third playtest round (30 Nov): everything is solid, paths stop at the bridge.** `Main.unity` was re-baked and saved, as Wesley asked.
  - *Paths under the bridge:* the bridge is not changed. The lane and footpath ribbons now stop at the edge of the bridge footprint (`KaliKampungBuilder.Bands.cs`, `UnderBridge`). The riverside lanes stop on both sides of the deck, and the approach paths end at the ramp feet. No path triangle is left under the bridge.
  - *Plain blue drums* (water drum next to Rumah Biasa B, and behind the Warung Madura) had no collider. Both are solid now (`Rumah_Drum`, `Warung_Drum`).
  - *Bins against walls and drums:* `KaliKampungBuilder` placed each bin 2.2 m from the house centre only, so with the bigger houses bins ended up against walls, drums and stairs. It now tries four spots and keeps the first one where nothing solid is in the way. After all houses are placed, it drops any bin that still touches one. The result is 15 bins, none touching anything.
  - *Other see-through parts* found by walking a test player into all 48 buildings from 24 directions:
    - Rumah Biasa A/B: the clotheslines had no poles. They now have two wooden poles each and are solid. The terrace chair and pots are solid too.
    - Pos Medis: the yellow bollards are solid.
    - Pos Medis and Bank Sampah: the display trash (bags, syringe boxes, jerrycans, sacks, bottles) is solid.
    - Warung: the red stools and the bottle crate are solid. The crate's box is tall enough that you cannot step onto it.
  - *Head through roofs:* the veranda lean-tos of all three rumah panggung were only 1.25 to 1.4 m above the veranda floor, so the player's head went through the roof edge at the top of the stair. Their low edge is now 1.95 m above the floor (`rumah_varian.py`, `rumah_panggung.py`). The warung awning valance moved from 1.95 m up to 2.2 to 2.45 m. The WARUNG MADURA banner is still uncovered. Test: 88 standing spots on the verandas, no head inside a roof.
  - *Villagers walking home* now pick a house on their own bank and go around obstacles with one detour point when the straight line is blocked. Es teh sellers step into their own warung. All 26 have a clear route; the longest is 33 m.
  - Ivan's files edited with Wesley's permission: `KaliKampungBuilder.cs` (bin spots), `KaliKampungBuilder.Bands.cs` (paths stop at the bridge), `KaliAmbientNpc.cs` (routes). All the new boxes are added by **KALI > Environment > Make Kampung Solid**. It only rewrites a prefab when a box is missing or different, so reruns do not churn git.
  - Checked after the re-bake: QA 42/42 (4,815 asserts), the walk-in test is clean for all 48 buildings, 0 path triangles under the bridge, and no bin touches anything.
- **For Ivan:** the map tree `Pohon Kota Timur 2` (`item_31`, map 940,500) stands under the corner of the stilt house `kband_east_dalam_rumah_35`. Moving it to map `940,564` puts it in free ground 4.8 m from the nearest footpath. That file is yours, so it is not changed here. Re-bake after moving it.

## New assignment (2026-11-30): village house remodel

- [x] **Remodel the village houses** in `Environment/` (`SM_Env_RumahPanggung` and its prefab).
- Keep, so the game keeps working: the prefab name and pivot, a footprint close to the current one (kampung rows, minimap and clearances depend on it), stilts down to `-0.5` m, collider names that contain `Rumah` (including the floor and stairs; footsteps and villagers use them), and solid colliders on floor and stairs.
- The 7 wall and 5 roof paint colours are applied by Ivan's importer; say which materials should take them.
- Stay within the building budget (600-3,000 triangles).
- Push, then tell Ivan so the map is re-baked and checked.
- Niki's new welcome screen flies over your Step 7C camera points; re-check those views after the remodel and send Niki any changed points.

**Done (Wesley, 2026-11-30), with a new village layout Wesley asked for.** Wesley allowed edits to Ivan's `Scripts/Editor` and `Data/` for this one task; every change is listed below so Ivan can review it.

*Re-baked by Ivan, 30 Nov:* `Main.unity` has the new village. One fix in `MapJsonImporter`: `kampung_band` and `kampung_lane` items no longer spawn a placeholder block each.

*Houses (`Environment/`):* `PF_Env_RumahPanggung` is unchanged. Four new models from `blender/Scripts/wesley_env/rumah_varian.py` (`SM_Env_RumahVarian.fbx`), built by **KALI > Environment > Build Kampung House Variants** (`EnvHouseBuilder`):
- `PF_Env_RumahPanggung_B`: Malay gable facing the river, stair along the veranda (824 tris).
- `PF_Env_RumahPanggung_C`: hipped roof, bamboo walls, full-width veranda (802 tris).
- `PF_Env_RumahBiasa_A`: plastered ground house with a terrace (402 tris).
- `PF_Env_RumahBiasa_B`: hipped roof, half-walled terrace, kitchen lean-to (332 tris).

All four keep the contract: pivot bottom centre, front +X, footprint inside the old one, stilts from -0.5 m, solid `Rumah_*` colliders (floor `Rumah_Lantai`, stairs `Rumah_Tangga`) and a veranda bulb. The two ground houses are under the 600-triangle floor of the budget on purpose (simple boxes read better at that size); add detail if Ivan wants the floor kept.

*Paint materials:* `M_Env_PapanTeal` takes the wall colour and `M_Env_SengKarat` the roof colour, as before. New: `M_Env_TembokRumah` (plaster) takes the wall colour lightened 55% (case added to `PaintHouse`). `M_Env_Bambu` stays natural.

*Village layout (Wesley's request):* from the forest down to the river on each bank:
- houses facing the river
- two-way lane
- houses facing away from the river
- stilt houses facing the river, with the Kopdes, the four warungs and the drop sites
- one-way riverside lane
- the river

The rows follow the curved river edge and keep 2.5-4.5 m gaps so people can walk between houses. Result: 43 buildings (west 17, east 26), 161 forest trees.

**Ivan's files changed (please review):**
- `KaliKampungBuilder.Bands.cs` (new, `partial`): the bands, lane ribbons (`M_Env_JalanKampung`: bare packed dirt `T_Env_JalanTanah` in the bank soil colour, no grass, per Wesley's footpath photo) and the forest. `KaliKampungBuilder.cs` changes:
  - made `partial`
  - `prefabPath` and `facesRiver` on `ExpandedBuilding`
  - `ComputeFootprintXZ` by prefab path
  - optional `bands` / `lanes` parameters
  - `TembokRumah` paint case
  - the old rows path still works.
- `MapJsonImporter.cs`:
  - `MapItem` fields for `kampung_band` / `kampung_lane`
  - `CollectRowsAndAvoidance` returns bands and lanes
  - houses also keep off the two drop kiosks, my B3 kiosk, the slipway + truck stop and the `KaliDropBoxSetup` sites.
- `kali-river-map.json`:
  - the 11 `kampung_row` items became 6 bands + 2 riverside lanes
  - the Kopdes moved into the west riverside row (map 315.3, 1040; it was 195, 1085)
  - four warungs (`warungZ` west -22.4 / 20, east 18 / 50)
  - Mbok Nah's group moved in front of her warung
  - 3 new es teh seller groups
  - the long inland footpaths became the two-way lanes (+ bridge, Pos Medis and spawn-Kopdes links)
  - 7 `pohon` items that stood in the rows moved to the forest edges
  - `item_8` excavator spot moved onto the slipway (it is parked there anyway).
- `KaliNpcBuilder.cs`: three es teh sellers (Bu Ijah, Pak Udin, Mak Ros); a lone seller faces the lane.
- `KaliMapBackdropBuilder.cs`: play walls moved to x = ±64 (inner face ±62) so the rows and the forest fit; the bank top is flat to the map edge.
- `KaliCoreQaTests.cs`:
  - new Kopdes protected point
  - the facing-away row is checked as facing away
  - kampung needs >= 40 buildings (west >= 15, east >= 20)
  - chatters 3-9
  - the four warung sellers sell es teh.

**Checked in Main.unity (baked, not saved):** **KALI > QA > Run Core Verification** passes 42/42 (4,643 asserts) on top of Ivan's 30 Nov main. No lamp, plant or landmark collider touches a house (558 checked). Pos Ronda slid 0.8 m to free ground. The two warung stalls are retired: the riverside row has the four real warungs.

**Ivan: please re-bake Main.unity** (**KALI > Load Default Purpose-Built Map**) and check in Play Mode.

**Niki:** the six 7C points still frame well after the remodel (re-rendered 30 Nov). No point changed.

## Status 2026-11-29: what changed in your area

Ownership of `Environment/` and `Shaders/` has not changed.

- Ivan edited `SG_KaliWater` for the sky and sun glint (`4c02fbe`, `146e7e4`); the repo has no record of asking you first. Tell Ivan if it should be undone.
- Ivan added a small `TODO(Wesley)` edit to `EnvServicePointMarks` (`52ca6df`); you resolved it.
- Ivan changed some of your `Environment/` prefabs and added new ones and a material while placing the kampung dressing and quest landmarks (`a63234c`).
- Scene overrides, your prefabs untouched: Pengepul sign position (`d6c3c1e`), your R1-R5 hand-over points connected (`ab2df99`), and station service zones now ignore your lamp glow quads (`9f702aa`).
- The HUD, shop, menus and audio are now Ivan's: replaced without asking Niki first, agreed by Niki afterwards ([plan.md](./plan.md) "Who owns what now"). Step 7C: the title menu is Ivan's `KaliHud` and **no camera fly-over is built yet**. *(30 Nov: the welcome screen, with your fly-over, is Niki's.)* *(30 Nov: the HUD layout is Niki's again.)*

**Still open for you:** 4E (ongoing check), an in-Unity look at 7A (trash on turbid water). The washer position on `tangga cuci` is done (30 Nov). Waiting on others: truck calling (Ivan R3-I2) and the noon-light decision in your lighting note.

**Wesley's answers (2026-11-29):**
- `SG_KaliWater` sky/sun-glint edits (`4c02fbe`, `146e7e4`): **keep them** - they tie the water to the day/night cycle. Wesley's later changes sit on top (contact fade 7A, muddy colour ×0.6 and clarity-scaled glint R5-W1).
- 7A in-Unity look: done in Main.unity - before/after `_ContactFade` renders at clarity 0.12, then 2,500 `PF_Trash_InstBundle_*` at noon and golden hour (R5-W1). Bundles read over the muddy water at both times.
- Washers on `tangga cuci`: `KaliNpcBuilder` puts `npc_washer_west_mid` on the shoreline formula at y 0.15, not on the steps (landing top is y 0.20). `PF_Env_TanggaCuci` now carries **`Washer_Spot_1`** (local 3.05, 0.20, 0.25) and **`Washer_Spot_2`** (2.85, 0.20, 1.10): on the landing at the river lip, forward (+Z) facing the water, clear of the needle-box corner. **Ivan**: snap Bu Siti's two washers to these two transforms (position + rotation) instead of the shoreline point. Built and checked in Main.unity: today `NPC_Washer_14` stands on the sloped talud wall beside the stairs (Tangga local 1.20, 0.83, −1.78) and `NPC_Washer_15` is in the water behind the hand rail (1.20, −0.05, 1.38); both spots sit on the landing at the water's edge. The builder now keeps every searched placement (Pos Ronda, B3 kiosk, slipway + truck stop, egg spots) where it already is on a rebuild, so your parked excavator / truck / eggs stay aligned.
  - Done by Ivan on 30 Nov: both washers sit on your two spots.

## 1. Identity & Scope Boundaries

- **Owner**: Wesley Goeinawan (Wesley)
- **Student ID**: `0706012410011` | **Tracked Level Diagram**: [kali_game_flow_and_architecture.png](./docs/kali_game_flow_and_architecture.png)
- **Track**: 3D Riverbank Architecture (`SM_Env_*` Meshes) + Custom URP Shader Graphs (`SG_KaliWater`, `SG_TrashTriplanar`)
- **Unity Version Alignment**: Current workspace operates on Unity `2022.3.46f1 LTS`. To address `CVE-2025-59489` security vulnerabilities, team will coordinate either upgrading to patched Unity `2022.3.67f2` or migrating to patched Unity 6 (`6000.0.58f2+` / `6000.3.29f1 LTS`) prior to final build packaging.
- **Git Contributor Hygiene**: Local personal git author commits only. Zero AI bot author attribution, zero `Co-Authored-By` trailers.
- **Primary Deliverables**:
  1. Curved riverbed & kampung embankment terrain (`SM_Env_RiverValleyTerrain`) synced **100% identically** to `RiverMath` (`130m x 180m`, dry banks `+1.40m`, sunken riverbed `-2.0m`).
  2. Indonesian riverbank structures, 3 dedicated waste station hubs (`Bank Sampah` for Normal, `Pos Medis B3` for Medical, `Karantina Biohazard` for Biohazard), `Gudang Pengepul` (near Spawn), `Koperasi Desa (Kopdes)`, `Warung Madura` (x7), `Dermaga` (exclusive embark/disembark river ports x2), elevated `Jembatan Utama`, upstream `Gunung Sampah` (`-Z`), & downstream **`+Z` `Pintu Air Siaga 1`** inside `Assets/_Project/Environment/`.
  3. Dynamic river water shader `SG_KaliWater.shadergraph` driven globally by Ivan's C# **`_WaterClarity`** float (`0.05` muddy brown -> `1.00` clean emerald teal) scrolling **`+V`** (`+Z` downstream).
  4. Height-blended world triplanar shader `SG_TrashTriplanar.shadergraph` for `SM_Env_GunungSampah_3Tiers`.

### Allowed Files & Directories (READ & WRITE)
- `unity/Assets/_Project/Environment/**` (`Meshes/`, `Materials/`, `Textures/`, `Prefabs/`)
- `unity/Assets/_Project/Shaders/**` (`SG_KaliWater.shadergraph`, `SG_TrashTriplanar.shadergraph`, subgraphs/materials)

### Strictly Forbidden (DO NOT MODIFY OTHER FOLDERS)
- `unity/Assets/_Project/Scripts/**`, `Data/**` *(Owned by Ivan - C# contracts are locked)*
- `unity/Assets/_Project/Props/**`, `Rigging/**`, `Lighting/**` *(Owned by JC)*
- `unity/Assets/_Project/VFX/**`, `UI/**` *(Owned by Niki)*
- `unity/Assets/_Project/Audio/**` *(Ivan's since 2026-11-29)*

### Context Files to Read
1. `AGENTS.md` (Scale, `RiverMath` `130m x 180m` curve, `_WaterClarity`, Collider name hooks)
2. `docs/ARCHITECTURE.md` (Section 2 & Section 3A-3C C# integration points)
3. `docs/DESIGN.md` (Exact color hexes: `#3B2818`, `#1B6B63`, `#06B6D4`, PBR bamboo/zinc/silt rules)
4. `docs/PRD.md` (Zone 1 Kampung Hulu, Zone 2 Jembatan, Zone 3 Pintu Air & Gunung Sampah)

---

## 2. Hard Technical Constraints (Locked in Ivan's C# Scripts)

- **Exact Terrain World Size**: `130m wide (X) x 180m long (Z)`, centered at `(0, 0, 0)` (`WorldW=1040`, `WorldH=1440`, `MapScale=0.125`).
- **River Channel S-Curve**: Centerline follows `CenterX(mapY) = 520 + sin((mapY / 1440) * PI * 1.6) * 58`; base river width is `22.5m` (narrows at `mapY = 740` bridge choke, widens at south bay `mapY = 1220` & northern basin `mapY < 320`).
- **Current Flow Axis**: Debris & water flow toward **`+Z` downstream** (from upstream **`-Z` `Gunung Sampah`** straight down to downstream **`+Z` `Pintu Air Siaga 1`**). Baseline water starts near `Y = 0.0m` and rises linearly (`Overflow >= +1.40m`, `Sell-Lock >= +1.85m`); walkable village embankments sit at **`Y = +1.40m`** with stilts extending down to `-0.5m` so banks look natural as water rises and overflows!
- **Required Prefab Names & Colliders**:
  - `Bank Sampah` prefab GameObject name must contain `"Bank Sampah"` + Collider (Normal waste station).
  - **`Koperasi Desa (Kopdes)`** prefab GameObject name must contain **`"Koperasi Desa"`** or **`"Kopdes"`** + Collider (upgrade/gear shop).
  - **`Dermaga`** (`SM_Env_Dermaga`) prefab GameObject name must contain **`"Dermaga"`** + solid Collider (exclusive river port for boarding/disembarking boats and dry-dock swim stamina recovery).
  - **`Pos Medis B3`** prefab GameObject name must contain **`"Pos Medis"`** + Collider (dedicated Medical B3 waste clinic near `Jembatan Utama` West approach).
  - **`Karantina Biohazard`** prefab GameObject name must contain **`"Karantina Biohazard"`** + Collider (dedicated Biohazard/Radioactive containment bunker on East bank).
  - **`Gudang Pengepul`** prefab GameObject name must contain **`"Gudang Pengepul"`** + Collider (located near Spawn / `Bank Sampah` on West bank; cheap all-in-one bulk collector).
  - `Gunung Sampah` tiers must have `"Gunung Sampah"` in their name + Collider + bottom-anchored pivot (`Y = 0`) so scaling/dredging never leaves the mound floating!
  - `Jembatan Utama` deck MUST sit at **`Y >= +3.60m`** with center `>= 12m` channel clear of bridge piers so boats pass underneath cleanly.
- **Roof / Tower Clearances**: Leave top roof overhangs on `SM_Env_WarungMadura` and top tower pad on **`SM_Env_PintuAirSiaga1` (`+Z` downstream)** clear so JC's `PF_Lantern_Warung` & `PF_WarningBeacon_PintuAir` attach without clipping.

---

## 3. Milestone Tasks (Prioritized)

### Current Status & Unity Guardrail Note
Previous commit `7509ca6` (`SM_Env_RiverValleyTerrain` & `KaliWaterClarityPreview.cs`) was reverted in `a04d46c`. Environment assets are now on main via the `wesley-env-shaders` merge (`d4b1266`, `Main.unity` bake `e50ff50`). **Unity 6 Guardrail**: If working locally in Unity 6, only commit/push assets inside `Environment/` & `Shaders/` (plus their `.meta`s) - NEVER push `ProjectSettings/ProjectVersion.txt` alone without team-wide migration.

### Completed Onboarding
- [x] **Step 0: Onboarding & Greybox Inspection** (`git pull origin main`, inspect 53-node greybox via `KALI > Load Default Purpose-Built Map`).

### Priority 1: MVP Blockers (Kerjakan Sekarang)
- [x] **Step 1A: Terrain & Hero Water Shader (`SM_Env_RiverValleyTerrain` + `SG_KaliWater`)**: model/export `SM_Env_RiverValleyTerrain.fbx` (`130m x 180m`, riverbed `-2.0m`, banks `+1.40m`) + prefab, and build `SG_KaliWater.shadergraph` (`_WaterClarity`, Beer-Lambert depth tint `#3B2818` -> `#1B6B63`, `+V` dual-flow normals, shoreline foam, `0.05m` sine wave).
- [x] **Step 1B: Core Interactive Station Hubs + Pengepul (`Environment/Prefabs/`)**: build & push collider-ready prefabs matching C# string hooks for `Bank Sampah` (`SM_Env_BankSampah`), `Pos Medis` (`SM_Env_PosMedisB3`), `Karantina Biohazard` (`SM_Env_KarantinaBiohazard`), and `Gudang Pengepul` (`SM_Env_GudangPengepul`).

### Priority 2: Climax Landmarks, Triplanar Shader & Bridge (Setelah Terrain & Stations)
- [x] **Step 2: Landmarks & Bridge**: `SM_Env_PintuAirSiaga1.fbx` (`+Z` sluice gate, clear tower pad for JC beacon), `SM_Env_GunungSampah_3Tiers.fbx` (`-Z` upstream, bottom-anchored `Y = 0` pivot), `SG_TrashTriplanar.shadergraph`, and `SM_Env_JembatanUtama.fbx` (`Y >= +3.60m` deck, `>= 12m` center channel clear).

### Priority 3: Kampung Dressing, Natural Environment Replacements & Verification
- [x] **Step 3: Kampung Structures**: `SM_Env_KoperasiDesa` (`Koperasi Desa / Kopdes`), `SM_Env_RumahPanggung` (stilts to `-0.5m`, x11 nodes), `SM_Env_WarungMadura` (24-jam Warung Madura kiosk w/ clear roof overhang for lantern, x7 nodes), `SM_Env_Dermaga` (`Y = 0.0m` waterline pivot, exclusive boat port, x2 nodes).
- [x] **Step 4A: Tropical Tree Models (`kelapa` & `pisang` in `Environment/`)**: model/export `SM_Env_PohonKelapa.fbx` + `SM_Env_PohonPisang.fbx` and build prefabs (`PF_Env_PohonKelapa.prefab`, `PF_Env_PohonPisang.prefab`) using shared paletted/weathered materials (`Environment/Materials/`) to replace the 86 generated slim low-poly tree stand-ins in `KaliMapBackdropBuilder.CreateLowPolyTree()` (`11` `pohon` + `75` rear groves).
  - *Dependency*: Wait for Ivan's kampung rows re-layout commit (`plan_ivan.md`), then Ivan wires the prefab paths in `KaliKampungBuilder.cs` / `KaliMapBackdropBuilder.cs`.
  - *Done (Wesley)*: `PF_Env_PohonKelapa` + `PF_Env_PohonPisang` (+ `PF_Env_PohonKetapang`, `PF_Env_Bambu`) built from `SM_Env_Vegetasi.fbx` with trunk colliders. **Ivan**: swap them in where `CreateLowPolyTree()` is called.
- [x] **Step 4B: Backdrop Hills Horizon Mesh (`Environment/`)**: model/export `SM_Env_BackdropHills.fbx` + `PF_Env_BackdropHills.prefab` (`420m` outer rolling horizon ring matching the `130m × 180m` bank lip `Y = +1.40m` and `M_Env_TanahBantaran` / `SG_EnvWeathered`) to replace the procedural ring generated by `KaliMapBackdropBuilder.BuildBackdropHillsMesh()`. Keep `-Z` upstream profile low enough not to occlude `KaliSky`'s golden-hour sunset behind `Gunung Sampah`.
  - *Dependency*: Wait for Ivan's kampung rows re-layout commit; Ivan swaps the procedural hill mesh in `KaliMapBackdropBuilder.cs`.
  - *Done (Wesley, 2026-11-28)*: `SM_Env_BackdropHills.fbx` (`blender/Scripts/wesley_env/bukit.py`, 6.5k tris) + `PF_Env_BackdropHills` (place at the origin, shadows off, no collider). Heights are a 1:1 port of `SampleBackdropHeight`, so it is a drop-in for `Backdrop_RollingHills`: checked in Main.unity, all 24 backdrop houses/trees still sit on it (worst −0.34 m, i.e. slightly sunk, never floating) and the river valleys line up with the continuation ribbons. Looks: 4 m sampling at the play edge, jittered faceted low-poly hills, riverbed mud in the valleys, `M_Env_BukitJauh` haze past 150 m.
- [x] **Step 4C: River Washing Steps (`tangga cuci`) & Additional Jetties (`Environment/`)**: model/export `SM_Env_TanggaCuci.fbx` + `PF_Env_TanggaCuci.prefab` (stepped stone/concrete bank access descending to `Y = 0.0m` waterline, visually distinct from `Dermaga` boat ports) and additional rustic wooden jetties (`SM_Env_JettyKayu.fbx` + `PF_Env_JettyKayu.prefab`) to upgrade the procedural `KaliKampungBuilder` plank jetties.
  - *Dependency*: Wait for Ivan's kampung rows re-layout commit; used directly by Ivan's Ambient NPC system (`plan_ivan.md` / `KALI_NPC_BRIEF.md` — `Ibu-ibu` washing at `tangga cuci`, `Bapak-bapak` fishing & `Bocah-bocah` jumping from jetties).
  - *Done (Wesley, 2026-11-28)*: Tangga Cuci = `PF_Env_TanggaCuci` (Step 6A). `SM_Env_JettyKayu` + `PF_Env_JettyKayu` = drop-in for `CreateJettyObject()`: same pivot (bank edge, +X to the river), same deck footprint (x −1.2..2.6, z ±0.8, top 1.46) and the same deck BoxCollider, so the moored boats at (1.65, 0.05, ±1.65) still fit. Uneven weathered planks with gaps and one broken plank, joists, rope-lashed octagonal posts, two mooring posts with rope coils, bamboo ladder into the water. Checked by swapping `Kampung_Jetty_03` in Main.unity.
- [x] **Step 4D (Optional): Kampung Fences & Footpath Meshes (`Environment/`)**: modular low-poly bamboo/wood fences (`PF_Env_PagarKampung`) and stepped bank footpath tiles (`PF_Env_JalanSetapak`) for dense bank dressing between `RumahPanggung` rows.
  - *Dependency*: Optional polish after Steps 4A–4C; Ivan places along cleared bank corridors in `KaliKampungBuilder.cs`.
  - *Done (Wesley, 2026-11-28)*: `PF_Env_PagarKampung` (2.0 m woven split-bamboo bay along +Z, post at z 0 only so bays chain; box collider) + `PF_Env_PagarKampung_Tiang` (end post), `PF_Env_JalanSetapak` (1.2 × 2.0 m cement tile with brick kerb, +Z) + `PF_Env_JalanSetapak_Tangga` (3 steps, +0.45 m over 1.2 m, mesh collider). Mesh source `blender/Scripts/wesley_env/kampung_kit.py`. Ivan places them along the cleared bank corridors.
- [ ] **Step 4E: Blender `Ctrl + A -> All Transforms` (`-Z Forward`, `Y Up`, Lightmap UV2), `Environment/Prefabs/` Verification & Unity 6 Guardrail**: verify every new FBX/Prefab pivot, collider, and `Environment/` `.meta`, and NEVER push `ProjectSettings/ProjectVersion.txt` alone without team agreement (`plan_ivan.md` Task 4C).
  - *Ongoing (Wesley)*: every new FBX/prefab in Steps 4–7 has its `.meta`, pivots/colliders checked in Main.unity; `ProjectVersion.txt` never pushed. Menu: **KALI/Environment/Build Backdrop Hills & Kampung Kit** rebuilds the Step 4 prefabs.

---

### New River Loop (do next; master plan: [plan.md](./plan.md))
Planned, not built. Numbers are starting values until the simulator confirms them.
- [x] **R1-W1 Water and bank range for a fill-driven river**: check banks, jetties and stations from the normal level to the flood level; jam area at Pintu Air reads as clogged.
  - *Done (Wesley, 2026-11-29)*: checked Main.unity at water 0 / 1.40 / 1.85 / 2.45 (Dermaga Awal, Dermaga Tengah, Pintu Air). Banks and stations read correctly; the river spills over the bank at 1.40 as designed. **Ivan**: jetty and Dermaga decks (top 1.46) are under water from Sell-Lock 1.85 up — if boats must still dock in high water, give the Dermaga pontoons a `RiverWaterSurfaceFollower` (they are floating HDPE). Jam: new `PF_Env_PintuAirSumbatan` = art for your `PintuAirPile_Zone` greybox (same 24.8 × 4.5 m footprint, pivot = zone centre at the waterline, gate on +Z): 3 tiers of Gunung trash pieces on a ragged foam scum; `EnvJamPile` shows tier 1/2/3 at `KaliBundleField.JamCount` ≥ 1 / 400 / 1500 and floats it on `currentWaterLevelY`. Swap: disable the zone's MeshRenderer (keep its trigger), instantiate the prefab at the zone's x/z.
- [x] **R2-W1 River drop boxes**: trash drop box plus medical / biohazard boxes near the middle of the map, about 8-10 m walk from the water on the player side (reuse or extend `PF_Env_DropOffB3`).
  - Ivan placed placeholder drop points (Phase 2) and two service points at your east kiosk; east points are 6.6-6.9 m from water. Your `EnvServicePointMarks` got a small `TODO(Wesley)` edit (no floor marks on drop boxes). `Gudang Pengepul/LampuBohlam_1` floats about 35 cm off the wall.
  - *Done (Wesley, 2026-11-29)*: `PF_Env_DropOffSampah` (`blender/Scripts/wesley_env/dropoff_sampah.py`) = Bank Sampah twin of the B3 kiosk (same pad/canopy, front −X, big green "BANK SAMPAH" bin + sorted-plastic sacks, night bohlam, trigger `DropOff_Sampah_Trigger`). **Ivan**: replace the "Kotak Bank Sampah Tengah" placeholder cube with it at (−16.8, 1.40, −8.4), rotation 180 like "Kios B3 Tengah"; the bin centre is the holder origin, so your service point at +3.3 m (world) still sits 2.4 m in front of the bin face. Gudang Pengepul `LampuBohlam_1` fixed (moved 0.35 m onto the recessed wall bay). `EnvServicePointMarks`: your "Kotak" exclusion kept, TODO resolved.
- [x] **R3-W1 Excavator pad and truck stop**: ramp at the river edge so the parked excavator reaches water, and a truck stop beside it (west bank).
  - *Done (Wesley, 2026-11-29)*: `PF_Env_LandasanEkskavator` (concrete slipway down the west talud, grooved, hazard kerbs, bollards, "LANDASAN EKSKAVATOR" board, walkable MeshCollider) placed in `PF_Env_QuestLandmarks` at (−6.21, 0, −53.5), right at the bundle pour point (`SourceZ` −52); child `Excavator_Park` (local 2.6, 0.75, 0; forward = toward the river). `PF_Env_HalteTruk` (painted 3.6 × 9.5 m bay, wheel stops, "TRUK SAMPAH [E] PANGGIL TRUK" sign) at (−17.71, 1.40, −53.5); child `Truck_Park` for JC's `PF_Prop_TrukSampah` (forward +Z). **Ivan**: move "Landasan Ekskavator" (currently at −33.1, 0, −46.9, buried in the bank) to `Excavator_Park`; the truck service uses `Truck_Park`. Checked with both vehicles parked: the arm reaches the water, nothing clips.
- [x] **R4-W1 Easter egg spots** at the mountain foot, reachable on foot, not touching the mountain mesh.
  - *Done (Wesley, 2026-11-29)*: `EasterEggSpot_1..4` in `PF_Env_QuestLandmarks` at (−40, 1.40, −82), (55, 1.40, −65), (−10, 1.40, −58), (23, 1.40, −55): flat bank-top ground 1.2–3.5 m from a Gunung mesh (never touching), clear of colliders, and reachable on foot by a ≥ 2 m wide path from the kampung (flood-fill check). Each is framed by two rocks and an alang clump, centre left free. **Ivan (R4-I2)**: parent JC's `PF_EasterEgg_*` to these spots.
- [x] **R5-W1 Dense-river readability**: water shader and colours with thousands of bundles (extends Step 7A).
  - *Done (Wesley, 2026-11-29)*: tested with 2,500 of JC's `PF_Trash_InstBundle_*` on the river at clarity 0.12, noon and golden hour. At noon the muddy water washed out to beige (gamma-intensity sun, see lighting note) and white bundles blended in. `SG_KaliWater`/`M_KaliWater`: `_MuddyColor` darkened ×0.6 (olive-brown at noon, still #3B2818-looking at dusk) and the sun glint scales with `_WaterClarity` (0.4× when dirty → no white sparkles that read as trash; full sparkle on clean water). White, coloured and hazard bundles now separate clearly from the water at both times.

- [x] **Jembatan Utama gapura raised (Wesley's request, corrected 2026-11-30)**: the 29 Nov deck raise is reverted (deck back to 3.8 m, ramps 8.5 m, as the contract and your greybox expect). What Wesley meant was the gateway: the end posts go from 2.3 to 5.2 m and 30% thicker, a tie beam with knee braces joins them, and the "JEMBATAN UTAMA" board is bigger (1.05 x 6.3 m) and sits 5.2 m above the deck (4.1 m head room under the beam; was 2.1 m). It now reads from both the bank and the deck. 2,064 tris. Concave MeshCollider updates with the mesh; ramps checked, they hit nothing.

### Priority 0-A: Core Mechanics v2 — readability ([docs/MECHANICS_SPEC.md](./docs/MECHANICS_SPEC.md) §A, D)
- [x] **Step 7A: Trash visibility on turbid water**: make sure floating trash at +0.06 m always reads over `SG_KaliWater` at low `_WaterClarity` (no alpha/fog hiding it); keep the polluted look.
  - *Done (Wesley)*: root cause = trash bob (±0.08 m) + water vertex waves (±0.05 m) dip the bundle bottoms up to ~7 cm under the surface, where the muddy alpha (≥ 0.35 + Beer-Lambert) and the white contact foam covered them. `SG_KaliWater` now multiplies alpha by `saturate(thickness / _ContactFade)` (`_ContactFade` = 0.15 m): water thinner than 15 cm in front of an object fades out, so the submerged edge of every bundle stays visible and the foam becomes a ring *around* it instead of a sheet over it. Deep water keeps the full polluted brown. Needs an in-Unity look at clarity 0.12.
- [x] **Step 7B: Service-point decals**: a painted floor mark / small mat + sign in front of each counter (Bank Sampah, Pos Medis B3, Karantina, Gudang Pengepul, Kopdes) where Ivan's `<Station>_ServicePoint` sits, so players know where to stand.
  - *Done (Wesley)*: `SM_Env_TandaLayanan.fbx` (`blender/Scripts/wesley_env/layanan.py`) = 4.4 m worn-paint floor ring on the 2.0 m radius ("BERDIRI DI SINI", [E] keycap, shoe prints; `T_Env_TandaLantai`, tinted per station) + a post sign per station beside the ring (`T_Env_PapanLayanan`: name + "[E] SETOR…/BELI…/JUAL…"). `PF_Env_TandaLayanan` carries `EnvServicePointMarks`, which snaps each mark onto the matching `*_ServicePoint` (name keyword) at Start and faces it toward the counter, so it follows Ivan's re-imports. It is nested inside `PF_Env_KampungDressing` — **Ivan: instantiate only `PF_Env_KampungDressing` (not the marks prefab separately) to avoid duplicates.** Paint albedo is capped (brightest linear channel 0.2) because flat ground gets the full noon sun — see the lighting note below.

- [x] **Step 7C: Title-screen fly-over path**: pick 4–6 scenic camera points (bridge market, Gunung Sampah silhouette at golden hour, kampung rows, Pintu Air) and list them (position + look target) in `plan_wesley.md` for Niki's Start menu camera.
  - *Done (Wesley)* — world metres (`RiverMath`: x = (mapX − 520) × 0.125, z = (mapY − 720) × 0.125; water y ≈ 0, bank top 1.40, Gunung peak ≈ 20 m). Play them in order as one slow loop (Catmull-Rom or plain lerp, ~8–10 s per leg, ease in/out, 50–55° FOV); the path flows *with* the river (+Z) from the dump to the sluice gate, which is the game's story in one take.

| # | Shot | Camera position (x, y, z) | Look target (x, y, z) | Notes |
|---|---|---|---|---|
| 1 | Gunung Sampah silhouette | (6.6, 4.0, −22.0) | (0.6, 10.0, −71.3) | low over the river looking upstream at all three peaks; golden hour (`KaliDayNightCycle.SetHour(17.4f)`) |
| 2 | Kampung hulu + Solar Interceptor | (12.5, 6.0, −25.0) | (−11.6, 2.5, −22.5) | east of mid-river, panning across to the west house row and jetty 2 |
| 3 | Jembatan Utama market | (1.0, 3.5, 20.0) | (3.9, 3.0, 2.5) | under-bridge eye level looking upstream at the bridge stalls |
| 4 | Kampung tengah rows | (5.0, 10.0, 50.0) | (−18.3, 2.0, 27.5) | high three-quarter view over the west rows, Tangga Cuci and lamps |
| 5 | Pintu Air Siaga 1 | (−6.3, 8.0, 56.0) | (−6.9, 2.5, 83.8) | straight at the sluice gate and its warning beacon |
| 6 | Title hold (establishing) | (−6.9, 28.0, 77.5) | (3.8, 0.0, −2.5) | rise above the gate and hold on the whole river while the menu is up |

  Positions come from `kali-river-map.json` and were checked with renders in Main.unity (2026-11-28): nothing clips a roof or the bank.

> **Lighting note for Ivan (found while checking 7B):** `ProjectSettings/GraphicsSettings` has `m_LightsUseLinearIntensity: 0`, so the noon sun at intensity 2.15 acts like ~5.4× on flat ground. Saturated colours on horizontal URP Lit surfaces clip (green paint turned cyan, purple turned white; the grass terrain also reads pale yellow at noon). Vertical faces are fine. Either lower the noon sun to ~1.3 in `KaliDayNightCycle` or switch to linear intensity (then retune every light) — team decision, not changed here.
> *Ivan, 30 Nov: done for midday: the 09:00-14:30 sun is 1.5 (was 2.15). The project stays in gamma colour space.*

### Priority 0: Progression & Village Life — Quest Landmarks
Spec: [docs/PROGRESSION_REDESIGN.md](./docs/PROGRESSION_REDESIGN.md). Goal: rewards are EARNED (trust tiers + quests), the village reacts and talks, and the SDG win is reachable for good play.
- [x] **Step 6A: Quest landmarks (`Environment/`)**: `PF_Env_TanggaCuci` at Bu Siti's spot (`npc_washer_west_mid`, map 442,865) sized for the Q2 needle cluster; jetty-2 snag area (`npc_fisher_jetty2`, map 492,561) with posts the Kail Kusut prop can wrap around; `PF_Env_WarungStall` (bench + counter + awning) for both warungs (`npc_chatter_west_warung` 472,563, `npc_chatter_east_warung` 598,1058); Pak RT's pos ronda / notice board near spawn (310,1210) for the tutorial.
  - *Done (Wesley, verified in Main.unity 2026-11-28)*: `PF_Env_QuestLandmarks` = Tangga Cuci (tiers Y 1.40/1.20/1.00/0.80/0.60/0.40, landing 0.18), Tiang Nyangkut at jetty 2, Pos Ronda + notice board, 3 wayfinding posts. The builder slides land pieces to the nearest free flat ground: Pos Ronda moved 6.8 m west (it overlapped Gudang Pengepul's yard). Both `PF_Env_WarungStall_*` are **not placed**: Ivan's kampung already builds a full warung frontage (etalase, tenda, papan buka) on those spots, so a second stall would only overlap. The stall prefabs stay available if a free spot is wanted later.
- [x] **Step 6B: Readability & clean-water payoff**: wooden wayfinding signs to Pos Medis / Karantina / Bank Sampah (cuts the 60 s reward gaps), and a "clean" variant hook for washing steps/jetties (wet-stone darkening vs. trash-stained) that Ivan can toggle by `waterClarity`.
- [x] **Step 6C (Optional): Shortcut drop-offs**: small medical/biohazard drop-box meshes near Dermaga Tengah if the team approves the P2 playtest fix.
  - *Done (Wesley, 2026-11-28, on Wesley's request — playtest P2-7)*: `SM_Env_DropOffB3.fbx` (`blender/Scripts/wesley_env/dropoff.py`, 204 tris) + `PF_Env_DropOffB3`: concrete pad, seng canopy, "DROP-OFF B3 · [E]" header, yellow "LIMBAH MEDIS B3" bin and purple "BIOHAZARD" locker, a night bohlam. Placed inside `PF_Env_QuestLandmarks` at the land end of Dermaga Tengah (≈ 25.9, 1.40, −13.1), front facing the river. **Ivan (gameplay)**: it has two triggers, `DropOff_Medis_Trigger` and `DropOff_Biohazard_Trigger` (sphere r 1.4 m, in front of each bin) — hook them to the Medical / Biohazard deposit (e.g. same payout as the station, or slightly less as the convenience cost) and re-run `progression_sim.py` to confirm the 60 s gaps shrink.

## 4. Sidang Q&A Preparation (30% Understanding of the Process)
Be ready to open Blender + Shader Graph live and explain:
1. Why **`Scene Depth - Screen Position (W)`** + **`_WaterClarity`** models the Beer-Lambert light absorption switch from turbid brown sewage to crystal river water.
2. Why **Dual Normal Panning along `+V`** avoids visible seam loops and visually matches `RiverFlowBuoyancy`'s **`+Z` downstream** current.
3. Why **World-Space Triplanar Mapping (`SG_TrashTriplanar`)** eliminates UV stretching across huge organic shapes like `Gunung Sampah`.

## Note from Ivan (2026-11-29 playtest)
Gudang Pengepul sign and board were repositioned (`Tanda_Pengepul` x -22.69, board +1.61 x / +0.65 z) as scene overrides in `MapJsonImporter.ApplyPlaytestLayout`; your prefab is untouched.

### Ivan: hand-over connected (2026-11-29)
All five are wired in `MapJsonImporter` / `KaliEasterEggSetup` and survive a re-bake: drop-off kiosk, jam art at the gate (the zone marker has no collider any more, nothing used it), excavator on `Excavator_Park`, truck parked as scenery on `Truck_Park` (calling it is not built), eggs on spots 1-3 (spot 4 unused, there are three eggs), Dermaga pontoons and boats float with the water.

## Price boards tell the truth (2026-12-06)
- Gudang Pengepul now pays a flat **Rp 100 per ikat** for every class (`KaliStorage.PengepulFlatPay`). The QA test and the PRD, PHASE2 and MECHANICS specs were updated to match.
- Every station board shows the game's own numbers (`papan.py`):

| Board | Price shown |
|---|---|
| Gudang Pengepul | Rp 100 per ikat (Normal, Medis, Biohazard); no materials; B3 lowers trust |
| Bank Sampah ledger | Rp 200, or Rp 230 at trust 70+, Rp 150 under Sidak DLH, Rp 140 via the drop box; +1 Plastik |
| Pos Medis B3 | Rp 450 per ikat; +10 HP, +1 APD; Capit required; +15% / -25% |
| Karantina | Rp 700 per ikat; +1 Logam; Ganco required |
| Warung Madura | Es Teh Rp 5.000 (+30 HP); Extra Joss Rp 4.000 (stamina 150 for 3 minutes); open 24 hours, closed during floods |
| B3 and Bank Sampah kiosks, service-point posts | Price of their own class |
| Drop boxes (kotak titip) | 70% of the station rate, Rp 140 / 315 / 490, paid when the petugas collects |

- Removed claims the game does not do:
  - per-kg prices;
  - "denda bila salah setor", because [E] only takes the right class;
  - "dilarang masuk tanpa APD";
  - pulsa, kuota and other goods the warung does not sell.
- Warung stall boards (`PF_Env_WarungStall_*`) are not placed in the map, so they were left unchanged.

## Bridge, kids, Karantina and the sea (2026-12-06)
- **Under Jembatan Utama:** Niki got wedged there while running and jumping. The walkway under the deck stays open (1.9-2.2 m, the player is 1.8 m). Only the spots where the gap drops under 2 m are filled: a block at each gapura foot plus 8 one-metre steps under each ramp. `EnvSolidColliders.AddBridgeKolong` builds them and `MapJsonImporter` adds them on every bake.
- **Bridge structure redone (Wesley's sketch):**
  - the bank bents at +-12 m are gone; they stood in the walkway;
  - the tall gapura posts now reach the ground on footings, with a sill beam under the deck;
  - a Warren deck truss (triangles) runs under each stringer from the river pier to the bank edge (7.2-10.6 m). It stops at the pier, so the drawbridge opening stays clear.
  - References: timber deck truss and knee-braced trestle.
  - Each truss has one solid box collider, so nobody gets caught in the diagonals.
  - The riverside lanes (`Lane_klane_west/east_tepi`) now run through under the deck. `KaliKampungBuilder.UnderBridge` only cuts paths from the gapura foundations outward (|x| >= 13.75 m).
- **Checks for the bridge:**
  - walking under the deck: 0 blocked spots;
  - no deck or ramp standing spot touches a step;
  - all 26 villager routes are still clear.
- **Kids in the water hit by the player:** they stagger like every other villager (no special flip any more).
- **Karantina Biohazard faces the river:** `TURN_180` is off in `karantina_biohazard.py`, because the map rotation of 180 already turns it. The airlock, signs and floor mark now face the water, and the prefab colliders were turned with it.
- **Sea past the map edge:** `bukit.py` adds a flat water sheet at y 0 (submesh 5, `M_KaliWater`) beside Ivan's up- and downstream river ribbons, out to 420 m. The carved valley mud is now under water. Mud is only drawn below the water line, so no riverbed shows past Pintu Air.
- QA: 45/45 suites pass (5,016 asserts).

## Save keeps the clock and positions (2026-12-06)
- Save version 2 (`KaliSave.Version`): the clock hour, the player's position and view, riding the boat or the excavator, and where the excavator is parked. Version 1 saves are not loaded (Wesley: fine to drop old saves).
- Still every 30 s, on pause and on leaving to the title. A quest in progress starts again after Continue, and there is one save slot (both on purpose).
- `KaliPlayerController.CaptureSavePose / ApplySavePose`. A pose outside the map or NaN keeps the spawn point.
- Checked: QA 48/48 (new asserts in `KaliCoreQaTests.Save.cs`). Play Mode test: player, excavator and 06:30 all come back after Continue.

## Victory cutscene and excavator squash (6 Dec)
- `TrueSdgVictory` now plays a film-style third-person cutscene before the SDG report (`Scripts/Player/KaliVictoryCutscene.cs`): crane shot over the clean river, Pak RT walks up and hangs the **Medali Pahlawan Kali** (`SM_Env_MedaliPahlawan`, 516 tris, `Environment/Resources/PF_Env_MedaliPahlawan`) on the player's stand-in, then **Life** from **Reef Rescue** (the next group's game) asks for help at the beach. End card "Perjalanan berlanjut ke REEF RESCUE". [Spasi]/click = next line, [Enter] = skip.
- Hook: `RiverGameManager.EndingCutscene` + `FinishEnding()` (Ivan's file; the report still fires from `OnEndingTriggered`, just later).
- Replay in Play Mode: **KALI > Debug > Putar Cutscene Kemenangan** (no ending, save untouched).
- Excavator hits squash villagers flat, then they hop back up (`KaliHitStagger.Squash`, called from `KaliNpcInteractable.TryHitNearest(..., fromExcavator)`, range 7.5 m, 0.3 s after the dig starts).

## Opening cutscene "Pulang Kampung" (6 Dec)
- A new game (no save to continue) opens with a third-person scene: title card, Ivan walks in from the city, looks down the brown river, crane shot of the **Gunung Sampah** at the Pintu Air, Pak RT Agus walks up from the far end of the road and tells him that since his father passed away nobody has handled the village's trash. Ivan vows to clean the river; Pak RT explains serok, pilah, Bank Sampah / Pos Medis / Karantina. End card "KALI · Sebelum musim hujan tiba".
- Same class as the victory scene (`KaliVictoryCutscene.RunOpening`). Time is frozen (`timeScale 0`) while it plays, restored after. Continue (save present) does not play it.
- Hook: `RiverGameManager.OpeningCutscene`, called at the end of `StartRun()` when there is no save (Ivan's file).
- Replay in Play Mode: **KALI > Debug > Putar Cutscene Pembuka**.
