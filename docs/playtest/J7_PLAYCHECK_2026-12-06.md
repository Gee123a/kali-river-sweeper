# J7 play check: quests, tools, villagers (JC, 6 Dec 2026)

Run headless in Unity 6 on `main` at `7639196` (J4 merged), with `Main.unity` open. **No human has played these yet:** this file records what the scripted checks and renders show. A person still has to play one round (see the end).

## Summary

| Area | Result |
|---|---|
| Quests | **Pass** (run before Evakuasi was removed on 6 Dec, PR 27; 5 quests remain). `VerifyQuests` passes, covering all 6 quests, material prizes, the Belajar and Gotong waypoints, and Evakuasi played to the end and failed and retried. |
| Tools in hand | **One bug found and fixed** on `jc-report`: the hanging tools filled the screen. All 20 tools now sit in the hand. |
| Villager skin and clothing tints | **Bug found, not fixed (needs Ivan):** the clothing tint also colours the skin and hat on 16 of the 26 villagers. |
| Core QA | 47 of 48 groups pass. `VerifyDermagaRiverPortLimits` ("Cannot board boat off-dock along riverbank") fails on `main` without any JC change. |

## Tools (all 20, as `KaliPlayerController` equips them)

![tools in hand](j7/tools_in_hand.png)

Order is #1 to #20, left to right and top to bottom.

- Every tool prefab exists, and all its colliders are triggers.
- Every tool is 364-1,120 tris, inside the 300-1,200 budget.
- The left hand is on the shaft for the 10 long +Z tools. It is hidden for the 6 -Z tools and for the 4 short ones (#1-#4).

**Fixed: hanging tools filled the screen.** The -Z tools are #5, #9, #14, #15, #16 and #18 (buckets, cast net, siphon, magnet, engine pump).

- Cause: they are parented at `Euler(-18, -8, 0)`, so their load points back toward the player. Since J2/J3 the hold sits 0.40 m closer to the camera, so these tools covered most of the view.
- Fix: a new `Idle_Hang` rest for the rope-bucket, cast-net and pump families.
  - The fist is low on the right, and the load hangs down from it.
  - `EmberLempar`, `JalaTebar` and `PompaSedot` start and end there.
- Checks: Blender QA 0 FAIL, plus a new check that a -Z tool hangs down. Unity arms test passes 39 checks.

**For Ivan, not changed:** `KaliPlayerController.ReachesShaft` hides the left arm when a tool is shorter than `ShaftReachM`.

- The left fist used to sit 0.42 m up the shaft. Since J2/J3 it rests at 0.18 m and can slide 0.16-0.60 m.
- With a lower threshold, tools #1-#4 might keep both hands on them.

## Villagers in `Main.unity`

There are 26 villagers.

- Bodies: 20 `SK_VillagerNPC`, 3 `_Bare`, 3 `_Sarung`.
- Tints: 10 white, 5 `#D1BDA3`, 4 `#FFF5B2`, 3 `#F0C2D6`, 2 `#C7F5CC`, 2 `#D6E6FF`.

`KaliAmbientNpc.ApplyClothingTint` sets the tint as `_BaseColor` on the whole body renderer and its accessory. That multiplies the entire palette texture, skin included. The faces below are one villager per tint; white is first.

![faces per tint](j7/villager_faces.png)

- Green `#C7F5CC` gives olive skin and a green hat.
- Blue `#D6E6FF` gives pale skin.
- Pink `#F0C2D6` and yellow `#FFF5B2` push the skin toward orange.
- The shirt colours themselves look right.

Proposed fix, in two parts:

1. JC bakes one palette texture per tint, with only the clothing swatches tinted, into `Rigging/Textures/`. The quest givers already work this way (Rigging README, "Villager variety").
2. Ivan's NPC setup sets `paletteTexture` to that texture and leaves `clothingTint` white.

This needs Ivan's OK because it touches the NPC builder.

## Still needs a person (≈15 minutes)

1. Equip one tool of each family:
   - check each Scoop/Hook press plays the right take
   - check that pick-up, unload at a station and `Q` dump play
   - check that buckets, the net and pumps hang without covering the view
2. Play Belajar Memilah. Follow the waypoint to each station, then check that the prize toast lists the materials.
3. (Evakuasi was removed on 6 Dec, PR 27: nothing to play here.)
4. Walk past the warung and the jetties and look at the villagers' skin.

Scripts used (scratch, not committed): `TmpJ7.cs` (polycounts, tools, villager tints), `TmpFaces.cs` and `TmpArmsTest.cs`.
