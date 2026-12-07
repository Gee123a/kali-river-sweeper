# ARCHITECTURE.md — Unity URP + Blender System Design & Contracts

> **Purpose**: Defines the conflict-free folder hierarchy, `RiverMath` coordinate mapping (`130m × 180m`), C#-to-Shader/Collider contracts, and the `SK_ExcavatorAmfibi` IK + hydraulic piston rigging spec shared across **Ivan**, **JC**, **Wesley**, and **Niki**.

![Game Flow & River Topology](./kali_game_flow_and_architecture.png)

---

## 1. Repository Directory Structure (Conflict-Free Ownership)

```text
kali-river-sweeper/
├── AGENTS.md                                # [Ivan] Master AI rules, directory boundaries & guardrails
├── CLAUDE.md                                # [Ivan] Quick AI entry pointer
├── README.md                                # [Shared] Overview, team split & quick start
├── plan_ivan.md                             # [Ivan] Isolated implementation plan (Core C#, Map, Report)
├── plan_jc.md                               # [JC] Isolated implementation plan (Props, Tools, IK Rig, Lighting)
├── plan_wesley.md                           # [Wesley] Isolated implementation plan (12 Env Meshes, Shaders)
├── plan_niki.md                             # [Niki] Isolated implementation plan (VFX, SDG report, narrative)
├── docs/
│   ├── PLAYBOOK.md                          # Master AI-assisted production playbook & rubric scorecard
│   ├── PRD.md                               # Product Requirements, 20 Kopdes BuyTool tools, swim/stamina/drowning, 3-class waste & 5 endings
│   ├── ARCHITECTURE.md                      # System design, C# contracts & rigging architecture (this file)
│   ├── DESIGN.md                            # Visual identity, color palette, PBR rules & HUD typography
│   ├── TECH_STACK.md                        # Unity 2022.3.46f1 URP, Blender 5.3.0 & poly budgets
│   ├── TEAM_WORKFLOW.md                     # Integration sequence, Git rules & ready-to-paste prompts
│   └── KALI_Asset_Master_Tracker.xlsx/.tsv  # Complete asset deliverable tracker
├── tools/
│   ├── play-3d.html                         # [Ivan] Standalone Three.js browser prototype (zero Unity needed)
│   └── map-editor.html                      # [Ivan] Interactive river level layout editor
└── unity/
    ├── ProjectSettings/ProjectVersion.txt   # Unity 2022.3.46f1
    ├── Packages/manifest.json               # URP 14.0.11, ShaderGraph
    └── Assets/_Project/
        ├── Scripts/                         # [Ivan ONLY] Core/ (incl. ToolCatalog, RiverTrashItem, RiverTrashSpawner), Player/ (incl. KaliHud, KaliShop, KaliMinimap), Editor/
        ├── Data/kali-river-map.json         # [Ivan ONLY] 53 spatial river nodes, +Z flow & 3 stations + Pengepul
        ├── Props/                           # [JC ONLY] Trash/ (Normal, Medical, Biohazard), Tools/ (20 PF_Tool_*), Equipment/
        ├── Rigging/                         # [JC ONLY] SK_ExcavatorAmfibi.fbx & Animator controllers
        ├── Lighting/                        # [JC ONLY] KaliLightingBuilder.cs, PF_LightingRig, Profiles
        ├── Environment/                     # [Wesley ONLY] Meshes/, Materials/, Textures/, Prefabs/ (SM_Env_*)
        ├── Shaders/                         # [Wesley ONLY] SG_KaliWater.shadergraph, SG_TrashTriplanar
        ├── VFX/                             # [Niki ONLY] 4 URP VFX / Shuriken particle prefabs
        ├── UI/                              # [Niki ONLY] Canvas_SDGImpactReport, Fonts (also used by Ivan's HUD & shop); Canvas_HUD, Canvas_ShopBankSampah retired
        ├── Audio/                           # [Ivan ONLY] Ambience, splash, siren, footsteps & UI SFX
        ├── HudArt/                          # [Ivan ONLY] Ink icons for the HUD and shop
        └── Scenes/                          # [Ivan Integration] Generated via KALI > Load Default Purpose-Built Map
```

