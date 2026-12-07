# Report section: props, rigging and lighting (JC)

Author: Jason Christopher (JC). Task J6 in `plan.md`. Numbers are from `main` on 6 Dec 2026. The polycounts were measured from the Unity prefabs; per-prefab data is in [JC_polycount.csv](JC_polycount.csv).

## 1. What JC built

| Subsystem | Assets | In the game |
|---|---|---|
| River trash | 19 trash prefabs: Indonesian packaging (Aqua bottle and galon, Indomy, Sari Boti, Bingo kecap, Moli and Risol sachets, styrofoam, kresek, cigarette box), medical B3 (syringe box, medical bag, medis bundle), biohazard drums, raft of bottles | spawned by `MapJsonImporter`; the waste class is read from the name (Normal, Medical, Biohazard) |
| Trash bundles | 19 instanced bundles (4 normal, medis, biohazard, 8 branded, 5 organic and bulky: eceng gondok, banana trunk, flip-flops, tyre, kapok mattress) | the river's `KaliBundleField` draws them with GPU instancing (J5); all 5 organic bundle names (`BanBekas`, `BatangPisang`, `EcengGondok`, `KasurKapuk`, `SandalSwallow`) are wired into `MapJsonImporter.NormalTrashNames` and baked into `Main.unity` |
| Clean products | 9 shop and world items matching the trash brands | Kopdes shelves, warung |
| Tools | 20 tools of the `ToolCatalog` ladder (spoon to hydraulic skimmer) + 2 spares | held in first person; 3 are buried as easter eggs |
| Equipment | 23 props: sampan, rakit, Trash Boom, spill barrier, pump generator, kampung bin, garbage truck, solar interceptor, quest props (ball, tangled hook, needle box), villager props, quest marker, easter-egg mounds | boats, upgrades, quests; `PF_Prop_SpillBarrierFloat` (`SpillBarrierFloat_1/2`) and `PF_Prop_PumpGenerator` (`PumpGenerator_PosMedis`) are wired in `MapJsonImporter` and baked into `Main.unity` |
| Villagers | `SK_VillagerNPC` (1,292 tris, Humanoid), 4 body variants (bare, sarung, ibu, bapak tua), 4 hats/hair, 20 clips (fisher, washer, kids, chatter, reactions, walk), 5 quest-giver and 9 crowd palettes | 26 villagers in `Main.unity` |
| Player in third person | `SK_PlayerTPP` (1,380 tris): Ivan for cutscenes, same rig and clips as the villagers | wired into `KaliVictoryCutscene` (`MapJsonImporter`) and baked into `Main.unity` |
| First-person arms | `SK_PlayerArms` (2,328 tris, 35 bones with finger chains), 12 clips | every tool swing, pick-up, unload, `Q` dump |
| Excavator | `SK_ExcavatorAmfibi` (4,554 tris, 4 materials, IK arm with hydraulic pistons) + `KaliExcavatorRig` | dig, aim, tracks (J1) |
| Lighting props | `PF_Lantern_Warung` (flicker) and `PF_WarningBeacon_PintuAir` (rotating amber beacon) | on every warung and on the sluice gate |
| Quests | `KaliQuestCatalog`, `KaliQuestManager`: 5 quests with cash, trust and material prizes (190 Logam in all) and waypoints; Evakuasi was removed on 6 Dec (PR 27) | J4 |
| Branding | KALI logo (wooden planks over the river), HUD kit | welcome screen, HUD |

## 2. Process (rubric: Process Proof)

- **Every asset comes from code.** Each prop family has a Python module under `blender/Scripts/kali_blender/` (`trash/`, `tools/`, `products/`, `equipment/`, `bundles/`, `villager*.py`, `player_arms.py`, `excavator_*.py`). One headless command rebuilds a family: `blender -b --factory-startup -P blender/Scripts/build_all.py -- --only <family>`. The `.blend` files in `blender/` are what was last built, so the meshes, UVs and rigs can be opened and shown live.
- **Export contract.** Every exported FBX has its transforms applied, `-Z Forward`, `Y Up` and scale 1.0. Unity builders turn the FBX files into prefabs with the same settings each time:
  - `KaliPropPrefabBuilder`: **KALI > JC > Build All JC Prefabs**
  - `KaliToolSwingBuilder`: **KALI > JC > Build Tool Swing Rig**
  - `KaliLightingPropsBuilder`
