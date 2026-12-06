# KALI Master Plan: The Million-Piece River

Updated **6 December 2026**. Where this plan conflicts with `docs/PRD.md`, `docs/MECHANICS_SPEC.md`, `docs/PROGRESSION_REDESIGN.md` or the open items in `plan_<member>.md`, **this plan wins**. The previous version (ownership record, balance history, Phase 0 findings) is in [docs/plan_history_2026-11-30.md](./docs/plan_history_2026-11-30.md).

Markers: **[agreed]** said by Ivan (not a promise from the task's owner) · **[default]** proposed, change if wrong · **[open]** needs a decision.

## 1. Where the build stands

| Branch / PR | Holds | Compiles | Tests | Played |
|---|---|---|---|---|
| `feat/ivan-plan-finish` (6 Dec) | everything of `main` plus: `ShaftReachM = 0.30f` & `Icon_Item_6.png` (`f6fd0ed`); 60 FPS cap, 6 s unstuck, `KaliRiverBanks`-synced boat boundaries, tutorial toggle & `Canvas_StartMenu` Save v2 parity (`416e9fe`); `PullFromRiver`/`Walk` crew clips, `SK_PlayerTPP` victory cutscene, 5 organic bundles, `SpillBarrierFloat_1/2`, `PumpGenerator_PosMedis`, `Canvas_StartMenu` root & `item_31` move (`5433e75`); `river_loop_sim.py` `PENGEPUL_FLAT = 100` (`d51febf`); EditMode QA (`0d986b2`); `EnvServicePointMarks.Snap` & `Main.unity` re-bake (`0a378ad`: `buildings=42`, `jetties=2`, `bins=16`, `boats=2`, `npcs=26`, `rearTrees=161`, `backdrop=69`, `boundaries=4`) | yes | **53/53 core verification suites passed (5,606 Assert calls)** headless on `Unity 2022.3.46f1` (`KaliCoreQaTests.RunMainSceneCoreVerification`, 0 compiler warnings/errors, 0 failures) | scripted + EditMode QA; **no person has played a full run yet** |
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
- Settings (sensitivity, volume, music, `TargetFrameRate = 60` via `KaliSettings.ApplyFrameRateCap()`, `"Tampilkan Tutorial Lagi"` via `KaliTutorial.ShowAgain()`), 9 achievements, skippable 5-step tutorial, Pause `"Saya terjebak"` (unlocks after `6.0s` stuck within `0.25m` while holding movement via `KaliPlayerController.TryUnstuck()`), dotted path with distance, quest pin, key-hint strip.
- Villagers can be hit (they stagger and complain), go home at night, and do not walk through buildings.
- **Saving (#19, save v2 by Wesley):** one autosave slot (every 30 s, on pause, on leaving to the title); `Lanjutkan` on the title; `[N]` twice for a new game. Save v2 also keeps the clock, the player's position and view, a boat or excavator ride, and where the excavator is parked. Version 1 saves are not loaded. A quest in progress starts again after Continue (on purpose).
- **Trash (#24):** bundles flow around piers, dermaga pontoons, moored boats and guide posts, and jam against anything that blocks the whole width. The scan is repeated when the water moves 0.25 m (PR 26, open).
- **Regu Warga crew (#34, wired `5433e75`):** the hired crew is visible. 2, 4 or 6 villagers (levels 1, 2, 3) stand on the river banks near Pintu Air, bend toward the water (`PullFromRiver` forward playback and `Walk` wired in `KaliAmbientNpc.cs`, `KaliNpcBuilder.cs`, `KaliCrewWorkers.cs`), and a bundle from the river flies into their hands each time the crew takes bundles. They idle when the crew is stopped (trust or upkeep), walk inland and hide in a storm, and are hidden on the title and ending screens. Rates and money are unchanged. They are runtime copies of a baked villager (no scene re-bake). The HUD line shows the rate, for example `Regu Lv 2: aktif (3/dtk)`.
- **Demo key (#25):** pressing `U` while playing gives Rp 1,000,000. It counts as earnings and moves the Kopdes milestones. **Resolved (6 Dec):** keep `U` enabled for the Sidang demo.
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
| X7 | Drawbridge: the two leaves of Jembatan Utama lift to 75 degrees for an excavator within 14 m along the river and close beyond 17 m (being tuned to 20 m / 24 m with 2 s swing and unbatched leaf flags in `feat/playtest-physics-fixes`). Built and merged. **Measured on the real scene 6 Dec (PR 26):** hinges at ±7.2 m, each leaf 7.23 m long and 4.45 m wide, hinge gap 0.20 m on both sides, both leaves lift upward and the tip is 6.97 m above the deck at 75 degrees. A restart from the pause menu used to leave it open; fixed in PR 26. No villager route reaches a leaf. **Model points for Wesley:** the leaves clip the river pier posts and caps (closed up to 15 cm, open up to 20 cm), the fixed rope rails (2 cm closed, 15 cm open), and the two inner rope-rail ends overlap by 3 cm at the centre. The numbers are printed by `VerifyDrawbridgeGeometry` as `DRAWBRIDGE NOTE` lines | Wesley (model review), Ivan (code) |

Status 6 Dec: X1 and X2 built and fixed, scripted check passes, not driven by a person. X3 done (#18). X4 ramp and pad exist from earlier, nothing new reported, needs a check with the driving excavator. X5 not on `main`. X6 not finished (play by two people). X7 code and geometry check done, model points open.

Order of what is left: a person drives it (X1, X2, X6), then the X7 model points and X4, then X5.

## New assignments (1 December 2026)

The 1 Dec task list (points: S = 1, M = 2, L = 3, everyone 13) with its **status on 6 Dec**. The status comes from `main`, the open pull requests and each member's own plan notes; "not reported" means nothing in the repository says it was done, so the owner should say.

### Ivan

| ID | Task | Status 6 Dec | What is left |
|---|---|---|---|
| I1 | Compile, test, merge, push | **Done 1 Dec** | none |
| I2 | Excavator driving and scooping (X1, X2) | Built and fixed (#21); scripted check passes | drive it by hand, fix what breaks, finish X6 |
| I3 | Balance | **Simulator synced (`d51febf`)**: `docs/playtest/river_loop_sim.py` updated to `PENGEPUL_FLAT = 100` in `pay_built`; all 8 targets PASS across 20 seeds (`Careful` 100% win, median `1951s`; `Optimizer` 100% win, median `1948s`; `Newcomer` 100% win, median `4067s`; `Dumper` 100% win, median `4581s`; `Idle` 0% win, flood median `1408s`; `Careless` 0% win, flood median `4725s`) | tune from a real human playtest |
| I4 | Docs match the rules | **Done 6 Dec** (`feat/ivan-plan-finish`): synced `plan.md`, `docs/PRD.md`, `docs/DESIGN.md`, `AGENTS.md`, `docs/ARCHITECTURE.md` (5 quests, Pengepul flat Rp 100, 60 FPS cap, 6s unstuck, bank-synced boat, tutorial toggle, StartMenu Save v2, `53/53` QA) | none |
| I5 | Frame rate on the demo laptop, Unity version decision | `KaliSettings.TargetFrameRate = 60` (`ApplyFrameRateCap()`) implemented (`416e9fe`); 8,000-bundle laptop test not reported yet | measure 8,000 bundles on the laptop; decide the Unity version |
| I6 | Report: core systems and balance | **Done 6 Dec**: [docs/report/IVAN_CORE_AND_BALANCE.md](./docs/report/IVAN_CORE_AND_BALANCE.md) | none |
| I7 | Play check: money, materials, crew, boat, flood | not done by a person | play it (the `U` key gives money for this) |
| I8 | Drawbridge in the game | Code, tests and geometry check done, restart bug fixed (PR 26, merged) | lift it with the excavator in a real play |

Done since 1 Dec: save system (#19), guide path (#20), excavator fixes (#21), re-bake with JC's 8 brands (#22), trash around obstacles (#24), demo key `U` (#25).
Done on `feat/ivan-plan-finish` (`f6fd0ed`, `416e9fe`, `5433e75`, `d51febf`, `0d986b2`, `0a378ad`): `ShaftReachM = 0.30f` & `Icon_Item_6.png`; 60 FPS cap, 6 s unstuck (`"Saya terjebak"`), `KaliRiverBanks`-synced boat boundaries, `"Tampilkan Tutorial Lagi"` toggle, `Canvas_StartMenu` Save v2 parity; `PullFromRiver`/`Walk` crew clips, `SK_PlayerTPP` victory cutscene, 5 organic bundles in `NormalTrashNames`, `SpillBarrierFloat_1/2` & `PumpGenerator_PosMedis`, `Canvas_StartMenu` root placement, `item_31` move (`y: 500 -> 564`); `river_loop_sim.py` `PENGEPUL_FLAT = 100`; EditMode QA (`53/53`, `5,606` asserts); `EnvServicePointMarks.Snap(hideMissing: false)` & clean `Main.unity` re-bake.
Decisions for Ivan (**All 6 resolved 6 Dec**): (1) **No** — stations do not buy from a parked excavator within 20 m; (2) **Yes** — `"Saya terjebak"` button unlocks only after `>= 6 s` stuck while holding movement (`416e9fe`); (3) **Yes** — `"Tampilkan Tutorial Lagi"` button (`416e9fe`); (4) **60 FPS** cap (`KaliSettings.TargetFrameRate = 60`, `416e9fe`); (5) **Keep** `U` demo key; (6) **Keep** Trash Boom counting toward pickups (built as yes).

### JC

| ID | Task | Status 6 Dec | What is left |
|---|---|---|---|
| J1 | Excavator arm and movement clips (X3) | **Done** (#18) | none |
| J2 | Tool use clips by family | **Done** (#28): cast net, rope bucket and magnet, grabber, pump and skimmer | check them in a real play |
| J3 | Pick-up and put-away clips | **Done** (#28): pick-up, unload at a station or drop box, `Q` dump | check them in a real play |
| J4 | Quests: material rewards, waypoints for Belajar and Gotong | **Done** (#29, merged 6 Dec): material prizes (190 Logam over five quests since PR 27) and waypoints for Belajar and Gotong | play it once; the Evakuasi prizes in it go with PR 27 |
| J5 | Branded bundles into the river, missing `.meta` files | **Done** (#17; the re-bake #22 put them in the scene: 8 brands, 178 to 219 each of 3,005 bundles) | none |
| J6 | Report: props, rigging, lighting | **Done** (`docs/report/JC_PROPS_RIGGING_LIGHTING.md`) | written (PR #39+) |
| J7 | Play check: quests, tools, villager skin with clothing tints | **Automated playcheck done (`docs/playtest/J7_PLAYCHECK_2026-12-06.md`); human full run pending** | verify in a full human run |
| J8 | **New 6 Dec:** `PullFromRiver` clip for the Regu Warga workers (in `SK_VillagerNPC.fbx`) | **Wired (`5433e75`)**: `KaliAmbientNpc.cs`, `KaliNpcBuilder.cs`, `KaliCrewWorkers.cs` wire `PullFromRiver` (`pullFromRiverClip`, forward playback) and `Walk` (`walkClip`) onto crew workers | verify in a real play |

Also done by JC since 1 Dec: modelled hands, elbow-jointed arms and spear thrust (#15), HUD kit in the KALI logo style (#16).
Heads-up: Evakuasi is removed (Ivan's decision, JC agreed), so J4 no longer needs to "play Evakuasi to the end".

### Wesley

| ID | Task | Status 6 Dec | What is left |
|---|---|---|---|
| W1 | Excavator landing, ramp and collision (X4) | ramp and pad exist from earlier; nothing new reported | check with the driving excavator that banks and jetties do not snag it |
| W2 | Drop-box officers at Utara Timur walk over the water | **Fixed in `KaliDropBoxManager.ResolveWalkDirection` (walk stays on dry bank)** | verify in Play Mode |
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

1. **Done 6 Dec (`feat/ivan-plan-finish`):** `Icon_Item_6.png` committed (`f6fd0ed`), `Main.unity` re-baked cleanly (`0a378ad`), `KALI > QA > Run Core Verification` passed **53/53 (5,606 asserts)**, `river_loop_sim.py` synced to `PENGEPUL_FLAT = 100` (`d51febf`), 60 FPS cap / 6 s unstuck / tutorial toggle / StartMenu Save v2 implemented (`416e9fe`), and `I4`/`I6` completed. **Next:** sort out why the trash is not drawn on the friend's laptop (see section 1), merge/push when ready, and have everyone pull `main`.
2. **Everyone plays once** (**I7, J7, W9, N8**): this is the biggest gap, because nobody has played a full run. Drive the excavator, lift the drawbridge, go through a storm and a flood, buy tools, try Continue.
3. **Fix what the plays show:** Wesley's bridge overlaps and jetty colliders (X7, W9), the excavator landing (W1, X4), Niki's excavator prompts and effects (N1, X5), layout checks (N4, N5), and tune balance from real play (I3).
4. **Frame rate:** measure 8,000 bundles on the demo laptop and decide the Unity version (I5); all 6 design decisions are resolved.
5. **Writing:** remaining report sections (**J6** done; **W8, N7** open; **I6** done in `docs/report/IVAN_CORE_AND_BALANCE.md`), the new Sidang script (N3), then a Sidang rehearsal. No dates are in this plan: Ivan sets them.

Every task ends with: compiles, **KALI > QA > Run Core Verification** passes, played once, committed by its owner. Push to `main` only with Ivan's OK; pull before editing, and after pushes (the asset-tracker job adds a commit).

## 5. Known gaps and decisions

| Item | State |
|---|---|
| Balance | **Synced 6 Dec (`d51febf`).** `docs/playtest/river_loop_sim.py` (`--preset built`, `PENGEPUL_FLAT = 100`) passes all 8 targets over 20 seeds: Careful 100% win (median `1951s`), Optimizer 100% win (median `1948s`), Newcomer 100% win (median `4067s`), Dumper 100% win (median `4581s`, `#9` bought 0%), Idle 0% win (flood median `1408s`), Careless 0% win (flood median `4725s`). It models rules only, so a real playtest decides. |
| Pompa Skimmer | **Checked in sim (`d51febf`).** Trash Boom (`boom`, live C# price `Rp 499,000`, sim constant `75,000`) yields `Rp 1,500 / 5s` (`Rp 300/s`); seed 0 Optimizer buying `boom` after `crew1` reaches `boom` at `368.2s` -> Win `1953.0s`, end `Rp 8,521,396`. |
| New shop icon | **Resolved (`f6fd0ed`, `0a378ad`).** `Icon_Item_6.png` + `.meta` (GUID `41d38ce4f356a440d8d9e82025efe722`) committed in `HudArt/Tools/` and `Main.unity` re-baked. |
| Evakuasi (rescue kids) | **Removed 6 Dec** (PR 27 merged; `Main.unity` re-baked cleanly in `0a378ad`). |
| Trash width | **Fixed (`416e9fe`).** Real water edges are measured per 2 m slice (`KaliRiverBanks`: 18.8 to 24.5 m wide vs 16.4 to 21.5 m old band, 0 fallback slices). `KaliPlayerController.cs` now syncs boat navigation boundaries (`RiverNavEdges`, `IsPointInBoatChannel`, `ChannelPointNear`, `TryToggleBoat`, `ResolvePermittedMoveInBoat`, `StepMovement`) with `KaliRiverBanks`. |
| Flood and obstacles | Obstacles and banks are measured again when the water moves 0.25 m (PR 26 and PR 31, merged). Not seen in a real flood yet. |
| Colliders missing for the trash | Kampung jetty posts (`PF_Env_JettyKayu`) and `PF_Env_KampungDressing`: the trash passes through them. Wesley adds colliders. |
| Demo key `U` | **Resolved (6 Dec):** Keep `U` enabled (gives Rp 1,000,000 while playing, #25). |
| HUD intro (tutorial) | **Resolved (`416e9fe`, `ab3a6e7`).** 5-step HUD tutorial (`KaliTutorial.cs`) fixed so `KaliHud.Build()` no longer deletes `kali_tutorial_done` on startup, and players can replay it anytime via `"Tampilkan Tutorial Lagi"` in Settings (`KaliTutorial.ShowAgain()`, `KaliHud.Menus.cs`, `KaliStartMenuController.cs`), and `Pak RT` diegetic spawn nudge (`KaliNpcInteractable.PakRtSpawnGreeting`) is wired and verified. **Still open (Wesley / playtest):** Wesley's `plan_wesley.md` `Step 4E` / `W1`, `W3–W9` remain pending verification. |
| Unity licence | A headless run needs Unity Hub signed in; a signed-out Hub stops it with "No valid Unity Editor license". |
| Voices | **Paused.** The Mac voice and the TTSMaker Javanese voices were rejected. |
| Saving | **In `main` (#19), extended by Wesley (save v2), and wired to `Canvas_StartMenu` (`416e9fe`, `5433e75`).** One autosave slot (every 30 s, on pause, on menu and on quit), `Lanjutkan` on the title screen, `[N]` twice for a new game, an ending deletes the save. Save v2 also keeps the clock, the position and view, a boat or excavator ride, and the excavator pose; a quest in progress restarts (on purpose); version 1 saves are not loaded. `Canvas_StartMenu.prefab` is placed in `Main.unity` (`NikiRootPrefabs`) and `KaliStartMenuController.cs` now has full Save v2 parity (`"Lanjutkan  [Enter]"` / `"Mulai  [Enter]"`, `"Tersimpan <savedAt>"`, cloned `Btn_NewGame` `"Permainan baru  [N]"` with 3 s 2-press confirm & `[N]` hotkey, 4-vs-5 button layout, plus `"Tampilkan Tutorial Lagi"` in Settings). Edits JC's `KaliQuestManager`: tell JC. |
| Trash Boom | **Resolved (6 Dec):** Keep counting toward pickups (built as yes). |
| Not planned now | Truck service, kampung projects, map rebalancing, driving the boat onto land |
