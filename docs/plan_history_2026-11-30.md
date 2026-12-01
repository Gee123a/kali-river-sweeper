> **Archive.** The master plan as it stood on 30 November 2026, kept for the ownership record, the balance history and the Phase 0 findings. The current plan is [plan.md](../plan.md).

# KALI Master Plan: The Million-Piece River

Status: **Phases 1, 2 and 4 built, Phase 5 audio mostly built (not Play Mode tested); Phase 3 vehicles not started. The 30-45 minute balance and the other agreed patches are in the game since 30 Nov (tests pass, not Play Mode tested)** (section 9). Phase 2 design: [docs/PHASE2_SPEC.md](./PHASE2_SPEC.md). Per-member tasks live in [plan_ivan.md](../plan_ivan.md), [plan_jc.md](../plan_jc.md), [plan_wesley.md](../plan_wesley.md), [plan_niki.md](../plan_niki.md) under "New River Loop". Task IDs are `R<phase>-<member><n>` (I Ivan, J JC, W Wesley, N Niki).

Where this plan conflicts with `docs/PRD.md`, `docs/MECHANICS_SPEC.md` or `docs/PROGRESSION_REDESIGN.md`, **this plan wins**. Those docs are updated in Phase 6.

Markers: **[agreed]** said by Ivan (it does not mean the owner of a task agreed to it). **[default]** proposed, change if wrong. **[open]** needs a decision. All numbers are untested in play until a Play Mode run confirms them. Where a row shows **Game today** and **Agreed**, the game runs the **Agreed** value since 30 Nov.

## Who owns what now (2026-11-29)

