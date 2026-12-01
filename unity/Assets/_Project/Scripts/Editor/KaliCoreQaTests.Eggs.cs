#if UNITY_EDITOR
using UnityEngine;
using KaliRiverSweeper.Core;

namespace KaliRiverSweeper.Editor
{
    public static partial class KaliCoreQaTests
    {
        // R4-I2: three easter eggs (tools #5, #16, #19) on bank ground at the foot of Gunung Sampah.
        private static void VerifyEasterEggs()
        {
            int[] toolIndices = { 5, 16, 19 };

            KaliEasterEgg[] baked = UnityEngine.Object.FindObjectsOfType<KaliEasterEgg>(true);
            Assert(baked.Length == 3, $"Baked scene has exactly 3 easter eggs (got {baked.Length})");
            Assert(UnityEngine.Object.FindObjectsOfType<KaliEasterEggKeeper>(true).Length == 1, "Baked scene has exactly one easter egg keeper");

            int west = 0, east = 0;
            foreach (int index in toolIndices)
            {
                KaliEasterEgg found = null;
                int count = 0;
                foreach (KaliEasterEgg egg in baked)
                {
                    if (egg.toolIndex != index) continue;
                    found = egg;
                    count++;
                }

                Assert(count == 1, $"Exactly one baked easter egg for tool #{index} (got {count})");
                Vector3 p = found.transform.position;
                Assert(!RiverMath.IsInRiver(p), $"Easter egg #{index} is on land, not in the river");
                Assert(Mathf.Abs(p.y - 1.40f) < 0.1f, $"Easter egg #{index} stands at bank height (y={p.y:0.00})");
                Assert(ToolCatalog.SourceOf(index) == ToolSource.EasterEgg, $"Tool #{index} is sourced as EasterEgg");
                if (p.x < 0f) west++; else east++;
            }
            Assert(west >= 1 && east >= 1, $"Easter eggs span both banks (west={west}, east={east})");

            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;

                foreach (int index in toolIndices)
                {
                    Assert(!gm.BuyTool(index) && !gm.IsToolOwned(index), $"BuyTool refuses easter egg tool #{index}");
                }

                KaliEasterEggKeeper keeper = ctx.Track(new GameObject("QA_EasterEggKeeper")).AddComponent<KaliEasterEggKeeper>();
                KaliEasterEgg[] eggs = new KaliEasterEgg[toolIndices.Length];
                for (int i = 0; i < toolIndices.Length; i++)
                {
                    GameObject go = ctx.Track(new GameObject("QA_Egg_" + toolIndices[i]));
                    go.transform.position = new Vector3(i * 10f, 0f, 0f);
                    BoxCollider box = go.AddComponent<BoxCollider>();
                    box.isTrigger = true;
                    box.size = Vector3.one;
                    eggs[i] = go.AddComponent<KaliEasterEgg>();
                    eggs[i].toolIndex = toolIndices[i];
                }
                keeper.eggs = eggs;
                keeper.Subscribe();

                Vector3 near = new Vector3(2f, 0f, 0f); // 1.5 m from the 1 m box, inside 2.5 m
                Vector3 far = new Vector3(4f, 0f, 0f);  // 3.5 m, outside
                Assert(!eggs[0].TryCollect(far, 2.5f) && eggs[0].gameObject.activeInHierarchy, "Easter egg is not collected out of range");
                Assert(keeper.IsEggInReach(near) && !keeper.IsEggInReach(far), "Easter egg prompt shows within 2.5 m only");

                for (int i = 0; i < toolIndices.Length; i++)
                {
                    Vector3 nearEgg = eggs[i].transform.position + near;
                    Assert(eggs[i].TryCollect(nearEgg, 2.5f), $"Easter egg #{toolIndices[i]} collects in range");
                    Assert(!eggs[i].gameObject.activeInHierarchy, $"Collected easter egg #{toolIndices[i]} is hidden");
                    Assert(!eggs[i].TryCollect(nearEgg, 2.5f), $"Easter egg #{toolIndices[i]} cannot be collected twice");
                    int slot = (int)ToolCatalog.GetTool(toolIndices[i]).Role;
                    Assert(gm.hotbar[slot] == toolIndices[i] && gm.FindHotbarSlot(toolIndices[i]) == slot,
                        $"Easter egg tool #{toolIndices[i]} is granted into role slot {slot}");
                }
                Assert(!keeper.IsEggInReach(near), "Collected easter eggs no longer show the prompt");

                keeper.HandleRunReset();
                for (int i = 0; i < toolIndices.Length; i++)
                {
                    Assert(eggs[i].gameObject.activeInHierarchy, $"Run reset restores easter egg #{toolIndices[i]}");
                }
                Assert(keeper.IsEggInReach(near), "Restored easter egg shows the prompt again");
                Assert(eggs[0].TryCollect(near, 2.5f), "Restored easter egg can be collected again");

                // Swapping a treasure tool out at the shop must not destroy it for the run.
                gm.hotbar[(int)ToolRole.Ganco] = 0; // #19 from the first pass is the bigger hook, so #16 would be refused
                Assert(eggs[1].TryCollect(eggs[1].transform.position + near, 2.5f), "Restored easter egg #16 collects again");
                gm.rupiah = 200000;
                gm.plastik = 840; // tool #07 costs 840 plastik
                Assert(gm.BuyTool(7) && eggs[0].gameObject.activeSelf, "Buying over the treasure net puts its egg back");
                Assert(!eggs[1].gameObject.activeSelf, "A treasure tool still owned stays collected");
            }
        }
    }
}
#endif
