# KALI Master Plan: The Million-Piece River

Updated **1 December 2026**. Where this plan conflicts with `docs/PRD.md`, `docs/MECHANICS_SPEC.md`, `docs/PROGRESSION_REDESIGN.md` or the open items in `plan_<member>.md`, **this plan wins**. The previous version (ownership record, balance history, Phase 0 findings) is in [docs/plan_history_2026-11-30.md](./docs/plan_history_2026-11-30.md).

Markers: **[agreed]** said by Ivan (not a promise from the task's owner) · **[default]** proposed, change if wrong · **[open]** needs a decision.

## 1. Where the build stands

| Branch | Holds | Compiles | Tests | Played |
|---|---|---|---|---|
| `main` (also on GitHub, `677ae9f`, 1 Dec) | 30 Nov playtest fixes, Wesley's items, JC's pull requests, higher excavator cab and key hints, recycled materials, Regu Warga crew, excavator driving, drawbridge, corrected balance simulator, re-baked `Main.unity` | yes, no errors | 59/59 groups, official check passes | **not yet** by a person; a script run before these merges passed 50 checks and failed 2 |

The feature branches (`fix/excavator-view-hints`, `feature/materials-regu`, `feature/excavator-drive`, `feature/drawbridge`, `feature/balance-retune`, `bake/main-scene-2026-12-01`) are all inside `main` now and can be deleted.

**What is still unchecked in the game:** driving the excavator, the drawbridge lifting and its collision at the 0.2 m gap, villagers standing on a leaf when it lifts, and how materials and crew feel. Tests prove the rules, not the feel.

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

- Pay per bundle: normal Rp 200, medical Rp 450, B3 Rp 700. Gudang Pengepul takes everything for less. Eight drop boxes pay 70%.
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

### Quests (JC; cash and trust, once each)

| Quest | Goal | Prize (Rp) |
|---|---|---|
| Belajar Memilah | 5 clean bundles at each of the 3 stations | 10,000 |
| Jarum di Tangga Cuci | 12 medical to Pos Medis in 150 s | 35,000 |
| Kail Nyangkut | 40 bundles at Dermaga 2 in 30 s | 30,000 |
| Bola Hanyut | catch 3 balls | 25,000 |
| Gotong Royong | 120 correct before the next storm | 80,000 |
| Evakuasi (storm) | 3 children, 3 s beside each, 45 s | 20,000 |

### Also in the game

- Warung: seller inside behind the counter, closed during floods; `E` Es Teh (Rp 5,000, +30 HP), `R` Extra Joss (Rp 4,000, stamina 150 for 3 minutes).
- Settings (sensitivity, volume, music), 9 achievements, skippable 5-step tutorial, dotted path with distance, quest pin, key-hint strip.
- Villagers can be hit (they stagger and complain), go home at night, and do not walk through buildings.

## 3. Must have: the amphibious excavator works

**[agreed 1 Dec] The excavator must work.** Built on `main` (1 Dec): `E` boards, W/S drive and A/D turn on land and on the river, the cab is higher, and a swing scoops from the bucket's reach. It compiles and its rules pass the tests, but **nobody has driven it yet**. Unconfirmed assumptions: the nose of the model is +Z, the start position has room, and the height probe may climb onto a deck or roof.

**[agreed 1 Dec]** It drives on land and on the river. This replaces the 29 Nov rule that it never moves. "Works" means all of the following.

| ID | Done when | Owner |
|---|---|---|
| X1 | `E` boards and leaves; it drives on land and on the river (floats when deep), cannot cross houses, bridge piers or the map edge, and never traps the player | Ivan |
| X2 | A swing scoops from the bucket's reach with the excavator's own catch size; the 3,000 hold fills, `E` unloads it; scooping is clearly faster than by hand | Ivan |
| X3 | Arm idle and dig clips from the IK rig; tracks or paddles move while driving | JC |
| X4 | Landing and ramp it can drive down; collision shapes on banks and jetties that do not snag it | Wesley |
| X5 | Boarding and driving prompts, splash and wake particles, engine sound hooked up (`SFX_ExcavatorEngine` exists) | Niki |
| X6 | Restart, storm, pause and game end handled; tests added; played by two people | Ivan + any teammate |
| X7 | Drawbridge: the two leaves of Jembatan Utama lift to 75 degrees for an excavator within 14 m along the river and close beyond 17 m. Built and merged; the file imports with both hinges right (±7.2 m) and the leaves swing up. **Open points for Wesley:** loose rope rails when open, the river pier posts overlapping the leaves' edges, the 0.2 m gap at each hinge | Wesley (model review), Ivan (code) |

Order: X4 and X1 first (placeholder arm), then X2, then X3 and X5, then X6.

## New assignments (1 December 2026)

Assigned by Ivan; **[open]** until each member confirms. Points: S = 1, M = 2, L = 3. Everyone carries **13**. Report sections and one Play Mode round are included for everyone.

### Ivan (13)

| ID | Task | Size |
|---|---|---|
| I1 | **Done 1 Dec:** compiled, tested (59/59, official check), merged into `main` and pushed | S |
| I2 | Excavator driving and scooping (X1, X2): built; drive it, fix what breaks, finish X6 | L |
| I3 | Balance: the simulator now matches the game (careful run about 32 min, new player wins); confirm by playing and tune from what you see | M |
| I4 | **Done 2 Dec:** `PRD.md`, `MECHANICS_SPEC.md`, `ARCHITECTURE.md`, `AGENTS.md` match section 2 (prices, materials, crew, storms every 300 s, quest prizes, drawbridge and excavator name contracts) | M |
| I5 | Frame rate on the demo laptop (8,000 bundles, 60 FPS) and the Unity version decision | S |
| I6 | Report: core systems and balance | M |
| I7 | Play check: money, materials, crew, boat, flood | S |
| I8 | Drawbridge in the game: lift, close, the hinge gap, the collision with the leaves, villagers on a leaf (X7 code) | S |

### JC (13)

| ID | Task | Size |
|---|---|---|
| J1 | Excavator arm and movement clips (X3) | M |
| J2 | Tool use clips by family (scoop, thrown net, tongs, pump, hooks); today two swings serve 20 tools | L |
| J3 | Pick-up and put-away clips (station, drop box, `Q` dump) | M |
| J4 | Quests: material rewards **[default]**, mostly Logam; a waypoint for Belajar and Gotong; play Evakuasi to the end | M |
| J5 | Put the branded bundles into the river; commit the missing `.meta` files for bundles and `Branding/` | S |
| J6 | Report: props, rigging, lighting | M |
| J7 | Play check: quests, tools, villager skin with clothing tints | S |

### Wesley (13)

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

### Niki (13)

| ID | Task | Size |
|---|---|---|
| N1 | Excavator prompts, splash and wake effects, engine sound (X5) | M |
| N2 | SDG report leftovers: word wrap, `Row_6` overlap, old copy, "Misi Warga" | M |
| N3 | Sidang script for the 3-minute demo, matching the new rules | M |
| N4 | Screen layout at 16:9 and 16:10: tutorial, key hints, materials line, crew card, help sheet, flood panel | M |
| N5 | Logo on the welcome screen; shadow frame-rate check | S |
| N6 | On-screen text for the B3 Geiger tick and flood siren | S |
| N7 | Report: VFX, UI and narrative | M |
| N8 | Play check: a first-time player run; note every confusing moment | S |

## 4. Order of work

1. **I1** is done. Everyone pulls `main`, lets Unity re-import, and plays once before building on it.
2. Excavator: **W1, I2, I8** → **J1, N1** → X6.
3. Balance (**I3, J4**) from what the first plays show.
4. Art and layout (**J2, J3, W3, W4, N4**) in parallel.
5. Play checks (**I7, J7, W9, N8**) → fixes → report sections → Sidang rehearsal.

Every task ends with: compiles, **KALI > QA > Run Core Verification** passes, played once, committed by its owner. Push to `main` only with Ivan's OK; pull before editing, and after pushes (the asset-tracker job adds a commit).

## 5. Known gaps and decisions

| Item | State |
|---|---|
| Balance | **Corrected 1 Dec.** The simulator's "built" preset was stale (20,000 bundles). The game already has 50,000 bundles, pour 30/s and a 120 lift cap; with those values the simulator passes every target: careful players win in about 32 minutes, a slow new player wins, material waits stay under 3 minutes. It models rules only, so a real playtest decides. |
| Pompa Skimmer | **[open]** The old "3% of the mountain left" figure came from the stale preset; re-check it in the simulator before relying on it. |
| New shop icon | Done: `Main.unity` was re-baked headless (commit `677ae9f`) and the shop test passes. Re-bake again after anyone changes the map or shop icons. |
| Evakuasi (rescue kids) | **2 Dec, not played:** players did not understand it. It only starts at a storm and needs standing within 3 m of each child for 3 s. Children now call out within 10 m and count down (`fbad98a`). JC owns the quest files: tell JC. Still **[open]:** a marker or arrow on the child. |
| HUD intro (tutorial) | It shows once and is then saved as done (`kali_tutorial_done`). A tester who finished or skipped it, or an earlier test run, hides it for good on that machine. Delete that setting to see it again. |
| Unity licence | A headless run needs Unity Hub signed in; a signed-out Hub stops it with "No valid Unity Editor license". |
| Voices | **Paused.** The Mac voice and the TTSMaker Javanese voices were rejected. |
| Saving | **Written 4 Dec on `feature/save-system`; compiled and tested 5 Dec, not played by hand.** One autosave slot (every 30 s, on pause, on menu and on quit), `Lanjutkan` on the title screen, `[N]` twice for a new game, an ending deletes the save. Positions and a running quest are not saved. `Lanjutkan` is on the `KaliHud` title; Niki's `Canvas_StartMenu` (not in `Main.unity`) does not have it. Edits JC's `KaliQuestManager`: tell JC. |
| Trash Boom | **[open]** Counts as picking up (built as yes). |
| Not planned now | Truck service, kampung projects, map rebalancing, driving the boat onto land |
