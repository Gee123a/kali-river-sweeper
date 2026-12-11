# KALI Plan (exhibition)

Updated 8 December 2026. Game rules are in [docs/PRD.md](./docs/PRD.md); this file does not repeat them. Setup, controls and build steps are in [README.md](./README.md).

## Build status

- Unity `2022.3.46f1`. As of 6 Dec the code compiled and `KALI > QA > Run Core Verification` passed 53/53 suites (5,606 asserts), headless.
- Latest merged game work: save v2 and Continue on the title screen, 60 FPS cap, "Saya terjebak" button, tutorial replay, bank-synced boat limits, visible Regu Warga crew, victory cutscene, five quests (Evakuasi removed), amphibious excavator and drawbridge, re-baked `Main.unity`.
- The balance simulator passed all 8 targets on 6 Dec. It lives at `docs/playtest/river_loop_sim.py`. It models rules only, so a real play decides.
- **No person has played a full run yet.** Tests prove the rules, not the feel. Not yet checked by hand: driving the excavator, the drawbridge lifting for it, a storm and a flood with the current trash rules, how materials and crew feel.

## Who owns what now

| Member | Owns |
|---|---|
| **Ivan** (coordinator) | `Scripts/` (core, player, editor), `Data/`, `Audio/`, `HudArt/`, `tools/`, pause and end menus, minimap, Kopdes shop, HUD game logic |
| **JC** | `Props/`, `Rigging/`, `Lighting/`, `Branding/`, quest scripts (`KaliQuest*`) |
| **Wesley** | `Environment/`, `Shaders/` |
| **Niki** | `VFX/`, `UI/`, welcome screen, HUD layout, SDG report, Sidang script, villager dialogue lines, shadow settings |

- Niki's delivered HUD, shop and audio work counts as Niki's contribution, although Ivan's versions replaced it (agreed by Niki afterwards).
- Editing another member's files needs their OK. Only Ivan saves `Main.unity` unless agreed.

## Still open

Everything below is unchecked or not reported. "Say if done" means nothing in the repo shows it.

### Play checks (the biggest gap)

- One full human run each (Ivan, JC, Wesley, Niki): buy tools, sort at all three stations, a storm, a flood, Continue after quitting. Note every confusing moment.
- Drive the excavator: board, drive on land and river, scoop, unload, restart, storm and pause while aboard. Two people should do it.
- Lift the drawbridge with the excavator.

### Ivan

- Measure frame rate with 8,000 bundles on the exhibition laptop.
- Decide whether to stay on Unity `2022.3.46f1` or patch (`CVE-2025-59489`); never commit another version's `ProjectVersion.txt` unless the whole team moves.
- Tune balance from the first real play.
- Review the quest-tool grant rule: if the role slot already holds a stronger tool, the grant is refused and the reward is lost.
- Villagers who give quests speak only quest lines while a quest is offered or running. Keep, or mix in the water and trust lines?
- The "Air surut" message can appear for a boat that left the channel without a flood.
- Board a boat at a dock with a pier close by (the boat's wider collision shape is not overlap-checked).
- East drop points are 6.6 to 6.9 m from the water (spec 8 to 10 m).
- Gudang Pengepul service point in high water: check in play.

### Wesley

- Drawbridge model points: the leaves clip the river pier posts and caps (up to 15 cm closed, 20 cm open) and the fixed rope rails (2 cm closed, 15 cm open); the two inner rope-rail ends overlap by 3 cm. `VerifyDrawbridgeGeometry` prints them as `DRAWBRIDGE NOTE`.
- Colliders for kampung jetty posts (`PF_Env_JettyKayu`) and `PF_Env_KampungDressing`; trash passes through them now.
- Excavator landing, ramp and bank collision (X4): check that banks and jetties do not snag it.
- Say if done: drop-box officers at Utara Timur stay on the dry bank (fix is in `KaliDropBoxManager.ResolveWalkDirection`), Karantina marker readable from far and the pos ronda look, seller behind the counter and B3 kiosk zones, transforms, lightmap UVs and `.meta` for every environment prefab.
- River and jam readability with 8,000 bundles; trash visibility on turbid water.
- Report section: environment and shaders.

### Niki

- Excavator prompts, splash and wake particles, engine sound (X5): not in `main`; old branch `niki-vfx` has 28 commits not in `main` (last 27 Nov), say whether anything in it is needed.
- Check screen layout in Play Mode at 16:9 and 16:10 (tutorial, key hints, materials line, crew card, help sheet, flood panel).
- Rebuild the start menu (`KALI > UI > Build Canvas_StartMenu`) and check the shadow frame rate at 60 FPS.
- End-of-run visual check of the SDG report.
- Quest tools and egg tools: the shop should show their source instead of a Beli button.
- Report section: VFX, UI and narrative.

### JC

- Check the first-person tool, pick-up, unload and `Q` dump clips in play.
- Check the quests once, including the material prizes and waypoints.
- Do not change the player hand rig (agreed with Agus and Cecil).
- Report section: props, rigging and lighting.

### Team

- A trash-not-drawn bug on one friend's laptop (6 Dec, unresolved): the 14 bundle variants point at meshes by GUID. If that copy created its own `.meta` files for `Props/Bundles/Meshes/` and `Branding/` before the committed ones arrived, the GUIDs differ and nothing is drawn, with no error. Check `git status` for untracked `.meta` files there and the `Managers` object's `KaliBundleField` variants for "None (Mesh)".
- Everyone pulls `main` and lets Unity re-import before editing; push to `main` only with Ivan's OK.

Not planned: truck service, kampung projects, map rebalancing, driving the boat onto land.

## Exhibition checklist

- [ ] Merge branch `fix/exhibition-paper-rename`, then rebuild `KALI.app` (start-menu paper fix and product rename to KALI). Steps are in [README.md](./README.md).
- [ ] Open the fresh build and check the start menu, then a full start-to-first-sale in under a minute.
- [ ] Every visitor can start a fresh game: with a save present the title shows `Lanjutkan` and `Permainan baru` (press it twice, or `N` twice, to delete the save and start clean). Check this on the exhibition laptop. After an ending the save is deleted and `R` restarts.
- [ ] Booth runs staffed, so no idle-reset timer is needed. A staff member restarts from the Pause menu (`Esc`, then `Ulang dari awal`, confirm) or the ending screen (`R`) between visitors.
- [ ] How-to-play card at the booth: print [docs/BOOTH.md](./docs/BOOTH.md) (one page).
- [ ] English pitch (30 to 60 seconds): the problem (trash blocks the only river of a village), what the player does (scoop, sort at three stations, buy better tools, survive storms), the SDG links (6.3, 11.5, 14.1), and what the team built (Unity, Blender, shaders). Draft in [docs/BOOTH.md](./docs/BOOTH.md); Ivan owns it.
- [ ] Demo key `U` (+Rp 1,000,000) is on; mention it to staff for skipping ahead.
- [ ] Frame rate and sound checked on the exhibition laptop at the booth's screen size.

Every task ends with: compiles, **KALI > QA > Run Core Verification** passes, played once, committed by its owner.