**Ivan took over parts of Niki's plan without asking Niki first. On 29 Nov, afterwards, Niki agreed to use Ivan's versions** (Niki's answer, passed on by Ivan). No file of Niki's was deleted: the old HUD and shop prefabs and scripts stay in the project, switched off or unused. Niki's audio package was changed in place, including five overwritten clips (`AMB_RiverCalm`, `BGM_KalimasTheme`, `SFX_EquipClick`, `SFX_StationFineBuzzer`, `SFX_StationPass`; the originals are in git history). The split below is the agreed one.

| Area | Planned owner | What happened | In the game now | Owner now | Niki's agreement |
|---|---|---|---|---|---|
| In-game HUD, toasts, speech bubbles, quest line, station sheet (4B, 6A, 6B, 7A, R2-N1, R4-N1) | Niki | edited by Ivan (`75f4d42`, `4c02fbe`, `146e7e4`, `d5e4a09`, `2a74e45`, `52ca6df`), then replaced (`0a725d4`) | Ivan's `KaliHud`; `Canvas_HUD` switched off | Ivan | after the fact |
| Title, pause and end menus (7B) | Niki | built by Ivan (`0a725d4`); the welcome screen went back to Niki on 30 Nov | `KaliHud.Menus` (title until Niki's screen lands) | Niki: welcome screen; Ivan: pause and end | after the fact |
| HUD minimap | Niki | replaced (`923f32e`, `053a324`) | Ivan's `KaliMinimap` | Ivan | after the fact |
| Kopdes shop (Task 2, R2-N2) | Niki | edited by Ivan (`d5e4a09` to `663c72d`), then replaced (`9f702aa`) | Ivan's `KaliShop`; `Canvas_ShopBankSampah` switched off | Ivan | after the fact |
| Audio (Task 3, 6D, R5-N1) | Niki | moved to Ivan (`fb72f69`, `cfcccef`, `9f702aa`), built on Niki's package | Ivan, `Audio/` | Ivan | after the fact |
| SDG report, VFX, Sidang script, villager dialogue lines | Niki | still Niki's | `Canvas_SDGImpactReport`, 4 VFX prefabs | Niki | not affected |

- **Niki could not see the replacements.** Ivan's commits from `cfcccef` on, including the new HUD, were not on GitHub then (pushed since), and the new shop did not exist when Niki restyled the old HUD and shop on `niki-shop` (`574e9ea`, 29 Nov 16:19). The audio move note and the earlier shop edits were visible. That restyle is not merged and not shown in game; merging it conflicts in `UI/Scripts/KaliShopController.cs`.
- **Niki's delivered work (counts as their contribution):** HUD prefab, controller and fonts (`32a02d4`), HUD sprites, station dock, minimap and SDG report (`29eda76`, `d1f1914`, `cef1669`, `d8df205`), the 4 VFX prefabs and their events (`9e8f56b`, `cbb65c5`), first shop (`e547daf`), audio package and director (`8233d7b`, `b6db7ef`), the restyle on `niki-shop` (`574e9ea`).
- **Smaller edits in JC's and Wesley's folders** are listed in their plans.

**[agreed] Split from now on:**
- **Ivan:** pause and end menus, minimap, Kopdes shop and audio; HUD game logic (its layout is Niki's since 30 Nov).
- **Niki:** welcome screen and HUD layout (since 30 Nov), SDG report, VFX, Sidang script and villager dialogue lines.
- The `niki-shop` restyle (`574e9ea`) is not merged. Ask the owner before changing their screen.

## New assignments (2026-11-30)

Assigned by Ivan. Details, files and limits are in each person's plan.

**On GitHub since 30 Nov:** the 30 Nov game changes (balance, boat unload, hold to scoop, movement fixes, dermaga boarding area, Dermaga Tengah turn, slower river, weaker drop boxes, villager fix and dialogue). Pull `main` before starting; they are not Play Mode tested.

| Work | Who | Touches someone else's area | Wait for |
|---|---|---|---|
| Quests | JC | Quest scripts in Ivan's `Scripts/` | nothing; pull `main` first (`balance_45min` rewrote quest prizes and goals) |
| Shadows | Niki | Sun light in JC's `Lighting/`, render settings in `Settings/` | nothing; tell JC and Ivan before changing settings |
| Village house remodel | Wesley | none (`Environment/`); Ivan places the houses | nothing; Ivan re-bakes the map afterwards |
| Welcome screen with a map overview (animated or rendered) | Niki | replaces the title screen in Ivan's `KaliHud`; Wesley's six camera points | JC's logo (placeholder until then) |
| Logo | JC | used on Niki's welcome screen | nothing |
| HUD remodel: less clutter, money / cargo / waste types to the bottom left with the tools, slimmer | Niki | `KaliHud` layout in Ivan's `Scripts/` | slot 4 is removed (3 cards); pull `main` first |

## 1. Core loop

- **[agreed]** Gunung Sampah has **1,000,000 HP**. **[agreed, 29 Nov]** One floating bundle is **20 HP**, so a run holds **50,000 bundles** (game today: 50 HP, 20,000).
- **[agreed]** The mountain pours trash into the river. Pouring does **not** lower HP. HP drops **only when trash is picked up**.
- **[agreed]** Trash never disappears. What is not picked up stays, jams at Pintu Air and fills the river back upstream.
- **[agreed]** The river must look **very full**. A river that is too full overflows. Flooding is forgiving.
- **[agreed]** Every tool, including hooks and the excavator, takes trash **from the river**. Nothing touches the mountain. Gunung dredging is removed.
- **[default]** `mountain stock = HP / bundle HP - bundles in river` (picked-up bundles have already left HP). Pouring stops when the stock is 0.
- **[default]** **Win:** HP reaches 0 (as built, the moment the last bundle is picked up, sold or not). **Lose:** flood, health, or emergency flush.
- **[default]** Dumping cargo (`Q`) returns the bundles to the river and restores their HP. The river only takes what keeps the water below Sell-Lock; the rest goes back into the mountain stock, so a dump never floods.

## 2. River fill and water

| Setting | Value | Marker |
|---|---|---|
| River capacity (overflow) | 8,000 bundles | default |
| River at the start | 3,000 bundles | default |
| Pour below 3,000 bundles in the river | **Agreed 30/s** (game today 17/s) | agreed 29 Nov |
| Pour at or above 3,000 | 3.06/s with the spoon rising to 8.5/s with the best Serok or the excavator, slowing as HP drops. Same speed as today; full pressure starts at lift **120** (game today 60) | agreed 29 Nov |
| Top-up floor (keeps the river looking full) | 3,000 bundles while stock lasts | default |
| Spoon-only idle player floods at | about 22 minutes (was 5, then 9; too fast in playtest) | playtest |
| Target winning run | **30-45 minutes** (replaces an unconfirmed 15 minute default). Simulator: careful player 33 min, skilled 31 min; real first-time players will probably be slower | agreed 29 Nov |

- Water level follows fill **above the starting 3,000 bundles**: `waterY = fatal * clamp01((count - 3000) / 5000) + storm rise` (fatal 2.45 m), so a run starts at the normal water line. Built in Phase 1.
- Monsoon storms stay as built (3:00, 45 s, every 180 s). **[agreed]** The storm's temporary rise takes **1,100 bundles** of headroom (drains in about 20 s).
- **Biggest balance risk:** the simulator is the only evidence for the new numbers. Aim speed and how dense the river is move the result most (a slow, walking player on a thin river: about 58 min).

## 3. Tools: lift per click and source

**[agreed]** Lift matches the object (a bucket lifts far more than tongs). Tools come from the Kopdes shop or easter eggs near the mountain (quests pay cash). **[agreed, 29 Nov]** Every lift except #1 doubles, and prices above Rp 6,000 rise so upgrades last the whole run (`6000 x (price / 6000) ^ 1.75`, then x1.4, each rounded to Rp 1,000).

| # | Tool | Role | Source | Lift today | Lift agreed | Price today (Rp) | Price agreed (Rp) |
|---|---|---|---|---|---|---|---|
| 1 | Sendok bengkok | Serok (trash) | start | 1 | **1** | | |
| 2 | Gayung | Serok | Kopdes | 3 | **6** | 3,000 | **3,000** |
| 5 | Ember 5L | Serok | easter egg | 8 | **16** | | |
| 6 | Gayung saringan bambu | Serok | Kopdes | 12 | **24** | 18,000 | **57,000** |
| 7 | Serokan waring 3m | Serok | Kopdes | 20 | **40** | 30,000 | **140,000** |
| 9 | Ember 20L | Serok | Kopdes | 30 | **60** | 45,000 | **286,000** |
| 12 | Serokan jumbo 4.5m | Serok | Kopdes | 60 | **120** | 75,000 | **699,000** |
| 14 | Jala lempar | Serok | Kopdes | 150 | **300** | 120,000 | **1,589,000** |
| 3 | Centong nasi | Capit (medical) | Kopdes | 1 | **4** | 5,000 | **5,000** |
| 4 | Garpu taman | Capit | Kopdes | 2 | **8** | 22,000 | **81,000** |
| 10 | Capitan ular | Capit | Kopdes | 4 | **16** | 55,000 | **406,000** |
| 15 | Pompa siphon | Capit | Kopdes | 25 | **30** | 50,000 | **900,000** |
| 18 | Pompa mesin 49cc | Capit | Kopdes | 60 | **60** | 110,000 | **2,000,000** |
| 20 | Skimmer hidrolik | Capit | Kopdes | 200 | **120** | 280,000 | **4,500,000** |
| 8 | Ganco 1 mata | Ganco (biohazard) | Kopdes | 1 | **4** | 6,000 | **6,000** |
| 11 | Arit panjang | Ganco | Kopdes | 8 | **10** | 6,000 | **60,000** |
| 13 | Ganco ganda winch | Ganco | Kopdes | 5 | **20** | 65,000 | **543,000** |
| 16 | Blok magnet 50kg | Ganco | easter egg | 12 | **32** | | |
| 19 | Gergaji ganda | Ganco | easter egg | 80 | **48** | | |
| 17 | Senapan panah tali | Ganco | Kopdes | 16 | **80** | 210,000 | **4,231,000** |

- One slot per role and 50% trade-in stay. Egg tools cannot be bought. **[agreed, 30 Nov]** The shop shows an unfound egg tool as "?" (no name, picture or numbers).
- **[agreed, 30 Nov]** Three slots. Slot 4 (Garuk) is gone: #15, #18 and #20 are Capit, #11 and #19 are Ganco, and both ladders lift more. The Serok takes the jammed trash at the gate. Simulator (40 runs): careful 32 min, skilled 31 min; medical clicks -25%, biohazard -45%, normal-trash clicks +40% (the rake lifted normal trash).
- One click only sweeps a circle of at most 5 m (about 230 bundles in the jam), so the lifts of 300 and 400 will not fill in one click.
- **[agreed]** The excavator sweeps **all classes** (trash, medical, biohazard). Tool roles still apply to hand tools.

## 4. Storage

**[agreed]** The tool sets how much one click grabs. Storage sets how much you hold before delivering.

`grab = min(tool lift, free storage, bundles in reach)`; then `carried += grab`, `HP -= grab * bundle HP`. What does not fit stays in the river.

| Level | Storage | Capacity | Source [default] | Price today (Rp) | Price agreed (Rp) |
|---|---|---|---|---|---|
| 0 | hands | 40 -> **100** | start | | |
| 1 | sack or cart | 150 -> **500** | Kopdes | 3,000 | 3,000 |
| 2 | sampan | 600 -> **1,200** | Kopdes | 40,000 | **166,000** |
| 3 | excavator | 2,000 -> **3,000** (a 300 scoop is not built) | Kopdes | 120,000 | **1,589,000** |

- On foot you carry in hands or the sack (the sack replaces hands; they do not add up). Boat and excavator each have their own hold.
- All waste classes share capacity.
- The shop should warn when a tool lifts more than you can carry (not built).
- **[agreed]** Boat and excavator storage work **only while aboard**; the load stays in the vehicle.

## 5. Vehicles and delivery

- **[agreed]** The excavator does **not** move. It is boarded where it is parked, and must reach the river from there.
- **[default]** Unload by hand: `[E]` on a vehicle moves a load into your own storage. **[agreed, 29 Nov, in the game since 30 Nov]** For the sampan: `[E]` at any jetty, on foot (`docs/playtest/boat_unload.patch`).
- **[default]** The boat stays on water: dock, then carry.
- **[agreed, idea stage]** A pickup truck takes the excavator's load. `[E]` calls it; it drives up, loads, leaves; payment about 40 s later at about 70% of station price. Never crosses the bridge. One truck at a time.
- **[default]** Stations accept only their own class. During high water Gudang Pengepul stays open, so a full load can never trap the player.
- **[agreed]** **Drop boxes near the river:** one each for trash, medical and biohazard, near the middle of the map, about 8-10 m walk from the water. The main stations stay where they are. **[agreed 2026-11-30]** Boxes pay 70% of the station price, with no trust, healing or biohazard reset; there are 8 of them. Wesley's B3 kiosk by Dermaga Tengah covers medical and biohazard on the east bank.

## 6. Money and hazards

- **[default]** Pay per bundle: Normal Rp 200, Medical Rp 450, Biohazard Rp 700 (unchanged). Tool and upgrade prices are set by the simulator (sections 3 and 4).
- **[agreed, 29 Nov]** Machines: Trash Boom Rp 75,000 -> **499,000**; Tempat Sampah Kampung Rp 30,000 -> **100,000**.
- **[default]** Mix stays 80 / 14 / 6. Medical prick chance applies **once per click**, not per bundle. **[agreed, 29 Nov]** A prick costs **4 HP** (game today 10), so a player without Capitan Ular can finish; the starter grabber alone is still deadly.
- **[open]** Trash Boom: counts as picking up (lowers HP)? Default yes.
- **[agreed, 29 Nov]** Kampung bins stay as built: every pour is 20% slower, also the refill, so buying them early delays the win.

**[agreed, 29 Nov] Quests** (one time each, cash + trust):

| Quest | Goal today -> agreed | Spawned today -> agreed | Prize today -> agreed (Rp) |
|---|---|---|---|
| Belajar Memilah | 5 clean per station (same) | | 2,000 -> **10,000** |
| Jarum di Tangga Cuci | 6 -> **12** medical in 150 s | 10 -> **20** | 6,000 -> **35,000** |
| Kail Nyangkut | 25 -> **40** in 45 s | 36 -> **60** | 5,000 -> **30,000** |
| Bola Hanyut | 3 balls (same) | | 4,000 -> **25,000** |
| Gotong Royong | 60 -> **120** sorted before the storm | | 15,000 -> **80,000** |
| Evakuasi | 3 children (same) | | 3,000 -> **20,000** |

## 7. Phases

Each phase ends with: compile clean, `KALI QA` pass, independent check, commit. Push only with Ivan's OK. Play Mode testing by Ivan.

| Phase | Goal | Tasks | Done when |
|---|---|---|---|
| 0 | Prove it works | R0-I1 simulator of the new loop; R0-I2 frame-rate spike with 8,000 floating bundles | targets reachable; at least 60 FPS on the demo laptop, else lower the drawn count |
| 1 | Core river | R1-I1 mountain HP and pouring; R1-I2 bundle field, jam, water from fill; R1-I3 remove dredging; R1-J1; R1-W1 | river full from the start; HP drops only on pickup; overflow works |
| 2 | Tools and storage | R2-I1 lift table; R2-I2 storage levels, pay, delivery; R2-I3 drop boxes; R2-W1; R2-J1; R2-N1; R2-N2 | table and storage rules pass QA |
| 3 | Vehicles and truck | R3-I1 boarding storage, hand unload; R3-I2 truck service (placeholder); R3-J1 (= JC Task 7C); R3-W1; R3-N1 | excavator load reaches money both ways |
| 4 | Quests and easter eggs | R4-I1 quest system giving tools (extends 6C); R4-I2 easter egg pickups; R4-J1; R4-W1; R4-N1 | every tool obtainable |
| 5 | Look and feel | R5-I1 to R5-I5 audio; R5-W1 water and jam readability | dense river reads clearly |
| 6 | Balance, docs, QA | R6-I1 tune with simulator; R6-I2 update PRD, MECHANICS_SPEC, PROGRESSION_REDESIGN | targets met, docs match the game |

Art never blocks code: Ivan ships placeholder shapes first.

## 8. What this replaces

- Replaced: Gunung dredging, timed spawn of a few bundles, hidden numeric barrier pile, cargo 8 / 22 / 60, tool unlock only by cumulative money.
- Ivan's 6B (trust tiers) is **paused**: tool sources are now shop, quest and easter egg. 6C feeds R4-I1. 6E folds into R6-I1.
- Kept: monsoon rework, tool roles, waypoints, boat model, NPC talk, Es Teh.

## 9. Applied patches and what is left

1. Done on 30 Nov: balance, boat unload, friction fix, hold-to-scoop, movement fixes with bunny hop, the turned middle jetty and the safe cuts are applied and pushed.
2. Done: compiled, scene re-baked, 55/55 test groups and the official check pass.

3. Play Mode: time one full run (aim 30-45 min); tap and hold the left button to scoop (a hold must not start from a menu click, and a full bag warns once); board, collect, land, unload with `[E]`, deliver; finish Kail Nyangkut (without the sack it must be started empty-handed); check shop cards with prices up to Rp 6,999,000; listen to the new sounds. Movement ([PHYSICS note](./playtest/PHYSICS_2026-11-30.md)): chain Space on landing (bunny hop), sprint down both bridge ramps, stand on every floating dock while the water rises, drive the boat past bridge posts and into jetties, take it out during a flood and let the water fall, jump under the bridge and stilt houses. At Dermaga Tengah walk bank, deck, stairs and pontoon, then board, unload and land. Safe cuts: let Unity reload the packages, check the Console is clean and the rain, splash and trash particles still play, then rebuild the map so the four old `_RiverDockTrigger` objects leave the scene.
4. Then delete the **Game today** values here and update `docs/PRD.md`, and make the new values the simulator's `built` preset.

- **[open]** No save system was found: a run must be finished in one sitting.
- **[open]** Dermaga Tengah was placed backwards (pontoon inside the east bank). Turned 180 degrees in `jetty_turn.patch` (approved 30 Nov); seen in editor renders, not walked in Play Mode. Numbers in the [PHYSICS note](./playtest/PHYSICS_2026-11-30.md).
- **[open]** Trash Boom: counts as picking up (lowers HP)? Built as yes.
- Wesley's kiosk, hills, jetties, trash readability and floor marks are merged. The hills, jetties, trees, fences and paths are not placed in the map yet.

**Changes on 2026-11-29**
- **[agreed, after the fact]** Audio was moved from Niki to Ivan (`unity/Assets/_Project/Audio/`). Tasks R5-I1 to R5-I5 in [plan_ivan.md](../plan_ivan.md). See "Who owns what now".
- **[agreed]** Only 3 Warung Madura on the map; stilt houses are painted (7 wall and 5 roof colours). The floating warung lanterns are gone.
- **Balance (2026-11-29):** game length 30-45 minutes; stronger tools, faster refill, higher later prices, bigger quests, sampan unload at a jetty. Findings and reasons: [docs/playtest/BALANCE_2026-11-29.md](./playtest/BALANCE_2026-11-29.md).
- **Shop and sound (2026-11-29, Niki agreed afterwards):** new Kopdes shop (`KaliShop`) replaces `Canvas_ShopBankSampah`; paper-style UI sounds, swimming, trash put-away and surface footsteps added.

- **Quests (playtest 2026-11-29):** harder goals, cash + trust prizes only (table in `docs/PRD.md`). Tools #10, #12, #13, #18, the sampan and the Trash Boom are bought at Kopdes. 20 drop points pay on petugas pickup after 15 s. Es Teh stays a paid purchase; trust tiers and combo are cancelled.

### Playtest round 4 (2026-11-30)

| Reported | What was found | Owner |
|---|---|---|
| Villagers hover (e.g. Pak RT) | Measured in Play Mode: Pak RT 0.33 m and Mbok Nah 0.30 m above the ground; one washer 0.45 m above the sloped wall by Tangga Cuci. **Fixed 30 Nov** (humanoid avatar folded the knees; washers moved to the steps); Play Mode check left | Ivan |
| Excavator never moves, cannot be entered | Boarding (R3-I1) is not built; owning it only raises capacity and boat reach. The model has no animation clips | Ivan (boarding), JC (clips) |
| Slot 4 (Garuk) has no clear purpose | The Serok also takes jammed trash, and a jam has no penalty (it only changes the gate art) | Done 30 Nov: slot removed |
| Tool animations unfinished | Two swings (`SerokanScoop`, `GancoHookSwing`) are shared by all 20 tools | JC (clips), Ivan (wiring) |
| Picking up and putting away trash look bad | One swing on click, trash vanishes at once, no put-away animation | JC (rig and clips), Ivan (timing and moving the trash) |
| Too many pop-ups around the Gunung Sampah panel; HUD too cluttered | Up to two red alert cards and three toasts stack under the top-centre panel; some repeat each other | Niki (HUD remodel) |

- Map balance (30 Nov, applied): drift 0.75 to 0.15 m/s so trash spreads along the river; drop boxes 20 to 8, paying 70% without trust or healing. Simulator (`built` preset, 40 seeds): idle flood unchanged at 1301 s; a player who only uses boxes wins about 40-60 s later.
- **[open]** Map balance, not applied: move Bank Sampah to the north-east; a bulk bonus at main stations; the south and east are still thin.
- **[open]** Excavator: section 5 says it stays parked. The playtest expected to see it move and to sit inside it. Keep it parked with a moving arm, or let it drive?
- **[open]** Both found hooks (#16, #19) now share slot 3: after finding #19 (or buying #17) the magnet #16 can only be taken by first trading down.
- **[agreed, 30 Nov]** Slot 4 (Garuk) removed and its five tools shared between Capit and Ganco (section 3).

## 10. Phase 0 findings (2026-11-29)

*History: this first model had a truck, a movable excavator scoop and a sampan usable on land, none of which the game has. For current balance use `--preset built` (game today) and `--preset proposed` (agreed numbers).*

**Simulator** (`docs/playtest/river_loop_sim.py`, 100 seeds). Plan values fail: idle floods at 216 s and careful players never win. The `rec` preset passes (idle 294 s; careful wins about 90% at about 1081 s; optimizer about 100% at about 1059 s). Adopted on 2026-11-29: drop boxes near the river, excavator sweeps all, storm rise 1,100. With only these (preset `adopted`): idle floods at 294 s, careful wins 64% at about 1187 s, optimizer 97% at about 1087 s: all targets pass. Careful losses in a 20-seed run are health failures. Sampan price (25,000) and capacity (1,000) from `rec` were **not** adopted:

| Change | Plan | `rec` |
|---|---|---|
| Drop-off points | spread out | grouped at the river edge |
| Storm fill rise (bundles) | 1630 | 1100 |
| Excavator sweeps | trash only | all classes |
| Sampan price | Rp 40,000 | Rp 25,000 |
| Sampan capacity | 600 | 1000 |

Winning runs take about 18-20 minutes, above the 15 minute aim. The model ignores walking in the river, local density and real player skill.

**Frame test** (Edit Mode on Ivan's Mac, 1920x1080, shadows off, about 235 triangles per bundle; not Play Mode, not the demo laptop). Scene render median: 0 bundles 8.5 ms, 2,000 9.6 ms, 4,000 35 ms, 8,000 86 ms. CPU update and submit at 8,000: 2.3 ms.
- Draw at most about 2,000-3,000 with the current meshes. Re-test with JC's under-100-triangle meshes (R1-J1). Logical bundle count can stay higher than the drawn count.
- Filling from the gate upstream leaves the water near the player empty even at 8,000. R1-I2 must spread bundles along the whole river.
