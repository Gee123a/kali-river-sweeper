# Playtest feedback plan (2026-11-30)

**Approach:** fix every feedback item with the smallest change. Haiku workers each own a separate set of files in their own git worktree; each branch is merged into `feedback-30nov`, compile-checked, reviewed, then tested in Unity.

**Scope**
- In: all items below.
- Out: pushing, merging into `main`, JC's unmerged branches, a driving excavator (agreed: it stays parked).

## Ivan (core, menus, shop, audio)

| ID | Feedback | Change | Worker |
|---|---|---|---|
| I1 | Gabisa ganti sens | Sensitivity setting in pause menu, saved | menus |
| I18 | Volume harus bisa diatur | Master and music volume in pause menu, saved | menus |
| I5 | Achievement system | 9 achievements, toast on unlock, list in pause menu | menus |
| I17 | SFX agak aneh | Alert sounds repeat less; each has on-screen text | menus |
| I2 | Di air gabisa lompat | Small hop while swimming | player |
| I10 | Glitch langsung naik ke dermaga | No climb-out onto dock edges from water | player |
| I22 | Countdown B3 ga mulai di perahu | Grace timer and damage also run aboard | player |
| I6 | Jeda banjir terlalu cepat | Storm every 300 s (was 180 s) | player |
| I9 | Banjir membingungkan | SIAGA levels match real thresholds, overflow alert, plain HUD water line | player + hud |
| I12, I23 | Banyak dock tapi perahu gabisa; tidak semua dock/perahu bisa | Every jetty and moored boat can board and land | player |
| I11 | Perahu kurang intuitif | Persistent `[E]` boat prompt and aboard hint | hud |
| I15 | Storage bisa upgrade lagi; benerin excavator | Cart tier; excavator holds cargo only while aboard (parked, boardable) | storage |
| I16 | Warga harusnya bantu | Trusting villagers pull trash from the river | npc |
| I3 | Terlalu banyak chevron | One ground path to the current target | path |
| I7 | Tempat sampah kampung gajelas | Plain-language effect text | shop |
| I19 | Kenapa capit/ganco lebih mahal | Shop shows role and pay per bundle | shop |
| I14 | Nama tools aneh (with JC) | Role-first names (Serok / Capit / Ganco ...) | shop |
| I8 | Audio AI | **Open:** meaning unclear. Sounds are script-synthesized today | none |
| I20 | Kurang intuitif | Covered by tutorial, hints, path, prompts | hud |

## Niki (HUD, tutorial, navigation; shared with Ivan)

| ID | Feedback | Change | Worker |
|---|---|---|---|
| I4 | Tidak ada tulisan shift untuk lari | Persistent key-hint line | hud |
| I24 | Tidak diberi tahu bisa tahan klik | Key-hint line and "tahan terus" while scooping | hud |
| I21 | Tidak ada tutorial awal | First-run step tutorial, skippable | hud |
| I13 | Susah navigasi | Path with distance, minimap legend shown at start | path |

## JC (quests, villager look)

| ID | Feedback | Change | Worker |
|---|---|---|---|
| J1 | Logic evakuasi aneh | Rescued kid runs home, progress shown, 45 s, dwell resets per kid | path |
| J2 | Tugas warga tanpa waypoint | Path and minimap pin to the quest objective | path |
| J3 | Warga kurang hitam | Darker skin in Blender palette source | shop |

## Wesley (environment, NPC). Marked 🛠️: check Wesley is not mid-edit before merging.

| ID | Feedback | Change | Worker |
|---|---|---|---|
| W1 | Karantina kurang jelas | Tall lime beacon mast visible from far | art |
| W2 | Tulisan "dipakai" di shop | "SEDANG DIPAKAI" / "PILIH" | shop |
| W3 | Bocah gabisa dipukul | Wider hit check so every character reacts with a bubble | npc |
| W6 | Ragdoll saat dipukul | Hit stagger | npc |
| W8 | Toko tutup, penjual di balik etalase, jual Es Teh + Extra Joss | Closed stall when not buyable; seller behind counter; second drink | npc |
| W9 | NPC tembus rumah / pos ronda | Fuller path check and pos ronda colliders | npc |
| W4 | Model pos ronda jelek | Remodel in Blender | art |
| W5 | Nama dropoffB3 aneh, service area salah | Rename and fix zone position | art |
| W7 | Urutan drum terbalik | Normal, medis, biohazard on both banks | art |

## Order and validation

- [x] Wave 1 in parallel: player, menus, path, shop, hud.
- [x] Wave 2 in parallel: npc, art, storage.
- [x] After each merge: compile both assemblies.
- [x] Re-bake `Main.unity`; all 57 test groups and **KALI > QA > Run Core Verification** (43/43) pass.
- [x] Independent QA review of the whole diff; its findings are fixed.
- [ ] Play Mode check by a person (not automated). **Nothing here has been played.**

## Check in Play Mode

| Owner | Check |
|---|---|
| Ivan | Leaving the excavator and its cab view; reach to the water; landing from the boat at a kampung jetty (probably puts you on the bank); swim hop; dock climb-out |
| Ivan | Pause menu layout; achievements; whether villager help is noticeable (0.5 to 1 bundle/s, a few percent of the refill) |
| Niki | Tutorial card, key-hint line, flood panel and minimap at 16:9 and 16:10 |
| JC | Dotted path over the bridge and under roofs; rescued child walking home; villager skin with clothing tints (some may look too dark) |
| Wesley | Beacon visible from far (thin mast, small panels); pos ronda look; es teh seller behind the counter (offset is assumed); B3 kiosk circles and drum order |

## Still open

- I8 "Audio AI": meaning unclear.
- I17: the biohazard geiger and flood siren have no on-screen text; villager barks have no timer to slow.
- W6 is a stagger, not a physics ragdoll. "Pompa ..." tools (15, 18, 20) are Capit without the word in the name.
- Balance: the simulator misses the 30 to 45 minute target, as before. Its `built` preset still has old storage sizes (40/150), so it now reports 0% wins; with the game's sizes (100/500/1200) it reports 100% wins.
- `docs/PRD.md`, `docs/MECHANICS_SPEC.md` and `AGENTS.md` still describe the old boat-hold biohazard pause, dock climb-out and tool names.