---

## 2. Single Source of Truth Constants & Coordinate Contract (`RiverMath`)

Defined in `unity/Assets/_Project/Scripts/Core/RiverFlowBuoyancy.cs` and mirrored in `tools/play-3d.html`:

| Constant / Method | Exact Value / Formula | Impact Across Team |
| :--- | :--- | :--- |
| `WorldW` / `WorldH` / `MapScale` | `1040f` / `1440f` / `0.125f` | **Wesley's Terrain Footprint** MUST equal **`130m (X) × 180m (Z)`**, centered at `(0, 0, 0)`. |
| `ToWorld3D(mapX, mapY, elev)` | `((mapX - 520) * 0.125, elev, (mapY - 720) * 0.125)` | Converts `kali-river-map.json` nodes into Unity meters. |
| `RiverCenterMapX(mapY)` | `520 + sin((mapY / 1440) * PI * 1.6) * 58` | Exact S-curve centerline Wesley's `SM_Env_RiverValleyTerrain` riverbed must follow. |
| `RiverHalfWidthMap(mapY)` | Base width `22.5m`, narrows at `mapY = 740` (Bridge), widens at `mapY < 320` & `mapY = 1220` | Houses/warung madura (`+0.8m` elev) must stay clear of channel banks (`IsInRiver()`); boat navigation (`RiverNavEdges`, `IsPointInBoatChannel`) syncs with `KaliRiverBanks`. |
| Current Vector & Linear Water Y | `waterLevelY = -0.25f + TotalTrashInRiver * 0.020f` (`Overflow 1.40m`, `Sell-Lock 1.85m`, `Fatal 2.45m`), drift toward **`+Z` downstream** (`Gunung Sampah` `-Z` upstream $\to$ `Pintu Air` `+Z` downstream barrier) | Floating trash (`JC`), water flow UV pan (`Wesley`, **`+V`**), and foam (`Wesley`/`Niki`) align on **`+Z`**. |

---

## 3. C# Runtime Hooks & Integration Contracts

All subsystems integrate via these verified symbols in `Scripts/`:

### A. Shader Global Contract (`RiverGameManager.cs` $\leftrightarrow$ `Wesley`)
- `RiverGameManager.NotifyState()` (throttled ~10 Hz on continuous ticks) executes **`Shader.SetGlobalFloat("_WaterClarity", waterClarity)`** (`0.05f` polluted muddy brown $\rightarrow$ `1.0f` crystal turquoise).
- `SG_KaliWater.shadergraph` MUST define a Blackboard Float property with exact Reference Name **`_WaterClarity`**.
- Water surface panning: dual normal maps scrolled in **`+V`** (`+Z` downstream world flow); depth absorption via `Scene Depth - Screen Position (W)`; shoreline/trash foam via `Step(0.35, DepthDiff)`.

