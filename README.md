# KALI: Indonesian River Sweeper (`kali-river-sweeper`)

Repository for **KALI: Indonesian River Sweeper** (*Penjaga Terakhir Sungai Nusantara*), the IMT01303501 Computer Graphics final project (ALP), Universitas Ciputra Surabaya, Game track. Built in **Unity `2022.3.46f1` LTS (URP)** and **Blender `5.3.0`**.

> *"Di dunia ini, gunung sampah telah menumpuk sangat tinggi hingga mencekik satu-satunya sungai di desa, dan kamu adalah generasi terakhir penjaga sungai yang tersisa."*

A first-person river cleanup game. Trash drifts down the river from the Gunung Sampah (upstream, `-Z`) toward the floodgate Pintu Air (`+Z`). You scoop it, sort it at three stations (Bank Sampah, Pos Medis B3, Karantina Biohazard) or sell it cheaply at Gudang Pengepul, and buy better tools at the village co-op (Kopdes). The river rises with the trash in it: overflow, then sell-lock, then flood. You win by clearing the Gunung Sampah. The game touches SDG 6.3, 11.5 and 14.1. All rules are in [docs/PRD.md](./docs/PRD.md).

## Team and role ownership

| Member | Role | Student ID | Owns (under `unity/Assets/_Project/` unless noted) |
| :--- | :--- | :--- | :--- |
| **Stevanus Ivan Santoso** (`Ivan`) | Coordinator and core lead | `0706012410029` | `Scripts/` (core, player, editor, HUD logic, menus, minimap, shop), `Data/`, `Audio/`, `HudArt/`, `tools/` (repo root), `Main.unity` |
| **Jason Christopher** (`JC`) | Props, rigging and lighting lead | none listed | `Props/`, `Rigging/`, `Lighting/`, `Branding/`, quest scripts (`KaliQuest*`), `blender/**` |
| **Wesley Goeinawan** (`Wesley`) | Environment and shader lead | `0706012410011` | `Environment/`, `Shaders/` |
| **Nicholas Gerwin Mawardji** (`Niki`) | VFX, UI and narrative lead | `0706012410015` | `VFX/`, `UI/`, welcome screen, HUD layout, SDG report, villager dialogue lines, shadow settings |

Current ownership rules and open work: [plan.md](./plan.md).

## How to play

Keys, verified in `Scripts/Player/KaliPlayerController.cs` and the help sheet in `KaliHud.Menus.cs`:

| Key | Action |
| :--- | :--- |
| `W` `A` `S` `D` (or arrows) | Walk, swim, drive the excavator |
| `Shift` | Sprint |
| `Space` | Jump |
| Mouse | Look (right click locks or frees the cursor) |
| Left click (hold) | Use the tool: scoop trash |
| `1` `2` `3`, scroll wheel, `[` `]` | Switch tool slot (Serok, Capit, Ganco) |
| `E` | Deposit at a station, talk, buy, board or leave a boat or the excavator, open the Kopdes shop |
| Hold `E` | Sell everything at Gudang Pengepul |
| `R` | Buy Extra Joss at a warung (on the ending screen: restart) |
| Hold `Q` | Dump cargo on high ground |
| Hold `Shift` + `X` | Emergency ocean flush (sell-lock only; ends the run as a failure) |
| `M` | Big map (`N` or `+` `-` zoom the map) |
| `T` | Skip to the next time of day |
| `H` or `F1` | Controls sheet |
| `U` | Demo key: +Rp 1,000,000 |
| `Esc` | Pause |

Goal: sort trash at the right station, buy better tools, keep the river below the flood level, and clear the Gunung Sampah. Medical trash needs the Capit, biohazard drums need the Ganco.

## Build the game (macOS)

1. Install Unity `2022.3.46f1` (Unity Hub) and sign in so the licence is valid.
2. Open the folder `./unity` in Unity Hub.
3. Menu `File > Build Settings`. Scene list: `Assets/_Project/Scenes/Main.unity`. Platform: macOS. Click Build.
4. Name the output `KALI.app`.

Do not commit `unity/ProjectSettings/ProjectVersion.txt` from a different Unity version.

## Documents

- [AGENTS.md](./AGENTS.md) and [CLAUDE.md](./CLAUDE.md): rules for AI agents and code contracts.
- [plan.md](./plan.md): status, ownership, open work, exhibition checklist.
- [docs/PRD.md](./docs/PRD.md): game rules as built.
- [docs/BOOTH.md](./docs/BOOTH.md): exhibition card, English pitch, booth routine.
- [docs/ARCHITECTURE.md](./docs/ARCHITECTURE.md): folders, coordinate math, runtime hooks, excavator rig.
- [docs/DESIGN.md](./docs/DESIGN.md): visual identity, colours, HUD typography.
- [docs/TECH_STACK.md](./docs/TECH_STACK.md): versions, polygon budgets, script list.
- [PRODUCT.md](./PRODUCT.md): HUD product brief.
- [docs/report/](./docs/report/): per-member report sections.
- Asset tracker: [docs/KALI_Asset_Master_Tracker.xlsx](./docs/KALI_Asset_Master_Tracker.xlsx) and [.tsv](./docs/KALI_Asset_Master_Tracker.tsv).
