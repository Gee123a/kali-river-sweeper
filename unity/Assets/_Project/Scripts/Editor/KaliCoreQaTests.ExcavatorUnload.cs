using System.Reflection;
using UnityEngine;
using KaliRiverSweeper.Core;
using KaliRiverSweeper.Player;

namespace KaliRiverSweeper.Editor
{
    public static partial class KaliCoreQaTests
    {
        // Playtest: [E] beside the parked excavator did nothing when a hub was in reach, and with a full foot holder it silently boarded.
        private static void VerifyExcavatorUnloadRepeatsAndBeatsHub()
        {
            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                gm.excavatorUnlocked = true;
                var storage = (KaliStorage)typeof(RiverGameManager).GetField("storage", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(gm);
                storage.Add(KaliStorage.Holder.Excavator, WasteClass.Normal, 500);

                for (int round = 0; round < 3; round++)
                {
                    int loadBefore = gm.ExcavatorLoad;
                    int moved = gm.UnloadExcavator();
                    Assert(moved > 0 && gm.ExcavatorLoad == loadBefore - moved, $"Unload round {round + 1} moves load out of the excavator");
                    EmptyFootHolderAtStation(gm);
                }

                // Full foot holder: nothing moves, the load stays, and the machine is not offered for unload.
                Assert(gm.UnloadExcavator() > 0 && gm.cargoCount == gm.cargoCapacity, "Unload fills the foot holder");
                int stuck = gm.ExcavatorLoad;
                Assert(stuck > 0 && gm.UnloadExcavator() == 0 && !gm.CanUnloadExcavator && gm.ExcavatorLoad == stuck,
                    "A full foot holder leaves the excavator load in place");
                EmptyFootHolderAtStation(gm);
                storage.Add(KaliStorage.Holder.Excavator, WasteClass.Normal, 300);

                // Beside the excavator and its counter: the hub is in reach, yet [E] unloads first, twice.
                Vector3 p = new Vector3(300f, 0f, 300f); // away from the baked scene
                GameObject parked = ctx.Track(new GameObject("Landasan Ekskavator"));
                parked.transform.position = p + Vector3.up;
                parked.AddComponent<BoxCollider>().size = new Vector3(4f, 2f, 6f);

                GameObject go = ctx.Track(new GameObject("QA_ExcavatorPlayer"));
                go.AddComponent<CharacterController>();
                KaliPlayerController player = go.AddComponent<KaliPlayerController>();
                typeof(KaliPlayerController).GetField("parkedExcavator", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(player, parked.transform);
                go.transform.position = p + new Vector3(-3f, 0f, 0f);
                go.transform.rotation = Quaternion.LookRotation(Vector3.right); // faces the counter at +x

                GameObject hub = ctx.Track(new GameObject("Bank Sampah"));
                hub.transform.position = p + new Vector3(-2.4f, 0f, 0f);
                GameObject point = new GameObject("Bank Sampah_ServicePoint");
                point.transform.SetParent(hub.transform, false);
                point.AddComponent<SphereCollider>().radius = 0.5f;

                Physics.SyncTransforms();
                player.RefreshNearbyHub();
                Assert(player.HasNearbyHub && player.CanUnloadExcavatorHere(gm), "Next to the hub, the excavator unload is still offered");

                MethodInfo press = typeof(KaliPlayerController).GetMethod("OnInteractPressed", BindingFlags.Instance | BindingFlags.NonPublic);
                for (int round = 0; round < 2; round++)
                {
                    int loadBefore = gm.ExcavatorLoad;
                    press.Invoke(player, new object[] { gm });
                    Assert(gm.ExcavatorLoad < loadBefore, $"[E] next to the hub unloads the excavator (round {round + 1})");
                    EmptyFootHolderAtStation(gm);
                }
            }
        }

        private static void EmptyFootHolderAtStation(RiverGameManager gm)
        {
            for (int k = 0; k < 5 && gm.cargoCount > 0; k++) gm.DiscardWasteAtStation(DiscardStationType.BankSampah, WasteClass.Normal);
            Assert(gm.cargoCount == 0, "A sell at the station empties the foot holder");
        }
    }
}
