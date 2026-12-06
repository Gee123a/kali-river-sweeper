# Playtest Fixes & Verification Tracker (2026-12-06)

- **Branch**: `feat/playtest-physics-fixes`
- **Worktree**: `/Users/mynamegee/kali-playtest-fixes-wt` (branched from `origin/main` @ `ab3a6e7`)
- **Date**: `2026-12-06`

---

## Section A: JC Checklist & PR Merge Status Verification

> Status legend: `[ ]` Pending verification / implementation, `[x]` Verified / complete.

| # | Status | Item | Verification Notes |
| --- | --- | --- | --- |
| A1 | `[x]` | Re-bake `Main.unity` (Ibu, bapak tua, crowd looks, Walk, angry reaction). | Verified in `ab3a6e7`: `SK_VillagerNPC_Ibu.fbx` / `SK_VillagerNPC_Tua.fbx` + `walkClip` (`Walk`) + `angryClip` (`Angry_Shake` on 8 `Standard` NPCs) baked across 26 `KaliAmbientNpc` in `Main.unity`. |
| A2 | `[x]` | Wire `SK_PlayerTPP` into `KaliVictoryCutscene`. | Verified in `ab3a6e7`: `KaliVictoryCutscene.cs` (`guid: ce2af7811c694536be778a5f53d33b16`) wired via `MapJsonImporter.cs` and baked into `Main.unity`. |
| A3 | `[x]` | Lower `ReachesShaft` threshold (`0.42 m` -> `0.30 m`). | Verified in `ab3a6e7`: `KaliPlayerController.ShaftReachM = 0.30f` (`f6fd0ed`). |
| A4 | `[x]` | Wire `PullFromRiver` into `KaliCrewWorkers`. | Verified in `ab3a6e7`: `KaliCrewWorkers.cs` wires `src.pullFromRiverClip` (`pullPlayReverse = false`) and `walkClip` (`5433e75`). |
| A5 | `[x]` | Update `J6`, `J7`, `J8` status in `plan.md` (`J6` and `J7` still say "not reported"). | Synced in `plan.md` (`J6` Done, `J7` Automated playcheck done / human run pending, `J8` Wired `5433e75`) + `JC_PROPS_RIGGING_LIGHTING.md` pre-merge notes updated. |
| A6 | `[x]` | Add 5 new organic bundle names (`BanBekas`, `BatangPisang`, `EcengGondok`, `KasurKapuk`, `SandalSwallow`) to `NormalTrashNames` & re-bake `Main.unity`. | Verified in `ab3a6e7`: all 5 names present in `MapJsonImporter.NormalTrashNames` and baked into `Main.unity` (`5433e75`, `0a378ad`). |
| A7 | `[x]` | Place `PF_Prop_SpillBarrierFloat` and `PF_Prop_PumpGenerator` on the map. | Verified in `ab3a6e7`: `SpillBarrierFloat_1`, `SpillBarrierFloat_2`, and `PumpGenerator_PosMedis` placed via `MapJsonImporter.cs` and baked into `Main.unity`. |
| A8 | `[ ]` | Check 20 m villager and bundle readability note. | _Pending human Play Mode_ |

---

## Section B: Playtest Feedback & Physics/Gameplay Issues

