# Report section: core systems and balance (Ivan)

Author: Stevanus Ivan Santoso (Ivan, `0706012410029`). Task I6 in `plan.md`. Numbers and symbols are from branch `feat/ivan-plan-finish` on 6 Dec 2026 (`f6fd0ed` through `0a378ad`).

## 1. Core Architecture & State Machine

| Subsystem | Scripts / Assets | Role in the game |
|---|---|---|
| Core game state | `RiverGameManager.cs` | Single source of truth for Rupiah, cumulative earnings, `Gunung Sampah` HP (`1,000,000` HP, `20` HP/bundle = `50,000` bundles), river bundle count (`3,000` start, `8,000` flood), `waterLevelY` (`1.40 m` overflow, `1.85 m` Sell-Lock, `2.45 m` flood), `Siaga 4..1`, repeating storms (`180 s` first, `45 s` duration, `300 s` cycle), `_WaterClarity` shader global, and 5 endings (`TrueSdgVictory`, `PartialSurvival`, `CompromisedOceanFlush`, `FloodFail`, `HealthFail`) |
| Tools & storage | `ToolCatalog.cs`, `KaliStorage.cs` | 20 tools across 3 hotbar roles (Serok, Capit, Ganco; 50% money trade-in; 6 top-tier tools require Plastik/Logam); 5 storage holders (`100` Hands, `500` Sack, `1,000` Gerobak, `1,200` Sampan, `3,000` Excavator); `KaliStorage.PengepulFlatPay` (`Rp 100` flat per bundle at `Gudang Pengepul`) |
| River math & banks | `RiverFlowBuoyancy.cs`, `KaliRiverBanks`, `KaliBundleField` | `130 m × 180 m` world (`MapScale = 0.125f`), `+Z` downstream drift, GPU-instanced trash bundles, per-2 m water edge measurement (`KaliRiverBanks`: `18.8` to `24.5 m` wide, re-scanned every `0.25 m` water level change) |
| Drawbridge & vehicles | `KaliDrawbridge`, `KaliPlayerController.cs` | `Jembatan Utama` leaves (`Jembatan_Daun_Barat`, `Jembatan_Daun_Timur`) lift `75°` when the excavator is within `14 m` and close beyond `17 m`; `Landasan Ekskavator` drives on land (`3.5 m/s`) and river (`2.5 m/s`) |
| Save system (v2) | `KaliSave.cs`, `RiverGameManager.Save.cs`, `KaliStartMenuController.cs` | Single autosave slot (`30 s` interval, pause, menu, quit); preserves clock, player position/view, boat/excavator ride, excavator pose, and `doneQuestIds` |
| HUD, menus & settings | `KaliHud.cs`, `KaliHud.Menus.cs`, `KaliTutorial.cs`, `KaliSettings.cs`, `KaliShop.cs`, `KaliMinimap.cs` | Runtime uGUI (`HUD_Kali`), Kopdes shop, minimap, 5-step tutorial, Pause & Settings menus, and `Canvas_StartMenu.prefab` Save v2 integration |
| Scene bake & QA | `MapJsonImporter.cs`, `kali-river-map.json`, `KaliCoreQaTests.*.cs` | Deterministic `Main.unity` level builder and headless EditMode QA verification suite |

## 2. Movement, Boat Navigation, 6s Unstuck & FPS Cap

- **Shaft reach adjustment (`f6fd0ed`)**: Updated `ShaftReachM = 0.30f` in `KaliPlayerController.cs`.
- **Bank-synced boat navigation (`416e9fe`)**: Previously, boat movement used the computed `RiverMath` width while trash spanned the measured `KaliRiverBanks` width. `KaliPlayerController.cs` now syncs boat navigation boundaries (`RiverNavEdges`, `IsPointInBoatChannel`, `ChannelPointNear`, `TryToggleBoat`, `ResolvePermittedMoveInBoat`, `StepMovement`) directly with `KaliRiverBanks`.
- **6-second stuck monitor & Pause unstuck (`416e9fe`)**:
  - `KaliPlayerController.cs` adds `StuckSecondsToUnlock = 6.0f`, `StuckMaxMoveDistance = 0.25f`, `IsStuckUnlocked`, `StepStuckMonitor(...)`, and `TryUnstuck()`.
  - When `IsStuckUnlocked` becomes true (player holds movement for `6.0 s` while moving `< 0.25 m`), `KaliHud.cs` displays `"Terjebak? Tekan [Esc] -> Saya terjebak"` in `keyHint`, and `KaliHud.Menus.cs` (Pause menu expanded to `592f`) unlocks `"Saya terjebak"`.
- **60 FPS frame rate cap (`416e9fe`)**: `KaliSettings.cs` adds `TargetFrameRate = 60` and `ApplyFrameRateCap()` (`QualitySettings.vSyncCount = 0; Application.targetFrameRate = 60`), invoked from `ApplyOnStart()`.
- **Tutorial replay & StartMenu Save v2 parity (`416e9fe`)**:
  - `KaliHud.cs` removes `PlayerPrefs.DeleteKey(KaliTutorial.PrefKey)` from `Build()`, exposes `KaliHud.Instance`, and adds public `RestartTutorial()`.
  - `KaliTutorial.cs` adds `ShowAgain()` (clears `kali_tutorial_done`, saves `PlayerPrefs`, calls `KaliHud.Instance?.RestartTutorial()`).
  - `"Tampilkan Tutorial Lagi"` is wired into both the Pause Settings menu (`KaliHud.Menus.cs`, expanded to `470f`) and the `Canvas_StartMenu` Settings subcard (`KaliStartMenuController.cs`).
  - `KaliStartMenuController.cs` implements Save v2 parity via `KaliSave.Read()`: `"Lanjutkan  [Enter]"` / `"Mulai  [Enter]"`, `"Tersimpan <savedAt>"`, cloned `Btn_NewGame` (`"Permainan baru  [N]"` with `3 s` 2-press confirm and `[N]` hotkey), and 4-vs-5 button layout.

