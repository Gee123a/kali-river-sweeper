# KALI Master Plan: The Million-Piece River

Updated **6 December 2026**. Where this plan conflicts with `docs/PRD.md`, `docs/MECHANICS_SPEC.md`, `docs/PROGRESSION_REDESIGN.md` or the open items in `plan_<member>.md`, **this plan wins**. The previous version (ownership record, balance history, Phase 0 findings) is in [docs/plan_history_2026-11-30.md](./docs/plan_history_2026-11-30.md).

Markers: **[agreed]** said by Ivan (not a promise from the task's owner) · **[default]** proposed, change if wrong · **[open]** needs a decision.

## 1. Where the build stands

| Branch / PR | Holds | Compiles | Tests | Played |
|---|---|---|---|---|
| `main` (GitHub, 6 Dec) | everything of 1 Dec plus: visible Regu Warga worker NPCs on the river bank (#34), trash across the whole measured water width (#31), obstacles and banks measured again when the water moves 0.25 m and drawbridge fixes with a geometry check (#26), the Evakuasi quest removed (#27), JC's quest material prizes and waypoints (#29, J4), save system with Continue and a safe new game (#19), guide path (#20), excavator drive and notice fixes (#21), JC's excavator animation (#18), branded bundles (#17), re-baked `Main.unity` with the 8 brands (#22), trash that flows around piers and dermaga (#24), hidden demo key `U` (#25), JC's tool-family clips and pick-up / put-away clips (#28), Wesley's price boards, bridge truss, sea past the map edge and save v2 | yes | **52/52 core suites, 5,364 asserts** on `main` with the crew workers merged (branch run before #34, headless, 6 Dec); an earlier run in the Unity editor passed too. Not re-run on the merged commit itself | briefly by Claude on Ivan's PC 6 Dec: Continue works, HUD is right, trash gathers at the bridge piers. A scripted check: excavator boards, drives, `Dig()` with 0 errors. **No person has played a full run yet** |
No open pull requests for game code at the time of writing (PR 26, 27 and 31 are merged; JC's J4, #29, was merged with Evakuasi still in it and PR 27 dropped its prizes: 190 Logam remain over five quests).

**Trash not drawn on another laptop (6 Dec, being investigated):** on a friend's laptop the river showed no trash at all. The scene's 14 bundle variants point at the meshes by GUID. If that copy of the project generated its own `.meta` files for `Props/Bundles/Meshes/` and `Branding/` before JC's committed ones arrived (5 Dec, #17), the GUIDs do not match, the meshes are missing, and the field draws nothing without an error. Check there: `git status` for untracked `.meta` files in those folders, and the `Managers` object's `KaliBundleField` variants for "None (Mesh)".

**What is still unchecked in the game:** the drawbridge lifting with the excavator and the model overlaps below, driving the excavator by hand, a storm and a flood with the new trash rules, and how materials and crew feel. Tests prove the rules, not the feel.

**Old branch on GitHub:** `niki-vfx` has 28 commits that are not in `main` (last commit 27 Nov): Niki to say whether anything in it is still needed.

## Who owns what now

Unchanged from 29 Nov (full record with commits in the [archive](./docs/plan_history_2026-11-30.md#who-owns-what-now-2026-11-29)).

| Member | Owns |
|---|---|
| **Ivan** (coordinator) | `Scripts/` (core, player, editor), `Data/`, `Audio/`, `HudArt/`, `tools/`, pause and end menus, minimap, Kopdes shop, HUD game logic |
| **JC** | `Props/`, `Rigging/`, `Lighting/`, `Branding/`, quest scripts (`KaliQuest*`) |
| **Wesley** | `Environment/`, `Shaders/` |
| **Niki** | `VFX/`, `UI/`, welcome screen, HUD layout, SDG report, Sidang script, villager dialogue lines, shadow settings |

- Niki's delivered HUD, shop and audio work counts as Niki's contribution, although Ivan's versions replaced it (agreed by Niki afterwards).
- Editing another member's files needs their OK. Only Ivan saves `Main.unity` unless agreed.

## 2. Game rules (as built on `main`)

### River, storms, end of run

| Setting | Value |
|---|---|
| Gunung Sampah | 1,000,000 HP; one bundle = 20 HP (50,000 bundles) |
| River | starts at 3,000 bundles, overflows toward 8,000; refills 30 bundles/s below 3,000 |
| Water level | rises with bundles above 3,000, plus storm rain; healing stops at 1.40 m, selling locks at 1.85 m, flood at 2.45 m |
| Storms | first at 3:00, 45 s long, then every 300 s (was 180 s) |
| Win / lose | HP 0 wins; flood, health 0 or emergency flush loses |
| Waste mix | 80% normal, 14% medical, 6% B3 |
| Hazards | needle prick 4 HP per click; B3 grace 30 s, then damage, also in the boat |

### Money and materials

- Pay per bundle: normal Rp 200, medical Rp 450, B3 Rp 700. Gudang Pengepul pays a flat Rp 100 per bundle for every class (`KaliStorage.PengepulFlatPay`, since 6 Dec). Eight drop boxes pay 70% of the station rate.
- **Materials** come only from correct sorting, 1 per bundle (70% at drop boxes, none at Pengepul):

| Material | From | Used for |
|---|---|---|
| Plastik | normal trash at Bank Sampah | buckets, nets, rope, hoses, floats |
| Logam | B3 at Karantina (neutralised drums as scrap) | frames, engines, weights, spearheads |
| APD (gloves, masks) | medical at Pos Medis, handed out as a ration | hiring Regu Warga levels 2 and 3 |

- Only the six strongest tools cost materials. The HUD and shop show materials once a player is close to needing them.

### Tools (three slots: Serok, Capit, Ganco; 50% money trade-in)

| # | Tool | Lift per click | Price (Rp) | Materials |
|---|---|---|---|---|
| 1 | Serok Sendok | 1 | start | |
| 2 | Serok Gayung | 6 | 3,000 | |
| 5 | Serok Ember Kecil | 16 | easter egg | |
| 6 | Serok Saringan | 24 | 57,000 | |
| 7 | Serok Jaring | 40 | 140,000 | |
| 9 | Serok Ember Besar | 60 | 286,000 | Plastik 600 |
| 12 | Serok Jumbo | 120 | 699,000 | Plastik 1,600 · Logam 80 |
| 14 | Serok Jala | 300 | 1,200,000 | Plastik 4,000 · Logam 160 |
| 3 | Capit Centong | 4 | 5,000 | |
| 4 | Capit Garpu | 8 | 60,000 | |
| 10 | Capit Ular | 16 | 250,000 | |
| 15 | Pompa Sedot | 30 | 500,000 | |
| 18 | Pompa Mesin | 60 | 900,000 | Plastik 800 · Logam 240 |
| 20 | Pompa Skimmer | 120 | 1,600,000 | Plastik 1,800 · Logam 260 |
| 8 | Ganco Kecil | 4 | 6,000 | |
| 11 | Ganco Arit | 10 | 50,000 | |
| 13 | Ganco Derek | 20 | 350,000 | |
| 17 | Ganco Tombak | 80 | 1,600,000 | Plastik 1,000 · Logam 360 |
| 16 | Ganco Magnet | 32 | easter egg | |
| 19 | Ganco Gergaji | 48 | easter egg | |

### Storage, machines and helpers

| Item | Effect | Price (Rp) |
|---|---|---|
| Hands / Karung / Gerobak | carry 100 / 500 / 1,000 on foot (Gerobak needs the Karung) | free / 3,000 / 400,000 |
| Sampan | 1,200 while aboard; boards and lands at any jetty | 166,000 |
| Ekskavator Amfibi | 3,000 while aboard (see section 3) | 1,589,000 |
| Trash Boom | clears jams at the gate, Rp 1,500 per 5 s | 499,000 |
| Tempat Sampah Kampung | trash enters the river 20% slower, trust +25 | 100,000 |

**Regu Warga** (replaces free villager help; normal trash only; stops in storms, below its trust level or with unpaid upkeep):

| Level | Hire | Upkeep per 5 min | Trust | Bundles per s | Your share |
|---|---|---|---|---|---|
| 1 Ronda Kali | Rp 150,000 | 20,000 | 40 | 1 | none |
| 2 Gotong Royong | Rp 750,000 + APD 200 | 50,000 | 60 | 3 | 30% money and plastik |
| 3 Armada Warga | Rp 2,500,000 + APD 600 | 150,000 | 75 | 6 | 50% money and plastik |

### Quests (JC; 5 quests, total Rp 180,000; cash and trust, once each; Evakuasi removed 6 Dec, Ivan's decision)

| Quest | Goal | Prize (Rp) |
|---|---|---|
| Belajar Memilah | 5 clean bundles at each of the 3 stations | 10,000 |
| Jarum di Tangga Cuci | 12 medical to Pos Medis in 150 s | 35,000 |
| Kail Nyangkut | 40 bundles at Dermaga 2 in 30 s | 30,000 |
| Bola Hanyut | catch 3 balls | 25,000 |
| Gotong Royong | 120 correct before the next storm | 80,000 |
| ~~Evakuasi (storm)~~ | **removed 6 Dec** (Ivan's decision, JC agreed; PR 27 merged). Five quests and Rp 180,000 in cash prizes remain | ~~20,000~~ |

JC's J4 (#29) adds materials on top of the cash: 190 Logam over the five quests (Gotong 80, Kail 40, Jarum 30, Belajar 20, Bola 20; it was 220 over six before Evakuasi went), plus Plastik and APD for some.

### Also in the game

- Warung: seller inside behind the counter, closed during floods; `E` Es Teh (Rp 5,000, +30 HP), `R` Extra Joss (Rp 4,000, stamina 150 for 3 minutes).
- Settings (sensitivity, volume, music), 9 achievements, skippable 5-step tutorial, dotted path with distance, quest pin, key-hint strip.
- Villagers can be hit (they stagger and complain), go home at night, and do not walk through buildings.
- **Saving (#19, save v2 by Wesley):** one autosave slot (every 30 s, on pause, on leaving to the title); `Lanjutkan` on the title; `[N]` twice for a new game. Save v2 also keeps the clock, the player's position and view, a boat or excavator ride, and where the excavator is parked. Version 1 saves are not loaded. A quest in progress starts again after Continue (on purpose).
- **Trash (#24):** bundles flow around piers, dermaga pontoons, moored boats and guide posts, and jam against anything that blocks the whole width. The scan is repeated when the water moves 0.25 m (PR 26, open).
- **Regu Warga crew (#34):** the hired crew is visible. 2, 4 or 6 villagers (levels 1, 2, 3) stand on the river banks near Pintu Air, bend toward the water, and a bundle from the river flies into their hands each time the crew takes bundles. They idle when the crew is stopped (trust or upkeep), walk inland and hide in a storm, and are hidden on the title and ending screens. Rates and money are unchanged. They are runtime copies of a baked villager (no scene re-bake). The HUD line shows the rate, for example `Regu Lv 2: aktif (3/dtk)`.
- **Demo key (#25):** pressing `U` while playing gives Rp 1,000,000. It counts as earnings and moves the Kopdes milestones. **[open]** keep it for the Sidang demo or remove it before submission.
- **First-person arms (#28):** one clip per tool family (cast net, rope bucket and magnet, grabber, pump and skimmer) and pick-up, unload and `Q` dump clips.

## 3. Must have: the amphibious excavator works

**[agreed 1 Dec] The excavator must work.** Built on `main` (1 Dec): `E` boards, W/S drive and A/D turn on land and on the river, the cab is higher, and a swing scoops from the bucket's reach. It compiles and its rules pass the tests. **Update 6 Dec:** drive fixes are in `main` (#21: it drives over low ground pieces, floats when parked, and says why it will not move or board), JC's arm and track animation is in (#18), and a scripted check boarded it, drove it and ran `Dig()` with 0 errors. **No person has driven it yet.** Unconfirmed assumptions: the nose of the model is +Z, the start position has room, and the height probe may climb onto a deck or roof.

**[agreed 1 Dec]** It drives on land and on the river. This replaces the 29 Nov rule that it never moves. "Works" means all of the following.

| ID | Done when | Owner |
|---|---|---|
| X1 | `E` boards and leaves; it drives on land and on the river (floats when deep), cannot cross houses, bridge piers or the map edge, and never traps the player | Ivan |
| X2 | A swing scoops from the bucket's reach with the excavator's own catch size; the 3,000 hold fills, `E` unloads it; scooping is clearly faster than by hand | Ivan |
| X3 | Arm idle and dig clips from the IK rig; tracks or paddles move while driving | JC |
| X4 | Landing and ramp it can drive down; collision shapes on banks and jetties that do not snag it | Wesley |
| X5 | Boarding and driving prompts, splash and wake particles, engine sound hooked up (`SFX_ExcavatorEngine` exists) | Niki |
| X6 | Restart, storm, pause and game end handled; tests added; played by two people | Ivan + any teammate |
| X7 | Drawbridge: the two leaves of Jembatan Utama lift to 75 degrees for an excavator within 14 m along the river and close beyond 17 m. Built and merged. **Measured on the real scene 6 Dec (PR 26):** hinges at ±7.2 m, each leaf 7.23 m long and 4.45 m wide, hinge gap 0.20 m on both sides, both leaves lift upward and the tip is 6.97 m above the deck at 75 degrees. A restart from the pause menu used to leave it open; fixed in PR 26. No villager route reaches a leaf. **Model points for Wesley:** the leaves clip the river pier posts and caps (closed up to 15 cm, open up to 20 cm), the fixed rope rails (2 cm closed, 15 cm open), and the two inner rope-rail ends overlap by 3 cm at the centre. The numbers are printed by `VerifyDrawbridgeGeometry` as `DRAWBRIDGE NOTE` lines | Wesley (model review), Ivan (code) |

Status 6 Dec: X1 and X2 built and fixed, scripted check passes, not driven by a person. X3 done (#18). X4 ramp and pad exist from earlier, nothing new reported, needs a check with the driving excavator. X5 not on `main`. X6 not finished (play by two people). X7 code and geometry check done, model points open.

Order of what is left: a person drives it (X1, X2, X6), then the X7 model points and X4, then X5.

## New assignments (1 December 2026)

The 1 Dec task list (points: S = 1, M = 2, L = 3, everyone 13) with its **status on 6 Dec**. The status comes from `main`, the open pull requests and each member's own plan notes; "not reported" means nothing in the repository says it was done, so the owner should say.

### Ivan

| ID | Task | Status 6 Dec | What is left |
|---|---|---|---|
| I1 | Compile, test, merge, push | **Done 1 Dec** | none |
| I2 | Excavator driving and scooping (X1, X2) | Built and fixed (#21); scripted check passes | drive it by hand, fix what breaks, finish X6 |
| I3 | Balance | Simulator matches the game (careful run about 32 min, new player wins) | tune from a real play. The simulator still assumes Pengepul pays 50% of each class price (`PENGEPUL_FRAC` in `docs/playtest/river_loop_sim.py`), the game now pays a flat Rp 100: same for normal (200), different for medical (450) and B3 (700). Update it |
| I4 | Docs match the rules | **Done 2 Dec**; Pengepul flat pay added to the specs by Wesley 6 Dec | quest count is 5 since PR 27 |
| I5 | Frame rate on the demo laptop, Unity version decision | not reported | measure 8,000 bundles on the laptop; decide the Unity version |
| I6 | Report: core systems and balance | not reported | write it |
| I7 | Play check: money, materials, crew, boat, flood | not done by a person | play it (the `U` key gives money for this) |
| I8 | Drawbridge in the game | Code, tests and geometry check done, restart bug fixed (PR 26, merged) | lift it with the excavator in a real play |

Done since 1 Dec: save system (#19), guide path (#20), excavator fixes (#21), re-bake with JC's 8 brands (#22), trash around obstacles (#24), demo key `U` (#25).
Open work: PR 26, 27 and 31 are merged; re-bake `Main.unity` once (clears the leftover Evakuasi kids and the Quest_Manager link, and takes in all merged scene changes); commit `Icon_Item_6.png` (shop icon of tool #6; the scene already points at it but the file was never committed).
Decisions for Ivan **[open]**: should stations also buy a parked excavator's load within about 20 m; a "Saya terjebak" button; a "show tutorial again" button; a 30/60 FPS limit; keep or remove the `U` demo key; Trash Boom counts as picking up (built as yes).

### JC

| ID | Task | Status 6 Dec | What is left |
|---|---|---|---|
| J1 | Excavator arm and movement clips (X3) | **Done** (#18) | none |
| J2 | Tool use clips by family | **Done** (#28): cast net, rope bucket and magnet, grabber, pump and skimmer | check them in a real play |
| J3 | Pick-up and put-away clips | **Done** (#28): pick-up, unload at a station or drop box, `Q` dump | check them in a real play |
| J4 | Quests: material rewards, waypoints for Belajar and Gotong | **Done** (#29, merged 6 Dec): material prizes (190 Logam over five quests since PR 27) and waypoints for Belajar and Gotong | play it once; the Evakuasi prizes in it go with PR 27 |
| J5 | Branded bundles into the river, missing `.meta` files | **Done** (#17; the re-bake #22 put them in the scene: 8 brands, 178 to 219 each of 3,005 bundles) | none |
| J6 | Report: props, rigging, lighting | not reported | write it |
| J7 | Play check: quests, tools, villager skin with clothing tints | not reported | play it once |
| J8 | **New 6 Dec:** `PullFromRiver` clip for the Regu Warga workers (in `SK_VillagerNPC.fbx`) | not started. The workers now play the villager's `ThrowTrash` clip backwards as a stand-in (#34) | author the clip: about 0.9 s (27 frames at 30 fps), no loop, no root motion. 0.00 to 0.25 s: hinge forward at hips and spine with a wider stance, both arms reaching forward and down as if grabbing floating debris; 0.25 to 0.60 s: brace back and bend the elbows, pulling the bundle up to waist and chest height, slight torso twist (about 10 degrees); 0.60 to 0.90 s: settle the arms back into the `Idle` rest pose without a snap. Then tell Ivan so the stand-in can be replaced |

Also done by JC since 1 Dec: modelled hands, elbow-jointed arms and spear thrust (#15), HUD kit in the KALI logo style (#16).
Heads-up: Evakuasi is removed (Ivan's decision, JC agreed), so J4 no longer needs to "play Evakuasi to the end".

### Wesley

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

### Niki

| ID | Task | Status 6 Dec | What is left |
|---|---|---|---|
| N1 | Excavator prompts, splash and wake, engine sound (X5) | no commit in `main` | build it, or say it is somewhere else (old branch `niki-vfx`, 28 commits not in `main`, last 27 Nov) |
| N2 | SDG report leftovers | checked clean on `main` (1 Dec); on 6 Dec the screen rendered the same before and after the re-bake | end-of-run visual check |
| N3 | Sidang script for the 3-minute demo, matching the new rules | only an old draft (27 Nov) on a local branch `agy/sidang-play3d` on Ivan's machine, not pushed | rewrite it for the new rules (Pengepul Rp 100, five quests, drawbridge, save, `U` key) |
| N4 | Screen layout at 16:9 and 16:10 | code updated 2 Dec | check in Play Mode at both ratios |
| N5 | Logo on the welcome screen; shadow frame-rate check | logo wired 2 Dec | build `KALI > UI > Build Canvas_StartMenu`, 60 FPS shadow check |
| N6 | Text for the B3 Geiger tick and flood siren | **Done 2 Dec** (`GeigerChip`, `SIAGA 1/2 · SIRINE BANJIR` status) | none |
| N7 | Report: VFX, UI and narrative | not reported | write it |
| N8 | Play check: a first-time player run | not reported | play it; note every confusing moment |

Also done by Niki 2 to 3 Dec: start menu clean-up, `Pengaturan` (settings) replaces `Panduan` on the main menu and is saved, settings submenu from Pause, compact hotbar footer, centred launch tutorial, toast margins, floating `!` quest markers.
Heads-up for Niki: PR 27 (merged) removed the two `evakuasi_*` rows from `NPC_DIALOGUE_KALI.csv` (both copies stay identical).

## 4. Order of work

1. **Done 6 Dec:** PR 26, 27, 31 and 34 (crew workers) are merged; the last full run passed 52/52. **Next:** sort out why the trash is not drawn on the friend's laptop (see section 1). Ivan re-bakes `Main.unity` once, runs **KALI > QA > Run Core Verification**, commits `Icon_Item_6.png`, and pushes. Everyone pulls `main` and lets Unity re-import.
2. **Everyone plays once** (**I7, J7, W9, N8**): this is the biggest gap, because nobody has played a full run. Drive the excavator, lift the drawbridge, go through a storm and a flood, buy tools, try Continue.
3. **Fix what the plays show:** Wesley's bridge overlaps and jetty colliders (X7, W9), the excavator landing (W1, X4), Niki's excavator prompts and effects (N1, X5), layout checks (N4, N5), balance and the simulator's Pengepul rule (I3).
4. **Frame rate and the open decisions:** 60 FPS on the demo laptop (I5), the four open design questions and the `U` key.
5. **Writing:** report sections (**I6, J6, W8, N7**), the new Sidang script (N3), then a Sidang rehearsal. No dates are in this plan: Ivan sets them.

Every task ends with: compiles, **KALI > QA > Run Core Verification** passes, played once, committed by its owner. Push to `main` only with Ivan's OK; pull before editing, and after pushes (the asset-tracker job adds a commit).

## 5. Known gaps and decisions

| Item | State |
|---|---|
| Balance | **Corrected 1 Dec.** The simulator's "built" preset was stale (20,000 bundles). The game already has 50,000 bundles, pour 30/s and a 120 lift cap; with those values the simulator passes every target: careful players win in about 32 minutes, a slow new player wins, material waits stay under 3 minutes. It models rules only, so a real playtest decides. |
| Pompa Skimmer | **[open]** The old "3% of the mountain left" figure came from the stale preset; re-check it in the simulator before relying on it. |
| New shop icon | `Main.unity` was re-baked on 6 Dec (#22) and the shop test passes. The scene points at the icon of tool #6 (`Icon_Item_6.png`, `Serok Saringan`) but that file was never committed, so the shop shows a missing icon for it until it is added to `HudArt/Tools/` (Ivan's folder). Re-bake again after anyone changes the map or shop icons. |
| Evakuasi (rescue kids) | **Removed 6 Dec** (Ivan's decision, JC agreed; PR 27 merged, code, dialogue, tests, docs and simulator). The `Main.unity` still holds `NPC_Kids_03/04/05_npc_kids_east_shallow` and the Quest_Manager link to that group; the code ignores them, they behave as ordinary river kids. Clear them at the next re-bake. |
| Trash width | **Found 6 Dec in Play Mode, fixed in PR 31 (merged):** a strip of water along each bank stayed empty, because trash was spread over only 85% of a computed river width. Now the real water edge is measured per 2 m slice (`KaliRiverBanks`): on the real scene the water is 18.8 to 24.5 m wide against 16.4 to 21.5 m for the old band, 0 slices fell back to the formula. **Not seen in Play Mode yet.** Boat movement and swimming still use the old formula width (`RiverMath`), so a boat may stop at the old edge while trash floats up to about 0.6 m inside the measured edge. |
| Flood and obstacles | Obstacles and banks are measured again when the water moves 0.25 m (PR 26 and PR 31, merged). Not seen in a real flood yet. |
| Colliders missing for the trash | Kampung jetty posts (`PF_Env_JettyKayu`) and `PF_Env_KampungDressing`: the trash passes through them. Wesley adds colliders. |
| Demo key `U` | Gives Rp 1,000,000 while playing (#25). **[open]** keep for the Sidang demo or remove before submission. |
| HUD intro (tutorial) | It shows once and is then saved as done (`kali_tutorial_done`). A tester who finished or skipped it, or an earlier test run, hides it for good on that machine. Delete that setting to see it again. |
| Unity licence | A headless run needs Unity Hub signed in; a signed-out Hub stops it with "No valid Unity Editor license". |
| Voices | **Paused.** The Mac voice and the TTSMaker Javanese voices were rejected. |
| Saving | **In `main` (#19) and extended by Wesley (save v2).** One autosave slot (every 30 s, on pause, on menu and on quit), `Lanjutkan` on the title screen (seen working in Play Mode 6 Dec), `[N]` twice for a new game, an ending deletes the save. Save v2 also keeps the clock, the position and view, a boat or excavator ride, and the excavator pose; a quest in progress restarts (on purpose); version 1 saves are not loaded. `Lanjutkan` is on the `KaliHud` title; Niki's `Canvas_StartMenu` (not in `Main.unity`) does not have it. Edits JC's `KaliQuestManager`: tell JC. |
| Trash Boom | **[open]** Counts as picking up (built as yes). |
| Not planned now | Truck service, kampung projects, map rebalancing, driving the boat onto land |
