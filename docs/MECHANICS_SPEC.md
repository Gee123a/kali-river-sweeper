# KALI — Core Mechanics Spec v2 (2026-11-28, from Ivan's playthrough)

Low-poly look, **real-world logic**. A player should be able to guess every rule from what they see.
Builds on [PROGRESSION_REDESIGN.md](./PROGRESSION_REDESIGN.md).

> **As-built status (2026-11-29, R6-I2):** A, B, C2, E, F and I are built as written, except where a line below says otherwise. D and G are updated to the code. Numbers and mechanics that the code no longer uses are marked *superseded*. The playthrough table is kept as history.

## Playthrough findings → root cause
| What Ivan felt | Root cause (code) |
|---|---|
| Spawned and had no idea what to do | No objective. `KaliFieldGuideOverlay` is hidden until [H]. |
| Could sell "from a mile away" | Hub detection = 7.5 m `OverlapSphere` that also matches the `*_RiverDockTrigger` boxes, which span from the station to the river (`MapJsonImporter.cs:838`). |
| [1]/[3] pink lines meaningless | The `BC_StationDockSheet` quick-discard keys use a magenta "DENDA" hatch for wrong-station classes, and nothing explains it. |
| Buying tools doesn't work | `Canvas_ShopBankSampah.prefab` was never built (importer skips it silently). The [1–4] Kopdes fallback sells only upgrades, never tools. |
| Can't switch tools | Only scroll / `[ ]` cycles **owned** tools, and nothing can be bought, so the player only ever has #1. No hotbar. |
| Trash too small and too few to flood | Prefabs are real scale (7–22 cm). 1 unit per 4.2 s, cap 72. Every floating item raises water 2 cm (not physical). |
| Biohazard too frequent and punishing | 15% of spawns, a 10 s grace, then 4–12 HP/s. |

## A. Stations — "stand at the counter"
- Every station gets one **service point**: a small trigger in front of its door/counter, named `<Station>_ServicePoint`, sphere r = 2.0 m, at ground level.
- An interaction is valid only if:
  - the player is inside the service point, **and**
  - they are facing it (dot ≥ 0.5), **and**
  - they are on foot or docked.
- River dock triggers are used only for boat docking at Dermaga, never for selling.
- The prompt shows only when valid: `[E] Setor di Bank Sampah`.

## B. Selling — auto-sort, no fine keys
- **[E] at a station** deposits only the waste that station accepts. Everything else stays in cargo. The [1]/[2]/[3] discard keys are **removed**.
- **The prompt tells the truth before you press:**
  - `Bank Sampah menerima: Normal ×5 → Rp 20.000`
  - grey line: `Medis ×2 → bawa ke Pos Medis`
- **No accidental fines.** Fines and trust loss happen only from deliberate bad choices:
  - Gudang Pengepul "jual semua" (hold [E] 1 s; flat Rp 100 per bundle; trust -1 per 5 hazard bundles, max -10 per sale). *Superseded: was -8 / -12 per item.*
  - [Q] dump outside Sell-Lock (same trust rule; free during Sell-Lock)
- **The dock sheet becomes an "Accepts" card:**
  - station name
  - accepted class with an icon and price
  - a cargo preview
  - no hatch or pink, unless the player is actually about to do something harmful (Pengepul hazard).