## 3. Tools, Rigging, Cutscene & Prefabs Wiring

- **Missing shop icon (`f6fd0ed`)**: Added `Icon_Item_6.png` + `.meta` (GUID `41d38ce4f356a440d8d9e82025efe722`) in `unity/Assets/_Project/HudArt/Tools/`.
- **Regu Warga crew animations (`5433e75`)**: `KaliAmbientNpc.cs`, `KaliNpcBuilder.cs`, and `KaliCrewWorkers.cs` wire `PullFromRiver` (`pullFromRiverClip`, forward playback) and `Walk` (`walkClip`) onto crew workers.
- **Victory cutscene (`5433e75`)**: `KaliVictoryCutscene.cs` wires `SK_PlayerTPP.fbx`, `T_Villager_Palette_Ivan.png`, and `Idle` / `Talk_Gesture` clips via serialized fields populated at bake time.
- **Map importer & scene layout (`5433e75`, `0a378ad`)**:
  - `MapJsonImporter.cs` adds JC's 5 organic bundle names (`BanBekas`, `BatangPisang`, `EcengGondok`, `KasurKapuk`, `SandalSwallow`) to `NormalTrashNames`.
  - `MapJsonImporter.cs` adds `Canvas_StartMenu.prefab` to `NikiRootPrefabs` with stray cleanup.
  - `MapJsonImporter.cs` places `PF_Prop_SpillBarrierFloat.prefab` (`SpillBarrierFloat_1`, `SpillBarrierFloat_2`) flanking `Trash Boom Timur` and `PF_Prop_PumpGenerator.prefab` (`PumpGenerator_PosMedis`) behind `Pos Medis B3`.
  - `kali-river-map.json` moves `item_31` (`Pohon Kota Timur 2`) from `y: 500` to `y: 564`.
  - `MapJsonImporter.cs` runs `EnvServicePointMarks.Snap(hideMissing: false)` at bake time (`0a378ad`), and `Assets/_Project/Scenes/Main.unity` was re-baked cleanly (`buildings=42`, `jetties=2`, `bins=16`, `boats=2`, `npcs=26`, `rearTrees=161`, `backdrop=69`, `boundaries=4`).

## 4. Economy & Flood Balance Verification (`docs/playtest/river_loop_sim.py`)

Commit `d51febf` updated `docs/playtest/river_loop_sim.py` (`PENGEPUL_FLAT = 100` in `pay_built`) to match the live C# `Gudang Pengepul` flat payout (`Rp 100`/bundle across all 3 waste classes).

### `--preset built` (20 seeds) — All 8 Targets PASS

| Archetype | Win rate | Median time | Min time | Notes / Target check |
|---|---|---|---|---|
| **Idle (AFK)** | `0%` | Flood `1408 s` | — | Target `>= 1250 s`: **PASS** |
| **Careless** | `0%` | Flood `4725 s` | — | **PASS** |
| **Careful** | `100%` | `1951 s` | `1906 s` | Target `1680–2700 s`: **PASS** (seed 0 end `Rp 6,613,225`) |
| **Optimizer** | `100%` | `1948 s` | `1933 s` | Target `1680–2700 s`: **PASS** (seed 0 end `Rp 8,678,015`) |
| **Newcomer** | `100%` | `4067 s` | `3826 s` | **PASS** |
| **Dumper** | `100%` | `4581 s` | `4543 s` | `#9` bought `0%` (`<= 10%`): **PASS** |

### Additional Simulator Checks (`--sanity` & `boom` / Pompa Skimmer)

- **`--sanity`**: Idle `505.75 s`; pour rates `L0 = 0.80/s`, `L1 = 2.70/s`, `L2 = 12.00/s`, `L3 = 45.26/s`; oracle win `1000.2 s`.
- **Trash Boom (`boom`, live C# price `Rp 499,000`, sim constant `75,000`)**: Seed 0 Optimizer buying `boom` after `crew1` reaches `boom` at `368.2 s` (`Rp 499,000`) wins in `1953.0 s` with end `Rp 8,521,396`; yields `Rp 1,500 / 5 s` (`Rp 300/s`).

## 5. EditMode QA Results & Known Gaps

- **Headless Unity QA (`0d986b2`, `0a378ad`)**: Executed `KaliCoreQaTests.RunMainSceneCoreVerification` on `Unity 2022.3.46f1`:
  - Exit code `0`, `0` compiler warnings/errors, `0` failures.
  - Output: `[KALI QA] PASS: 53/53 core verification suites passed (5606 Assert calls).`
- **Known gaps**:
  - Automated EditMode QA and `river_loop_sim.py` verify rules and scene wiring, not human game feel; a full end-to-end human playthrough (including driving the excavator, lifting the drawbridge, and surviving storms/floods) is still pending (`plan.md` §1, §4).
  - Demo-laptop framerate measurement under `8,000` bundles and the Unity version decision (I5) are not yet reported.