### B. Collider & Name Hooks (`KaliPlayerController.cs` $\leftrightarrow$ `Wesley` & `JC`)
- `TryFindNearestHub()` scans `Physics.OverlapSphere(pos, 7.5f)` for **`1 / 2 / 3 / E`** station interactions:
  - GameObject containing **`"Bank Sampah"`** with Collider $\rightarrow$ `Normal` waste station.
  - GameObject containing **`"Pos Medis"`** with Collider $\rightarrow$ `Medical` B3 waste clinic.
  - GameObject containing **`"Karantina Biohazard"`** with Collider $\rightarrow$ `Biohazard` quarantine bunker.
  - GameObject containing **`"Gudang Pengepul"`** with Collider (near Spawn) $\rightarrow$ cheap all-in-one bulk dump (`SellAllAtPengepul()`).
  - GameObject containing **`"Koperasi Desa"`** or **`"Kopdes"`** with Collider $\rightarrow$ upgrade, vessel & 20-tool shop (`OnShopRequested`, `BuyTool(int)`, `IsToolOwned(int)`; `MapJsonImporter` remaps legacy `"toko_alat"` JSON types to `KoperasiDesa`).
  - GameObject containing **`"Dermaga"`** with Collider $\rightarrow$ exclusive `[E]` boat embark/disembark port (`OnNearbyDermagaChanged`) and dry-dock recovery; on foot, players can walk/sprint (`6.5/10.5 m/s`) or enter `RiverMath.IsInRiver` to **swim on the water surface** (`swimSurfaceOffset = 0.25f`, `swimStamina` draining `8/16/4 s⁻¹`, `18 s⁻¹` regen on land/`Jembatan`/`Dermaga`/boat, `14 HP/s` drowning damage at `0` stamina) and climb back out at banks/`Dermaga`.
  - Wrong-station discards trigger Rupiah fines (`[E]` calls safe `DiscardLegalAtStation`); during `IsSellLocked` (`waterLevelY >= 1.85m`), hubs lock and player holds **`Q`** (`0.5s`) to dump cargo on high ground.
- `TryScoopOrDredge()` uses camera-aimed nearest-target selection (`SafeClosestPoint` for non-convex `MeshCollider` safety) on **`Left Click`**:
  - GameObject with **`RiverFlowBuoyancy`** + **`RiverTrashItem`** + Collider $\rightarrow$ scoops `Normal`, `Medical` (prick risk mitigated to `0%` once `#10 Capitan Ular` milestone unlocks), or `Biohazard` (DoT in cargo past `30s`).
  - `PintuAirPile_Zone` is an invisible marker (storm chevron target) with no collider or renderer; jammed trash at the gate comes from `KaliBundleField`.
  - GameObject containing **`"Gunung Sampah"`** + `GunungNodeController` + Collider $\rightarrow$ bottom-anchored dredge scaling (`excavatorUnlocked` or tool `#13+`).
  - **Equipped Tool Colliders**: `PF_Tool_*` `BoxCollider` must be **`isTrigger = true` or disabled while equipped** (`KaliPlayerController` forces this on equip).

### C. Prefab Auto-Spawner Hooks (`MapJsonImporter.cs` $\leftrightarrow$ `JC` & `Wesley`)
Menu item **`KALI > Load Default Purpose-Built Map`** splits West/East `Ground_Daratan` banks (open water channel down to `-2.0m`, when `SM_Env_RiverValleyTerrain` is absent), elevates `Jembatan Utama` (`Y = +3.6m`), attaches `RiverTrashSpawner`, adds `HUD_Kali` (`KaliHud` with the `[H]` guide, `KaliShop`, `KaliHud.Instance`, `RestartTutorial()`), `KaliMinimap`, and `Canvas_StartMenu.prefab` (`NikiRootPrefabs` with stray cleanup + Save v2 parity in `KaliStartMenuController`), snaps service point marks (`EnvServicePointMarks.Snap(hideMissing: false)`), registers JC's 5 organic bundles (`BanBekas`, `BatangPisang`, `EcengGondok`, `KasurKapuk`, `SandalSwallow`) in `NormalTrashNames`, places `PF_Prop_SpillBarrierFloat.prefab` (`SpillBarrierFloat_1`, `SpillBarrierFloat_2`) and `PF_Prop_PumpGenerator.prefab` (`PumpGenerator_PosMedis`), parses all **53 nodes** in `kali-river-map.json`, and auto-loads:
- `Assets/_Project/Lighting/Prefabs/PF_LightingRig.prefab`
- `Assets/_Project/Lighting/Prefabs/PF_Lantern_Warung.prefab` (attached above `warung` nodes)
- `Assets/_Project/Lighting/Prefabs/PF_WarningBeacon_PintuAir.prefab` (attached atop `+Z` downstream `sluice_gate`)
- `Assets/_Project/Props/Equipment/Prefabs/PF_Prop_TrashBoomSegment.prefab`
- `Assets/_Project/Props/Trash/Prefabs/PF_Trash_{BotolLifeman,BotolSprit,BungkusIndomy,BungkusRisol,BungkusSariBoti,KotakRokok,SachetKecapBingo,SachetMoli,StyrofoamMakanan,AquaBottle_600ml,AquaGalon_19L,MedicalBag,SyringeBox}.prefab` (plus legacy/fallback `PF_Trash_BiohazardDrum` / `PF_Trash_RadioactiveBarrel`)
- `Assets/_Project/Props/Tools/Prefabs/PF_Tool_<Name>.prefab` (`#01 SendokMakanBengkok` .. `#20 GarukSkimmerHidrolik`)
  - **Drawbridge (1 Dec)**: the scene object **`"Jembatan Utama"`** (FBX `SM_Env_JembatanUtama`) has two child leaves named exactly **`Jembatan_Daun_Barat`** and **`Jembatan_Daun_Timur`**, each with its origin on its hinge (x = -7.2 and +7.2 m, deck underside). `KaliDrawbridge` attaches itself to the bridge at runtime (no scene change), turns the leaves 75 degrees in 3 s while the excavator is aboard within 14 m along the river, adds kinematic colliders to the leaves, and never closes onto the excavator or player. The fixed deck keeps the baked `MeshCollider`. Keep both names and the pivots when re-exporting; re-bake the map after changing the mesh.
  - **Excavator**: found by the name **`"Landasan Ekskavator"`**; `KaliPlayerController` drives it (land speed 3.5, water 2.5 m/s, turn 45 deg/s) and blocks it only on colliders it does not already touch. Its box collider is about 4.8 x 5.7 x 9.3 m.

