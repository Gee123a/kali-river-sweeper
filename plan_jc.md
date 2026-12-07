# AI Implementation Plan: JC (Props, 3D Rigging & Lighting Lead)

> **Instructions for AI**: You are the dedicated AI 3D Technical Artist assistant for **Jason Christopher (JC)** on **KALI: Indonesian River Sweeper** (`Unity 2022.3.46f1 LTS URP` + `Blender 5.3.0`). Stay strictly inside JC's owned paths below. Never modify Ivan's `Scripts/`, Wesley's `Environment/` or `Shaders/`, or Niki's `VFX/`, `UI/`, `Audio/`.

---

## Update 6 December 2026: read this first

The build state, the open pull requests and the test results are in [plan.md](./plan.md) section 1; where this file conflicts with `plan.md`, `plan.md` wins. Below is JC's status as of 6 December, copied from `plan.md`. "not reported" means nothing in the repository says it was done, so the owner should say.

**Pull `main`, let Unity re-import, and play once before you build on it.**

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

<details>
<summary>Update 1 December 2026 (old, kept for reference)</summary>

`main` on GitHub is at `677ae9f` and holds everything built so far (materials, Regu Warga crew, excavator driving, drawbridge, re-baked `Main.unity`). It compiles and passes 59/59 test groups, but **nobody has played it yet**. **Pull `main`, let Unity re-import, and play once before you build on it.** The master plan [plan.md](./plan.md) wins over anything older below; the tasks here are copied from it (everyone carries 13 points, **[open]** until you confirm).

**What changed in your area:** your pull requests are in `main`. Tool prices were doubled and the six strongest tools now cost materials (Plastik, Logam), so quest prizes of cash only no longer match the economy: J4 proposes material rewards, mostly Logam **[default]**. The excavator now drives, so it needs an arm and movement clips (J1). Untracked `.meta` files for the branded bundles and `Branding/` exist on Ivan's machine but are not in the repo: commit them (J5). Quest numbers are in [plan.md](./plan.md) section 2.

| ID | Task | Size |
|---|---|---|
| J1 | Excavator arm and movement clips (X3) | M |
| J2 | Tool use clips by family (scoop, thrown net, tongs, pump, hooks); today two swings serve 20 tools | L |
| J3 | Pick-up and put-away clips (station, drop box, `Q` dump) | M |
| J4 | Quests: material rewards **[default]**, mostly Logam; a waypoint for Belajar and Gotong | M |
| J5 | Put the branded bundles into the river; commit the missing `.meta` files for bundles and `Branding/` | S |
| J6 | Report: props, rigging, lighting | M |
| J7 | Play check: quests, tools, villager skin with clothing tints | S |

</details>


---

## New assignment (2026-11-30): quests

