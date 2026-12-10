using System.Collections.Generic;
using UnityEngine;
using KaliRiverSweeper.Core;

namespace KaliRiverSweeper.Editor
{
    public static partial class KaliCoreQaTests
    {
        // NPC river stages (9 Dec): the village only recovers with Gunung Sampah progress, and every villager speaks each stage.
        private static void VerifyNpcRiverStages()
        {
            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                Assert(KaliNpcDialogue.RiverStage(gm) == 0, "Gunung Sampah intact -> river stage 0");
                gm.gunungSampahHealth = 0.7f;
                Assert(KaliNpcDialogue.RiverStage(gm) == 1, "30% of Gunung Sampah cleared -> river stage 1");
                gm.gunungSampahHealth = 0.4f;
                Assert(KaliNpcDialogue.RiverStage(gm) == 2, "60% cleared -> river stage 2");
                gm.gunungSampahHealth = 0.2f;
                Assert(KaliNpcDialogue.RiverStage(gm) == 3, "80% cleared -> river stage 3");
                gm.gunungSampahHealth = 0f;
                Assert(KaliNpcDialogue.RiverStage(gm) == 4, "Gunung Sampah gone -> river stage 4");

                string docs = System.IO.File.ReadAllText(Application.dataPath + "/../../docs/NPC_DIALOGUE_KALI.csv");
                string game = System.IO.File.ReadAllText(Application.dataPath + "/_Project/Data/Resources/NPC_DIALOGUE_KALI.csv");
                Assert(docs == game, "docs/ copy of NPC_DIALOGUE_KALI.csv matches the game copy byte for byte");

                // Lead columns only: no id, name or state holds a comma (the quoted line is checked through the loader below).
                var states = new Dictionary<string, HashSet<string>>();
                var names = new Dictionary<string, string>();
                foreach (string raw in game.Split('\n'))
                {
                    string[] f = raw.TrimEnd('\r').Split(',');
                    if (f.Length < 5 || f[0] == "villager_id") continue;
                    if (!states.TryGetValue(f[0], out HashSet<string> set)) states[f[0]] = set = new HashSet<string>();
                    if (f[3] == "state") set.Add(f[4]);
                    names[f[0]] = f[1];
                }
                Assert(states.Count >= 10, "Every villager_id is readable from the served CSV");
                foreach (KeyValuePair<string, HashSet<string>> villager in states)
                {
                    for (int stage = 0; stage < 5; stage++)
                    {
                        string state = "river_" + stage;
                        Assert(villager.Value.Contains(state), villager.Key + " has a " + state + " line");
                        Assert(KaliNpcDialogue.HasRiver(names[villager.Key], stage), villager.Key + " " + state + " loads through KaliNpcDialogue");
                    }
                }

                // A villager without stage lines keeps the old clarity line.
                gm.gunungSampahHealth = 1f;
                gm.isMonsoonStorm = false;
                gm.communityTrust = 50;
                gm.waterClarity = 0.2f;
                Assert(KaliNpcInteractable.PickLine(gm, "Warga") == "Bau sekali sungainya...", "No stage lines: dirty fallback");
                gm.waterClarity = 0.9f;
                Assert(KaliNpcInteractable.PickLine(gm, "Warga") == "Airnya mulai jernih, Nak!", "No stage lines: calm fallback");
            }
        }
    }
}