### D. Event Subscriptions for UI & VFX (`RiverGameManager.cs` & `KaliPlayerController.cs` $\leftrightarrow$ `Ivan`: HUD, shop, audio; `Niki`: VFX, SDG report)
- `RiverGameManager.Instance.OnStateChanged` (throttled ~10 Hz on continuous ticks) $\rightarrow$ Refresh the HUD (`KaliHud`: `rupiah`, `cumulativeEarnings`, `playerHealth`, `swimStamina`, `maxSwimStamina`, `SwimStaminaNormalized`, `isPlayerSwimming`, `IsSwimming`, `IsDrowning`, `cargoCount/cargoCapacity`, `normalCargo/medicalCargo/biohazardCargo`, `currentWaterLevelY`, `IsBankOverflowing`, `IsSellLocked`, `IsBiohazardDotActive`, `BiohazardGraceRemaining`, `SiagaLevel`, `floodPressure`, `monsoonCountdownRemaining`, `equippedToolIndex/highestUnlockedToolIndex`, `waterClarity`, `gunungSampahHealth`, `communityTrust`, `medicalWasteSecured`, `biohazardWasteSecured`, `infectionIncidents`, `wrongDiscardCount`, `totalFinesPaid`, `unpaidFineDebt`, `pengepulHazardDumped`).
- As built since 2026-11-29: `Canvas_HUD` is switched off; `KaliHud` (code-built uGUI under `HUD_Kali`) reads the state itself each frame and draws the HUD and menus. `KaliMinimap` draws the map.
- `RiverGameManager.Instance.OnToolUnlocked(ToolDefinition)` & `OnEquippedToolChanged(ToolDefinition)` $\rightarrow$ Show Kopdes tool-availability toast (no free auto-equip; purchase via `BuyTool(int)`) & update active tool HUD slot.
- `RiverGameManager.Instance.OnHazardOrAlert(string msg, bool isDanger)` & `OnStationAuditReceipt(StationAuditReceipt)` $\rightarrow$ Display prick, Biohazard DoT, swim stamina/drowning warnings, wrong-station fine receipts, and Sell-Lock alert banners.
- `KaliPlayerController.OnSwimStateChanged(bool isSwimming)` & `OnAimTargetChanged` $\rightarrow$ Drive swim HUD/wake feedback and crosshair target hazard preview.
- `RiverGameManager.Instance.OnWeatherChanged(bool isMonsoonStorm)` $\rightarrow$ Toggle `VFX_MonsoonRain` and storm lighting/audio.
- `RiverGameManager.Instance.OnEndingTriggered(GameEnding)` / `OnEndingWithDiagnosisTriggered(GameEnding, string)` $\rightarrow$ Display `Canvas_SDGImpactReport` for **`TrueSdgVictory`**, **`PartialSurvival`**, **`CompromisedOceanFlush`**, **`FloodFail`**, or **`HealthFail`**.

