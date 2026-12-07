# AI Implementation Plan: Ivan (Coordinator & Core Lead)

> **Instructions for AI**: You are the dedicated AI coding assistant for **Stevanus Ivan Santoso (Ivan)**, Coordinator and Lead Core Architect of **KALI: Indonesian River Sweeper**. Focus strictly on C# gameplay systems, physics math, level data, integration hooks, browser prototypes, and academic ALP deliverables. Do not edit Blender models/lighting (`JC`), environment/shaders (`Wesley`), or VFX/UI (`Niki`) inside their folders. Audio, the HUD, menus, minimap and shop are Ivan's: taken over without asking, then agreed by Niki on 29 Nov. Read "Taken over from teammates" below before touching any of it. Since 30 Nov the HUD layout and the welcome screen are Niki's.

---

## Update 6 December 2026: read this first

The build state, the open pull requests and the test results are in [plan.md](./plan.md) section 1; where this file conflicts with `plan.md`, `plan.md` wins. Below is Ivan's status as of 6 December, copied from `plan.md`. "not reported" means nothing in the repository says it was done, so the owner should say.

**Pull `main`, let Unity re-import, and play once before you build on it.**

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

<details>
<summary>Update 1 December 2026 (old, kept for reference)</summary>

`main` on GitHub is at `677ae9f` and holds everything built so far (materials, Regu Warga crew, excavator driving, drawbridge, re-baked `Main.unity`). It compiles and passes 59/59 test groups, but **nobody has played it yet**. **Pull `main`, let Unity re-import, and play once before you build on it.** The master plan [plan.md](./plan.md) wins over anything older below; the tasks here are copied from it (everyone carries 13 points, **[open]** until you confirm).

**Done:** I1 (compiled, tested, merged, pushed). **Built, not driven:** excavator (X1, X2), drawbridge (X7). The balance simulator now matches the game (careful run about 32 minutes, a slow new player wins), so I3 is a play-and-tune task.

**Housekeeping:** the six feature branches are inside `main` and can be deleted; a headless Unity run needs Unity Hub signed in; re-bake `Main.unity` after any map or shop-icon change (the last bake is commit `677ae9f`). Docs to bring in line (I4): `PRD.md`, `MECHANICS_SPEC.md`, `ARCHITECTURE.md`, `AGENTS.md`.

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

</details>


---

## 1. Identity & Scope Boundaries

