# KALI Master Plan: The Million-Piece River

Status: **Phases 1, 2 and 4 built, Phase 5 audio mostly built (not Play Mode tested); Phase 3 vehicles not started**; Phase 2 design: [docs/PHASE2_SPEC.md](./docs/PHASE2_SPEC.md). Per-member tasks live in [plan_ivan.md](./plan_ivan.md), [plan_jc.md](./plan_jc.md), [plan_wesley.md](./plan_wesley.md), [plan_niki.md](./plan_niki.md) under "New River Loop". Task IDs are `R<phase>-<member><n>` (I Ivan, J JC, W Wesley, N Niki).

Where this plan conflicts with `docs/PRD.md`, `docs/MECHANICS_SPEC.md` or `docs/PROGRESSION_REDESIGN.md`, **this plan wins**. Those docs are updated in Phase 6.

Markers: **[agreed]** said by Ivan (it does not mean the owner of a task agreed to it). **[default]** proposed, change if wrong. **[open]** needs a decision. All numbers are untested starting values until the simulator confirms them.

## Who owns what now (2026-11-29)

**Ivan took over parts of Niki's plan without asking Niki first. On 29 Nov, afterwards, Niki agreed to use Ivan's versions** (Niki's answer, passed on by Ivan). No file of Niki's was deleted: the old HUD and shop prefabs and scripts stay in the project, switched off or unused. Niki's audio package was changed in place, including five overwritten clips (`AMB_RiverCalm`, `BGM_KalimasTheme`, `SFX_EquipClick`, `SFX_StationFineBuzzer`, `SFX_StationPass`; the originals are in git history). The split below is the agreed one.

| Area | Planned owner | What happened | In the game now | Owner now | Niki's agreement |
|---|---|---|---|---|---|
| In-game HUD, toasts, speech bubbles, quest line, station sheet (4B, 6A, 6B, 7A, R2-N1, R4-N1) | Niki | edited by Ivan (`75f4d42`, `4c02fbe`, `146e7e4`, `d5e4a09`, `2a74e45`, `52ca6df`), then replaced (`0a725d4`) | Ivan's `KaliHud`; `Canvas_HUD` switched off | Ivan | after the fact |
| Title, pause and end menus (7B) | Niki | built by Ivan (`0a725d4`) | `KaliHud.Menus` | Ivan | after the fact |
| HUD minimap | Niki | replaced (`923f32e`, `053a324`) | Ivan's `KaliMinimap` | Ivan | after the fact |
| Kopdes shop (Task 2, R2-N2) | Niki | edited by Ivan (`d5e4a09` to `663c72d`), then replaced (`9f702aa`) | Ivan's `KaliShop`; `Canvas_ShopBankSampah` switched off | Ivan | after the fact |
| Audio (Task 3, 6D, R5-N1) | Niki | moved to Ivan (`fb72f69`, `cfcccef`, `9f702aa`), built on Niki's package | Ivan, `Audio/` | Ivan | after the fact |
| SDG report, VFX, Sidang script, villager dialogue lines | Niki | still Niki's | `Canvas_SDGImpactReport`, 4 VFX prefabs | Niki | not affected |

- **Niki could not see the replacements.** Ivan's commits from `cfcccef` on, including the new HUD, are not on GitHub yet, and the new shop did not exist when Niki restyled the old HUD and shop on `niki-shop` (`574e9ea`, 29 Nov 16:19). The audio move note and the earlier shop edits were visible. That restyle is not merged and not shown in game; merging it conflicts in `UI/Scripts/KaliShopController.cs`.
- **Niki's delivered work (counts as their contribution):** HUD prefab, controller and fonts (`32a02d4`), HUD sprites, station dock, minimap and SDG report (`29eda76`, `d1f1914`, `cef1669`, `d8df205`), the 4 VFX prefabs and their events (`9e8f56b`, `cbb65c5`), first shop (`e547daf`), audio package and director (`8233d7b`, `b6db7ef`), the restyle on `niki-shop` (`574e9ea`).
- **Smaller edits in JC's and Wesley's folders** are listed in their plans.

**[agreed] Split from now on:**
- **Ivan:** in-game HUD, menus, minimap, Kopdes shop and audio.
- **Niki:** SDG report, VFX, Sidang script and villager dialogue lines.
- The `niki-shop` restyle (`574e9ea`) is not merged. Ask the owner before changing their screen.

## 1. Core loop

- **[agreed]** Gunung Sampah has **1,000,000 HP**. One floating bundle is **50 HP**, so the run holds **20,000 bundles**.
- **[agreed]** The mountain pours trash into the river. Pouring does **not** lower HP. HP drops **only when trash is picked up**.
- **[agreed]** Trash never disappears. What is not picked up stays, jams at Pintu Air and fills the river back upstream.
- **[agreed]** The river must look **very full**. A river that is too full overflows. Flooding is forgiving.
- **[agreed]** Every tool, including hooks and the excavator, takes trash **from the river**. Nothing touches the mountain. Gunung dredging is removed.
- **[default]** `mountain stock = HP / 50 - bundles in river` (picked-up bundles have already left HP). Pouring stops when the stock is 0.
- **[default]** **Win:** HP reaches 0. **Lose:** flood, health, or emergency flush.
- **[default]** Dumping cargo (`Q`) returns the bundles to the river and restores their HP. The river only takes what keeps the water below Sell-Lock; the rest goes back into the mountain stock, so a dump never floods.

## 2. River fill and water

| Setting | Starting value | Marker |
|---|---|---|
| River capacity (overflow) | 8,000 bundles | default |
| River at the start | 3,000 bundles | default |
| Base pour rate | 17 bundles/s below 3,000 in the river; at or above it 17 x 0.18 with the spoon rising to 17 x 0.5 with a 60-lift Serok or the excavator; slowing as HP drops | playtest |
| Top-up floor (keeps the river looking full) | 3,000 bundles while stock lasts | default |
| Spoon-only idle player floods at | about 22 minutes (was 5, then 9; too fast in playtest) | playtest |
| Target winning run | about 15 minutes | default |

- Water level follows fill **above the starting 3,000 bundles**: `waterY = fatal * clamp01((count - 3000) / 5000) + storm rise` (fatal 2.45 m), so a run starts at the normal water line. Built in Phase 1.
- Monsoon storms stay as built (3:00, 45 s, every 180 s). **[agreed]** The storm's temporary rise takes **1,100 bundles** of headroom (drains in about 20 s).
- **Biggest balance risk:** the player must reach a removal rate close to the pour rate (storage level 2) before the river fills. The simulator has to prove this first (R0-I1).

## 3. Tools: lift per click and source

**[agreed]** Lift matches the object (a bucket lifts far more than tongs). Tools come from the Kopdes shop, mystery quests, or easter eggs near the mountain. Numbers and sources are **[default]**.

| # | Tool | Role | Lift | Source |
|---|---|---|---|---|
| 1 | Sendok bengkok | Serok (trash) | 1 | start |
| 2 | Gayung | Serok | 3 | Kopdes |
| 5 | Ember 5L | Serok | 8 | easter egg |
| 6 | Gayung saringan bambu | Serok | 12 | Kopdes |
| 7 | Serokan waring 3m | Serok | 20 | Kopdes |
| 9 | Ember 20L | Serok | 30 | Kopdes |
| 12 | Serokan jumbo 4.5m | Serok | 60 | Kopdes |
| 14 | Jala lempar | Serok | 150 | Kopdes |
| 3 | Centong nasi | Capit (medical) | 1 | Kopdes |
| 4 | Garpu taman | Capit | 2 | Kopdes |
| 10 | Capitan ular | Capit | 4 | Kopdes |
| 8 | Ganco 1 mata | Ganco (biohazard) | 1 | Kopdes |
| 13 | Ganco ganda winch | Ganco | 5 | Kopdes |
| 16 | Blok magnet 50kg | Ganco | 12 | easter egg |
| 17 | Senapan panah tali | Ganco | 16 | Kopdes |
| 11 | Arit panjang | Garuk (jam) | 8 | Kopdes |
| 15 | Pompa siphon | Garuk | 25 | Kopdes |
| 18 | Pompa mesin 49cc | Garuk | 60 | Kopdes |
| 19 | Gergaji ganda | Garuk | 80 | easter egg |
| 20 | Skimmer hidrolik | Garuk | 200 | Kopdes |

- One slot per role and 50% trade-in stay.
- **[agreed]** The excavator sweeps **all classes** (trash, medical, biohazard). Tool roles still apply to hand tools.

## 4. Storage

**[agreed]** The tool sets how much one click grabs. Storage sets how much you hold before delivering.

`grab = min(tool lift, free storage, bundles in reach)`; then `carried += grab`, `HP -= grab * 50`. What does not fit stays in the river.

| Level | Storage | Capacity | Source [default] |
|---|---|---|---|
| 0 | hands | 40 | start |
| 1 | sack or cart (new) | 150 | Kopdes |
| 2 | sampan | 600 | Kopdes |
| 3 | excavator | 2,000 (scoop 300) | Kopdes |

- On foot you carry in hands or the sack (the sack replaces hands; they do not add up). Boat and excavator each have their own hold.
- All waste classes share capacity.
- The shop warns when a tool lifts more than you can carry.
- **[agreed]** Boat and excavator storage work **only while aboard**; the load stays in the vehicle.

## 5. Vehicles and delivery

- **[agreed]** The excavator does **not** move. It is boarded where it is parked, and must reach the river from there.
- **[default]** Unload by hand: `[E]` on a vehicle moves a load into your own storage.
- **[default]** The boat stays on water: dock, then carry.
- **[agreed, idea stage]** A pickup truck takes the excavator's load. `[E]` calls it; it drives up, loads, leaves; payment about 40 s later at about 70% of station price. Never crosses the bridge. One truck at a time.
- **[default]** Stations accept only their own class. During high water Gudang Pengepul stays open, so a full load can never trap the player.
- **[agreed]** **Drop boxes near the river:** one each for trash, medical and biohazard, near the middle of the map, about 8-10 m walk from the water. The main stations stay where they are. **[default]** Boxes pay station price. Wesley's B3 kiosk by Dermaga Tengah covers medical and biohazard on the east bank.

## 6. Money and hazards

- **[default]** Pay per bundle drops sharply: Normal Rp 200, Medical Rp 450, Biohazard Rp 700. Tool and upgrade prices are set by the simulator.
- **[default]** Mix stays 80 / 14 / 6. Medical prick chance applies **once per click**, not per bundle.
- **[open]** Trash Boom: counts as picking up (lowers HP)? Default yes.
- **[open]** Kampung bins: default lowers the pour rate by 20%.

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

## 9. Before building

- Wesley's kiosk, hills, jetties, trash readability and floor marks are merged. The hills, jetties, trees, fences and paths are not placed in the map yet.
- Decide the **[open]** items in section 6.

**Changes on 2026-11-29**
- **[agreed, after the fact]** Audio was moved from Niki to Ivan (`unity/Assets/_Project/Audio/`). Tasks R5-I1 to R5-I5 in [plan_ivan.md](./plan_ivan.md). See "Who owns what now".
- **[agreed]** Only 3 Warung Madura on the map; stilt houses are painted (7 wall and 5 roof colours). The floating warung lanterns are gone.
- **Shop and sound (2026-11-29, Niki agreed afterwards):** new Kopdes shop (`KaliShop`) replaces `Canvas_ShopBankSampah`; paper-style UI sounds, swimming, trash put-away and surface footsteps added.

- **Quests (playtest 2026-11-29):** harder goals, cash + trust prizes only (table in `docs/PRD.md`). Tools #10, #12, #13, #18, the sampan and the Trash Boom are bought at Kopdes. 20 drop points pay on petugas pickup after 15 s. Es Teh stays a paid purchase; trust tiers and combo are cancelled.

## 10. Phase 0 findings (2026-11-29)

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
