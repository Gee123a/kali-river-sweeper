# KALI — Progression, NPC Interaction & Mini-Quest Redesign (2026-11-28)

Source: the playtest report of the old timed-spawn model (removed 30 November; it is in the git history).
Problem: rewards are **handed out**. Tools unlock automatically from cumulative Rp, there are 6 toasts in the first minute, and nothing asks for skill or choices. Meanwhile the start is empty, the storm doesn't threaten, and the SDG win sits at ~7%. The villagers are scenery only.
Goal: every unlock is **earned** through how well you clean, sort and help the kampung. The villagers are the people you are cleaning *for*, and they react, ask and reward.

> **As-built status (2026-11-29, R6-I2):** Trust tiers (the §2 tier table and its rules), the combo streak ("Setoran Bersih"), the Es Teh side quest, and the "one tier banner" toast are **cancelled**. Quests are the as-built table in §5. Sections are marked *built*, *partly built* or *cancelled* where that matters. Unmarked text is still design. The earlier rule "cumulative Rp no longer unlocks anything" is **not** in code: shop tools still unlock on cumulative Rp (see §2).

## 1. Design pillars
1. **Earned, not given.** No unlock without a reason the player can name: "I got the Capitan Ular from Bu Siti's washing-steps quest." Quests grant tools (built).
2. **Two currencies.**
   - **Rupiah** buys things.
   - **Kepercayaan Warga** (community trust, `communityTrust` 0–100) is built. It moves the pay multiplier (`×1.15` at 70+, `×0.75` under audit). *Cancelled: trust no longer opens tool tiers.*
3. **Always a next goal within 30 s.** Every moment shows one clear target: a quest marker, a tool goal, or the water level.
4. **The village reacts to you.** Cleaner water brings the kids back to swim and the washers back to the steps; dirty water and storms send them away. That is the visible SDG reward.
5. **Short and readable.** A run has no timer ending, so quests should still take 30–60 s, use 1–2 lines of dialogue, and need no menus.

## 2. Tool access and trust (as built)
*Cancelled:* the Tier 0–4 table, `GetToolTier`, `IsTierOpen` and tier gating in `BuyTool`.