| # | Status | Issue / Feedback | Category | Notes |
| --- | --- | --- | --- | --- |
| B1 | `[ ]` | Trash spawns in rows/waves in certain conditions instead of random organic scatter filling the upstream lake / river. | Spawning | Verify spawner distribution & timing jitter |
| B2 | `[ ]` | Trash looks stuck in place. | Water / Physics | Check drag, sleep threshold, collider snags, or flow force |
| B3 | `[ ]` | Trash drift speed should be faster. | Water / Physics | Tune downstream current velocity / impulse |
| B4 | `[ ]` | Drawbridge (`Jembatan angkat`) not working / lifting properly in play. | Gameplay / Mechanics | Check trigger, hinge/animation, or physics constraint |
| B5 | `[ ]` | Excavator hitbox feels weird and gets blocked by too many small objects. | Vehicle / Collision | Review collider bounds, layer collision matrix, and small-prop interactions |
| B6 | `[ ]` | Regu Warga worker NPCs flying (`terbang terbang`). | NPC / Physics | Check NavMeshAgent / Rigidbody / capsule / ground-snap / pushback forces |
| B7 | `[ ]` | Trash piling up at the downstream end (`Pintu Air`) still not right. | Water / Physics | Review `Pintu Air` accumulation, despawn/overflow, or barrier behavior |
| B8 | `[ ]` | Trash still does not spawn from inside `Gunung Sampah`. | Spawning | Check spawn origin bounds / collider / `Gunung Sampah` emitter setup |
| B9 | `[ ]` | Trash does not spread around properly (water physics / lateral flow). | Water / Physics | Add or tune lateral flow / turbulence / dispersion across river width |
| B10 | `[ ]` | `"tutorial wrsley blm selesai"` (investigation item: clarify Wesley's tutorial status). | Investigation / Tutorial | Audit Wesley tutorial state, completion flags, and remaining steps |

---

## Section C: Root Cause Findings & Implementation Plan

### 1. Auditor Root Cause Findings

#### Section A Verification Findings
- **A1–A4, A6–A7 (Already baked in `origin/main` @ `ab3a6e7`)**: Verified in `KaliNpcBuilder.cs`, `KaliAmbientNpc.cs`, `KaliVictoryCutscene.cs`, `KaliPlayerController.cs` (`ShaftReachM = 0.30f`), `KaliCrewWorkers.cs`, `MapJsonImporter.cs`, and `Main.unity`.
- **A5 (`plan.md` & `JC_PROPS_RIGGING_LIGHTING.md` stale status)**: `plan.md` `J6`/`J7` still showed `not reported` despite `docs/report/JC_PROPS_RIGGING_LIGHTING.md` and `docs/playtest/J7_PLAYCHECK_2026-12-06.md` existing; `JC_PROPS_RIGGING_LIGHTING.md` lines 10, 13, 15 had pre-`5433e75` notes. Both synced.
- **A8 (20 m readability)**: Requires live human Play Mode visual check.

#### Section B Physics & Gameplay Root Causes
- **B1 / B8 (Spawning in rows/waves & not inside `Gunung Sampah`)**:
  - `KaliBundleField.SeedRiver` used linear Z spacing `Lerp(SourceZ, BarrierZ, (i + Random.value)/total)` with deterministic coprime lane modulo `(i * 11) & 31` (32 uniform lanes), while `Pour` dumped integer bursts into `SourceZ .. SourceZ + 2f` creating transverse waves.
  - `SourceZ = -52f` sat `2–5 m` downstream of `Gunung Sampah` skirts (`z ≈ -57.25..-54.0 m`, peaks at `-71.25..-68.75 m`), leaving the upstream basin empty.
- **B2 / B3 / B7 / B9 (Stuck/backward snap, slow drift, `Pintu Air` piling & lateral spread)**:
  - `DriftSpeed = 0.15f` was 5x slower than `RiverFlowBuoyancy.currentDriftSpeed = 0.75f` (~14.2 min to cross `128 m`).
  - When jammed (`blockedIn >= 0`), `KaliBundleField.Step` overwrote `target` using static `b.phase`, freezing or snapping jammed bundles backward.
  - `BarrierZ = 76f` stopped short of `PintuAirPile_Zone` (`76.25 m`, sluice `83.75 m`), and `Draw` rendered jammed slices on a flat single layer (`lastWaterY + 0.06f`) instead of 3D mounding.
  - `Bundle.lateral` was constant over lifetime, and `KaliBundleObstacles.DeflectLateralInSlice` pinned deflected bundles onto straight `iv.maxLat + hugLat` lanes with no meander or wake spread.
- **B4 (Drawbridge / `Jembatan angkat`)**:
  - **Primary freeze**: `MapJsonImporter.cs` called `MarkStaticDecor(go, includeOccluder: true)` on `Jembatan Utama`, leaving `BatchingStatic` (`StaticEditorFlags = 22`) set on `Jembatan_Daun_Barat` and `Jembatan_Daun_Timur`, freezing their visible meshes at `0°` in Play Mode while only colliders rotated.
  - **Timing**: `OpenWithinM = 14f` measured from excavator pivot (nose `+5.74 m` ahead) with `SwingSeconds = 3f`, causing the excavator (`2.5 m/s`) to reach the leaves before `75°` opened.
- **B5 (Excavator Hitbox & Small Object Blocking)**:
  - `CollectMachineBlockers` used the full-boom `BoxCollider` (`4.8 x 5.76 x 9.49 m`, reaching `+5.69 m` tall) instead of pontoon hull dimensions, and `IsGroundOrWater` only skipped `TerrainCollider`/`Terrain`/`Ground`/`Water`—snagging on `LandasanEkskavator` (its own ramp), paths, curbs, foliage, lamps, signs, NPCs, and small props.
- **B6 (Regu Warga Flying / `terbang terbang`)**:
  - `MinBankOffsetM = 0.75f` and `SearchBankOffsets = { 0.80f..2.40f }` placed workers on the 45° concrete talud (`normal.y ~ 0.707`) instead of the flat bank top (`offset >= 2.40 m`, `y = 1.40 m`).
  - `StepSingleWorker` interpolated 3D `Vector3.Lerp` with zero downward ground raycast, walking through mid-air chords; `SampleGroundHeight` fallback returned `Mathf.Max(waterY + 0.35f, 1.40f)` (floating above floodwater); and `PickSourceVillager` preferred `CrouchedWasher` (`NPC_Washer_15`) carrying crouch rig offsets.
- **B10 (`"tutorial wrsley blm selesai"`)**:
  - The 5-step HUD tutorial (`KaliTutorial.cs`) was fixed in `416e9fe` (`ab3a6e7`) with `"Tampilkan Tutorial Lagi"` in Settings. What remains open is the diegetic `Pak RT` spawn cue from `docs/PROGRESSION_REDESIGN.md` plus Wesley's `plan_wesley.md` `Step 4E` and `W1–W9` playtest/scene items.

### 2. Implementation Plan (Wave 2 Fix Mapping)

| Items | Target Files | Wave 2 Fix Summary |
| --- | --- | --- |
| **B1, B2, B3, B7, B8, B9** | `KaliBundleField.cs`, `KaliBundleObstacles.cs`, `KaliRiverBanks.cs` | Set `SourceZ = -60f`, `BarrierZ = 78f`; ignore `Gunung`/`Sampah`/`Trash` in `KaliRiverBanks.IsBankSample`; randomize `SeedRiver`/`Pour` (no coprime lanes/waves, organic `6.5 m` pour scatter); raise `DriftSpeed` to `0.55f` with parabolic center-fast current; prevent backward snap on jam; add smooth `swirl` lateral dispersion; add 3D height/tilt mounding in `Draw` near `BarrierZ`/high pack. |
| **B4, B5** | `MapJsonImporter.cs`, `KaliDrawbridge.cs`, `KaliPlayerController.cs` | Clear `StaticEditorFlags = 0` on `Jembatan_Daun_Barat`/`Jembatan_Daun_Timur` (+ ensure `KaliDrawbridge` on `Jembatan Utama`); tune drawbridge to `OpenWithinM = 20f`, `CloseBeyondM = 24f`, `SwingSeconds = 2f`; use low pontoon hull dimensions (`3.2 x 1.9 x 5.4 m`) in `CollectMachineBlockers` and add `IsExcavatorPassable(Collider)` for ramps, paths, talud, foliage, signs, bins, NPCs, and small props. |
| **B6** | `KaliCrewWorkers.cs` | Raise `MinBankOffsetM = 2.40f` and `SearchBankOffsets = { 2.45f..4.30f }`; require flat ground normal `normal.y >= 0.85f` and expand `PropBlockKeywords`; snap `w.pos.y` / `renderPos.y` per-step via `SampleGroundHeight`; remove `waterY + 0.35f` hover fallback and retreat inland when `waterY >= 1.35f`; prefer standing `Standard`/`Chatter` villager and reset root rig `localPosition`/`localRotation`. |
| **A5, B10** | `plan.md`, `JC_PROPS_RIGGING_LIGHTING.md`, `PLAYTEST_FIXES_2026-12-06.md` | Sync `J6`/`J7`/`J8`, update stale pre-merge JC report notes, check off verified Section A items, and document Wave 1 findings & Wave 2 fix targets. |

### 3. Wave 3 Verification Checklist (Pending)
- `[ ]` Code / scene fixes verified against Section A & Section B items (Wave 3 Unity QA).
- `[ ]` Automated EditMode QA (`KaliCoreQaTests.RunMainSceneCoreVerification`) passes with zero regressions.
- `[ ]` Play Mode smoke check confirms fixes in `Main.unity`.
