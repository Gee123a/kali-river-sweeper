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
            Assert(baked != null && baked.boxes.Count == 8, "Baked scene registers 8 drop points (5 kiosk/box + the north-east trio)");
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

            Vector3 utaraPoint = new Vector3(11.08f, 1.4f, 68.5f);
            Vector3 utaraBin = new Vector3(13.28f, 1.4f, 68.5f);
            Vector3 utaraDir = KaliDropBoxManager.ResolveWalkDirection(utaraPoint, utaraBin);
            Assert(!RiverMath.IsInRiver(utaraPoint + utaraDir * 3f), "W2 Utara Timur drop-box walk midpoint stays on dry land");
            Assert(!RiverMath.IsInRiver(utaraPoint + utaraDir * 6f), "W2 Utara Timur drop-box walk endpoint stays on dry land");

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

                // A box pays 70% of the station price and gives no trust, healing or biohazard reset.
                gm.communityTrust = 50;
                gm.playerHealth = 40f;
                int rupiahWas = gm.rupiah;
                int full = (int)System.Math.Round(10 * KaliStorage.PayPerBundle(WasteClass.Medical, 50, false));
                int paid = gm.PayDropPickup(DiscardStationType.PosMedisB3, 10);
                Assert(paid == Mathf.RoundToInt(full * RiverGameManager.DropBoxPayShare) && gm.rupiah == rupiahWas + paid, $"Box pays 70% ({paid} of {full})");
                Assert(gm.communityTrust == 50 && Mathf.Approximately(gm.playerHealth, 40f), "A box pickup gives no trust and no healing");
                gm.biohazardCargo = 2;
                gm.biohazardExposureTimer = 5f;
                Assert(gm.TakeCargoForDrop(DiscardStationType.KarantinaBiohazard) == 2 && Mathf.Approximately(gm.biohazardExposureTimer, 5f),
                    "A box deposit keeps the biohazard carry clock");

                Assert(QaPickup(gm, WasteClass.Normal, 1) && manager.TryDeposit("QA Kotak Bank", gm), "Box can be used again");
                int cashBefore = gm.rupiah;
                manager.ResetRun();
                manager.Tick(KaliDropBoxManager.HoldSeconds + 1f, gm);
                Assert(manager.PendingAt("QA Kotak Bank") == 0 && gm.rupiah == cashBefore, "A new run clears waiting boxes without paying");
            }
        }
    }
}