- **Shop tools** (13 of them, see [PRD §3](./PRD.md#3-20-tool-roster-toolcatalogcs-as-built)): bought with Rp. A tool is available once **cumulative Rp** reaches its price (`IsToolUnlocked`). *Not built:* the design rule "cumulative Rp no longer unlocks anything".
- **Quest and easter-egg tools:** granted, not sold (`GrantTool`). Sources are in §5.
- **Trust moves (as built):**
  - correct delivery: `+1` per 5 bundles (min 1, max 10)
  - wrong station: `-1` per 5 bundles (min 1, max 10) plus a fine. The fine path is not reached by `[E]`.
  - Pengepul or Q-dump of hazards outside Sell-Lock: `-1` per 5 hazard bundles (max 10)
  - quest done: see §5 (`+10` to `+20`); Evakuasi failed: `-10`
  - Kampung Bins purchase: `+25`
  - Not built: prick or infection `-5`; kids evacuated `+10` (only via the Evakuasi quest)
- **Combo streak:** *cancelled*, not built.
- **Upgrades:** Sampan (Kail quest reward, or `Rp 40,000` at Kopdes), Trash Boom (Gotong Royong reward, or `Rp 75,000`), Excavator (`Rp 120,000`; its Tier 3 gate is cancelled).

## 3. Natural feel fixes
- **Diegetic tutorial:** Pak RT stands at spawn and says "Nak, sampah di Tangga Cuci itu dulu ya", pointing at the live tutorial pile 10 m away. The first sale lands in under 30 s. *Not verified in code.*
- **Live trash at start:** *built.* The river starts with 3,000 bundles.
- **Biohazard fairness:** *built at 30 s* (was 10 s; the design said 25 s). The safe carry is 30 s, then 1.5 HP/s, plus 0.5 per extra drum (cap 4 HP/s). The Geiger ticks are not verified.
- **Reward cadence:** quest markers sit along the river, so there is always something within ~40 m. *Not verified.*
- **Storm as climax:**
  - *partly built:* the storm speeds the upstream drift ×1.5 (was "surge 5 s → 1.5 s").
  - kids caught in the water become an **evacuation** moment (Evakuasi, built)
  - Siaga 2 should be reachable for active players. *Not verified.*
- **Fewer, bigger toasts:** *cancelled.* The "Tier Baru Terbuka!" banner is not built. The code still raises one alert per tool whose price is crossed (`CheckToolMilestones`).

## 4. NPC interaction (talk + reactions + NPC↔NPC)
*Partly built.* Built: `[E]` talk to a quest giver (`KaliQuestManager.OnNpcSpoke`) and the "!" marker. The state-based lines, reactions and NPC↔NPC chatter below are design only, unless `KaliAmbientNpc` says otherwise. Not checked in this pass.

- **[E] Bicara** within 2.5 m of any villager shows 1–2 lines in a speech bubble. Lines depend on game state:
  - **calm / clean:** "Airnya mulai jernih, Nak!"
  - **dirty:** "Bau sekali sungainya…"
  - **storm:** "Cepat naik! Banjir!"
  - **high trust:** "Ini dia pahlawan kali kita."
  - **low trust:** "Jangan buang limbah ke Pengepul lagi ya."
- **Reactive behaviour** (already partly in `KaliAmbientNpc`):
  - **Washers** step back from the water when `waterClarity` < 0.25, and return to scrub when it is ≥ 0.45.
  - **Kids** swim only when clarity ≥ 0.4; otherwise they sit on the jetty and point at the trash.
  - **Fishers** pull a "sampah nyangkut" bag up on the line every ~20 s while the river is dirty. It drops as a pickable item, so they feed trash to the player.
  - **Everyone** looks at the player (head turn) within 4 m, and cheers once (clap clip) when the player delivers a clean combo nearby. *Combo cancelled:* the cheer is for a clean delivery only, if built.
- **NPC↔NPC:**
  - **Chatters:** pairs at the warungs swap 1-line gossip that matches the state ("Katanya Gunung Sampah makin tinggi").
  - **Kids:** a kid runs to the nearest fisher, the fisher points and the kids follow (a scripted 6 s chain every ~45 s).
  - **Washers:** a washer calls her kids out of the water during a storm. This is the evacuation quest hook.

## 5. Quests (as built)
Six quests, from `Scripts/Core/KaliQuestCatalog.cs`. Giver names in brackets are the design names; the code uses only the group IDs.

| Quest | Giver (`groupId`) | Starts | Ask and goal (as built) | Reward |
|---|---|---|---|---|
| **Belajar Memilah** | `npc_chatter_east_warung` | Talk | A clean pass (receipt PASS) at each of `Bank Sampah`, `Pos Medis B3`, and `Karantina Biohazard` | +10 trust |
| **Jarum di Tangga Cuci** | `npc_washer_west_mid` (Bu Siti) | Talk | Spawns 3 Medical at the giver. Grab 3 within 8 m of the giver, then deliver to `Pos Medis B3`. A prick fails it. A Q dump resets the grabs. | +15 trust, tool **#10 Capitan Ular** |
| **Kail Nyangkut** | `npc_fisher_jetty2` (Pak Darto) | Talk | Spawns 6 Normal at the giver. Grab 6 within 8 m in 60 s. | +15 trust, **Sampan** (free), tool **#13 Ganco Ganda Winch** |
| **Bola Hanyut** | `npc_kids_west_jetty3` | Talk | A ball drifts `+Z` at 1.2 m/s. Get within 3 m of it before it reaches Pintu Air. No timer. | +10 trust, tool **#12 Serokan Jumbo 4.5m** |
| **Gotong Royong** | `npc_chatter_east_warung` (Pak RT) | Talk, after Belajar | Sort 15 bundles at stations (not Pengepul) before a storm. A storm starting fails it, and it cannot start during a storm. | +20 trust, **Trash Boom** |
| **Evakuasi** | `npc_kids_east_shallow` | Automatically when a storm starts | Reach a kid in the water within 20 s (3 m). | +10 trust, tool **#18 Pompa Mesin Rumput 49cc**. Failed: −10 trust. |

Rules (as built):
- At most 1 normal quest plus 1 storm quest at a time.
- Failed quests are not marked done, so they can be retried.
- Givers show a "!" marker.
- Quest tools use `GrantTool`. If the role slot already holds a tool with a bigger lift, the grant is refused, the quest still completes, and the reward is lost. *Gap, see the report.*
- **Es Teh Mbok Nah** is **not a quest**. It is a paid purchase: `Rp 5,000` for `+30 HP`, only while HP is below max (`TryBuyEsTeh`).

## 6. Tech shape (as built)
- `Scripts/Core/KaliQuestCatalog.cs`: static quest table (id, giver group, trigger, goal, time limit, rewards). Built.
- `Scripts/Core/KaliQuestManager.cs`: listens to station receipts, grabs, prick, dump, weather and NPC talk. Exposes `OnQuestStarted`, `OnQuestProgress`, `OnQuestCompleted` and `OnQuestFailed`. Built.
- `Scripts/Core/KaliNpcInteractable.cs`: proximity prompt on each NPC group root. Built.
- *Cancelled:* `GetToolTier`, `IsTierOpen`, tier gating in `BuyTool`, and the trust and combo rules around them.
- Quest QA is in `Editor/KaliCoreQaTests.Quests.cs`.

## 7. Who does what
See the "Progression & Village Life" section in each `plan_*.md`.
- **Ivan:** core systems, plus dialogue bubbles, quest HUD and audio (moved from Niki on 2026-11-29).
- **Niki:** Bahasa dialogue script.
- **JC:** talk and cheer animations, quest props.
- **Wesley:** quest landmarks.