---

## 4. Hero IK & Hydraulic Rigging Spec (`SK_ExcavatorAmfibi` — `JC`)

1. **Bone Hierarchy & Coordinate Alignment**:
   - Blender orientation: Excavator faces **`-Y`** (Front), Left = **`+X`**, Up = **`+Z`**. Ensure the Unity Prefab forward aligns with **`+Z` (blue arrow)** on the root hull.
   - `B_Root_Hull` (Pontoon hull + `B_Spud_Leg_FL/FR/BL/BR` lowering `0 to -3.5m` in Z)
   - $\rightarrow$ `B_Turret_Slew` (360° Z rotation) $\rightarrow$ `B_Arm_Boom` (`4.2m`) $\rightarrow$ `B_Arm_Stick` (`2.8m`) $\rightarrow$ `B_Tool_Bucket` (`1.4m` dredge scoop + clamp)
   - Hydraulic cylinder parents: `B_Piston_Boom_Base_L/R` under `B_Turret_Slew`; `B_Piston_Stick_Base` under `B_Arm_Boom`; **`B_Piston_Bucket_Base` under `B_Arm_Stick`** (matching physical stick-mounted actuator geometry).
   - Cab seat socket: `B_Cab_Seat` under `B_Turret_Slew` (inside the open operator cab). `KaliPlayerController` puts the camera 0.78 m above it while the player is aboard, so the view turns with the turret; arms and tool are hidden in the cab.
   - Controllers (Deform UNCHECKED): **`CTRL_IK_Bucket` anchored at wrist hinge** (`B_Tool_Bucket` head / `B_Arm_Stick` tail) + `POLE_Elbow_Target`.
2. **IK Solver & Rotation Control**:
   - Pose Mode on `B_Arm_Stick` $\rightarrow$ `Inverse Kinematics` constraint $\rightarrow$ Target `CTRL_IK_Bucket`, Pole `POLE_Elbow_Target`, **`Chain Length = 2`** (Boom + Stick only).
   - Add `Copy Rotation` on `B_Tool_Bucket` targeting `CTRL_IK_Bucket` so one wrist controller handles reach + scoop curl.
   - Note: Blender's IK solver with a Pole Target overrides `Limit Rotation` constraints; keep `CTRL_IK_Bucket` keyframes within ergonomic reach (Boom `-15°..75°`, Stick `-110°..+10°`) when animating.
3. **Zero-Clipping Hydraulic Pistons**: Mutual **`Damped Track` (`+Y`)** pairs (`Base` $\leftrightarrow$ `Rod`) for Boom L/R, Stick, and Bucket so chrome shafts telescope smoothly with zero gaps or clipping.
4. **FBX Export Protocol (Blender 5.3 $\to$ Unity 2022.3)**:
   - `Ctrl + A -> All Transforms` (`Scale: 1.0`, `Rot: 0,0,0`), reproducible build via `blender -b -P blender/Scripts/build_all.py`.
   - Forward: `-Z Forward`, Up: `Y Up`, Smoothing: `Face`.
   - Armature tab: **UNCHECK `Add Leaf Bones`** (verified zero `_end` bones).
   - Unity Inspector Rig tab: Animation Type **`Generic`**, Root Node **`B_Root_Hull`**.
   - Material slots (`4,298 tris`): `M_Excavator_Body`, `M_Hydraulic_Steel`, `M_Pontoon_Rubber`.