- **Owner**: Stevanus Ivan Santoso (Ivan)
- **Student ID**: `0706012410029` | **Email**: `ssantoso04@student.ciputra.ac.id` | **GitHub**: [@Gee123a](https://github.com/Gee123a)
- **Track**: Coordinator, Core C# Systems, Buoyancy/Flow Physics, Level Data & Integration
- **Unity Version Alignment**: Current workspace operates on Unity `2022.3.46f1 LTS`. To address `CVE-2025-59489` security vulnerabilities, team will coordinate either upgrading to patched Unity `2022.3.67f2` or migrating to patched Unity 6 (`6000.0.58f2+` / `6000.3.29f1 LTS`) prior to final build packaging.
- **Git Contributor Hygiene**: Local personal git author commits only. Zero AI bot author attribution, zero `Co-Authored-By` trailers.
- **Primary Deliverables**:
  1. Core state machine (`RiverGameManager.cs`, throttled ~10 Hz `NotifyState()`), linear `waterLevelY = f(trashInRiver)`, Overflow/Sell-Lock/`Q` high-ground dump, 3-class waste hazards (`Normal`, `Medical` prick, `Biohazard` DoT), swim stamina & drowning (`swimStamina`, `IsSwimming`, `IsDrowning`), 3 dedicated stations (`Bank Sampah`, `Pos Medis B3`, `Karantina Biohazard`) + fines vs `Gudang Pengepul`, Monsoon countdown, 20-tool Kopdes milestones & `BuyTool(int)` (`ToolCatalog.cs`), 5 endings (`TrueSdgVictory`, `PartialSurvival`, `CompromisedOceanFlush`, `FloodFail`, `HealthFail`).
  2. River math, `+Z` buoyancy & downstream `Pintu Air` barrier pileup (`RiverFlowBuoyancy.cs`, `RiverTrashItem.cs`, `RiverTrashSpawner.cs`).
  3. First-person walk/sprint/surface-swim/boat controller with dynamic boat Y tracking, surface-only swimming + bank/dock climb-out, camera-aimed nearest-target scoop (`SafeClosestPoint` for non-convex `MeshCollider`), bottom-anchored `Gunung Sampah` scaling, dual Input System + Legacy fallback, `1/2/3/E` station discard, `Q` dump, `Scroll/[ ]` tool switch (`KaliPlayerController.cs`), and `[H]` field guide + live toast (`KaliFieldGuideOverlay.cs`).
  4. 53-node purpose-built level data (`kali-river-map.json`) & 1-click spawner with split West/East banks, elevated `Jembatan Utama`, 3 waste stations + `Gudang Pengepul`, `Koperasi Desa (Kopdes)`, Dermaga-only river ports, `RiverTrashSpawner`, and `PF_Trash_MedicalBag`/`SyringeBox` (`MapJsonImporter.cs`).
  5. Browser 3D prototype (`tools/play-3d.html`) implementing the complete finalized loop in Safari without Unity installed.
  6. Prefab wire-up when JC, Wesley, and Niki push their `.fbx` / `.prefab` / `.shadergraph` assets + Final ALP Report.

### Allowed Files & Directories (READ & WRITE)
- `AGENTS.md`, `CLAUDE.md`, `README.md`, `docs/**`
- `unity/Assets/_Project/Scripts/**` (`Core/`, `Player/`, `Editor/`)
- `unity/Assets/_Project/Data/kali-river-map.json`
- `unity/Assets/_Project/Scenes/**` *(Integration assembly)*
- `unity/Assets/_Project/Audio/**` *(taken over from Niki on 2026-11-29)*
- `tools/**` (`play-3d.html`, `map-editor.html`) *(whole `tools/` folder is gitignored: `play-3d.html` and `map-editor.html` are local-only, not tracked in git)*

### Strictly Forbidden (DO NOT MODIFY ARTISTS' FOLDERS)
- `unity/Assets/_Project/Props/**`, `Rigging/**`, `Lighting/**` *(Owned by JC)*
- `unity/Assets/_Project/Environment/**`, `Shaders/**` *(Owned by Wesley)*
- `unity/Assets/_Project/VFX/**`, `UI/**` *(Owned by Niki)*

### Context Files to Read
1. `AGENTS.md`
2. `docs/ARCHITECTURE.md` (Coordinate contracts, C# hooks, prefab paths)
3. `docs/PRD.md` (20 Kopdes milestone tools `BuyTool`, surface swimming/stamina/drowning, 3-class waste & 3 stations vs Pengepul, linear flood/Sell-Lock, 5 endings)
4. `docs/KALI_Asset_Master_Tracker.tsv`

---

## Fix plan (2026-11-30)

**Approach:** finish every Ivan fix that needs no new decision; Haiku workers in separate copies, one person (coordinator) driving Unity.
**Not in scope:** slot 4, excavator, moving stations, tool animations (waiting on decisions or JC).

1. [x] Verify today's changes (official check, independent review) and commit.
2. [x] Apply the patches in order: `balance_45min`, `boat_unload`, `friction_bags_needles`, `hold_to_scoop`, `physics_bunnyhop`, `safe_cuts`; compile and test.
3. [x] Worker A: stop villagers hovering; snap Bu Siti's washers to `Washer_Spot_1/2`.
4. [x] Worker B: villagers speak Niki's dialogue CSV.
5. [x] Worker C: `AGENTS.md` and `CLAUDE.md` show the 30 Nov assignments.
6. [x] Integrate, re-bake, run all suites and the official check, independent review.
7. [ ] Play Mode checks by Ivan (pushed 30 Nov on Ivan's OK, before these checks).

**Result (30 Nov):** all patches applied, scene re-baked, 55/55 test groups and the official check pass. Pushed, not played yet.
- Villagers hovered because the Bare and Sarung bodies carried a humanoid avatar that folds the knees on the plain bone clips. The builder now removes it; checked in editor renders.
- Review fixes: a box deposit no longer resets the biohazard clock, pause forgets a held scoop, free cam forgets the pontoon, finished quest lines play once, the death text shows the real Capitan Ular price, two old test numbers updated.

**Left open from the reviews**
- [ ] Play Mode: board at a dock with a pier close by (the boat's wider collision shape is not overlap-checked).
- [ ] Villagers who give quests say only quest lines while the quest is offered or running. Keep, or mix with the water and trust lines?
- [ ] "Air surut" message can appear for a boat that left the channel without a flood.
- [ ] `docs/PRD.md` and `docs/MECHANICS_SPEC.md` still show old tool prices and the 10 HP prick (update with the Play Mode timing).

## New assignments (2026-11-30): what is on Ivan

- [x] **Before JC starts on quests:** `balance_45min` pushed on 30 Nov (it changes `KaliQuestCatalog.cs`, `KaliQuestManager.cs` and the quest tests).
- [ ] Hand the quest files to JC (list in `plan_jc.md`); stop editing them without telling JC. The quest line in `KaliHud` stays Ivan's.
- [ ] Agree with Niki which shadows are wanted; check the frame rate after the change.
  - 30 Nov: merged Niki's change. Rough Edit Mode timing on Ivan's Mac (1920x1080, forced GPU wait), before to after: village view 18.1 to 21.8 ms, river view 31.9 to 32.6 ms. Still to check in Play Mode against 60 FPS.
- [ ] Niki's `Canvas_StartMenu`: place it from `MapJsonImporter`, check start (button and Enter), the `H` guide and returning to the title.
- [ ] After Wesley's house remodel: re-bake, check minimap, villagers on house stairs, footstep sounds and drop box clearances.
  - 30 Nov: re-baked (42/42 test groups pass); fixed grey blocks the village band and lane items spawned in the map corner. The Play Mode checks above are still open.

## Taken over from teammates (2026-11-29): settle these first

The folder rules above were broken between 26 and 29 Nov. Details and options: [plan.md](./plan.md) "Who owns what now".

- [x] **Niki:** agreed on 29 Nov to use Ivan's HUD, menus, minimap, shop and audio (after the fact); `574e9ea` stays unmerged. Niki keeps the SDG report, VFX, Sidang script and dialogue lines. *(30 Nov: the welcome screen goes back to Niki.)* *(30 Nov: Niki also remodels the HUD layout.)*
- [ ] **Niki:** keep credit for their delivered work in the report and contribution record.
- [ ] **JC:** `SK_PlayerArms` was rebuilt (`923f32e`), the prop prefab builder was rewritten (`dd8dd93`), prefabs were generated (`b20d29b`, `75473b5`, `0062fb4`, `6200651`), and the first lighting builder, rig and sky were built in `Lighting/` (`4c02fbe`, `146e7e4`). Ask whether to keep them.
- [x] **Wesley:** answered 29 Nov (`plan_wesley.md`): keep the `SG_KaliWater` sky and sun-glint edits (`4c02fbe`, `146e7e4`).
- [ ] **Wesley:** confirm whether to keep the `Environment/` prefabs you changed and added (`a63234c`); his note does not say.
- [x] Bu Siti's two washers sit on `Washer_Spot_1` / `Washer_Spot_2` (asked by Wesley, 30 Nov).
- [x] Push (after Ivan's OK) so teammates can see the current game. *(on GitHub up to `ad1ebc0`)*
- [x] `CLAUDE.md` and `AGENTS.md` updated to the agreed split (`ad1ebc0`).

## 2. Roadmap & Milestone Tasks (Prioritized)

- **Timeline Overview**: **Completed (`main`)** -> **Fase 1: MVP Blockers (Sekarang)** -> **Fase 2: Env/Trash/Shop Wiring (Setelah Prefab Tim Masuk)** -> **Fase 3: Sidang Demo & Final Build**.

### Completed Core Systems (main)
- [x] **Task 1: Core C# State Machine, 20-Tool Milestones & Linear Flood (`Scripts/Core/`)**
  - [x] Implement `ToolCatalog.cs` (all 20 official `SM_Tool_*` tools unlocked via cumulative Rupiah milestones & purchased via `BuyTool` at Kopdes), `RiverTrashItem.cs`, and `RiverTrashSpawner.cs`.
  - [x] Implement linear `currentWaterLevelY = -0.25f + TotalTrashInRiver * 0.020f`, Overflow (`1.40m`), Sell-Lock (`1.85m`), `DumpCargoOnHighGround()`, Fatal Flood (`2.45m` -> `FloodFail`), `playerHealth` (`HealthFail`), Monsoon countdown win & `0%` Gunung Sampah win, and ~10 Hz throttled `NotifyState()`.
  - [x] Broadcast `Shader.SetGlobalFloat("_WaterClarity", waterClarity)` for Wesley's `SG_KaliWater`.
  - [x] Implement 3-class pickup (`Normal`, `Medical` prick mitigated by `#10 Capitan Ular`, `Biohazard` cargo DoT), 3 dedicated stations (`DiscardWasteAtStation` / `DiscardAllAtStation` with wrong-station fines) vs `SellAllAtPengepul`, `BuyKampungBins()`, `BuyUpgrade()`, `TriggerEmergencyFlush()`, and stage jumps (removed).
- [x] **Task 2: River Math & `+Z` Downstream Buoyancy (`Scripts/Core/RiverFlowBuoyancy.cs`)**
  - [x] Define `RiverMath` (`WorldW = 1040`, `WorldH = 1440`, `MapScale = 0.125` = `130m × 180m`).
  - [x] Flip drift toward **`+Z`** from upstream `-Z` `Gunung Sampah` toward downstream `+Z` `Pintu Air` barrier, dynamically tracking `currentWaterLevelY` + `GunungNodeController` bottom-anchored scaling.
- [x] **Task 3: Player Controller, Level Spawner & 3D Prototype (`KaliPlayerController.cs`, `MapJsonImporter.cs`, `tools/play-3d.html`)**
  - [x] Implement dual Input System / Legacy fallback, camera-aimed nearest-target scoop, dynamic boat Y tracking, `1/2/3/E` station quick-discard, `Q` high-ground dump, and `Scroll / [ ]` tool switching.
  - [x] Split left/right `Ground_Daratan` banks, elevate `Jembatan Utama`, move `Pintu Air` to `+Z` & `Gudang Pengepul` near Spawn, add `Pos Medis B3` & `Karantina Biohazard`, attach `RiverTrashSpawner`, and include `PF_Trash_MedicalBag` / `PF_Trash_SyringeBox`.
  - [x] Sync `tools/play-3d.html` with full playable `+Z` loop, 3 waste classes, 3 stations + fines vs Pengepul, linear flood / Sell-Lock / `Q` dump, 20 tools, Monsoon timer, and End-Run SDG Report.
- [x] **Task 3b: Visual Spec, VFX Event Contracts & Unity 2022.3.46f1 Verification**
  - [x] Push `docs/HUD_SPEC_NIKI.md` (`063ccad`, *Lembar Kalkir Zona Cahaya*).
  - [x] Add `OnWaterSplash(Vector3)` and `OnGunungTierBreached(Vector3)` to `RiverGameManager.cs` and triggers in `KaliPlayerController.cs` (`91fa930`).
  - [x] Verify Unity `2022.3.46f1 LTS` Play Mode (`MapJsonImporter.EnsureUrpPipelineAssigned()`, 53 greybox objects, 0 compile/runtime errors).
- [x] **Task 4A: Main Scene, URP Assets, Auto-Wiring Hooks, Generated Prefabs & Core QA**:
  - [x] Save `unity/Assets/_Project/Scenes/Main.unity` (`EditorBuildSettings` index 0) and push `URP_KaliPipeline.asset`, `URP_KaliRenderer.asset`, and 23 generated prefabs (`20 PF_Tool_*`, `PF_Trash_MedicalBag`, `PF_Trash_SyringeBox`, `PF_ExcavatorAmfibi`).
  - [x] Add prefab/material/UI/VFX auto-wiring table (`MapJsonImporter.cs`), extract `GunungNodeController.cs` & `RiverWaterSurfaceFollower.cs` for clean `.unity` serialization, fix `KaliPlayerController` child-collider lookup & `RiverGameManager` single-ending DoT guard, and pass `7/7` Unity batchmode QA suites (`KaliCoreQaTests.cs`).
- [x] **Task 4B (Parts 1 & 2): Merge `origin/niki-vfx`, 4-VFX Importer Hooks & `Main.unity` Bake**: merged `Canvas_HUD` + `Canvas_SDGImpactReport` + 4 VFX, added `KaliPlayerController.OnNearbyHubChanged` + `RiverMath` bounds, baked `Main.unity` (`75473b5` / `e9e6820`, QA 7/7), and verified Play Mode at `1280x720`.
- [x] **Task 4D: Game Flow UX Overhaul — Pickup/Sell, Live Audit & Fail/Retry (`Scripts/Core/`, `Scripts/Player/`, `KaliCoreQaTests.cs`, `tools/play-3d.html`)** *(Landed in `e7a8de3` & `8dd27dd`; 11/11 QA suites, 524 asserts)*
  - [x] **P0 Fail & Retry Loop**: `RestartRun()` + `[R]` retry hotkey, full `ResetStageState()` reset, `IsSellLocked` + confirm guard on `TriggerEmergencyFlush()`, `PartialSurvival` vs `TrueSdgVictory` split, `EndingDiagnosis`, and `tools/play-3d.html` in-place `resetGame()`.
  - [x] **P0 Safe `[E]` Deposit & Pickup Fixes**: `DiscardLegalAtStation()`, full-cargo scoop guard, `#10+` Medical prick `0%` lock, and pointer-lock click guard.
  - [x] **P1 Live Auditing, Trust Stakes & Dynamic SDG Scorecard**: `OnStationAuditReceipt`, `communityTrust` `+15%`/`-25%` modifiers, unpaid fine debt tracking, and `ComputeSdgScorecard()` (`S/A/B/C/F` + SDG `6.3`/`11.5`/`14.1`).
  - [x] **P1 Ergonomics, Navigation & Shop Polish**: `OnAimTargetChanged`, extended dock triggers + bank climb-out recovery, `0.5s` `[Q]` dump hold, `Pos Medis B3` emergency triage during `Sell-Lock`, Kopdes `1–4` selection fallback, and QA + browser smoke tests.
- [x] **Task 4E (Partial): Sync `main`, Task 5A & SSOT Docs**: pulled/rebased `main`, committed Task 5A + parent `.meta`s (`75f4d42`), and synced SSOT docs (`AGENTS.md`, `PRD.md`, `ARCHITECTURE.md`, `DESIGN.md`, `KALI_Asset_Master_Tracker`).
- [x] **Task 4F (Ivan Core Scope Complete)**: fixed `ApplyCargoGainAndMedicalCheck` event-ordering race, `IsToolUnlocked(index >= 1)`, duplicate `BuyUpgrade` guard, `sampanUnlocked` boat gate, `piledRiverTrashCount` sync, exposed `isInBoat`/`isFreeCam`/cooldown state, added `EventSystem` (`InputSystemUIInputModule`) + UI raycast guard, and reconciled `DESIGN.md` with `HUD_SPEC_NIKI.md`. *(Remaining UI prefab/controller items are tracked in `plan_niki.md` Tasks 4A–4B.)*
- [x] **Task 4G: Kopdes `BuyTool`, `SafeClosestPoint`, Field Guide Overlay (`8dd27dd`), SSOT Sync & Surface Swimming / Stamina / Drowning** *(12/12 QA suites, 550 asserts)*.
- [x] **Task 4H: Procedural Skybox, 12-Min Day/Night Cycle (`KaliDayNightCycle.cs`), Water Sun Glint & HUD Clock (`T` phase cycle)** *(12/12 QA suites, 563+ asserts)*.
- [x] **Task 4I (Initial Landing & Real-Footprint Re-Layout)**: dense kampung rows (`6ab0d43`) + real-footprint hub/dermaga/bridge/spawn clearance (`d7cdd17`, 61 houses across West/East banks, 5 jetties, 70 rear trees, 13/13 QA suites).
- [x] **Task 4J: Ambient River NPC System + Polish (`Scripts/Core/KaliAmbientNpc.cs`, `Scripts/Editor/KaliNpcBuilder.cs`, `kali-river-map.json`, `Main.unity`)** *(commit `d8dcad1`)*: `12 npc_group` entries expanding deterministically into **22 ambient NPCs** (`8` kids, `5` fishers, `5` washers, `4` chatters), using JC's `SK_VillagerNPC` read-only, `AnimatorCullingMode.CullUpdateTransforms` `PlayableGraph`, non-blocking zero-collider setup, `20:00–05:30` day/night fade, monsoon water evacuation. **Polish pass** added:
  - Rod-line & bobber world-space tracking (`rodTip`/`rodLine`/`rodBobber`), pivot angle `−8°`, all bobbers at `y ≈ −0.17` (water surface)
  - Foot/arm bones cached in `CacheComponents()` — ready for JC animation clip integration
  - `KidWader` hop amplitude `0.11f`, shallow-only guard; `KidChaser` oval track + `ClampOutsideBoatLane()`
  - Visibility fade `0.85f → 1.4f`; `ChatterBinCarrier` clip selection removed (now `KidChaser` only)
  - East warung chatters re-grounded: `(598, 1058, r=0.55)` on flat grass tile (`groundY=1.41`)
  - `KidJettyJumper` Jetty 05: anchor `(2.15, 0, −0.60)`, yaw `−28°`, jump target riverward — clears boat lane
  - `CrouchedWasher` footplant `pos.y -= 0.215f`; wash tub float bias removed (`Mathf.Max(−0.08f, binGroundY)`)
  - **14/14 QA suites, 1,909 asserts PASS**, `0` console errors, Play Mode verified `1280×720`

  > **📢 JC — Animation Clips Needed (blocks Task 5):** `SK_VillagerNPC` only has `Idle`, `CarryBin`, `ThrowTrash`. Missing:
  > `Anim_Fisher_SittingCast`, `Anim_Fisher_SittingIdle`, `Anim_Fisher_StandingIdle`,
  > `Anim_Washer_CrouchedScrub`, `Anim_Kid_WadeShallow`, `Anim_Kid_Splash`, `Anim_Kid_JettyJump`, `Anim_Chatter_TalkingIdle`.
  > Foot/arm bones are already cached — just drop clips into `Rigging/` and Ivan will wire them in Task 5.

  > **📢 Wesley — Washer Re-Snap After `tangga cuci`:** When wash steps land in `Environment/`, washer NPC Y positions need updating in `kali-river-map.json`. Ivan's `PlaceWashers()` reads `npc_group` `y` from JSON and applies `Mathf.Max(−0.08f, binGroundY)`. Just provide the world-space Y of each step tier and Ivan will update the JSON — no changes to `Environment/` files from Ivan's side.

  > *(Closed 2026-11-29: the splash hook is wired in `KaliAudioDirector`.)*
- [x] **Task 5A: Core Wiring Hardening** *(Play Mode verified at `1280x720`, 0 console errors)*.

### New River Loop (do next; master plan: [plan.md](./plan.md))
Phases 1, 2, 4 and most of 5 are built, not Play Mode tested. Vehicles and truck (R3) were left out on 2026-11-29.
- [x] **R0-I1 Simulator for the new loop**: 1,000,000 HP, 50 HP bundles, pour + top-up, fill-based water, lift table, storage levels, truck; report idle flood time, winning time, win rate. *(done; storm rise 1,100 in preset `adopted`)*
- [ ] **R0-I2 Frame-rate spike**: 8,000 floating bundles drawn as instanced data (not one GameObject each) with pickup queries; 60 FPS on the demo laptop or lower the drawn count. *(partial: Edit Mode estimate only, see plan.md section 10; Play Mode on demo laptop left)*
- [x] **R1-I1 Mountain HP and pouring** (`RiverGameManager`, spawner): HP drops only on pickup, dump restores it, pouring stops at zero stock; win at 0 HP. *(done: HP drops only on pickup, dump restores it, win at 0; QA 27/27; not Play Mode tested)*
- [x] **R1-I2 Bundle field and jam**: trash never despawns, jams at Pintu Air and fills upstream; water level from fill; river starts well filled. *(done: `KaliBundleField`, jam, water from fill above 3,000; not Play Mode tested)*
- [x] **R1-I3 Remove Gunung dredging** (hints, damage numbers, excavator dredge, QA). *(done: dredging removed)*
- [x] **R2-I1 Lift table** from `plan.md` section 3 in `ToolCatalog`; medical prick once per click. *(done: lift table, scoop radius grows with lift; QA 31/31; not Play Mode tested)*
- [x] **R2-I2 Storage and pay**: 40 / 150 / 600 / 2,000, grab = min(lift, free, reach), new pay per bundle, Pengepul open in high water. *(done: hands, sack, sampan, excavator; excavator hold counts once owned until R3-I1; `Q` dump capped below Sell-Lock, trust penalty max 10; not Play Mode tested)*
- [x] **R2-I3 River drop boxes**: trash, medical and biohazard drop points near the river with [E] deposit and waypoint chevrons (includes wiring the B3 kiosk triggers). *(done: three west-bank boxes plus two service points at the east kiosk; placeholder art; chevrons and [E] not Play Mode tested)*
- [ ] **R3-I1 Vehicle storage** only while aboard; `[E]` moves a load to hands; excavator parked within reach of the river (not drivable). Excavator sweeps all classes.
- [ ] **R3-I2 Truck service**: call, drive up, load, leave, pay after about 40 s at about 70%; placeholder model until JC Task 7C.
- [x] **R4-I1 Quest rewards** give tools (#10, #12, #13, #18); extends 6C. *(done: six quests in `KaliQuestCatalog` / `KaliQuestManager`; #10 Jarum, #13 Kail (+ free sampan), #12 Bola, #18 Evakuasi; Gotong Royong installs Trash Boom; Es Teh stays paid; trust tiers cancelled)*
- [x] **R4-I2 Easter eggs** at the mountain foot (#5, #16, #19); they never change HP. *(done: #5, #19 and #16 at the mountain foot, `[E]` pickup, restored on restart or menu)*
**Audio (taken over from Niki, 2026-11-29)**
- [x] **R5-I1 Make the game audible** *(do first)*: no camera has an `AudioListener`, so nothing plays. Add it in `MapJsonImporter`, re-bake, add a QA assert. *(done: listener on the player camera, QA assert)*
- [x] **R5-I2 Alert sounds**: the needle-prick clip plays on every danger alert (full cargo, flood warnings). Play it only on a prick. *(done: prick clip only on a prick; other danger alerts beep)*
- [x] **R5-I3 Wire unused clips**: NPC talk blip on `KaliNpcInteractable.OnSpoke`; quest complete with R4-I1. *(done)*
- [ ] **R5-I4 Gameplay sounds** (was R5-N1): scoop size by lift, truck, dense-river ambience, dump, purchase and UI click, boat and excavator engines, footsteps; replace the short placeholder loops. *(partial: footsteps by surface, swimming, trash put-away, paper UI cues, big scoop, dump, purchase, boat, dense river and longer music are wired; truck and excavator engines are generated but not wired until R3)*
- [x] **R5-I5 Village audio** (from Niki Task 3 and 6D): kids laughter bank and cheer, villager barks, combo tick, tier-open fanfare, storm evacuation shout. *(done: laughter, cheer, Indonesian barks and storm shout from the macOS voice; combo tick and tier fanfare dropped with those features)*

**Other changes done on 2026-11-29**
- [x] Codex review fixes: river drift follows the channel, per-slice jam, scoop preview matches the grab (`621d02c`).
- [x] 3 Warung Madura, painted stilt houses, floating warung lanterns removed *(QA 31/31; seen in editor screenshots only)*.

- [x] Six quests, three easter eggs, sound pass, tool swing arms, villager head look, Wesley scenery *(`cfcccef`; QA 36/36; independent review findings fixed)*.

**Open Play Mode checks**
- [ ] All five quests (Evakuasi removed 6 Dec, Ivan's decision), egg pickup, sounds, arm poses with short and hanging tools, villager head turn.

**Open from Phase 2 review**
- [x] Shop tools no longer unlock by cumulative rupiah: removed after playtest 3 (`663c72d`).
- [x] Pengepul payouts do not deduct unpaid fine debt. *(done)*
- [ ] East drop points are 6.6-6.9 m from the water (spec 8-10 m).
- [ ] Play Mode check: Gudang Pengepul service point in high water.
- [x] Re-run `docs/playtest/river_loop_sim.py --table adopted` against the built numbers. *(done: `adopted` passes, idle flood 294 s, careful 64%, optimizer 97%)*

- [ ] **R6-I1 Balance** with the simulator and QA (folds in 6E).
  - [x] Pick the game length: 30-45 minutes (29 Nov).
  - [x] Approve the 30-45 minute numbers (29 Nov).
  - [x] `balance_45min.patch` applied, compiled, QA passes (30 Nov).
  - [ ] Time one real run (see the balance note).
  - [x] Quest prizes and goals for the new numbers (approved 29 Nov, in the same patch).
  - [ ] Decide whether the game needs saving.
  - [x] Boat load could not be sold: unload by hand at a jetty chosen (29 Nov).
  - [x] `boat_unload.patch` applied, compiled, QA passes (30 Nov).
  - [ ] Play the unload loop.
  - [x] Friction fix for bag walking and needle deaths written as `docs/playtest/friction_bags_needles.patch` (approved 29 Nov).
  - [x] Applied, QA passes (30 Nov).
  - [ ] Check walking and needle damage in Play Mode.
  - [x] Hold to keep scooping, tap kept (`docs/playtest/hold_to_scoop.patch`, asked 30 Nov).
  - [x] Applied, QA passes (30 Nov).
  - [ ] Try tap and hold in Play Mode.
  - [x] Movement fixes P1-P10 and bunny hop written as `docs/playtest/physics_bunnyhop.patch` (asked 30 Nov), fifth in order.
  - [x] Applied, `KALI QA` passes with `VerifyMovementRules` (30 Nov).
  - [ ] Do the movement checks in `plan.md` section 9.
  - [x] Dermaga Tengah turned 180 degrees as `docs/playtest/jetty_turn.patch` (approved 30 Nov), sixth in order.
  - [ ] Check it in Unity: look, walk bank to pontoon, board and land. *(applied 30 Nov, look checked in renders and boarding in QA; walking in Play Mode left)*
  - [x] Ponytail audit safe first batch (30 Nov): unused TextMesh Pro samples, `KaliBillboard` and the old simulator deleted; jetty trigger, unheard player events and 8 packages in `docs/playtest/safe_cuts.patch`, seventh in order.
  - [x] Applied, packages reloaded, compiled, QA passes, scene re-baked (30 Nov).
  - [ ] Check the particles in Play Mode.
  - [ ] Remaining friction (`docs/playtest/FRICTION_2026-11-29.md`): state the goal, safer bag-full message, settings, saving.
- [x] **R6-I2 Docs**: update PRD, MECHANICS_SPEC, PROGRESSION_REDESIGN to match. *(done for PRD, MECHANICS_SPEC, PROGRESSION_REDESIGN)*

### Priority 1: Progression, QA & Unity Version Decision (Active Track)
- [x] **Task 4K: QA-Suite Fixes (`Scripts/Editor/KaliCoreQaTests.cs`)** *(Depends on Task 4L)*:
  - [x] Added `VerifyAmbientRiverNpcs` suite (`npc_group` determinism, per-role counts, hub/Dermaga/spawn/boat-lane clearance, zero blocking colliders, day/night & monsoon checks; `14/14` suites, `1,888` asserts PASS).
  - [x] Verify/update `VerifyKampungRowsAndMapEdge` & progression assertions alongside Task 4L progression balance fixes (`0` errors). *(Done: editor QA run `22/22` core suites, `2304` Assert calls, 0 compile errors.)*
- [x] **Task 4L: Progression Audit Fixes (`Scripts/Core/RiverGameManager.cs`, `ToolCatalog.cs`, `KaliPlayerController.cs`)**:
  - [x] *(Done: `BuyTool` now rejects locked tools with a "kumpulkan Rp X lagi" alert, shows a "Rupiah kurang" alert, and `GetToolPrice(int)` credits 50% of the best owned lower tool so stepping tier-by-tier is never worse than saving to skip — Niki's shop should display `GetToolPrice`.)* Audit & rebalance the **20-tool Kopdes `BuyTool(int)` ladder** (milestone vs purchase flow, cost/unlock pacing, and clear feedback so players climb tiers intentionally instead of skipping tools).
  - [x] *(Done: Rp 1,500 per 5 s, rupiah-only — no longer counts toward tool milestones; still drains 1 piled unit per cycle.)* Rebalance **Trash Boom passive income & water relief** (`boomTimer` `4s` loop in `RiverGameManager.cs`) so it complements active river sweeping without breaking Kopdes tool progression.
  - [x] *(Done: 30 s pre-storm warning alert; during the storm an upstream surge adds 1 piled unit every 8 s → 3 s as the countdown runs out, which Trash Boom partly offsets.)* Tune **monsoon storm pressure** (storm trigger, water-rise escalation, and cleanup urgency across the `300s` countdown) so mid-to-late game tension scales cleanly into `TrueSdgVictory` vs `PartialSurvival`.
- [ ] **Task 4C: Team Unity Version Decision & Git History Hygiene**: finalize team agreement on staying on `Unity 2022.3.46f1 LTS` for dev vs patching `CVE-2025-59489` (`2022.3.67f2` or `Unity 6` `6000.0.58f2+` / `6000.3.29f1 LTS`) prior to final build packaging, and scrub earlier AI bot / `Co-Authored-By` commits if approved.

### Priority 2: Teammate Deliverable Wiring (`MapJsonImporter.cs`, `Main.unity`)
- [ ] **Task 5: Integrate Teammate Assets & Resolve Shared Decisions** *(Depends on `plan_jc.md`, `plan_wesley.md`, `plan_niki.md`)*:
  - [ ] **From JC (`plan_jc.md`)** *(partial: done `PF_Prop_SolarInterceptor` mapped in `MapJsonImporter.cs:165` and "Solar Interceptor" instance in `Main.unity`, villager clips/props integrated, `jc-products` closed and branch deleted on origin; left: disable the procedural `ToolSocket` swing once JC wires `Anim_PlayerToolSwing`)*: wire `PF_Prop_SolarInterceptor` into `MapJsonImporter.cs`; disable `KaliPlayerController.cs`'s own `32°` procedural `ToolSocket` swing once JC wires `Anim_PlayerToolSwing`; integrate new villager NPC clips/props into `KaliAmbientNpc.cs`; confirm clean `jc-products` closure. *(2026-11-29: tool swing arms wired, procedural swing only as fallback, villager head look done; Play Mode check left)*
  - [ ] **From Wesley (`plan_wesley.md`)**: swap procedural tree stand-ins (`CreateLowPolyTree`), `Backdrop_RollingHills` ring, and plank jetties for Wesley's `kelapa`/`pisang` trees, backdrop hills mesh, `tangga cuci` steps (re-snapping washer NPCs), extra jetties, and optional fences/footpaths. *(partial: `PF_Env_KampungDressing` and `PF_Env_QuestLandmarks` placed by `MapJsonImporter` and re-baked; left backdrop tree/hills swap and extra jetties; washer snap onto `tangga cuci` needs a visual check)* *(2026-11-29: Wesley trees, backdrop hills and jetties swapped in; washer snap onto `tangga cuci` still needs a visual check)*
  - [ ] **From Niki (`plan_niki.md`)**: integrate `Canvas_ShopBankSampah` (`OnShopRequested`, optionally retire Kopdes `[1-4]` keyboard fallback), `Audio/`, `Canvas_SDGImpactReport` (`PartialSurvival` + `"Main Lagi"`), and HUD P0 fixes; resolve shared open decisions (Equipped Tool `#XX` pill vs transient toast; 4-pin vs 6-pin minimap legend) and re-bake `Main.unity`. *(partial: done shop, audio, SDG report, Kopdes keyboard fallback retired, HUD alert/biohazard fixes and re-bake; left the two open UI decisions and HUD minimap alignment check)* *(2026-11-29: the shop, HUD and audio parts were replaced by Ivan's versions, which Niki agreed to afterwards; the SDG report, VFX, Sidang script and villager dialogue lines still come from Niki.)*

### Priority 3: Academic ALP Report & Secondary Repo Maintenance
- [ ] **Task 6: Academic ALP Report & Final Sidang Build**: *Depends on Task 5 integrations + Niki's Sidang script (`plan_niki.md` Task 5)*. Capture demo screenshots (`T` time-of-day states + NPCs), run final Play Mode / build verification, and complete the ALP report.
- [ ] **Optional Post-MVP Repo Maintenance (`Task 4E` / `Task 5B` Ponytail Trim)**: only if time remains after Task 5 — prune merged remote branches, purge local `.impeccable/` + unused `.github` CI tracker churn, and trim unused C# shims / `manifest.json` packages / `tools/` boilerplate.

---

### Priority 0-A: Core Mechanics v2 from playthrough ([docs/MECHANICS_SPEC.md](./docs/MECHANICS_SPEC.md))
- [x] **Task 7A (Wave 1, done d5e4a09)**: counter service points (r 2 m, must face the counter), [E] auto-sort deposit with a truthful preview (remove [1][2][3] fine keys), 4-slot hotbar (keys 1–4 + scroll), literal trade-in when full, Kopdes shop wired (`Canvas_ShopBankSampah`) incl. upgrades tab.
- [x] **Task 7B (Wave 2, done 0cb3222)**: readable trash bundles (2.2× scale, 2–4 units, float +0.06 m), spawn ~2 s / cap 120, seeded start piles; water rises from **barrier blockage + storm rain**, not floating items; hazard mix 80/14/6, prick 10 dmg, biohazard 30 s grace + gentle DoT; always-visible objective chain (`CurrentObjective`, `OnObjectiveChanged`). Update `docs/playtest/progression_sim.py` to the new water model.

- [x] **Task 7C (done): Tool roles + game states ([MECHANICS_SPEC.md](./docs/MECHANICS_SPEC.md) §C2, §I)**: `ToolRole` per tool (Serok/Capit/Ganco/Garuk), slot = role, buy → role slot with auto trade-in, pickup rules per role (Medical needs Capit, Biohazard needs Ganco, barrier pile needs Garuk), re-tuned role ladders + Tier-0 starters; `State` Title/Playing/Paused/Ended + `OnGameStateChanged`, Esc pause, shop freezes time, restart re-seeds map piles; minimal fallback menus until Niki's UI lands.

### Priority 0: Progression & Village Life Redesign (Core Systems — do first)
Spec: [docs/PROGRESSION_REDESIGN.md](./docs/PROGRESSION_REDESIGN.md). Goal: rewards are EARNED (trust tiers + quests), the village reacts and talks, and the SDG win is reachable for good play.
- [x] **Task 6F: Monsoon rework** *(Play Mode not tested; compiles 0 errors, `KALI QA` 24/24, `Main.unity` re-baked)*: storms repeat (first at 180 s, 45 s each, every 180 s start to start); only flood, `0 HP`, dredge to 0% or flush end a run; `PartialSurvival` unreachable; `RainDecayPerSecond` 0.05 → 0.0275 (drain ~20 s); `stormsSurvived` added; `docs/playtest/progression_sim.py` runs 900 s with repeating storms.
- [ ] **Task 6A: Playtest P0 fixes** *(partial: `trash_pile` clusters baked and biohazard grace is 30 s via Task 7B)*: bake `trash_pile` clusters as live `RiverTrashItem`s in `MapJsonImporter.SpawnTrashCluster` (tutorial piles near spawn first); biohazard grace `10s → 25s` (or timer only on land); ~~stronger storm surge (`5s → 1.5s`)~~ superseded by Task 6F.
- [ ] **Task 6B: Earned tier progression (`RiverGameManager`, `ToolCatalog`)** *(paused: replaced by shop / quest / easter egg sources in plan.md)*: remove cumulative-Rp auto unlocks; add `GetToolTier(int)`, `IsTierOpen(int)` (trust threshold 30/50/70/85 + quest flags), tier gating in `BuyTool`, one `OnTierOpened` event (replaces 20 tool toasts); trust deltas per action (correct sort +2, quest +10–20, prick -5); "Setoran Bersih" combo streak (+5%/step, cap +25%, reset on mistake). Sampan and Trash Boom become quest rewards; Excavator stays Rp + Tier 3.
- [x] **Task 6C: Quest system** *(feeds R4-I1)*: `Scripts/Core/KaliQuestCatalog.cs` (static table: Q1 Belajar Memilah, Q2 Jarum di Tangga Cuci, Q3 Kail Nyangkut, Q4 Bola Hanyut, Q5 Gotong Royong, side Es Teh; Q6 Evakuasi removed 6 Dec, Ivan's decision) + `KaliQuestManager.cs` (listens to existing GM events, `ActiveQuest`, `OnQuestStarted/Progress/Completed/Failed`, max 1 active quest). Quest spawn points in `kali-river-map.json` (`quest_marker` items) and the ball/snag spawns. *(done through R4-I1; Evakuasi removed 6 Dec)*
- [ ] **Task 6D: NPC interaction (`KaliAmbientNpc`, new `KaliNpcInteractable.cs`, `KaliNpcDialogue.cs`)** *(partial: `[E]` talk with facing and state-based lines in `KaliNpcInteractable.cs` (no `KaliNpcDialogue.cs`), `OnSpoke` event; not built: head-look, reactive behaviours, NPC↔NPC chains)*: `[E] Bicara` within 2.5 m, state-based line pick (calm/dirty/storm/high-low trust) from Niki's Bahasa table; reactive behaviour (washers leave below clarity 0.25, kids swim only at clarity ≥ 0.4, fishers drop a "sampah nyangkut" pickable every ~20 s while dirty, head-look within 4 m, cheer on a nearby clean combo); NPC↔NPC chains (chatter gossip pairs, kid→fisher point-and-follow every ~45 s, washer calls kids out in storm → Q6). *(2026-11-29: head look done; reactive behaviours and NPC chains still open)*
- [ ] **Task 6E: QA + balance** *(folds into R6-I1)*: `KaliCoreQaTests` suites for tier gating, each quest's complete/fail path, combo reset, NPC talk prompt; re-run `docs/playtest/river_loop_sim.py` (add tiers + quests) to hit good-Sorter TrueSdgVictory 30–50%, no reward gap > 40 s, Tier 3 by ~150–170 s. *(Depends on 6B–6D; supersedes Task 4K.)*

### Playtest-2 Fixes (merged to `main`, `3b77747`..`6e88c16`; not Play Mode tested)
- [x] **Waypoint chevrons**: `KaliWaypointChevrons.cs` points at the current objective target; QA token tests in code, one instance in `Main.unity`.
- [x] **Objective pill under the HUD**: bound to `CurrentObjective`. *(2026-11-29: now drawn by `KaliHud`; `KaliFieldGuideOverlay` deleted.)*
- [x] **One end-screen restart**: IMGUI `Main Lagi` shows only when `Canvas_SDGImpactReport` has no `Card/Btn_PlayAgain`.
- [x] **`[E]` talk needs facing**: `KaliNpcInteractable.FacingDot = 0.5`, QA `VerifyNpcFacingTalkRule`.
- [x] **Five named villagers** (Pak RT, Bu Siti, Pak Darto, Raka, Mbok Nah) from `KaliNpcBuilder.cs`, with role clips and `Talk_Gesture` (clip names confirmed in `SK_VillagerNPC.fbx`).
- [x] **Mbok Nah sells Es Teh**: Rp 5.000 for +30 HP (`EsTehPrice`, `EsTehHeal`). Differs from `docs/PROGRESSION_REDESIGN.md` (free, once-per-run side quest): pick one.
- [x] **Trash bundles in importer lists** at authored scale (`PF_Trash_BundleKresek`, `PF_Trash_RaftBotol`, `PF_Trash_SlabStyrofoam`, `PF_Trash_BundleMedis`).
- [x] **Visible sampan** (boat stays free), **decorative clusters**, **3 seeded start bundles** (kept; more would change flood difficulty), **tutorial piles near the bank**: per commit `3b77747`, not re-checked in code.
- [x] **`KaliBillboard`** removed on 30 November: nothing ever used it.
- [x] **`Audio_Director`**: referenced by the importer (`Audio_Director.prefab`); drives Geiger.

Open follow-ups:
- Old 2.2× trash props look ~3× smaller than new bundles (JC/Ivan decision).
- Es Teh charges full price even for 1 HP.
- Wash tub may sit slightly under ground.
- Wesley decals and trash visibility on turbid water still open (`plan_wesley.md`).

## 3. Verification & Live Sidang Talking Points
- Explain **Beer-Lambert turbidity interpolation** (`_WaterClarity` global float driving shader opacity/absorption).
- Explain **`RiverMath` spline projection** (`CenterX` sinusoid, bridge chokepoint compression, `2.2x` monsoon current multiplier).
- Demonstrate the live demo flow (**`T`** time-of-day cycle) cleanly in 3 minutes without fumbles.

## Playtest fixes (2026-11-29, first Play Mode round)
- [x] Pengepul service point and sign placement persisted in `MapJsonImporter` (survives re-bake).
- [x] `PintuAirPile_Zone` is an invisible storm-chevron marker (no cube, no collider).
- [x] Flooding slowed: pour halved at or above 3,000 bundles (idle flood about 9 min, was about 5).
- [x] Arms raised (`ToolSocket` 0.30, -0.22, 0.68; near clip 0.1); spoon-sized tools stick out of the fist.
- [x] HUD: guide starts closed, smaller hotbar on the bottom edge, smaller top sheets, map under the cargo ledger.
- [x] Prompts under the crosshair (talk, accept quest, easter egg + 9 m hint); `!` over every quest giver and a nearest-quest line.
- [ ] Re-test in Play Mode.

## Playtest round 2 (2026-11-29)
- [x] Hand no longer wraps backward: elbow points moved low and outward in `blender/Scripts/kali_blender/player_arms.py`, FBX rebuilt.
- [x] Quests harder, cash + trust prizes only; quest tools sold at Kopdes.
- [x] 20 drop points; petugas collects after 15 s and pays then. Trash Boom labelled as the automatic machine.
- [x] New player-centred, zoomable, animated map (`KaliMinimap`, `[M]` big, `[N]` zoom).
- [x] Map restyled in the HUD's Lembar Kalkir look (vellum, ink contours, seal pins, tape, Barlow / Plex lettering).
- [x] New HUD (`KaliHud`, Codex design): tool rack with ink tool icons, crosshair advice, station / box sheet (pickup time only there), alerts, toasts, menus. Replaces `Canvas_HUD` and the IMGUI overlay.
- [x] Merged Wesley's R1-R5 and connected his five hand-over points (kiosk, jam art, vehicle parking, egg spots, floating pontoons).
- [x] Playtest 3: water pressure follows the best tool; no earnings lock; shop says why each item cannot be bought (descriptions corrected, Galah not sold).
- [x] New shop (`KaliShop`, approved mockup): one ladder per tool slot with ink icons, second page for boats and machines. Replaces `Canvas_ShopBankSampah`.
- [x] Paper sound set: UI paper cues, trash put-away per class, collector coins, swimming (enter, stroke, tread, exit), footsteps for grass, dirt path, wood, concrete, wading and boat.
- [x] Kopdes service zone moved to the counter (was 4 m off; Niki's report). Station zones now ignore the lamp glow quads (Pos Medis moved closer).
- [x] A treasure tool swapped out at the shop goes back to its mound.
- [ ] Listen to the new sounds in Play Mode (made by script, never heard yet).
- [ ] Re-test in Play Mode.

## Playtest round 4 (2026-11-30)
- [x] **Hovering villagers**: cause was the humanoid avatar on the Bare and Sarung bodies (knees folded 147 degrees in Play Mode). Removed by the builder; every washer and talking chatter re-baked on the ground.
- [ ] Play Mode: look at every villager.
- [x] **Washer on the slope**: Bu Siti's washers sit on Wesley's `Washer_Spot_1` / `Washer_Spot_2`.
- [ ] **Excavator (R3-I1)**: board it, see from inside, play JC's arm clips. Decide the **[open]** parked-or-driving question in `plan.md` first.
- [x] **Slot 4 (Garuk)** removed (30 Nov): #15 #18 #20 are Capit, #11 #19 are Ganco, bigger lifts; shop, HUD rack, guide and tests changed.
- [ ] **Tool animations**: one trigger per tool family once JC delivers the clips.
- [ ] **Pickup and discard feel** (after JC's clips): take the trash at the catch frame, show it moving into the tool and later into the bin, and play the put-away clip on station and drop box deposits and on `Q` dump. Today trash just vanishes on click and nothing moves when it is put away.
- [x] **Dermaga service area too big**: board within 1.3 m of the moored boat, land within 5 m; `jetty_turn.patch` applied for Dermaga Tengah. *(52/52 suites and the official check pass; both jetties seen in editor renders)*
- [x] **Selling zones** set by hand (30 Nov, 1.34 to 6.86 m) are kept by `MapJsonImporter.ServiceZones`. Only the trigger circle moves (arrows and map pins follow it); floor marks and the petugas path stay. Edit the table after moving zones in the scene.
- [x] **Clear midday** (30 Nov): 09:00-14:30 has a blue sky, thin haze, a softer sun and no pollution smog (`KaliDayNightCycle.ClearDay`, `VisibleSmog`, saved in `PF_LightingRig`). Golden hour, dusk and night are unchanged.
- [ ] Play Mode: sell at every station and drop box with the new zones; check the petugas path at the drop boxes.
- [ ] Play Mode: board and land at both jetties.
- [x] Niki's `docs/NPC_DIALOGUE_KALI.csv` is wired into the villagers (the game reads a copy in `Data/Resources/`; a test fails if the two differ). Fail and gossip rows are not used yet (evacuation rows removed 6 Dec, Ivan's decision).
- [x] **Map balance, first step**: drift 0.15 m/s; drop boxes 20 to 8, 70% pay, no trust or healing.
- [ ] Play Mode: check the slower river looks alive and the south has trash to collect.
- [ ] Map balance, open: move Bank Sampah north-east, perk for main stations.
- [x] **HUD too cluttered** (30 Nov): handed to Niki (HUD remodel, see `plan_niki.md`).
- [x] Before Niki starts on the HUD: the 30 Nov changes are pushed.
- [ ] Review Niki's HUD mockup.
