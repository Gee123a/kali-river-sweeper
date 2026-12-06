# Phase 2 design: tools, storage, pay and drop boxes

Builds on Phase 1 (`KaliBundleField`, mountain HP). Parent: [plan.md](../plan.md). Numbers match the simulator preset `adopted` unless marked **new**. R2-I1 to R2-I3 are built (not Play Mode tested).

## R2-I1 Lift table (`ToolCatalog`)
*Superseded: lifts changed on 29 and 30 November and the Garuk slot was removed. `ToolCatalog.cs` has the current values.*
Lift (`BatchCount`) per click:

| Role | #: lift |
|---|---|
| Serok | 1:1, 2:3, 5:8, 6:12, 7:20, 9:30, 12:60, 14:150 |
| Capit | 3:1, 4:2, 10:4 |
| Ganco | 8:1, 13:5, 16:12, 17:16 |
| Garuk (jam) | 11:8, 15:25, 18:60, 19:80, 20:200 |

- Prices, cooldowns and reach stay as in `ToolCatalog`.
- Scoop radius grows with lift so a big tool can actually fill: `radius = clamp(1.5 + sqrt(lift) * 0.25, 2.0, 5.0)` **new**.
- Role rules stay as in Phase 1.

## R2-I2 Storage, pay, hazards
**Storage**

| Level | Storage | Capacity | Price |
|---|---|---|---|
| 0 | hands | 40 | start |
| 1 | sack (new `UpgradeTier.Sack`) | 150 | Rp 3,000 |
| 2 | sampan | 600 | Rp 40,000 |
| 3 | excavator | 2,000 | Rp 120,000 |

- On foot: hands or sack. Sampan hold only while in the boat. Excavator hold only while aboard (boarding is Phase 3; until then the excavator hold counts once owned, **new** stopgap).
- Each holder keeps its own load; leaving a vehicle leaves its load inside.
- `grab = min(lift, free space, bundles in reach)`.
- The shop shows lift and warns "lifts more than you can carry".

**Pay per bundle:** Normal 200, Medical 450, Biohazard 700, times the trust multiplier (1.15 at trust 70+, 0.75 under audit). Pengepul pays a flat Rp 100 per bundle for any class and stays open in high water.

**Trust and fines, rescaled for large loads (new):** correct delivery +1 trust per 5 bundles (min 1, max 10 per delivery). Wrong station: fine 20 / 40 / 60 per bundle, trust -1 per 5 bundles (min 1, max 10).

**Hazards:** medical prick chance is rolled once per click, not per bundle. Biohazard exposure rules unchanged.

## R2-I3 Drop boxes
- Three boxes near the middle of the map, about 8-10 m walk from the water: trash, medical, biohazard.
- Each has a child named `<name>_ServicePoint` whose name contains `Bank Sampah`, `Pos Medis` or `Karantina Biohazard`, so the existing service-point, prompt and chevron code works with no new station type.
- Same price and rules as the station. Wesley's `PF_Env_DropOffB3` supplies medical and biohazard art; trash box is a placeholder until R2-W1.

## Order and tests
1. R2-I1, then R2-I2, then R2-I3 (all touch `RiverGameManager` or the importer, so one writer at a time).
2. QA: lift table values, capacity per level and aboard rule, grab clamps, pay and trust formulas, one prick roll per click, Pengepul open when sell-locked, drop boxes recognised as service points.
3. Re-run `docs/playtest/river_loop_sim.py --table adopted` after any number change.

## JC branches review (2026-11-29)
`jc-river-loop`, `jc-toolswing-unity`, `jc-headlook`: **merged**, prefabs built, river uses the instanced bundles (QA 27/27). Tool swing is built but not wired to the player.
- Six instanced bundles have no colliders and one instanced material; names carry `Medis` / `Biohazard`. After merge: run the JC build menus, point the importer's bundle lists at `PF_Trash_InstBundle_*` with scale 1, re-measure frame time.
- Truck prefab: origin at ground, forward +Z, child `Socket_Load`. Fits R3-I2.
- Easter egg prefabs carry a trigger box on the root as the pickup volume (R4-I2).
- Tool swing: run **KALI > JC > Build Tool Swing Rig**, wire per `Rigging/README.md`, then remove the procedural `ToolSocket` swing.
- Head look ships the animation only; making villagers look at the player is still Ivan's code.
- JC's outputs (prefabs, `.meta`) are not committed; they are built in Unity 2022.3 here.