## C. Tools — hotbar + Kopdes shop (realistic carrying)
- **Hotbar of 3 slots** (4 until 30 Nov) (you can't carry 20 tools):
  - Keys **1–3** select a slot.
  - Scroll / `[ ]` cycle.
  - Slot 1 starts with #1 Sendok.
  - The HUD shows slot icon, name, reach/batch, and the prick-risk %.
- **The Kopdes shop opens with [E] at its service point** (mouse UI, cursor unlocked, movement paused while open).
  - It lists tools whose tier is open (tier rules: PROGRESSION_REDESIGN §2).
  - Each entry shows price, stats (reach, batch, cooldown, prick %, can dredge Gunung) and state (owned / locked: reason / affordable).
- *Superseded by C2:* buying puts the tool in its **role's** slot, and the old tool there is traded in automatically for 50% (shop tools only).
- **Upgrades** (Kampung bins, Sampan, Trash Boom, Excavator) sit in a second tab. Sampan and Trash Boom later become quest rewards (redesign §2).
- **Materials and crew (built 1 Dec):** the six strongest tools also cost Plastik, APD or Logam from correct sorting; Regu Warga (3 levels) replaces free villager help. Numbers: [plan.md](../plan.md) section 2.
- **Excavator (built 1 Dec):** boardable with `E`, drives on land and river, scoops with its own catch size; the Jembatan Utama centre span lifts for it (`KaliDrawbridge`).
- `RiverGameManager` owns the hotbar state (`int[] hotbar`, `SelectSlot`, `OnHotbarChanged`). The UI only listens.

## D. Trash & water — readable and physical
- **Readable size:** river trash spawns as floating **bundles** (kresek bag, bottle raft, styrofoam slab). Each visual bundle is ~0.5–1.0 m and is scaled up 2.2× from prop scale. The low-poly exaggeration stays honest: each bundle carries 2–4 `trashUnits`.
- **Floats on top:** trash sits +0.06 m above the water surface with a bob. Turbid water must never hide it.
- **Volume (as built):** the mountain pours 30 bundles/s into a river that starts with 3,000 bundles. The mountain stock is HP / 20 = 50,000 bundles (1,000,000 HP). *Superseded: the spawn-interval, visual-cap and storm-interval numbers.*
- **Water rises with the bundle count (as built):** `waterY = 2.45 m × clamp((bundles − 3000) / 5000) + rainRise`. *Superseded: the pile-based formula (`0.022` / `0.004`).*
  - `rainRise` ramps 0 → +0.55 m over each storm, then drains to 0 in ~20 s.
- **Monsoon storms repeat (no timer ending):** first storm at 180 s of play, 45 s long, then every 300 s start to start (180, 480, 780 …). Alerts: 30 s before, on start, and on end (`Badai reda - air surut.`). The upstream surge (8 s → 3 s per piled unit) runs during each storm. Piled trash stays until the player clears it. Only flood, `0 HP`, dredging Gunung to 0% or an emergency flush end a run.
  - Clearing bundles from the river lowers the water, including the jammed **barrier pile** at Pintu Air (Serok). The Trash Boom also pulls jammed bundles at the gate.
  - The storm speeds the upstream drift ×1.5 (as built).
- **Thresholds stay (as built):** bank overflow 1.40 m (~5,860 bundles), Sell-Lock 1.85 m (~6,780), fatal 2.45 m (8,000). An idle player floods after about 23 minutes; a careful run wins in about 32 minutes (simulator, 1 Dec). Check with `docs/playtest/river_loop_sim.py --preset built`.

## E. Hazards — rare and fair
- **Spawn mix** (household plastic dominates real Indonesian rivers): Normal 80%, Medical 14%, Biohazard 6%.
- **Medical prick (as built):** damage 4 HP (was 18, then 10), one roll per click. Chance is halved: 25% #3, 12% #4, 0% #10 Capitan Ular.
- **Biohazard:**
  - 30 s safe carry, then 1.5 HP/s + 0.5 per extra drum (cap 4 HP/s).
  - Geiger ticks speed up through the last 10 s.
  - The grace timer pauses in a boat (sealed hold).

## F. Onboarding — an objective, always
- **Objective pill** (top-left, always visible), driven by `RiverGameManager.CurrentObjective` + `OnObjectiveChanged`. First-run chain:
  1. `Ambil sampah di sungai — klik kiri saat dekat (lihat tumpukan di depan)`
  2. `Bawa ke Bank Sampah — berdiri di depan loket, tekan [E]`
  3. `Sampah medis → Pos Medis, biohazard → Karantina (ikuti papan arah)`
  4. `Beli alat lebih baik di Kopdes [E] — pilih slot 1–3`
  5. `Badai datang! Bersihkan tumpukan di Pintu Air agar air turun`

  The chain then continues into the quests (Pak RT Q1).
- The controls panel auto-shows for the first 15 s, then folds into the [H] pill.
- Pak RT stands at spawn and delivers step 1 as dialogue once Task 6D lands.

## G. Money & progression (summary — full rules in PROGRESSION_REDESIGN)
- **Income:** station deposits (Rp 200 / 450 / 700 per bundle × trust mult), Trash Boom (Rp 1,500 every 5 s). Quests pay trust, not Rp. No clean-combo.
- **Tools** need cumulative Rp ≥ price, **and** Rp to buy. *Superseded: trust and quest tier gates and the combo streak are cancelled and not built.*

## H. NPC wiring (summary — Task 6D)
- [E] Bicara, state-based lines, reactions to clarity and storm, quest givers.

## Ownership
| Part | Owner |
|---|---|
| A, B, C, D, E, F logic and events (`RiverGameManager`, `KaliPlayerController`, `RiverTrashSpawner`, `MapJsonImporter`, `KaliFieldGuideOverlay`) | Ivan |
| Shop UI polish, hotbar HUD art, Accepts card art, objective pill art | Ivan (moved from Niki on 2026-11-29; built in `KaliHud` / `KaliShop`) |
| Bundle trash meshes (kresek bundle, bottle raft, styrofoam slab) | JC |
| Water shader readability (trash visible on turbid water), service-point floor decals at each counter | Wesley |
| Audio (R5-I1 to R5-I5: clips, director, SFX) | Ivan (moved from Niki) |

## C2. Tool roles — one slot per role (v2.1, replaces the "any tool in any slot" hotbar)
One slot per **role**; each role is the only way to handle one kind of trash, so the player switches for a reason.
| Slot | Role | Only this role can… | Ladder (existing indices, re-tagged; prices re-tuned) |
|---|---|---|---|
| 1 | **Serok** (scoop/net) | lift floating Normal bundles fast (batch grows with tier) | #1 Sendok → #2 Gayung → #6 Saringan Bambu → #7 Serokan Waring → #12 Serokan Jumbo → #14 Jala Lempar |
| 2 | **Capit** (grabber) | pick up Medical waste (other roles: blocked with hint) — prick risk falls per tier, #10 = 0% | #3 → #4 → #10 Capitan Ular → … |
| 3 | **Ganco** (hook) | haul Biohazard drums / heavy items; from #13 also dredge Gunung Sampah | #8 Ganco 1-Mata → #13 Ganco Ganda Winch → #17 Senapan Panah Tali … |
| 4 | *(removed 30 Nov)* | The Serok takes the jammed barrier pile; the former rake tools are Capit and Ganco tools. | |
- Any role can still pick up Normal one item at a time; Serok is just much better at it.
- Buying a tool puts it in **its role's slot**; the old tool in that slot is traded in automatically for 50% credit.
- Each role has a cheap Tier-0 starter at Kopdes so no trash type is impossible early.
- The HUD hotbar shows the role icon/name per slot, greyed when empty ("Beli di Kopdes").

## I. Game states & menus (v2.1)
`RiverGameManager.State`: `Title → Playing ⇄ Paused → Ended`, `OnGameStateChanged`. Gameplay `Tick` and player input run only in `Playing`; `Paused` and the open shop freeze time (`timeScale 0`) and unlock the cursor.
| Menu | Content |
|---|---|
| Start (Title) | KALI title, Mulai, Kontrol, Kredit, Keluar; slow camera fly-over of the river |
| Pause (Esc) | Lanjut, Kontrol (tool roles + which station takes what), Pengaturan (volume, mouse sensitivity), Ulang, Keluar ke Menu |
| End | Extend `Canvas_SDGImpactReport`: all 5 endings, score/rank, quests done, Main Lagi / Menu |
**Consistency:** all menus, the shop and the Accepts card use the HUD design system in `docs/DESIGN.md` (*Lembar Kalkir Zona Cahaya*): same fonts, vellum panels, color tokens and button style. Since 2026-11-29 Ivan owns the menu and shop UI; Niki owns the SDG report.
