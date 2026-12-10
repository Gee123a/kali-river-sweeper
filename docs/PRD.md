# Product Requirements Document (PRD) — KALI: Indonesian River Sweeper

| Field | Detail |
| :--- | :--- |
| **Project Title** | **KALI: Indonesian River Sweeper** (*Penjaga Terakhir Sungai Nusantara*) |
| **Course & Rubric** | IMT01303501 Computer Graphics (Universitas Ciputra Surabaya) — `20261-CG-Penilaian ALP.pdf` (**GAME** track, target **85–100% Grade A**) |
| **Engine / Art Pipeline** | Unity `2022.3.46f1` LTS (URP `14.0.11`) + Blender `5.3.0` |
| **Coordinator / Lead** | **Stevanus Ivan Santoso** (`0706012410029`) — Core C# Logic, Physics, Map Spawner, Contracts, HUD, menus, minimap, shop & audio (moved from Niki on 2026-11-29) |
| **Team Authors** | **Jason Christopher (JC)** (Props, Rigging & Lighting), **Wesley Goeinawan** (Environment & Water Shaders), **Nicholas Gerwin Mawardji (Niki)** (VFX, UI & Narrative) |

![Game Flow & River Topology](./kali_game_flow_and_architecture.png)

---

## 1. Story Premise & UN SDG Vision

> *"Di dunia ini, gunung sampah telah menumpuk sangat tinggi hingga mencekik satu-satunya sungai di desa, dan kamu adalah generasi terakhir penjaga sungai yang tersisa."*

* **English Summary**: In this world, mountains of trash (*Gunung Sampah* upstream at `-Z`) shed waste downstream (`+Z`) toward the floodgate (*Pintu Air Siaga 1*). Walk, sprint, swim on the river surface (managing swim stamina against drowning), or steer boats along `+Z` currents to scoop `Normal`, `Medical`, and `Biohazard` waste, routing each to its dedicated sorting station (or risking cheap bulk sales at `Gudang Pengepul`). Your 20 official JC scavenging tools come from the **Koperasi Desa (Kopdes)** shop (13 tools, bought with Rupiah once cumulative Rupiah reaches the price), five village quests, and three easter eggs near the mountain. Win by removing all of `Gunung Sampah`'s 1,000,000 HP (`0%` -> `TrueSdgVictory`) before fatal flood, `0 HP` death or emergency flush. Storms repeat and never end the run; there is no timer ending.
* **SDG Targets Integrated Into Mechanics**:
  * **SDG 6.3 (Clean Water & Sanitation)**: Driving `_WaterClarity` from polluted toxic brown (`0.05`) to healthy river turquoise (`1.00`) while safely isolating Medical (`Pos Medis B3`) and Radioactive Biohazard (`Karantina Biohazard`) waste.
  * **SDG 11.5 (Sustainable Cities / Flood Mitigation)**: Controlling river rise (`waterLevelY = 2.45m * clamp((bundles - 3000) / 5000) + storm rain`) before banks overflow (`+1.40m`, about 5,860 bundles), stations hit `Sell-Lock` (`+1.85m`), or fatal flood (`+2.45m`, 8,000 bundles) submerges Kampung Hulu.
  * **SDG 14.1 (Life Below Water)**: Choosing to clear river debris, dump on high ground (`Q`) during Sell-Lock, and dismantle `Gunung Sampah` rather than triggering `CompromisedOceanFlush`.

---

## 2. Core Game Loop & Interacting Mechanics

```text
  [1. SCOOP N/M/B (+Z) + SWIM STAMINA] ──> [2. SORT AT 3 STATIONS / PENGEPUL] ──> [3. KOPDES 20-TOOL & BOAT SHOP]
          ▲                                                                                    │
          └────────────── [5. PREVENT & AUTOMATE (Bins & Trash Boom)] ◄────────────────────────┘
                                              │
                                 [4. LINEAR WATER RISE -> SELL-LOCK -> MONSOON]
```

