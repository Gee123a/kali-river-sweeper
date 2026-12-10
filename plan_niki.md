# AI Implementation Plan: Niki (VFX, UI & Narrative Lead)

## Update 6 December 2026: Wooden HUD Kit & Start Menu

- **Wooden HUD & Menus (`Kalkir.cs`, `KaliPlayerHudSetup.cs`, `KaliHud.cs`, `KaliHud.Menus.cs`, `KaliMinimap.cs`, `KaliStartMenuController.cs`, `T_HUD_Paper_Clean.png`):** Applied JC's wooden HUD kit (`T_HUD_Board`, `T_HUD_Sign`, `T_HUD_Rack`, `T_HUD_Nail`) plus an aged, disheveled parchment sprite (`UI/Sprites/T_HUD_Paper_Clean.png`, deckled edges, tea-stain wear, no top-center circle) across the in-game HUD (`Survival`, `Objective`, `Ecology`, `Rack`, `Aim`, `Station`, `KeyHintStrip`, `Flood`, `GeigerChip`, `Tutorial`, `Alert0`, `Toast0`), pause/settings/achievements/help menus, minimap/legend, and `Canvas_StartMenu` (`MenuCard` & `SubCard`). Adjusted proportions for `Ecology` (with continuous 3-span sagging rope anchored to screen top), `Rack`, `Survival`, `Objective`, `Tutorial`, `KeyHintStrip`, and center `Aim` popup padding.
- **Start Menu Logo & Scene Placement (`Canvas_StartMenu.prefab`, `Main.unity`):** Fixed `Logo_KALI` `m_Texture` GUID to match `T_Logo_KALI.png.meta` (`3b05361412405814b94a3056fa23944c`), and placed `Canvas_StartMenu.prefab` in `unity/Assets/_Project/Scenes/Main.unity` (with Ivan's permission).
- **Game Over End Screen (`KaliHud.Menus.cs`, `SdgImpactReportController.cs`):** Replaced the Laporan SDG end-of-run popup with a wood-and-parchment **GAME OVER** screen (red `"GAME OVER"` title, cause of loss for drowning/`TENGGELAM` vs flood limit/`BANJIR MELUAP`, plus `Main lagi` and `Menu utama`), while keeping Wesley's `KaliVictoryCutscene` for `TrueSdgVictory` followed by a clean `MISI SELESAI` card.
- **Excavator Prompt Cleanup (`KaliHud.cs`):** Removed the redundant center `[E] Turun dari ekskavator` popup while aboard the excavator (still shown in the bottom key hint strip).
- **Big Map Tag Proportions (`KaliMinimap.cs`):** Replaced 9-sliced `NewSheet` on `TitleTag` (`PETA ALUR · KALI`) and `OpenTag` (`[M] Peta besar`) with crisp ink-bordered `NewTag` pills (fixing the squished 9-slice paper and overhanging shadow) and scaled/repositioned `titleTag` and `compass` proportionally for the `[M]` big map view.
- **Toggleable Trash Hover Popups (`KaliSettings.cs`, `KaliHud.cs`, `KaliHud.Menus.cs`, `KaliStartMenuController.cs`):** Added persisted `Label Sampah` toggle (`Aktif` / `Mati`, default `Aktif`) in both Start Menu and Pause Menu Settings to hide or show the center trash hover popups (`Sampah Normal`, `Limbah medis`, `Drum Biohazard`).
- **Ecology Sign Padding & Pause Cleanup (`KaliHud.cs`, `KaliHud.Menus.cs`):** Shifted text/bars down inside `SignMountain` and `SignMonsoon` wooden signs (`26 px` side margin) so labels no longer hug the edges, and removed the `Pencapaian` button and Achievements panel from the Pause menu.
- **Team Portraits in Credits (`KaliStartMenuController.cs`, `UI/Resources/Credits/`):** Converted and square-cropped both Dosen (`Caecilia.png`, `Rudi.png`) and all 4 member photos (`Ivan.png`, `Wesley.png`, `Niki.png`, `JC.png`, 256×256) and built the `CreditsPanel` portrait layout under **Kredit Tim**.

## Update 6 December 2026: read this first

The build state, the open pull requests and the test results are in [plan.md](./plan.md) section 1; where this file conflicts with `plan.md`, `plan.md` wins. Below is Niki's status as of 6 December, copied from `plan.md`. "not reported" means nothing in the repository says it was done, so the owner should say.

**Pull `main`, let Unity re-import, and play once before you build on it.**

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

<details>
<summary>Update 1 December 2026 (old, kept for reference)</summary>

`main` on GitHub is at `677ae9f` and holds everything built so far (materials, Regu Warga crew, excavator driving, drawbridge, re-baked `Main.unity`). It compiles and passes 59/59 test groups, but **nobody has played it yet**. **Pull `main`, let Unity re-import, and play once before you build on it.** The master plan [plan.md](./plan.md) wins over anything older below; the tasks here are copied from it (everyone carries 13 points, **[open]** until you confirm).

**What changed in your area:** the HUD gained a materials line and the shop a Regu Warga crew card (both need the 16:9 and 16:10 layout pass, N4); the excavator now drives, so it needs prompts, splash and wake, and its engine sound (N1, `SFX_ExcavatorEngine` exists); the drawbridge shows the messages "Jembatan angkat dibuka" and "Jembatan angkat ditutup" through the normal notice line. Voices are paused: the Mac voice and the TTSMaker Javanese voices were rejected.

| ID | Task | Size |
|---|---|---|
| N1 | Excavator prompts, splash and wake effects, engine sound (X5) | M |
| N2 | SDG report leftovers: word wrap, `Row_6` overlap, old copy, "Misi Warga" *(verified clean on `main` `65eacfb`; pending end-of-run visual check)* | M |
| N3 | Sidang script for the 3-minute demo, matching the new rules | M |
| N4 | Screen layout at 16:9 and 16:10: tutorial, key hints, materials line, crew card, help sheet, flood panel *(code updated in `KaliHud.cs` & `KaliShop.cs`; pending 16:9/16:10 Play Mode check)* | M |
| N5 | Logo on the welcome screen; shadow frame-rate check *(`T_Logo_KALI.png` wired into `KaliStartMenuPrefabBuilder.cs`; pending `KALI > UI > Build Canvas_StartMenu` + 60 FPS shadow check)* | S |
| N6 | On-screen text for the B3 Geiger tick and flood siren *(added `GeigerChip` & `SIAGA 1/2 · SIRINE BANJIR` status in `KaliHud.cs`)* | S |
| N7 | Report: VFX, UI and narrative | M |
| N8 | Play check: a first-time player run; note every confusing moment | S |

</details>


---

## Read this first (2026-11-29)

**Ivan took over parts of your plan without asking you first**: the in-game HUD, menus, minimap, Kopdes shop and audio. **You then agreed (29 Nov) to use Ivan's versions.** No file of yours was deleted, but your audio package was changed in place, including five overwritten clips (`AMB_RiverCalm`, `BGM_KalimasTheme`, `SFX_EquipClick`, `SFX_StationFineBuzzer`, `SFX_StationPass`; your originals are in git history). What follows is the agreed state. *(30 Nov: the HUD layout and the welcome screen are yours again.)*

| Your item | In the game now | Your files |
|---|---|---|
| `Canvas_HUD`, `KaliHudController` | Ivan's `KaliHud` (shows the clock), `KaliMinimap` | kept, switched off |
| HUD layout (since 30 Nov) | `KaliHud`; **its layout is yours** | edit in `Scripts/Player/KaliHud.cs` |
| Start / pause / end menus (planned, not built by you) | Ivan's `KaliHud.Menus`; **the welcome screen is yours since 30 Nov** | none |
| `Canvas_ShopBankSampah`, `KaliShopController` | Ivan's `KaliShop` | kept, switched off |
| Audio package and `KaliAudioDirector` | Ivan's version, built on yours | moved to Ivan |
| Your restyle on `niki-shop` (`574e9ea`) | not merged, not shown | on your branch |

- When you made `574e9ea`, Ivan's commits from `cfcccef` on (including the new HUD) were not on GitHub, and the new shop did not exist yet. The audio move note and earlier shop edits were visible. Merging that branch now conflicts in `UI/Scripts/KaliShopController.cs`.
- `KaliHud` and `KaliShop` use your Lembar Kalkir colours and the fonts in `UI/Fonts`. Keep those fonts.
- **Your delivered work counts as your contribution:** `32a02d4`, `9e8f56b`, `29eda76`, `d1f1914`, `cbb65c5`, `cef1669`, `e547daf`, `8233d7b`, `b6db7ef`, `d8df205`, `574e9ea`.

**Still yours, no change:** the SDG report (Task 4A leftovers: word wrap, `Row_6` overlap, old "sampai monsun selesai" copy; Task 6E "Misi Warga"), the 4 VFX, the Sidang script (Task 5) and the villager dialogue lines (Task 6C).

### New assignment (2026-11-30): shadows

- [x] **Add shadows (URP & Lanterns).** Enabled Soft Shadows (`Low` PCF for 60 FPS), 4 shadow cascades, `120 m` shadow distance, and additional-light shadows (`1024` atlas) in `Settings/URP_KaliPipeline.asset`, plus `LightShadows.Soft` (`strength = 0.75`) on `PF_Lantern_Warung.prefab` and `KaliLightingPropsBuilder.cs`. *(Pending: Play Mode FPS check at 60 FPS target, notify JC on `Lighting/` change, and ask Ivan whether river trash in `KaliBundleField.cs` should cast shadows.)*
  - 30 Nov (Ivan): merged into `main`. `PF_Lantern_Warung` is not placed in the map (the warung prefab has its own bulb), so the lantern shadows have no visible effect.
- [x] **Badai VFX (`VFX_MonsoonRain`) readability & 60 FPS pass:** Switched `M_MonsoonRain.mat` to Transparent Alpha (`a = 0.62`), fixed the main rain emitter so droplets fall downward (`VelocityModule` world-space `(2.5, -24, 1.5)`, `startSpeed = 0`, `ShapeModule` at local `y = 0`) with `Stretched Billboard` (`startSize = 0.055`, `velocityScale = 0.08`, `lengthScale = 3.5`, `max = 900`, `rate = 650`), added concentric ring texture `Textures/T_RainRipple.png` + `Materials/M_RainRipple.mat`, and remodeled `VFX_MonsoonRain_Ripples` to Horizontal Billboard with `SizeModule` (`0.2 -> 1.0` over `0.45s` up to `0.26m` diameter), `ColorModule` alpha fade-in/out, and `rate = 220` (`max = 260`). Updated `MonsoonRainToggle.cs` so rain spawns at `Mathf.Max(followOffset.y, cam.position.y + 8f)` and ripples track `currentWaterLevelY + 0.04f`.

### New assignment (2026-11-30): welcome screen

- [x] **Build the welcome screen** in `UI/` as a prefab named `Canvas_StartMenu`, with an overview of the map: a live camera fly-over (recommended: Wesley's six points, table in `plan_wesley.md` Step 7C) or a pre-rendered image / video.
  - Delivered `UI/Scripts/KaliStartMenuController.cs`, `UI/Editor/KaliStartMenuPrefabBuilder.cs` (`KALI > UI > Build Canvas_StartMenu`), and `UI/Prefabs/Canvas_StartMenu.prefab` (`sortingOrder = 14`, URP depth/color + Skybox on `StartMenu_FlyoverCamera` looping Wesley's 6 Step 7C points while `Main Camera` is disabled, `CanvasGroup` toggled on `RiverGameManager.OnGameStateChanged` for `KaliGameState.Title`, `Mulai`/`Enter` calling `StartRun()`, `Panduan`, `Kredit`, `Keluar`). *(Verified in Play Mode; tell Ivan to place `Canvas_StartMenu.prefab` in `Main.unity`.)*
- Content: JC's logo (use plain text until it arrives), Mulai, Panduan, Keluar (Kredit if wanted), following `docs/DESIGN.md`.
- Hook-up, no change to Ivan's scripts: Ivan's title menu steps aside while an **active** object named `Canvas_StartMenu` exists. Keep that object active and hide its contents (CanvasGroup) outside `KaliGameState.Title`. Listen to `RiverGameManager.OnGameStateChanged`.
- Mulai and the Enter key must call `RiverGameManager.Instance.StartRun()` (Ivan's Enter shortcut stops working while your screen exists). The `H` guide stays Ivan's: use canvas sorting order `14` so the guide draws above your screen.
- Animate with unscaled time, use your own camera for the fly-over and switch it off when the run starts. Do not edit `Main.unity`; tell Ivan to place the prefab.

### New assignment (2026-11-30): HUD remodel, less clutter

- [/] **Slim down the in-game HUD.** Merged the top-right `Ledger` (Kas, Warga trust, Muatan bar, and Normal/Medis/Bio counts) into the bottom-left `Rack` (`Rak alat`) sheet, removed the water level / Siaga gauge from `Survival` so it focuses on HP + swim stamina (stamina stacked above HP), moved `Survival` to the bottom-right, shifted `Objective` + `[H] Panduan` up to the top-left, and increased outer HUD safe-area margins (`52 px` all sides) in `Scripts/Player/KaliHud.cs`. *(Next: check in Play Mode / get Ivan's OK, confirm whether the trust line stays, reduce pop-ups, and run `KALI QA` HUD suite.)*
  - 30 Nov (Ivan): the KEJERNIHAN cell is removed from the top bar, which now has two cells (401 wide, centred). The value still drives the water colour, sky, villager lines and report.
  - 30 Nov: the slot 4 decision is made. The tool rack now has 3 cards and is 657 wide (was 872).
- [/] **Reduce pop-ups**: Reduced red alerts from 2 stacked cards to **1 most-urgent alert** (`Drowning/Stamina > Biohazard > Sell-Lock`, hidden when safe) and toasts from 3 centered cards to **1 off-center toast** tucked under the top-right minimap, filtering out redundant sale/cargo/tool-switch toasts in `Scripts/Player/KaliHud.cs`. *(Pending: Play Mode check & `KALI QA` HUD suite.)*
- Show Ivan a mockup and get a yes before building.
- You may edit the layout in `Scripts/Player/KaliHud.cs` (Ivan's folder). Keep its public fields and the element names the tests use (`Pickup`, `Clock`), and run the `KALI QA` HUD suite. Game rules, menus, minimap and shop stay as they are.
- **Pull `main` first:** the 30 Nov changes, including the patches that change HUD files, are pushed.
- Wait for Ivan's decision on the 4th tool slot: the rack may have 3 slots instead of 4.

**Agreed split:** the pause and end menus, minimap, shop and audio are Ivan's; the HUD layout is yours again (30 Nov), its game logic stays Ivan's. Do not build the items below tagged **[now Ivan's]**, and ask Ivan before changing those screens. Do not merge the `niki-shop` restyle; if you merge `main` into that branch, take `main`'s `KaliShopController.cs`.

> **Instructions for AI**: You are the dedicated AI Unity VFX & UI assistant for **Nicholas Gerwin Mawardji (Niki)** on **KALI: Indonesian River Sweeper** (`Unity 2022.3.46f1 LTS URP`). Work strictly inside `VFX/` and `UI/`. Read Ivan's C# event signatures in `RiverGameManager.cs` before wiring any Canvas or Particle script so UI and VFX subscribe cleanly with zero merge conflicts.

---

## 1. Identity & Scope Boundaries

- **Owner**: Nicholas Gerwin Mawardji (Niki)
- **Student ID**: `0706012410015`
- **Track**: URP VFX Systems, uGUI / TextMeshPro Interfaces & Sidang Demo Flow
- **Unity Version Alignment**: Current workspace operates on Unity `2022.3.46f1 LTS`. To address `CVE-2025-59489` security vulnerabilities, team will coordinate either upgrading to patched Unity `2022.3.67f2` or migrating to patched Unity 6 (`6000.0.58f2+` / `6000.3.29f1 LTS`) prior to final build packaging.
- **Git Contributor Hygiene**: Local personal git author commits only. Zero AI bot author attribution, zero `Co-Authored-By` trailers.
- **Primary Deliverables**:
  1. 4 VFX prefabs inside `Assets/_Project/VFX/`: `VFX_MonsoonRain`, `VFX_WaterSplashMuddy`, `VFX_MethaneSludgeBubbles`, `VFX_TrashAvalanche`.
  2. 3 Responsive UI Canvases inside `Assets/_Project/UI/`: `Canvas_HUD` **[now Ivan's]**, `Canvas_ShopBankSampah` **[now Ivan's]**, `Canvas_SDGImpactReport` (yours).
  3. Audio clips and mixer triggers **[now Ivan's]** *(moved to Ivan on 2026-11-29; you agreed afterwards)*
  4. Polished 3-minute Sidang live presentation script aligned to the normal-play demo flow (`T` time-of-day cycle).

### Allowed Files & Directories (READ & WRITE)
- `unity/Assets/_Project/VFX/**`
- `unity/Assets/_Project/UI/**` (including UI glue scripts inside `UI/Scripts/` subscribing to `RiverGameManager.Instance`)

### Strictly Forbidden (DO NOT MODIFY OTHER FOLDERS)
- `unity/Assets/_Project/Scripts/**`, `Data/**` *(Owned by Ivan - subscribe via public events only)*
- `unity/Assets/_Project/Props/**`, `Rigging/**`, `Lighting/**` *(Owned by JC)*
- `unity/Assets/_Project/Environment/**`, `Shaders/**` *(Owned by Wesley)*
- `unity/Assets/_Project/Audio/**` *(Ivan's since 2026-11-29)*

### Context Files to Read
1. `AGENTS.md` (Public C# event signatures in `RiverGameManager.cs`)
2. `docs/DESIGN.md` (Exact `Siaga 4 -> 1` alert colors `#22C55E`, `#FACC15`, `#F97316`, `#F43F5E`)
3. `docs/HUD_SPEC_NIKI.md` (*Lembar Kalkir Zona Cahaya*: `#F4F2EC` 90% vellum ground, `#E11D8F` dichroic alert accent, `Barlow Condensed` + `IBM Plex Mono`, empty bottom-left & bottom-center while sailing, `BC_StationDockSheet` `[1][2][3][E]` inside station zone, interactive preview `docs/hud_reference_lembar_kalkir.html?preview=1`)
4. `docs/PRD.md` (3 Choices, 3-class waste hazards, surface swimming/stamina/drowning, 3 stations vs Pengepul, Sell-Lock/`Q` dump, 5 Endings, SDG targets 6.3 / 11.5 / 14.1)

---

## 2. Public C# Event Contracts (`RiverGameManager.Instance`)

Your UI & VFX components subscribe cleanly to these public members in `RiverGameManager`:
- `OnStateChanged` (`Action`, throttled ~10 Hz on continuous ticks): Refresh HUD metrics whenever player scoops trash, trades/gets fined at stations, suffers Medical prick or Biohazard DoT, unlocks tools, or flood level changes.
  - **Health & Hazards**: `playerHealth` / `maxPlayerHealth` (`0..100`), `swimStamina` / `maxSwimStamina` (`0..100`), `SwimStaminaNormalized`, `isPlayerSwimming`, `IsSwimming`, `IsDrowning`, `IsBiohazardDotActive`, `BiohazardGraceRemaining`, `infectionIncidents`.
  - **3-Class Cargo & Economy**: `rupiah`, `cumulativeEarnings`, `cargoCount` / `cargoCapacity`, `normalCargo`, `medicalCargo`, `biohazardCargo`, `wrongDiscardCount`, `totalFinesPaid`, `unpaidFineDebt`, `pengepulHazardDumped`.
  - **Linear Water Rise & Monsoon**: `currentWaterLevelY` (`-0.25m` to `2.45m+`), `IsBankOverflowing` (`>= 1.40m`), `IsSellLocked` (`>= 1.85m`), `floodPressure`, `SiagaLevel` (`4..1`), `waterClarity`, `gunungSampahHealth`, `monsoonCountdownRemaining` (`MM:SS` timer), `communityTrust`, `medicalWasteSecured`, `biohazardWasteSecured`.
  - **Tools & Unlocks**: `equippedToolIndex` (`1..20`), `highestUnlockedToolIndex` (`1..20`), `EquippedTool`, `IsToolUnlocked(int)`, `IsToolOwned(int)`, `galahUnlocked`, `sampanUnlocked`, `trashBoomActive`, `excavatorUnlocked`, `kampungBinsInstalled`.
- `OnToolUnlocked` (`Action<ToolDefinition>`) & `OnEquippedToolChanged` (`Action<ToolDefinition>`): Drive Kopdes milestone-availability toast (`"Alat Baru Tersedia di Kopdes"`; bought via `BuyTool(int)`, no free auto-equip) and bottom tool badge updates.
- `OnHazardOrAlert` (`Action<string msg, bool isDanger>`) & `OnStationAuditReceipt` (`Action<StationAuditReceipt>`): Show immediate warning banner on Medical needle prick, Biohazard DoT, swim stamina / drowning alert, wrong-station fine, or Sell-Lock block.
- `OnWeatherChanged` (`Action<bool isMonsoonStorm>`): Enables/disables `VFX_MonsoonRain` and storm ambient sound. Storms now repeat (fires on/off several times per run).
- **Task 6F note:** the HUD `MONSUN` timer (`monsoonCountdownRemaining`) is no longer a run countdown: seconds to the next storm while calm, seconds left during a storm. `PartialSurvival` is unreachable, so `SdgImpactReportController` body copy that says "sampai monsun selesai" (lines ~129 and ~133) is stale.
- `OnWaterSplash` (`Action<Vector3 pos>`): fired when player scoops trash, paddles, or enters/swims in water; subscribe `WaterSplashEffect` here.
- `OnGunungTierBreached` (`Action<Vector3 pos>`): fired when `DamageGunungSampah()` breaks a dam tier; subscribe `TrashAvalancheEffect` here.
- `OnEndingTriggered` (`Action<GameEnding ending>`) & `OnEndingWithDiagnosisTriggered` (`Action<GameEnding, string>`): Displays `Canvas_SDGImpactReport` tailored to **`TrueSdgVictory`**, **`PartialSurvival`**, **`CompromisedOceanFlush`**, **`FloodFail`**, or **`HealthFail`** using `recycledKg`, `flushedKg`, `medicalWasteSecured`, `biohazardWasteSecured`, `totalFinesPaid`, `pengepulHazardDumped`, `communityTrust`, and `ComputeSdgScorecard()`.
- `KaliPlayerController` (`OnNearbyHubChanged`, `Action<bool isNear, DiscardStationType stationType, bool isKopdes, string hubName>` + `OnNearbyDermagaChanged`, `Action<bool isNear, bool isInBoat, string dermagaName>` + `OnSwimStateChanged` `Action<bool isSwimming>` + read-only `HasNearbyHub`, `NearbyStationType`, `NearbyIsKopdes`, `NearbyHubName`, `HasNearbyDermaga`, `NearbyDermagaIsInBoat`, `NearbyDermagaName`, `IsSwimming`): Emitted at ~10 Hz / on transitions when entering/exiting a station, Koperasi Desa (Kopdes), Dermaga boat port, or river swim state.
- `RiverMath` (`RiverFlowBuoyancy.cs`): World bounds `MinWorldX = -65f`, `MaxWorldX = 65f`, `MinWorldZ = -90f`, `MaxWorldZ = 90f` (`130m x 180m`).

---

## 3. Milestone Tasks (Prioritized)

### Merged to `main` (`a982cb1`)
- [x] `4 URP VFX Prefabs & Event Scripts (Assets/_Project/VFX/)`: `VFX_MonsoonRain` (`OnWeatherChanged`), `VFX_WaterSplashMuddy` (`OnWaterSplash`), `VFX_MethaneSludgeBubbles`, `VFX_TrashAvalanche` (`OnGunungTierBreached`) - auto-placed by `MapJsonImporter.cs`.
- [x] `Canvas_HUD` Core + Sprites + Minimap (`UI/Prefabs/Canvas_HUD.prefab`, `UI/Scripts/KaliHudController.cs`): Barlow Condensed + IBM Plex Mono, `UI_Vellum9Slice`, `UI_Hatch45_Tile`, `UI_CrossHatch90_Magenta`, `UI_Contour`, `UI_Chevron`, HP ramp cells, Siaga dot/ruler, clarity fill, cargo counts, and alerts.

### Priority 1: MVP Blockers (Selesai di branch Niki — siap push ke `niki-vfx`)
- [x] **Task 1A: Wire `BC_StationDockSheet`, Minimap `RiverMath` & 720p/TMP Fixes**: subscribed `KaliHudController.cs` to `KaliPlayerController.OnNearbyHubChanged` and `OnNearbyDermagaChanged`, wrapped `DENDA` / `[E] JUAL SEMUA` onto 2 lines (`96x40px`, auto-size) for `1280x720`, wired `BiohazardGraceRemaining` to `Image.Type.Filled`, anchored `UI_Contour.png` to `RiverMath` with solid `B/M/K/P` + outline `KD` (Kopdes) pin & `DAM` at `y = 237.5`, regenerated 8.4 MB SDF fonts (`BarlowCondensed-Bold` & `IBMPlexMono-SemiBold`), and imported `Assets/TextMesh Pro/` (TMP Essentials). *(Run `Build HUD Sprites` + `Build Canvas_HUD` in Unity before final push.)*
- [x] **Task 1B: Build `Canvas_SDGImpactReport` (`SdgImpactReportController.cs`, `Canvas_SDGImpactReport.prefab`)**: initial ending/victory modal covering core 4 endings (`TrueSdgVictory`, `CompromisedOceanFlush`, `FloodFail`, `HealthFail`; `PartialSurvival` added in Task 4A), summarizing recycled vs flushed kg, Medical/Biohazard secured, wrong-station fines, Pengepul hazard dumps, and **SDG 6.3 / 11.5 / 14.1** educational verdict.

### Priority 2: Economy Shop, Audio & End-Run SDG Parity
- [ ] **Task 2: `Canvas_ShopBankSampah` + `KaliShopController` (`Assets/_Project/UI/`)** *(partial: prefab, controller, `GraphicRaycaster`, `OnShopRequested` subscription and shop calls done; left `TriggerEmergencyFlush` hook)*: build `KaliShopController.cs` + `Canvas_ShopBankSampah.prefab` (`Sort Order = 20`, with `GraphicRaycaster`) for `Koperasi Desa (Kopdes)` & stations: **[now Ivan's]** `KaliShop` replaced it (`9f702aa`).
  - [x] Subscribe to `KaliPlayerController.OnShopRequested` (`[E]` at `Koperasi Desa / Kopdes`), replacing the temporary `[1-4]` Kopdes keyboard fallback in `KaliPlayerController.cs`.
  - [ ] Wire 20-tool shop (`BuyTool(int)`, `SelectTool(int)`, `IsToolUnlocked(int)`, `IsToolOwned(int)`, reading `ToolDefinition.UnlockRupiah`), `BuyKampungBins()` (`RiverGameManager.KampungBinsCost`), `BuyUpgrade(UpgradeTier)` (`RiverGameManager.GetUpgradeCost(UpgradeTier)`), and Choice A/C `TriggerEmergencyFlush()`. (partial: done BuyTool, SelectTool, IsToolUnlocked, IsToolOwned, GetToolPrice, BuyKampungBins, BuyUpgrade in KaliShopController; left TriggerEmergencyFlush UI hook)
  - *Dependency*: Uses Ivan's `RiverGameManager` & `KaliPlayerController.OnShopRequested` already in `main`; notify Ivan once merged so `Main.unity` is re-baked and the fallback notice can retire.
- **Task 3: Audio** *(moved to Ivan on 2026-11-29; open items are now R5-I1 to R5-I5)* **(`Assets/_Project/Audio/`)** *(partial: ambience, siren, Geiger, prick, splash, buzzer and unlock chime wired in `KaliAudioDirector`; left kids laughter bank)*: create/wire ambient & SFX clips with clean event subscriptions (zero per-frame polling): **[now Ivan's]**
  - [x] Calm river ambience loop vs heavy monsoon rain loop (`OnWeatherChanged`).
  - Kids laughter ambient bank SFX *(moved to Ivan on 2026-11-29, R5-I5)*
  - [x] Medical needle-prick warning SFX (`OnHazardOrAlert` / prick), Biohazard Geiger warning ticks (`IsBiohazardDotActive` / `BiohazardGraceRemaining`), and `Siaga 2 / 1` flood siren.
  - [x] Wet scoop splashes (`OnWaterSplash`), wrong-station fine buzzer (`OnStationAuditReceipt`), and tool unlock chime (`OnToolUnlocked`).
  - *Dependency*: Subscribes to Ivan's `RiverGameManager` events + optional kid-zone anchors from Ivan's Ambient NPC system (`plan_ivan.md`).
- [x] **Task 4A: `Canvas_SDGImpactReport` — `PartialSurvival` + `"Main Lagi"` Button (`UI/Scripts/SdgImpactReportController.cs`, `UI/Prefabs/Canvas_SDGImpactReport.prefab`)**:
  - [x] Add `GameEnding.PartialSurvival` headline/body/SDG verdict in `FillCopy()` and update stale `"sampai monsun selesai"` copy for the repeating-monsoon loop.
  - [x] Add `GraphicRaycaster` + `"Main Lagi"` button wired to `RiverGameManager.Instance.RestartRun()`, auto-hide on `activeEnding == GameEnding.None` and `OnGameStateChanged != Ended`.
  - [x] Fix `TMP_EndingBody` word wrap/auto-sizing and `Row_6` / `TMP_Sdg63` spacing; surface `ComputeSdgScorecard()` rank (`S/A/B/C/F`), `Rupiah`, `Tools Unlocked / 20`, and `infectionIncidents` parity.
  - *Dependency*: Consumes Ivan's `RestartRun()` & `ComputeSdgScorecard()` (already on `main`).

### Priority 3: HUD P0 Fixes & Sidang Demo Flow
- [ ] **Task 4B: HUD P0 Fixes (`UI/Scripts/KaliHudController.cs`, `HudMapLayout.cs`, `KaliHudPrefabBuilder.cs`)** *(partial: hatch mask, biohazard strip, alert strip, dock keys and toast queue done in code; left minimap alignment, `Box_Cleared` width and toast ellipsis; Play Mode not tested)*: **[now Ivan's]** `KaliHud` replaced `Canvas_HUD` (`0a725d4`).
  - [ ] Wire `Img_Hatch45Fill` (`Gunung Sampah`) via `RectMask2D` over tiled `RawImage` driven by `gunungSampahHealth`, and widen `Box_Cleared` so `"GUNUNG SAMPAH"` never spills onto hatch. (partial: `RectMask2D` fill driven by `gunungSampahHealth` done; `Box_Cleared` width needs a visual check)
  - [x] Fix `Strip_BiohazardTimer`: replace stretched `Image.Type.Filled` with tiled `RawImage` + `RectMask2D`, add `"BIOHAZARD · KE KARANTINA (K)"` label, and keep bar visible in `"PAPARAN AKTIF!"` state when `IsBiohazardDotActive == true` (instead of hiding at `0s`). (Done: `Mask_CrossHatch90` `RectMask2D` over a tiled `RawImage` from `Texture()`, both labels incl. `PAPARAN AKTIF!` in `KaliHudController`.)
  - [x] Wire `OnHazardOrAlert(string msg, bool isDanger)` into a visible contextual alert strip (stop dropping medical pricks, wrong-station fines, Sell-Lock, and `#13` dredge blocks).
  - [x] Fix `BC_StationDockSheet`: hide `[1][2][3]` discard keys at `Kopdes` & `Dermaga` (`[E] Buka Kopdes`, `[E] Turun/Naik Sungai`), add clear `#F4F2EC` vellum box behind `DENDA` (`#B50E6F`), and sync `player.HasNearbyHub` immediately inside `TrySubscribePlayer()`.
  - [ ] Fix minimap coordinate alignment (`HudMapLayout.cs` matching `MapJsonImporter.cs` `(item.x, item.y)` origins) and add FIFO queue + word-wrap/ellipsis for `OnToolUnlocked` toasts. (partial: done FIFO toast queue and word wrap; left minimap alignment check and ellipsis)
  - *Dependency / Coordination*: Resolve open spec decisions with Ivan (Equipped Tool `#XX` pill vs transient toast, 4-pin vs 6-pin minimap legend) and apply P1/P2 uGUI hygiene (`raycastTarget = false` on non-interactive graphics, `Layer 5 (UI)`, zero-alloc `TMP_Text.SetText`, safe-area fitter) if time permits.
- [ ] **Task 5: 3-Minute Sidang Script with `T` Time-of-Day Demo (`docs/SIDANG_DEMO_SCRIPT.md`)**: finalize/sync the Bahasa Indonesia 3-minute live Sidang presentation script covering cleanup -> Kopdes -> **`T`** time-of-day cycling (`Golden Hour 17:24 -> Dusk 18:40 -> Night 22:00 -> Dawn 05:50 -> Noon 12:00`) -> `Siaga` HUD warnings -> `Canvas_SDGImpactReport` (`PartialSurvival` vs `TrueSdgVictory`).
  - *Dependency*: Reconcile baseline in `agy/sidang-play3d` with Ivan's final `Main.unity` bake and ALP report (`plan_ivan.md` Task 6).

---

### New River Loop (do next; master plan: [plan.md](./plan.md))
Phases 1 and 2 are built in code. Numbers are in [plan.md](./plan.md).
- [ ] **R2-N1 HUD**: mountain HP counter (1,000,000), river fill meter, storage meter showing which storage is active; remove Gunung dredge wording. **[now Ivan's]** built in `KaliHud`.
- [ ] **R2-N2 Shop**: lift per click, source (Kopdes / quest / easter egg, locked reason), warning "lifts more than you can carry", sack upgrade. **[now Ivan's]** built in `KaliShop`.
  - Ivan's Phase 2 added a tiny `TODO(Niki)` shop edit: lift per click, over-capacity warning and the sack button. Open: source / locked reason. Old Trash Boom text still says Rp 2.500 per 4 s (code: Rp 1.500 per 5 s).
  - HUD strip still says selling is locked in high water, but Gudang Pengepul now stays open.
- [ ] **R3-N1 Truck UI**: call prompt, arrival countdown, payment toast. *(waiting: the truck itself is not built)*
- [ ] **R4-N1 Quest and easter egg notices** (extends Task 6B Quest HUD). Quests and eggs are built: subscribe to `KaliQuestManager.OnQuestStarted/Progress/Completed/Failed` and `KaliEasterEgg.OnCollected`; today an IMGUI tracker stands in. **[now Ivan's]** quest line and toasts are in `KaliHud`.
  - Shop still shows Beli buttons for quest tools (#10, #12, #13, #18) and egg tools (#5, #16, #19); buying is refused. Show their source instead (`ToolCatalog.SourceOf`).
- **R5-N1 Audio** *(moved to Ivan on 2026-11-29 as R5-I4)* **[now Ivan's]**

### Priority 0-A: Core Mechanics v2 UI ([docs/MECHANICS_SPEC.md](./docs/MECHANICS_SPEC.md) §B, C, F)
- [ ] **Task 7A: Restyle what Ivan ships functional-first**: Accepts card replacing the `[1][2][3]`/DENDA dock sheet (station name, accepted class icon + price, cargo preview from `GetDepositPreview`; pink only for real harm like Pengepul hazards); 4-slot hotbar HUD bound to `OnHotbarChanged` (icon, name, reach/batch, prick %); shop trade-in slot picker + upgrades tab polish; objective pill bound to `OnObjectiveChanged`. Ivan made minimal edits in `KaliHudController.cs` / `KaliShopController.cs` marked `TODO(Niki)` — pull first to avoid conflicts. **[now Ivan's]** station sheet and tool rack are in `KaliHud`, trade-in in `KaliShop`.

- [ ] **Task 7B: Start, Pause & End menus + one visual system ([MECHANICS_SPEC.md](./docs/MECHANICS_SPEC.md) §I)**: `Canvas_StartMenu` (Mulai/Kontrol/Kredit/Keluar over a river fly-over), `Canvas_PauseMenu` (Lanjut/Kontrol/Pengaturan volume+sensitivity/Ulang/Keluar ke Menu), extend `Canvas_SDGImpactReport` (all 5 endings, rank, quests, Main Lagi/Menu). All bound to Ivan's `RiverGameManager.State` / `OnGameStateChanged` (replace his IMGUI fallback). Restyle the shop + Accepts card + role hotbar (role icon per slot, greyed "Beli di Kopdes" when empty) so every screen uses the same `docs/DESIGN.md` fonts, panels, colors and buttons. **[now Ivan's]** basic menus are in `KaliHud.Menus`; volume and sensitivity settings and the title fly-over are not built. Extending the SDG report stays yours. *(2026-11-30: the start / welcome screen is yours again, see the new assignment; pause and end menus stay Ivan's.)*

### Priority 0: Progression & Village Life — Dialogue, Quest HUD & Audio
Spec: [docs/PROGRESSION_REDESIGN.md](./docs/PROGRESSION_REDESIGN.md). Goal: rewards are EARNED (trust tiers + quests), the village reacts and talks, and the SDG win is reachable for good play.
- [ ] **Task 6A: Dialogue UI (`UI/`)**: world-space speech bubble + `[E] Bicara` prompt, 1–2 lines, auto-hide after 4 s; subscribes to Ivan's `KaliNpcInteractable` events (no per-frame polling). **[now Ivan's]** speech bubbles are in `KaliHud`.
- [ ] **Task 6B: Quest HUD**: quest tracker pill (title + progress `2/3` + timer), "!" marker sync, Quest Complete / Failed stamp, **one** "Tier Baru Terbuka!" banner per tier (replaces 20 tool toasts), Kepercayaan Warga bar with tier ticks 30/50/70/85, combo "Setoran Bersih ×N" chip. **[now Ivan's]** a quest line is in `KaliHud`; the tier banner and combo chip were dropped with those features.
- [x] **Task 6C: Bahasa script (`KaliNpcDialogue` line table, deliver as text/CSV for Ivan)**: delivered at `docs/NPC_DIALOGUE_KALI.csv` covering all 5 named villagers (`Pak RT`, `Bu Siti`, `Pak Darto`, `Raka`, `Mbok Nah`) × 5 states (`calm`, `dirty`, `storm`, `high_trust`, `low_trust`) + quest offer/progress/done/fail lines (including `npc_chatter_east_warung`; `evakuasi` rows removed 6 Dec, Ivan's decision), Es Teh service lines, and 4 chatter gossip pairs.
  - Wired into the game on 30 Nov. Keep editing `docs/NPC_DIALOGUE_KALI.csv`, then tell Ivan: the game reads a copy (`Data/Resources/`) and a test fails until it is refreshed. Not used yet: fail and gossip rows.
- **Task 6D: Village audio** *(moved to Ivan on 2026-11-29, R5-I3 and R5-I5)* **[now Ivan's]**
- [x] **Task 6E: SDG report**: add "Misi Warga" section (quests done, trust tier) to `Canvas_SDGImpactReport` (`Row_10` `"Misi Warga selesai"` from `KaliQuestManager.Instance.IsDone(i)` / `KaliQuestCatalog.All.Length`, `Row_11` `"Status kepercayaan warga"` from `communityTrust` tiers; note: best combo was dropped with the combo chip).
- [x] **Low-Health Red Border Vignette (`UI/Scripts/LowHealthVignette.cs`)**: runtime ScreenSpaceOverlay red border vignette (`sortingOrder = 15`, `raycastTarget = false`) that fades in below 40% HP, pulses below 25% HP or while drowning, and briefly flashes on sharp damage hits without touching `Main.unity` or `Scripts/`.

### Status After Playtest-2 Sync (history from 28 Nov, outdated: see "Read this first")
- Done in code: Task 1B (report `PartialSurvival`), Task 4A copy/Main Lagi/auto-hide/raycaster/scorecard rank, HUD dock keys, alert strip and biohazard strip (4B), Task 2 shop subscription and calls, Task 3 ambience/siren/Geiger/prick/splash/buzzer/unlock SFX.
- Partial: Task 2 (`TriggerEmergencyFlush` hook), Task 4A (word wrap, `Row_6` overlap), Task 4B (minimap alignment, `Box_Cleared` width, toast ellipsis), Task 6C (line table).
- Not started: Task 5 Sidang script (`docs/SIDANG_DEMO_SCRIPT.md` absent), Task 6A dialogue bubble on `KaliNpcInteractable.OnSpoke`, Task 6B quest HUD (needs `KaliQuestManager`), Task 6E "Misi Warga", Task 7A restyle, Task 7B Start/Pause menus. Ivan's IMGUI fallbacks stay active until these land.
- Audio items (Task 3, 6D) are Ivan's now.

## 4. Verification & Live Sidang Talking Points
- Test every UI panel at `1920x1080` and `1280x720` with zero overlapping text.
- Be ready to explain VFX particle emission/collision parameters, how C# events drive the `Siaga` warning feedback without polling every frame, and how `Canvas_SDGImpactReport` proves SDG consequences (**10% Problem & Message + 10% Presentation**).

## Note from Ivan (2026-11-29 playtest, history in order; the current state is at the top)
HUD was too crowded, so `MapJsonImporter.ApplyPlaytestLayout` overrides your `Canvas_HUD` in the scene (prefab untouched): TL/TC/TR sheets at 0.85, `BR_VellumHydroMap` moved to top-right under the cargo ledger at 0.6. Tell Ivan if you redo the layout so the override can go.
`KaliMinimap` (player-centred, `[M]`/`[N]`) now replaces `BR_VellumHydroMap`, which the importer hides. The shop's quest-tool entries are ordinary purchases again.
`KaliMinimap` now uses your Lembar Kalkir style and the two project TTF fonts.
`KaliHud` (Codex's design, your Lembar Kalkir tokens and fonts) now draws the in-game HUD and menus; `Canvas_HUD` is switched off in the scene (prefab kept). Shop and SDG report are still yours and unchanged.
Shop (`KaliShopController`): statuses are now `TIDAK DIJUAL` / `KURANG Rp` / `BELI`, no `TERKUNCI`; three prefab descriptions are overridden at runtime because they were wrong (bins 20%, boom Rp 1,500 per 5 s, Galah not sold). Please fix the builder strings when you next touch it.
Shop replaced (2026-11-29, user-approved mockup): `KaliShop` on `HUD_Kali` (code-built, your Lembar Kalkir tokens) is the shop now; `Canvas_ShopBankSampah` is switched off in the scene (prefab and controller kept, not used). Ask Ivan before editing the shop. Paper UI sounds: call `KaliCues.Play(KaliCue.…)` from new panels.
Your Kopdes report (service zone too far from the shop) is fixed: the zone now sits in front of the counter.
Ivan's choice (2026-11-29, after comparing renders): keep `KaliHud` rather than the `niki-shop` restyle (`574e9ea`). You agreed on 29 Nov. `KaliHud` now shows the in-game clock.
