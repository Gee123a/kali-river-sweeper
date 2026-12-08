using UnityEngine;
using KaliRiverSweeper.Core;
using KaliRiverSweeper.Player;

namespace KaliRiverSweeper.Editor
{
    public static partial class KaliCoreQaTests
    {
        // Truk Sampah (9 Dec): a 2,000 land hold, loaded on foot with [E], sold from at stations while driving it.
        private static void VerifyTrukSampah()
        {
            Assert(KaliStorage.Capacity(KaliStorage.Holder.Truk) == 2000, "Truck bed holds 2,000");
            Assert((int)UpgradeTier.TrukSampah == 7 && RiverGameManager.GetUpgradeCost(UpgradeTier.TrukSampah) == 750000, "Truk Sampah is tier 7 at Rp 750,000");
            Assert(KaliStorage.ActiveHolder(true, true, true, true, false, false, true, true) == KaliStorage.Holder.Truk, "Driving the truck makes its bed the active hold");
            Assert(KaliStorage.ActiveHolder(true, true, true, true, false, false, true, false) == KaliStorage.Holder.Gerobak, "On foot the gerobak is still the hold");

            Assert(KaliPlayerController.TrukSteerAuthority(0f) == 0f && KaliPlayerController.TrukSteerAuthority(7f) == 1f
                && KaliPlayerController.TrukSteerAuthority(-3f) < 0f, "The truck cannot turn standing still, and steering mirrors in reverse");
            Assert(KaliPlayerController.TrukSpeedRate(2f, 7f) == KaliPlayerController.TrukAccel && KaliPlayerController.TrukSpeedRate(5f, -3f) == KaliPlayerController.TrukBrake,
                "Throttle up accelerates; reversing brakes first");
            Assert(!KaliPlayerController.TrukGroundBlocks(true, 1.6f, 1.4f, 0.5f), "Flat road ahead is drivable");
            Assert(KaliPlayerController.TrukGroundBlocks(true, 0.4f, 1.4f, 0.5f), "The river ahead stops the truck");
            Assert(KaliPlayerController.TrukGroundBlocks(true, 2.2f, 1.4f, 0.5f), "A 0.8 m rise ahead stops the truck");
            Assert(KaliPlayerController.TrukGroundBlocks(false, 0f, 1.4f, 0.5f), "No ground ahead stops the truck");

            using (QaContext ctx = new QaContext(isolateSceneGunungNodes: true))
            {
                RiverGameManager gm = ctx.Manager;
                gm.rupiah = 2000000;
                Assert(gm.BuyUpgrade(UpgradeTier.Sack), "Sack for the foot load");
                gm.normalCargo = 300; gm.medicalCargo = 100; gm.cargoCount = 400;
                Assert(!gm.CanLoadTruk && gm.LoadTruk() == 0, "No truck owned, nothing loads");
                Assert(gm.BuyUpgrade(UpgradeTier.TrukSampah) && gm.trukOwned && gm.rupiah == 2000000 - 3000 - 750000, "Truck bought for Rp 750,000");
                Assert(gm.CargoHolder == KaliStorage.Holder.Sack && gm.cargoCount == 400, "Owning the truck leaves the foot load alone");
                Assert(gm.LoadTruk() == 400 && gm.cargoCount == 0 && gm.TrukLoad == 400, "[E] at the truck tips the whole foot load into the bed");
                Assert(!gm.CanLoadTruk, "Empty hands: [E] gets in instead");

                gm.isPlayerAboardTruk = true;
                Assert(gm.CargoHolder == KaliStorage.Holder.Truk && gm.cargoCapacity == 2000 && gm.normalCargo == 300 && gm.medicalCargo == 100,
                    "Driving, the bed (2,000) is the active hold with its load");
                Assert(gm.TakeCargoForDrop(DiscardStationType.BankSampah) == 300 && gm.TrukLoad == 400, "Bank Sampah takes the Normal load from the bed (stashed on exit)");
                gm.isPlayerAboardTruk = false;
                Assert(gm.TrukLoad == 100 && gm.CargoHolder == KaliStorage.Holder.Sack, "Getting out leaves the Medical 100 in the bed");

                KaliSaveData saved = gm.CaptureSave();
                Assert(saved.truk && saved.storage.Length == 18 && saved.storage[(int)KaliStorage.Holder.Truk * 3 + (int)WasteClass.Medical] == 100,
                    "The save keeps the truck and its bed load (18 storage slots)");

                gm.RestartRun();
                Assert(!gm.trukOwned && !gm.isPlayerAboardTruk && gm.TrukLoad == 0, "A new run sells the truck back and empties the bed");
            }
        }
    }
}