1. **Dynamic `+Z` Current & Water Level (`RiverFlowBuoyancy.cs`, `RiverGameManager.cs`)**: Floating waste sheds from upstream `Gunung Sampah` (`-Z`) and drifts **`+Z` downstream** toward `Pintu Air` (`1.5x` faster in storms). `waterLevelY = 2.45m * clamp01((TotalTrashInRiver - 3000) / 5000) + rainRiseY` (rain up to `0.55m`): overflow at `1.40m` (~5,860 bundles), Sell-Lock at `1.85m` (~6,780), fatal flood at `2.45m` (8,000 bundles). The mountain (1,000,000 HP at 20 HP per bundle = 50,000 bundles) pours `30` bundles/s while the river is under 3,000. At or above that the rate follows the Serok owned (the other roles clear one loose bundle at a time): `30 x 0.102` (about `3`/s) with the spoon, rising on a log curve to `30 x 0.2833` (`8.5`/s) with a Serok lift of 120 or the excavator, and slowing as mountain HP drops. An idle run floods after about 23 minutes.
2. **Tools From Three Sources, One Per Role (`ToolCatalog.cs`, `RiverGameManager.cs`)**: The 3 hotbar slots are roles: Serok (scoop, also takes jammed trash), Capit (medical), Ganco (biohazard). Buying a tool puts it in its role slot and trades in the old one at 50% (shop tools only). Easter-egg tools are found, not sold (§3). Each Capit click rolls one medical prick (`-4 HP`) at `25%` (#3), `12%` (#4), or `0%` (#10 `Capitan Ular`). `Biohazard`: `30 s` safe carry, then `1.5 HP/s` + `0.5` per extra drum (cap `4 HP/s`); `0 HP` triggers `HealthFail`.
3. **Stations, Drop Boxes & Pengepul (`RiverGameManager.cs`, `MapJsonImporter.cs`)**: `[E]` at a station deposits only the class it accepts: `Bank Sampah` (Normal), `Pos Medis B3` (Medical), `Karantina Biohazard` (Biohazard). Pay is `Rp 200 / 450 / 700` per bundle times the trust multiplier. 8 drop points (the mid-map box and kiosks plus one three-bin site in the north-east) hold the waste; a petugas collects it 15 s after the first bag and the player is paid then, 70% of the station rate, with no trust, healing or biohazard reset. River trash drifts toward Pintu Air at `0.15 m/s`. `Gudang Pengepul` (hold `[E]` 1 s) buys all classes at a flat `Rp 100` per bundle and costs trust `-1` per 5 hazard bundles (max `-10`); it stays open in Sell-Lock. The wrong-station fine code path exists, but `[E]` does not reach it.
4. **Sell-Lock, High-Ground Dump (`Q`), Surface Swimming & `Dermaga` Boat Port**: Past `+1.85m`, stations flood (`Sell-Lock`) and reject sales (`Pos Medis B3` keeps emergency `+10 HP` triage accessible). Hold **`Q`** (`0.5s`) to dump cargo onto high ground: the river takes only what keeps water below Sell-Lock, the rest goes back to mountain stock, and the mountain regains HP. Dumping hazards outside Sell-Lock costs trust (max `-10`); during Sell-Lock it is free. Hold **`Shift+X`** (`1.5s`, Sell-Lock only) for Emergency Ocean Flush. On foot, players walk (`6.5 m/s`), sprint (`10.5 m/s`), or enter `RiverMath.IsInRiver` to **swim on the water surface** (`swimSpeed = 4.2`, `swimSprintSpeed = 6.2`, `swimStamina` `100` draining `8/16/4 s⁻¹` and recovering `18 s⁻¹` on dry land/`Jembatan`/`Dermaga`/boat; exhausting `swimStamina` to `0` triggers **drowning** at `14 HP/s` -> `HealthFail`). Boat boarding at `Dermaga` (`[E]`, `KaliPlayerController.TryToggleBoat`) is in code and is not gated by owning a sampan; boat navigation boundaries (`RiverNavEdges`, `IsPointInBoatChannel`, `ChannelPointNear`) sync with `KaliRiverBanks`. If the player gets stuck while holding movement for `6.0s` (moving `< 0.25m`), `KaliPlayerController.TryUnstuck()` unlocks `"Saya terjebak"` in the Pause menu (`KaliHud.Menus.cs`). The excavator can be boarded and drives on land and on the river (built 1 Dec, not yet played); truck service is **not built**.
5. **Root-Cause Prevention & River Automation (`Koperasi Desa / Kopdes`)**: Buying **Kampung Trash Bins** (`100,000 IDR`) cuts the pour rate by 20% and gives `+25` trust. **Trash Boom** (`499,000 IDR`, the automatic machine) pays `Rp 1,500` every 5 s and pulls up to 5 jammed bundles at the gate, which lowers mountain HP.
6. **12-Minute Procedural Sky, Day/Night Cycle & Water Sun Glint (`KaliSky.shader`, `KaliDayNightCycle.cs`, `SG_KaliWater.shadergraph`)**: An independent 720-second day/night clock (shown as `HH:MM` on `KaliHud`, not reset by `RestartRun()`) starts at evening Golden Hour (`17:30`) with the sun rising over `Pintu Air` (`+Z`) and setting behind `Gunung Sampah` (`-Z`). Atmosphere, trilight ambient, exponential fog, `SG_KaliWater` sun glint/sky tint, and URP Bloom/Tonemapping/ColorAdjustments respond dynamically to time of day (`T` cycles Golden Hour → Dusk → Night → Dawn → Noon), Monsoon overcast (`~6s` blend), and pollution smog (`waterClarity < 0.60`; since 30 Nov the smog is not shown from 09:00 to 14:30, so midday stays clear).

---

## 3. 20-Tool Roster (`ToolCatalog.cs`, as built)

Shop tools cost Rupiah and can be bought whenever the player has the money (`BuyTool`); there is no earnings lock (`IsToolUnlocked` is only a milestone event). Easter-egg tools are granted (`GrantTool`) and cannot be bought. `#01` starts owned. The role (hotbar slot) is shown in brackets. Trust and quest tier gates from the earlier design are **not built**. Prick is the effective chance after the `×0.5` scale in code. The Kopdes shop (`KaliShop`) shows one upgrade ladder per slot (in hand, buyable, too expensive with the missing amount, or treasure) and a second page for boats and machines.

| # | Mesh (`SM_Tool_*`) | Name | Role | Price (Rp) | Source | Reach / Lift | Medical Prick |
| :---: | :--- | :--- | :---: | :---: | :---: | :---: | :---: |
| **01** | `SendokMakanBengkok` | *Sendok Makan Bengkok* | Serok | `0` (start) | Start | `4.2m / 1` | `0%` |
| **02** | `GayungMandi` | *Gayung Mandi* | Serok | `3,000` | Shop | `4.5m / 6` | `0%` |
| **03** | `CentongNasi` | *Centong Nasi* | Capit | `5,000` | Shop | `4.8m / 4` | `25%` |
| **04** | `GarpuTaman` | *Garpu Taman* | Capit | `60,000` | Shop | `5.0m / 8` | `12%` |
| **05** | `EmberCat5L` | *Ember Cat 5L* | Serok | `17,000` | Easter egg | `5.2m / 16` | `0%` |
| **06** | `GayungSaringanBambu` | *Gayung Saringan Bambu* | Serok | `57,000` | Shop | `6.2m / 24` | `0%` |
| **07** | `SerokanWaring3m` | *Serokan Waring 3m* | Serok | `140,000` | Shop | `6.8m / 40` | `0%` |
| **08** | `GancoBesi1Mata` | *Ganco Besi 1-Mata* | Ganco | `6,000` | Shop | `7.0m / 4` | `0%` |
| **09** | `EmberCat20L` | *Ember Cat 20L* | Serok | `286,000` | Shop | `7.4m / 60` | `0%` |
| **10** | `CapitanUlar` | *Capitan Ular* | Capit | `250,000` | Kopdes | `7.8m / 16` | **`0%`** |
| **11** | `AritSabitPanjang` | *Arit Sabit Panjang* | Ganco | `50,000` | Shop | `8.0m / 10` | `0%` |
| **12** | `SerokanJumbo4_5m` | *Serokan Jumbo 4.5m* | Serok | `699,000` | Kopdes | `8.8m / 120` | `0%` |
| **13** | `GancoGandaWinch` | *Ganco Ganda Winch* | Ganco | `350,000` | Kopdes | `9.0m / 20` | `0%` |
| **14** | `JalaCincinLempar` | *Jala Cincin Lempar* | Serok | `1,200,000` | Shop | `9.6m / 300` | `0%` |
| **15** | `PompaSiphonManual` | *Pompa Siphon Manual* | Capit | `500,000` | Shop | `9.8m / 30` | `0%` |
| **16** | `BlokMagnet50kg` | *Blok Magnet 50kg* | Ganco | `2,348,000` | Easter egg | `10.4m / 32` | `0%` |
| **17** | `SenapanPanahTali` | *Senapan Panah Tali* | Ganco | `1,600,000` | Shop | `12.6m / 80` | `0%` |
| **18** | `PompaMesinRumput49cc` | *Pompa Mesin Rumput 49cc* | Capit | `900,000` | Kopdes | `11.6m / 60` | `0%` |
| **19** | `PenebasGergajiGanda` | *Penebas Gergaji Ganda* | Ganco | `3,230,000` | Easter egg | `12.2m / 48` | `0%` |
| **20** | `GarukSkimmerHidrolik` | *Skimmer Hidrolik* | Capit | `1,600,000` | Shop | `13.0m / 120` | `0%` |

**Recycled materials (built 1 Dec).** Correct sorting also gives one material per bundle: Plastik (normal, Bank Sampah), APD (medical, Pos Medis, handed out as a ration) and Logam (B3, Karantina, neutralised drums as scrap). Drop boxes give 70%, Gudang Pengepul none. Only the six strongest tools cost materials on top of Rupiah: #9 Plastik 600; #12 Plastik 1,600 + Logam 80; #14 Plastik 4,000 + Logam 160; #17 Plastik 1,000 + Logam 360; #18 Plastik 800 + Logam 240; #20 Plastik 1,800 + Logam 260.

**Regu Warga (built 1 Dec, replaces free villager help).** Hired at Kopdes, normal trash only, pauses in storms, below its trust level or with unpaid upkeep: Lv 1 Ronda Kali Rp 150,000 (1 bundle/s, upkeep Rp 20,000 per 5 min, trust 40); Lv 2 Gotong Royong Rp 750,000 + APD 200 (3/s, Rp 50,000, trust 60, you keep 30% of money and plastik); Lv 3 Armada Warga Rp 2,500,000 + APD 600 (6/s, Rp 150,000, trust 75, 50%).

**Gunung dredging is removed.** `ToolDefinition.GunungDamagePerSwing` still exists for #13/#16/#17/#19, but no gameplay path reads it. Only pickups (and the Trash Boom) lower Gunung HP.

**Vessel and storage (`KaliStorage.cs`, `Kopdes`)**: the load is held in one holder at a time:

| Holder | Capacity | Price | Source |
| :--- | :---: | :---: | :--- |
| Hands | `100` | start | — |
| Sack | `500` | `Rp 3,000` | Kopdes |
| Gerobak | `1,000` | `Rp 400,000` | Kopdes; replaces the sack on foot, needs the sack first |
| Sampan | `1,200` | `Rp 166,000` | Kopdes |
| Excavator | `3,000` | `Rp 1,589,000` | Kopdes; boardable and drivable (built 1 Dec, not yet played) |

**Excavator and drawbridge (`KaliPlayerController`, `KaliDrawbridge`)**: `E` boards and leaves the excavator; it drives on land (3.5 m/s) and on the river (2.5 m/s), scoops with its own catch size (3,000 hold, `E` unloads) and cannot cross houses, piers or the map edge. The two leaves of `Jembatan Utama` lift to 75 degrees (2 s) when the excavator is within 20 m along the river and close beyond 24 m. Not yet driven by a person in a full run.

**Regu Warga crew is visible**: 2, 4 or 6 villagers (levels 1, 2, 3) stand on the banks near Pintu Air and pull bundles from the river while hired; they idle when stopped, hide in storms.

On foot the sack replaces hands; the sampan hold works only while aboard. A click grabs `min(lift, free storage, bundles in reach)`. Trash Boom `Rp 499,000`. Galah 4 m (`Rp 20,000`) has no gameplay use, so the shop shows it as not sold.

**Village quests (`KaliQuestCatalog.cs`)**: five quests, total cash prize `Rp 180,000` (prizes are cash and trust only; `Evakuasi` removed 6 Dec, Ivan's decision).

| Quest | Goal | Prize |
| :--- | :--- | :--- |
| Belajar Memilah | 5 clean bundles to each of the 3 stations | `Rp 10,000`, +5 trust |
| Jarum di Tangga Cuci | 12 medical to Pos Medis in 150 s, one prick forgiven | `Rp 35,000`, +8 trust |
| Kail Nyangkut | 40 bundles at jetty 2 in 30 s | `Rp 30,000`, +6 trust |
| Bola Hanyut | catch 3 balls in a row, each faster | `Rp 25,000`, +5 trust |
| Gotong Royong | sort 120 correctly before the storm | `Rp 80,000`, +12 trust |

---

## 4. River Waste Taxonomy (3 Scoopable Classes)

| Class | Assets | Hazard & Station Contract |
| :--- | :--- | :--- |
| **`Normal`** | Shipped: `PF_Trash_BotolLifeman`, `BotolSprit`, `BungkusIndomy`, `BungkusRisol`, `BungkusSariBoti`, `KotakRokok`, `SachetKecapBingo`, `SachetMoli`, `StyrofoamMakanan`, `AquaBottle_600ml`, `AquaGalon_19L` *(plus `SandalSwallow`, `PopMieCup`, `KresekBag`, `KasurKapuk`, `BanBekas`, `EcengGondok`, `BatangPisang`)* | Safe to scoop; sort at **`Bank Sampah`** (`Rp 200` per bundle). |
| **`Medical`** | `PF_Trash_MedicalBag`, `PF_Trash_SyringeBox` (yellow + red B3 markings) | **Pickup Prick Hazard**: only the Capit role can pick it up. Each click rolls `-4 HP` at `25%` (#3), `12%` (#4), `0%` (#10). Sort at **`Pos Medis B3`** (`Rp 450` per bundle + `+10 HP`). |
| **`Biohazard`** | `PF_Trash_BiohazardDrum` / `RadioactiveBarrel` (runtime fallback; purple/lime glow) | **Cargo DoT Hazard**: `30 s` safe carry, then escalating DoT (see §2). Ganco role only. Sort at **`Karantina Biohazard`** (`Rp 700` per bundle). |

Spawn mix: 80% Normal, 14% Medical, 6% Biohazard (`RiverGameManager.cs`, mountain HP 1,000,000 at 20 HP per bundle).

Pay per bundle is multiplied by trust: `×1.15` at trust 70+, `×0.75` under audit (trust below 25 until it recovers to 30).

---

## 6. Also In The Game (as built, 6 Dec)

* **Warung**: the seller stands behind the counter and closes during floods. `E` Es Teh (`Rp 5,000`, `+30 HP`, only below max HP); `R` Extra Joss (`Rp 4,000`, stamina 150 for 3 minutes).
* **Saving**: one autosave slot (every 30 s, on pause, on leaving to the title). Title offers `Lanjutkan`; `Permainan baru` (or `N`) asks twice and deletes the save. An ending also deletes the save. The save keeps the clock, position and view, a boat or excavator ride and the excavator's parking spot. A quest in progress restarts after Continue. Version 1 saves are not loaded.
* **Settings and help**: sensitivity, volume, music, a 60 FPS cap, `Tampilkan Tutorial Lagi` (5-step skippable tutorial), `Saya terjebak` in Pause (unlocks after 6 s stuck while holding a move key), 9 achievements, `H` or `F1` for the controls sheet.
* **Trash in the river**: bundles flow around piers, pontoons, moored boats and guide posts, and jam against anything that blocks the whole width. Kampung jetty posts have no colliders yet, so trash passes through them.
* **Villagers**: can be hit (they stagger and complain), go home at night, do not walk through buildings.
* **Demo key**: `U` gives `Rp 1,000,000` while playing and counts as earnings. Kept on purpose for demos.

---

## 5. Three Meaningful Player Choices & Five Endings

1. **Choice A — 3 Dedicated Stations vs. `Gudang Pengepul` Shortcut**:
   - `[E]` at each station (`Bank Sampah`, `Pos Medis B3`, `Karantina Biohazard`) pays full rate and builds trust.
   - `Gudang Pengepul` pays a flat `Rp 100` per bundle for every class, with no fine. Hazardous loads cost trust (`-1` per 5 bundles, max `-10`). It is the only sale point open in Sell-Lock.
2. **Choice B — Personal Vessel vs. Upstream `Kampung Bins` (`100,000 IDR`)**:
   - Skipping prevention keeps the full pour rate. Buying `Kampung Bins` cuts it by 20% (code: `×0.8`). The `Trash Boom` (`Rp 499,000`) pays `Rp 1,500` every 5 s and pulls jammed bundles at the gate.
3. **Choice C — Repeating Monsoon Storms & Endings**:
   - **Storms repeat forever**: first storm at 180 s of play, 45 s long, then every 300 s start to start. 30 s warning alert before each storm; alerts on start and end. Each storm raises the river (rain ramps 0 → 0.55 m, then drains in ~20 s) with the upstream drift at `1.5x`. `monsoonCountdownRemaining` (HUD `MONSUN` timer) = seconds to the next storm while calm, seconds left during a storm. Survived storms are counted in `stormsSurvived`.
   - **`TrueSdgVictory`**: Reach **`0% Gunung Sampah`** (`mountainHp <= 0` from pickups only; calls `CompleteCleanBreach()`), at any time, including during a storm, without fatal flood or `0 HP` death.
   - **`PartialSurvival`**: Unreachable since the rework. Storms never end the run, so this enum value is kept only for UI code.
   - **`CompromisedOceanFlush`**: Hold `Shift+X` (`1.5s`) during Sell-Lock (`TriggerEmergencyFlush(confirmed: true)`). Saves Kampung from flooding, but flags **SDG 14.1 Failed**.
   - **`FloodFail`**: `waterLevelY >= 2.45m` (`+1.05m` over bank top, 8,000 bundles) floods Kampung Hulu fatally.
   - **`HealthFail`**: `playerHealth <= 0` from repeated `Medical` needle pricks, untreated `Biohazard` Cargo DoT, or **drowning** after exhausting `swimStamina`.
