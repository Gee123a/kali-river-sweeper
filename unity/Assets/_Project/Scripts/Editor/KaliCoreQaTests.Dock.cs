using System.Reflection;
using UnityEngine;
using KaliRiverSweeper.Core;
using KaliRiverSweeper.Player;

namespace KaliRiverSweeper.Editor
{
    public static partial class KaliCoreQaTests
    {
        // Playtest 2026-11-30: on the real jetties only the strip beside the moored boat offers [E].
        private static void VerifyBakedBoardingSpots()
        {
            MethodInfo toggle = typeof(KaliPlayerController).GetMethod("TryToggleBoat", BindingFlags.Instance | BindingFlags.NonPublic);
            foreach (string name in new[] { "Dermaga Awal", "Dermaga Tengah" })
            {
                GameObject dock = GameObject.Find(name);
                Assert(dock != null, "The scene has " + name);
                Bounds boat = default, deck = default, pontoon = default;
                foreach (Collider c in dock.GetComponentsInChildren<Collider>())
                {
                    if (c.name == "Dermaga_Perahu") boat = c.bounds;
                    else if (c.name == "Dermaga_Lantai") deck = c.bounds;
                    else if (c.name == "Dermaga_PontonLantai") pontoon = c.bounds;
                }
                Assert(boat.size != Vector3.zero && deck.size != Vector3.zero && pontoon.size != Vector3.zero, name + " has deck, pontoon and moored boat");

                using (QaContext ctx = new QaContext())
                {
                    GameObject go = ctx.Track(new GameObject("QA_BoardingPlayer"));
                    go.AddComponent<CharacterController>();
                    KaliPlayerController player = go.AddComponent<KaliPlayerController>();
                    bool NearAt(Vector3 at)
                    {
                        go.transform.position = at;
                        Physics.SyncTransforms();
                        player.RefreshNearbyHub();
                        return player.HasNearbyDermaga;
                    }
                    float side = Mathf.Sign(pontoon.center.z - boat.center.z);
                    Vector3 beside = new Vector3(boat.center.x, boat.max.y + 1f, boat.center.z + side * (boat.extents.z + 0.6f));

                    Assert(!NearAt(new Vector3(deck.center.x, deck.max.y + 1f, deck.center.z)), name + ": the deck away from the boat offers nothing");
                    Assert(!NearAt(beside + new Vector3(0f, 0f, side * 2f)), name + ": two more metres from the boat offers nothing");
                    Assert(NearAt(beside) && player.NearbyDermagaName == name, name + ": beside the boat offers boarding");
                    Assert((bool)toggle.Invoke(player, new object[] { ctx.Manager }) && player.isInBoat, name + ": boards beside the boat");
                    Assert(player.HasNearbyDermaga && RiverMath.IsInRiver(go.transform.position), name + ": the sampan starts in the river, able to land");
                    Vector3 spawn = go.transform.position;
                    Assert(!NearAt(spawn + new Vector3(0f, 0f, 9f)), name + ": a sampan 9 m along the river cannot land");
                    Assert(NearAt(spawn) && (bool)toggle.Invoke(player, new object[] { ctx.Manager }) && !player.isInBoat, name + ": lands from beside the boat");
                    Assert(!RiverMath.IsInRiver(go.transform.position) && go.transform.position.y - 0.9f >= deck.max.y - 0.02f, name + ": lands on dry boards, above the deck");
                }
            }
        }
    }
}