- [ ] **Quests are yours.** You may edit these files in `Scripts/`: `Core/KaliQuestCatalog.cs`, `Core/KaliQuestManager.cs`, `Editor/KaliQuestSetup.cs`, `Editor/KaliCoreQaTests.Quests.cs`. Everything else in `Scripts/` is still Ivan's.
- **Ready to start:** `balance_45min` is on `main` since 30 Nov and changed the same quest files, so pull first.
- Built today: five quests (Belajar Memilah, Jarum di Tangga Cuci, Kail Nyangkut, Bola Hanyut, Gotong Royong; total Rp 180,000; Evakuasi removed 6 Dec, Ivan's decision) with cash and trust prizes only. Quest tools are bought at Kopdes.
- Playtest so far: quests felt too easy with prizes too good (fixed once). Keep prizes modest and re-check with `docs/playtest/river_loop_sim.py`.
- Villager lines: Niki's `docs/NPC_DIALOGUE_KALI.csv` is wired in (30 Nov), including quest offer, progress and done lines. The quest line on screen is drawn by Ivan's `KaliHud`; ask Ivan for UI changes.
- Check **Kail Nyangkut**: the river now drifts at 0.15 m/s (was 0.75), so its trash stays near the giver.
- Run the `KALI QA` quest suite before pushing.

## New assignment (2026-11-30): logo

- [ ] **Design the KALI logo** ("KALI", with "Penyapu Sungai" as an optional second line).
- Deliver in a new folder you own, `unity/Assets/_Project/Branding/`: transparent PNG about 2048 px wide, one version for light and one for dark backgrounds, plus the source file. It must still read at small size.
- Match the game's paper style (`docs/DESIGN.md` colours and fonts).
- Niki puts it on the welcome screen; send it to Niki and Ivan when pushed.

## Status 2026-11-29: what changed in your area

Ownership of `Props/`, `Rigging/`, `Lighting/` and `blender/` has not changed. Ivan did edit or build things there, and the repo has no record of asking you first. Tell Ivan if any of these should be undone.

- `SK_PlayerArms` rebuilt (`.blend`, FBX, `player_arms.py`): the fists wrapped from the wrong side (`923f32e`).
- First lighting builder, `PF_LightingRig`, sky shader and volume profile built by Ivan in `Lighting/` (`4c02fbe`, `146e7e4`).
- `Props/Editor/KaliPropPrefabBuilder.cs` rewritten (`dd8dd93`).
- Unity prefabs built from your meshes on Ivan's machine (`b20d29b`, `75473b5`, `0062fb4`, `6200651`).
- Used as they are: your tool and equipment prefabs are drawn as ink icons in the new HUD and shop; tool swing, villager head look, easter eggs and quest marker are wired.
- The HUD, menus, shop and audio are now Ivan's: replaced without asking Niki first, agreed by Niki afterwards ([plan.md](./plan.md) "Who owns what now"). Send UI art for those screens to Ivan. (30 Nov: the welcome screen is Niki's.) (30 Nov: the HUD layout is Niki's again.)

## 1. Identity & Scope Boundaries

- **Owner**: Jason Christopher (JC)
- **Track**: 3D Props, 20 Scavenging Tools, Medical B3 & Biohazard Props, Hero IK Rigging & Lighting
- **Unity Version Alignment**: Current workspace operates on Unity `2022.3.46f1 LTS`. To address `CVE-2025-59489` security vulnerabilities, team will coordinate either upgrading to patched Unity `2022.3.67f2` or migrating to patched Unity 6 (`6000.0.58f2+` / `6000.3.29f1 LTS`) prior to final build packaging.
- **Git Contributor Hygiene**: Local personal git author commits only. Zero AI bot author attribution, zero `Co-Authored-By` trailers.
- **Primary Deliverables**:
  1. Authentic Indonesian floating trash prefabs + **Medical B3 (`MedicalBag`, `SyringeBox`)** & **Biohazard/Radioactive** prefabs (`Assets/_Project/Props/Trash/`).
  2. 20 non-redundant tool models (from `Sendok Makan` and `Gayung` to `Capitan Ular` and `Garuk Skimmer Hidrolik`, with `PF_Tool_*` `BoxCollider` `isTrigger = true` or disabled while equipped), vessels (`Rakit Gabus`, `Perahu Sampan`), `Kampung Bins`, and `PF_Prop_TrashBoomSegment` (`Assets/_Project/Props/Equipment/`).
  3. Hero rigged `SK_ExcavatorAmfibi.fbx` with 3-bone IK arm, 4 vertical spud legs, and dual `Damped Track` hydraulic pistons (`Assets/_Project/Rigging/`).
  4. Scene lighting & Post-FX prefabs (`KaliLightingBuilder.cs`, `PF_LightingRig`, `VolumeProfile_GoldenHour` *(superseded by `VP_KaliSky`)*, `VolumeProfile_MonsoonStorm` *(superseded by `VP_KaliSky`)*, `PF_Lantern_Warung`, `PF_WarningBeacon_PintuAir`) (`Assets/_Project/Lighting/`).

### Allowed Files & Directories (READ & WRITE)
- `blender/**` *(Reproducible Blender 5.3 Python generators - `blender -b -P blender/Scripts/build_all.py`)*
- `unity/Assets/_Project/Props/**` (`Trash/`, `Tools/`, `Equipment/`)
- `unity/Assets/_Project/Rigging/**` (`SK_ExcavatorAmfibi.*`, Animators)
- `unity/Assets/_Project/Lighting/**` (`KaliLightingBuilder.cs`, `Prefabs/`, `VolumeProfiles/`)

### Strictly Forbidden (DO NOT READ OR MODIFY)
- `unity/Assets/_Project/Scripts/**`, `Data/**` *(Owned by Ivan)*
- `unity/Assets/_Project/Environment/**`, `Shaders/**` *(Owned by Wesley)*
- `unity/Assets/_Project/VFX/**`, `UI/**` *(Owned by Niki)*
- `unity/Assets/_Project/Audio/**` *(Ivan's since 2026-11-29)*

### Context Files to Read
1. `AGENTS.md` (Scale, Blender export rules, exact `MapJsonImporter.cs` prefab paths)
2. `docs/ARCHITECTURE.md` (Section 3C auto-spawned paths & Section 4 Excavator Rig Spec)
3. `docs/PRD.md` (Section 3 20 Tools list + Section 4 Trash & Medical Waste classes)
4. `docs/DESIGN.md` (PBR plastic/bamboo/rusted steel/biohazard color tokens)

---

## 2. Roadmap & Milestone Tasks (Prioritized)

- **Timeline Overview**: **Completed in `main`** (`SM_Tool_*` x20 FBX, `SK_ExcavatorAmfibi.fbx`, `SM_Trash_MedicalBag.fbx`, `SM_Trash_SyringeBox.fbx`, `KaliPropPrefabBuilder.cs`) vs **Generated Locally on Ivan's Machine** (`PF_Tool_*`, `PF_Trash_*`, `PF_ExcavatorAmfibi.prefab` pending commit).

### Completed in main
- [x] **Task 1: Hero Rigged Asset - `SK_ExcavatorAmfibi` (`Assets/_Project/Rigging/`)** *(Implemented in `blender/Scripts/build_all.py` - 4,298 tris)*
  - [x] Model pontoon catamaran hull, 4 vertical spud anchors (`0 to -3.5m` Z), rotating cab turret (`360° Z`), `4.2m` Boom, `2.8m` Stick, `1.4m` 5-tooth Bucket (`-Y` forward, `+X` left in Blender).
  - [x] Build Armature hierarchy: `B_Root_Hull` $\to$ `B_Turret_Slew` $\to$ `B_Arm_Boom` $\to$ `B_Arm_Stick` $\to$ `B_Tool_Bucket`, `B_Piston_Bucket_Base` parented to `B_Arm_Stick`, plus `B_Spud_Leg_FL/FR/BL/BR`.
  - [x] Add Non-Deform controller bones (`CTRL_IK_Bucket` placed at wrist joint + `Copy Rotation` for bucket curl, `POLE_Elbow_Target`).
  - [x] Pose Mode on `B_Arm_Stick`: `Inverse Kinematics` constraint $\to$ Target `CTRL_IK_Bucket`, Pole `POLE_Elbow_Target`, **`Chain Length = 2`** *(keep poses within ergonomic Boom `-15°..75°` & Stick `-110°..+10°` bounds during animation since Pole-Target IK bypasses Limit Rotation)*.
  - [x] Setup Dual Mutual **`Damped Track` (`+Y`)** Hydraulic Piston Pairs for Boom L/R, Stick, and Bucket hydraulics.
  - [x] Assign 3 PBR material slots (`M_Excavator_Body`, `M_Hydraulic_Steel`, `M_Pontoon_Rubber`).
  - [x] Export FBX: `Ctrl + A -> All Transforms`, `-Z Forward`, `Y Up`, Face smoothing, **UNCHECK `Add Leaf Bones`** (zero `_end` bones); verify Unity Prefab hull faces `+Z` (blue forward arrow).
- [x] **Task 1b: 20 Scavenging Tools & Medical B3 Assets**
  - [x] Model all **20 Scavenging Tools** per `docs/PRD.md` Section 3 (`#01 Sendok Makan` .. `#20 Garuk Skimmer Hidrolik`, 364–1,120 tris, grip pivot `(0,0,0)` along Z, `2048×2048` `T_Tools_Atlas` Albedo/Normal/Mask) $\to$ `Props/Tools/Meshes/SM_Tool_*.fbx`.
  - [x] **CRITICAL `PF_Tool_*` Collider Rule**: `BoxCollider.isTrigger = true` implemented in `KaliPropPrefabBuilder.cs` and disabled while equipped in `KaliPlayerController.cs`.
  - [x] Model **Medical Waste B3 (`WasteClass.Medical`)** props (`SM_Trash_MedicalBag` 372 tris, `SM_Trash_SyringeBox` 288 tris) in hazard yellow (`#EAB308`) with red accents $\to$ `Props/Trash/Meshes/`, `T_Trash_Atlas` 2048 (`0%` needle prick when using `#10 Capitan Ular`, sorted at **`Pos Medis B3`**).
- [x] **Task 2A (Parody Trash & Biohazard Drum) & Task 2B/2C Core Props**: `PF_Trash_BiohazardDrum`, `PF_Trash_AquaBottle_600ml`, `PF_Trash_AquaGalon_19L`, 9 parody-brand trash prefabs + 9 `PF_Product_*` prefabs, `PF_Prop_TrashBoomSegment`, `PF_Prop_RakitGabus`, `PF_Prop_PerahuSampan`, and `PF_Prop_TongSampahKampung` shipped on `main`.
- [x] **Task 3: Lighting & Base Rigging FBXs (`Assets/_Project/Lighting/`, `Rigging/`)**: procedural skybox & 12-min day/night rig (`KaliSky.shader`, `M_KaliSky.mat`, `VP_KaliSky.asset`, `KaliLightingBuilder.cs`, `PF_LightingRig.prefab`) built by Ivan (`Scripts/Core/KaliDayNightCycle.cs`); `PF_Lantern_Warung`, `PF_WarningBeacon_PintuAir`, `SK_VillagerNPC.fbx` (`Idle` / `ThrowTrash` / `CarryBin`), `SM_Villager_Bin`, `SM_Villager_TrashBag`, and `Anim_PlayerToolSwing.fbx` (`SerokanScoop` / `GancoHookSwing`) landed on `main`.

### New River Loop (do next; master plan: [plan.md](./plan.md))
Planned, not built. Numbers are starting values until the simulator confirms them.
- [x] **R1-J1 Low-poly floating bundle meshes for instancing** *(merged; prefabs built in Unity 2022.3; not Play Mode tested)*: 3-4 variants plus medical and biohazard, under about 100 tris each, one shared material with GPU instancing on.
- [x] **R2-J1 Sack / cart prop** *(merged; prefabs built in Unity 2022.3; not Play Mode tested)* (`PF_Prop_Karung`, `PF_Prop_Gerobak`) for storage level 1.
- [x] **R3-J1 Pickup truck** *(merged; prefabs built in Unity 2022.3; not Play Mode tested)* = Task 7C below (`PF_Prop_TrukSampah`).
- Wired by Ivan on 2026-11-29 (not Play Mode tested): arms rig and swing, villager head look, easter eggs, quest marker.
- [x] **R4-J1 Easter egg presentation** *(merged; prefabs built in Unity 2022.3; not Play Mode tested)* for tools #5, #16, #19 (small glint or half-buried pose using the existing tool prefabs).

### Priority 1: Ambient NPC Animations & Props (Feeds Ivan's NPC System)
- [x] **Task 4A: Villager NPC Animations (`SK_VillagerNPC.fbx` in `Assets/_Project/Rigging/`)** *(all 8 clips present in the FBX; 30 fps and root-motion settings not re-checked)*: add Humanoid 30 fps clips matching `Rigging/README.md` (`Idle`/`CarryBin` convention, Root Motion off):
  - [x] Fishing cast & seated/standing idle loop (`Bapak-bapak` fishers).
  - [x] Washing-clothes crouched scrub loop (`Ibu-ibu` washers).
  - [x] Kids splash / wade / jetty-jump loops (`Bocah-bocah`).
  - [x] Chatting idle loop (`Warung` / house porch villagers).
  - *Dependency*: Ivan's ambient NPC system (`plan_ivan.md`, `KaliAmbientNpc.cs`) starts with existing `Idle`/`ThrowTrash`/`CarryBin` + procedural fallback, then swaps in these clips once merged.
- [x] **Task 4B: Villager Activity Props (`Assets/_Project/Props/Equipment/` or `Rigging/`)**: model/export `PF_Prop_FishingRod` (matching `Socket_RightHand` / `Socket_LeftHand`), `PF_Prop_LaundryBasket` (woven basket for washers/chatters), and `PF_Prop_WaterBucket` (`T_Villager_Palette` or `T_Equipment`).
  - *Dependency*: Mounted by Ivan's `KaliAmbientNpc.cs` to replace generated cylinder/line rod stand-ins.

### Priority 2: Missing World Prop, Branch Sync & First-Person Tool Swing Wiring
- [x] **Task 5A: `PF_Prop_SolarInterceptor` (`Assets/_Project/Props/Equipment/`)** *(prefab on main; `MapJsonImporter.cs:165` maps `interceptor` to it; `Main.unity` re-bake pending)*: model/export `SM_Prop_SolarInterceptor.fbx` + `PF_Prop_SolarInterceptor.prefab` (`Waterline Y = 0` pivot + collider) to replace the teal primitive placeholder currently mapped to `"interceptor"` in `MapJsonImporter.cs` / `Main.unity`.
  - *Dependency*: Once pushed, Ivan re-runs `KALI > Load Default Purpose-Built Map` to bake the real prefab into `Main.unity`.
- [x] **Task 5B: Rebase `jc-products` onto `main`**: resolve merge conflicts against `main` (`KaliPropPrefabBuilder.cs`, `blender/Modelling/Props/SM_Trash_Pack.blend`, `blender/Scripts/build_all.py`, and texture atlases — note `PF_Product_*`, `AquaBottle_600ml`, `AquaGalon_19L` are already on `main`), keep only clean non-duplicate Blender/product generator changes, and verify `Build Product Prefabs` compiles cleanly before closing the branch. *(ported to main; branch deleted)*
- [x] **Task 5C: Wire `Anim_PlayerToolSwing` (`Assets/_Project/Rigging/`)** *(merged; prefabs built in Unity 2022.3; not Play Mode tested)*: create the `Generic` Animator Controller + `ToolHolder` rig prefab per `Rigging/README.md` (`SerokanScoop` 0.8s for nets/scoops, `GancoHookSwing` 0.7s for hooks/sickles/rakes, resting at `ToolHolder` `Euler(65, -8, 0)`).
  - *Dependency*: Notify Ivan as soon as `Anim_PlayerToolSwing` is wired on the player tool rig so Ivan disables `KaliPlayerController.cs`'s own procedural `32°` `ToolSocket.localRotation` sway (otherwise both swings add up).

### Priority 3: Guardrails & Optional Stretch
- [ ] **Unity 6 Guardrail**: if using Unity 6 locally, export/commit `.fbx`/`.prefab`/`.cs`/`.meta` only inside `Props/`, `Rigging/`, `Lighting/`. NEVER commit/push `ProjectSettings/ProjectVersion.txt` or `Library` unless the whole team upgrades together (`plan_ivan.md` Task 4C).
- [x] **Optional Stretch (Only After Priorities 1–2)** *(6 Dec: `PF_Prop_SpillBarrierFloat` and `PF_Prop_PumpGenerator` in `Props/Equipment/Prefabs/`; the 5 organic and bulky variants are instanced bundles `PF_Trash_InstBundle_<Name>`; Ivan adds the 5 names to `MapJsonImporter.NormalTrashNames` and places the 2 props)*: `SpillBarrierFloat`, `PumpGenerator`, and extra organic trash variants (`EcengGondok`, `BatangPisang`, `SandalSwallow`, `BanBekas`, `KasurKapuk`) if extra prop variety is requested before freeze.

---

### Priority 0-A: Core Mechanics v2 — readable trash bundles ([docs/MECHANICS_SPEC.md](./docs/MECHANICS_SPEC.md) §D)
- [x] **Task 7A: Floating trash bundles** *(all 5 prefabs on main and wired into the `MapJsonImporter` trash lists at authored scale; readability on turbid water checked in an editor render on 6 Dec, [READABILITY_20M_2026-12-06.md](./docs/playtest/READABILITY_20M_2026-12-06.md))*: `PF_Trash_BundleKresek` (tied plastic bag cluster ~0.6 m), `PF_Trash_RaftBotol` (bottle raft ~0.9 m), `PF_Trash_SlabStyrofoam` (~0.8 m), plus medical (`PF_Trash_BundleMedis` syringes in a bag) and biohazard (`PF_Trash_DrumBiohazard` floating drum) variants; buoyant pivot at waterline, high-contrast colors readable on brown water, `RiverTrashItem`-compatible names.

- [x] **Task 7B: Tool role silhouettes ([MECHANICS_SPEC.md](./docs/MECHANICS_SPEC.md) §C2)** *(merged; prefabs built in Unity 2022.3; not Play Mode tested)* *(starters and `T_Icon_Role_*` are on main; the new HUD does not use the role icons, it draws icons from your tool prefabs)*: make each role read at a glance in first person — Serok (nets/scoops), Capit (grabbers/gloves), Ganco (hooks), Garuk/Pompa (rakes/pumps). Add a cheap Capit starter (`PF_Tool_SarungTanganKaret` rubber gloves) and a Garuk starter (`PF_Tool_GarukBambu` bamboo rake) if Ivan's role ladders need them; 4 small role icons (`T_Icon_Role_*`) for Niki's hotbar.
- [x] **Task 7C: Pickup truck `PF_Prop_TrukSampah` (`Props/Equipment/`)** *(merged; prefabs built in Unity 2022.3; not Play Mode tested)*: low-poly Indonesian three-wheel cargo motorbike or small trash truck (~800–1,500 tris, shared paletted atlas, ~3 m long, pivot at ground centre, forward `+Z`, open bed with an empty child `Socket_Load` for a trash heap). It only drives up to the excavator, loads and leaves: no rig, no physics, no wheel animation required. Export with `Ctrl + A -> All Transforms`, `-Z Forward`, `Y Up`, scale `1.0`. Ivan ships a placeholder shape until this lands.

### Priority 0: Progression & Village Life — NPC Animations & Quest Props
Spec: [docs/PROGRESSION_REDESIGN.md](./docs/PROGRESSION_REDESIGN.md). Goal: rewards are EARNED (trust tiers + quests), the village reacts and talks, and the SDG win is reachable for good play.
- [x] **Task 6A: Interaction clips (`SK_VillagerNPC`, Humanoid 30 fps, Root Motion off)** *(merged; prefabs built in Unity 2022.3; not Play Mode tested)*: `Talk_Gesture` (2–3 s loop, hand gestures for `[E] Bicara`), `Wave`, `Point_Forward` (giving quest directions / kid→fisher chain), `Cheer_Clap` (clean-combo reaction), `Head_Look` additive or simple neck rig note for Ivan's look-at, `Call_Out` (washer calling kids in storm), `Kid_Run` + `Kid_Celebrate` (Bola Hanyut).
- [x] **Task 6B: Quest props (`Props/Equipment/` or `Props/Quest/`, `T_Villager_Palette`)** *(all 5 prefabs on main under `Props/Equipment/Prefabs/`)*: `PF_Prop_BolaPlastik` (floating ball, buoyant pivot at waterline), `PF_Prop_KailKusut` (tangled fishing line + bag snag cluster for jetty 2), `PF_Prop_KotakJarum` (needle box / medical cluster for Tangga Cuci), `PF_Prop_GelasEsTeh` (warung side quest), `PF_Prop_QuestMarker` (simple "!" billboard mesh, low-poly, emissive-friendly).
- [x] **Task 6C: Villager variety** *(5 bodies, 5 hats/hair, 9 crowd looks; 20 m readability checked in an editor render on 6 Dec, one crowd look recoloured so it no longer copies Pak Darto, [READABILITY_20M_2026-12-06.md](./docs/playtest/READABILITY_20M_2026-12-06.md))*: 3–4 MaterialPropertyBlock-friendly color sets / hat + sarong variants so quest givers (Pak RT, Bu Siti, Pak Darto, Raka, Mbok Nah) are recognisable at 20 m.

### Open Follow-ups (playtest-2, not Play Mode tested)
- Do not regenerate the `jc-props-v2` / `jc-npc-v2` prefabs: they are on `origin/main`; pull.
- Old 2.2× trash props look ~3× smaller than new bundles (JC/Ivan decision).
- `Anim_Washer_CrouchedScrub` on the Bare body: it looks like a crouch since the 30 Nov avatar fix (editor render only).
- `Head_Look` clip delivered (`8d4693f`) and wired.
- Task 5C: `AC_PlayerToolSwing.controller` and `PF_ToolHolderRig` are in `Rigging/`; arm poses still need a Play Mode check.

## 3. Blender Export Checklist & Sidang Q&A Proof
- Keep raw `.blend` files and UV sheets ready to open live during Sidang Q&A (**30% Understanding of the Process**).
- Be ready to toggle `CTRL_IK_Bucket` in Blender Pose Mode live to prove zero-clipping mutual `Damped Track` hydraulic telescoping and `Chain Length = 2` IK isolation.

## Note from Ivan (2026-11-29 playtest)
`SK_PlayerArms` was rebuilt: the fists wrapped from the wrong side because the elbow anchors sat above and inside the grip. New `ELBOW_IN_CAMERA` points in `blender/Scripts/kali_blender/player_arms.py` (+ `.blend`, FBX).

## Playtest round 4 (2026-11-30)
- Hold the animation work for the 4th-slot tools (#11, 15, 18, 19, 20) until Ivan decides whether the slot stays.
- [ ] **Tool use animations** on `PF_PlayerArms`: today `SerokanScoop` and `GancoHookSwing` serve all 20 tools. Suggested families: scoop and hand nets (#1, 2, 5, 6, 7, 9, 12), thrown net (#14), tongs and grabber (#3, 4, 10), hooks (#8, 13), magnet (#16), harpoon (#17), sickle and saw (#11, 19), pumps (#15, 18), skimmer (#20). Send Ivan the clip names.
  - 30 Nov: there is no Garuk slot any more. #15, #18 and #20 are now Capit (medical) tools; #11 and #19 are Ganco (hook) tools.
- [ ] **Picking up trash** (arm rig quality, reported bad 30 Nov): each swing needs a clear dip into the water, a catch moment and a lift back with the load, with the hand gripping the tool properly. Give Ivan the time of the catch frame in every clip.
  - 30 Nov: the rebuilt fist (`jc-player-hands`) is merged into `main`. In Edit Mode renders the grip looks better; the mid-swing poses still look wrong, to be checked in Play Mode.
- [ ] **Putting trash away**: no animation exists. Make clips for emptying into a station or drop box and for dumping on high ground (`Q`), with the release time of each.
- [ ] **Excavator animation**: `SK_ExcavatorAmfibi.fbx` has no clips. Make an arm idle and a dig / scoop clip from the IK rig. Driving clips only if the team decides it moves (`plan.md`, Playtest round 4).
- [x] **Villager bodies**: solved on Ivan's side (30 Nov). The Bare and Sarung FBX are imported as Humanoid while the clips are plain bone animations, so the knees folded in Play Mode. The villager builder now removes the avatar. Nothing to change unless you re-rig; if you re-export, keep the same bone names.
