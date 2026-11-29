using System.Collections.Generic;
using UnityEngine;
using KaliRiverSweeper.Core;
using KaliRiverSweeper.Player;

namespace KaliRiverSweeper.Editor
{
    public static partial class KaliCoreQaTests
    {
        // Playtest 2026-11-29: a drop box holds the waste, the petugas pays on pickup; scattered sites and the map are baked.
        private static void VerifyDropBoxPickupAndMap()
        {
            KaliDropBoxManager baked = UnityEngine.Object.FindObjectOfType<KaliDropBoxManager>();
            Assert(baked != null && baked.boxes.Count == 20, "Baked scene registers 20 drop points (5 kiosk/box + 5 sites x 3)");
            Physics.SyncTransforms();
            var names = new HashSet<string>();
            foreach (KaliDropBoxManager.Box box in baked.boxes)
            {
                Assert(box.bin != null && box.point != null && names.Add(box.hubName), $"{box.hubName}: unique with bin and stand point");
                Vector3 p = box.point.position;
                Assert(!RiverMath.IsInRiver(p), $"{box.hubName} is on land");
                foreach (Collider c in Physics.OverlapCapsule(p + Vector3.up * 0.6f, p + Vector3.up * 1.6f, 0.4f, ~0, QueryTriggerInteraction.Ignore))
                    Assert(c.name.Contains("Terrain") || c.name.Contains("Ground") || c.GetComponentInParent<KaliPlayerController>() != null, $"{box.hubName}: {c.name} blocks the stand point");
            }

            KaliMinimap map = UnityEngine.Object.FindObjectOfType<KaliMinimap>();
            Assert(map != null && map.footprints.Length > 50 && map.paths.Length > 5 && map.mountains.Length > 0, "Baked minimap has houses, paths and mountains");

            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                var go = ctx.Track(new GameObject("QA_DropBoxes"));
                var manager = go.AddComponent<KaliDropBoxManager>();
                var boxes = new List<KaliDropBoxManager.Box>
                {
                    new KaliDropBoxManager.Box { hubName = "QA Kotak Bank", station = DiscardStationType.BankSampah, bin = go.transform, point = go.transform }
                };
                manager.Configure(boxes, null, null, null, null);

                Assert(!manager.TryDeposit("QA Kotak Bank", gm), "Empty hands put nothing in a box");
                gm.cargoCapacity = 40;
                Assert(QaPickup(gm, WasteClass.Normal, 3) && gm.normalCargo > 0, "Pick up Normal waste");
                int held = gm.normalCargo, cash = gm.rupiah, kg = gm.recycledKg, hp = gm.mountainHp;
                Assert(!manager.TryDeposit("Bank Sampah Berkah", gm) && gm.normalCargo == held, "A main station is not a drop box");
                Assert(manager.TryDeposit("QA Kotak Bank", gm) && gm.normalCargo == 0 && manager.PendingAt("QA Kotak Bank") == held, "The box holds the waste");
                Assert(gm.rupiah == cash && manager.IsHolding(DiscardStationType.BankSampah), "No pay before pickup");
                manager.Tick(KaliDropBoxManager.HoldSeconds - 0.1f, gm);
                Assert(gm.rupiah == cash && manager.PendingAt("QA Kotak Bank") == held, "Still waiting just before 15 s");
                manager.Tick(0.2f, gm);
                Assert(gm.rupiah > cash && gm.recycledKg == kg + held * 5 && manager.PendingAt("QA Kotak Bank") == 0, "Petugas pickup pays and empties the box");
                Assert(gm.mountainHp == hp, "Pickup leaves mountain HP alone");
                Assert(!gm.IsPayingDrop, "The drop payment flag is cleared after pickup");

                Assert(QaPickup(gm, WasteClass.Normal, 1) && manager.TryDeposit("QA Kotak Bank", gm), "Box can be used again");
                int cashBefore = gm.rupiah;
                manager.ResetRun();
                manager.Tick(KaliDropBoxManager.HoldSeconds + 1f, gm);
                Assert(manager.PendingAt("QA Kotak Bank") == 0 && gm.rupiah == cashBefore, "A new run clears waiting boxes without paying");
            }
        }
    }
}