- **Shared atlases.** Each family has one 2048 PBR atlas (Albedo, Normal, Mask, plus Emission for equipment), so each prop has 1 material. The trash labels are painted into the atlas from `labels.py`.
- **Tests before each pull request**:
  - Blender: `qa_spec_check`, `qa_rigging_check`, `test_excavator_mesh`, `test_excavator_rig`, `test_export`, `test_labels`.
  - Unity: headless tests of the prefabs, clips and Animator routing, plus renders checked by eye.
  - Each pull request (#15-#18, #28, #29) lists what was checked.

## 3. Polycount against the budget (`docs/TECH_STACK.md`)

| Category | Budget (tris) | Measured | Note |
|---|---|---|---|
| Small trash | 150-400 | 188-372 | inside since 7 Dec: `PF_Trash_BundleKresek` 470 to 340 (6-sided bags) and `PF_Trash_RaftBotol` 588 to 360 (nine bottles instead of twelve) |
| Tools | 300-1,200 | 364-1,120 | all inside |
| Vessels and automation | 500-2,500 | sampan 916, rakit 704, truck 1,054, solar interceptor 1,698 | inside; the Trash Boom is one 268-tri segment repeated along the river |
| Excavator | 4,000-6,000 | 4,554 | inside, 4 material slots (body, hydraulic steel, pontoon rubber, track) |
| Villager | 1,200-1,800 | 1,220-1,398 assembled | every look with its hat or hair is inside; the bare bodies alone are 1,172-1,380 |
| First-person arms | 800-2,400 | 2,328 | inside |
| Bundles | not set | 24-96 | instanced thousands of times |
| New equipment (stretch) | 150-400 | spill barrier 228, pump generator 226 | inside |

## 4. Rigging

- **Villagers.** A Humanoid T-pose rig uses Unity's bone names, so one set of clips plays on all three bodies through retargeting. The clips are written to fit their real placement in the map (for example, fishers sit on the jetty edge 0.42 m below the deck). `ThrowTrash` has its release frame documented, so gameplay can spawn the trash at that frame.
- **First-person arms (J2/J3).** These were rebuilt after the 30 Nov feedback that the arms bent in ways a real arm cannot.
  - The right arm is forward kinematics: shoulder (flexion, abduction, rotation), elbow, forearm rotation and wrist, each inside human joint limits. The tool follows the hand.
  - The left hand slides along the shaft and lets go when the shaft is out of its reach.
  - Fingers open on the cast-net release.
  - There are 7 family takes (scoop, rope bucket, cast net, grabber, pump, hook, harpoon) and 3 event takes (pick-up, unload, `Q` dump).
  - Buckets, the net and pumps rest in `Idle_Hang`, with the load hanging below the fist.
  - `KaliArmsDriver` picks the take from the equipped tool and the game events, with no change to the player code.
  - QA checks every frame: joints in range, no elbow flips, the hand on screen at rest.
- **Excavator (J1).** The arm is an IK chain. The pistons are Damped Track pairs in Blender and re-aim at each other every frame in `KaliExcavatorRig`. Digging, turning the turret toward the aim, and scrolling the tracks are all done in code (no Animator).

## 5. Lighting

- JC's lighting props:
  - The warung lantern has a warm point light and `LanternFlicker`.
  - The sluice-gate beacon has an amber spot light and `WarningBeaconRotator`.
  - The emission map is white only on the bulb and the lens, so the scripts animate just those parts.
- The map importer puts each prop on top of its building (prefab origin = roof mount point).
- The sky, sun and day-night cycle (`PF_LightingRig`, `KaliLightingBuilder`, `VP_KaliSky`) were built by Ivan, and the shadow settings are Niki's (`plan.md`, 30 Nov).

## 6. Known gaps

- Fixed 7 Dec, but only in the game after Ivan re-bakes `Main.unity`: the clothing tint also coloured the skin and hats (J7 play check). Unnamed villagers now wear crowd looks (body + hat or hair + palette) instead.
- The arm-less rig `PF_ToolHolderRig` was never used and was removed on 7 Dec.
- Readability at 20 m was checked in an editor render, not in play: [READABILITY_20M_2026-12-06.md](../playtest/READABILITY_20M_2026-12-06.md).
- Nothing above has been played by a person since J2-J4 were merged; the J7 file lists the check still to do.
