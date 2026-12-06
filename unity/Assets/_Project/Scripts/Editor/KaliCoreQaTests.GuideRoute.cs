#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using KaliRiverSweeper.Core;
using KaliRiverSweeper.Player;

namespace KaliRiverSweeper.Editor
{
    public static partial class KaliCoreQaTests
    {
        private static void VerifyGuideRoute()
        {
            Vector3 from = Vector3.zero, to = new Vector3(10f, 0f, 0f);

            var open = new List<Vector3>();
            KaliGuideRoute.Append(open, from, to, c => false);
            Assert(open.Count == 1 && open[0] == to, "Guide: open ground is one straight line");

            // A wall at x = 5 from z = -3 to 3.
            bool Wall(Vector2Int c) => c.x == 5 && Mathf.Abs(c.y) <= 3;
            var around = new List<Vector3>();
            KaliGuideRoute.Append(around, from, to, Wall);
            Vector3 previous = from;
            bool crossed = false;
            foreach (Vector3 p in around)
            {
                for (int i = 0; i <= 100; i++) crossed |= Wall(KaliGuideRoute.CellOf(Vector3.Lerp(previous, p, i / 100f)));
                previous = p;
            }
            Assert(!crossed, "Guide: the route goes around a wall");
            previous = from;
            bool hugged = false;
            foreach (Vector3 p in around)
            {
                for (int i = 0; i <= 100; i++)
                {
                    Vector2Int c = KaliGuideRoute.CellOf(Vector3.Lerp(previous, p, i / 100f));
                    hugged |= Mathf.Abs(c.x - 5) <= 1 && Mathf.Abs(c.y) <= 3;
                }
                previous = p;
            }
            Assert(!hugged, "Guide: with room to spare the route keeps a cell away from the wall");
            Assert(around.Count > 1 && around[around.Count - 1] == to, "Guide: the route still ends at the target");

            // A long wall with a one-cell gap: tight, but still the way through.
            bool Gap(Vector2Int c) => c.x == 5 && c.y != 0;
            var through = new List<Vector3>();
            KaliGuideRoute.Append(through, from, to, Gap);
            previous = from;
            bool intoWall = false;
            foreach (Vector3 p in through)
            {
                for (int i = 0; i <= 100; i++) intoWall |= Gap(KaliGuideRoute.CellOf(Vector3.Lerp(previous, p, i / 100f)));
                previous = p;
            }
            Assert(!intoWall, "Guide: a narrow gap is still used");

            var sealedIn = new List<Vector3>();
            KaliGuideRoute.Append(sealedIn, from, to, c => Mathf.Max(Mathf.Abs(c.x - 10), Mathf.Abs(c.y)) <= 1);
            Assert(sealedIn[sealedIn.Count - 1] == to, "Guide: an unreachable target still gets a path");

            // Playable boundary helpers: perimeter walls must never count as walkable ground and out-of-bounds cells block A*.
            Assert(KaliWaypointChevrons.IsInsidePlayableBounds(Vector3.zero)
                && KaliWaypointChevrons.IsInsidePlayableBounds(new Vector3(-57.5f, 0f, 75f))
                && KaliWaypointChevrons.IsInsidePlayableBounds(new Vector3(61.5f, 0f, 83.5f)),
                "Guide: interior points lie inside playable bounds");
            Assert(!KaliWaypointChevrons.IsInsidePlayableBounds(new Vector3(-63f, 0f, 0f))
                && !KaliWaypointChevrons.IsInsidePlayableBounds(new Vector3(63f, 0f, 0f))
                && !KaliWaypointChevrons.IsInsidePlayableBounds(new Vector3(0f, 0f, -85f))
                && !KaliWaypointChevrons.IsInsidePlayableBounds(new Vector3(0f, 0f, 85f)),
                "Guide: points outside PlayBoundary walls fail playable bounds check");

            Vector3 edgeFrom = new Vector3(-55f, 0f, 10f);
            Vector3 edgeTo = new Vector3(-55f, 0f, 30f);
            bool EdgeBlocked(Vector2Int c)
            {
                Vector3 wp = new Vector3(c.x * KaliGuideRoute.Cell, 0f, c.y * KaliGuideRoute.Cell);
                if (!KaliWaypointChevrons.IsInsidePlayableBounds(wp)) return true;
                return c.y == 20 && c.x >= -59 && c.x <= -50;
            }
            var edgeRoute = new List<Vector3>();
            KaliGuideRoute.Append(edgeRoute, edgeFrom, edgeTo, EdgeBlocked);
            Assert(edgeRoute.Count > 1 && edgeRoute[edgeRoute.Count - 1] == edgeTo, "Guide: edge-detour route reaches target");
            previous = edgeFrom;
            foreach (Vector3 p in edgeRoute)
            {
                for (int i = 0; i <= 50; i++)
                {
                    Vector3 sample = Vector3.Lerp(previous, p, i / 50f);
                    Assert(KaliWaypointChevrons.IsInsidePlayableBounds(sample),
                        $"Guide: route sample stays inside playable bounds (got {sample.x:F2}, {sample.z:F2})");
                }
                previous = p;
            }

            // Collider ground classification and bridge end lookup on synthetic and baked scene objects.
            GameObject boundaryGo = null;
            GameObject terrainGo = null;
            GameObject synBridge = null;
            Mesh synBridgeMesh = null;
            try
            {
                boundaryGo = new GameObject("PlayBoundary_QA_West");
                BoxCollider boundaryCol = boundaryGo.AddComponent<BoxCollider>();
                boundaryCol.size = new Vector3(4f, 30f, 176f);
                boundaryGo.transform.position = new Vector3(-64f, 10f, 0f);

                terrainGo = new GameObject("QA_GroundTerrain");
                BoxCollider terrainCol = terrainGo.AddComponent<BoxCollider>();
                terrainCol.size = new Vector3(130f, 3.4f, 180f);
                terrainGo.transform.position = new Vector3(0f, -0.3f, 0f);
                Physics.SyncTransforms();

                Assert(!KaliWaypointChevrons.IsGroundSized(boundaryCol), "Guide: PlayBoundary wall collider is never classified as walkable ground");
                Assert(KaliWaypointChevrons.IsGroundSized(terrainCol), "Guide: terrain-sized floor collider is classified as walkable ground");

                synBridge = new GameObject(KaliDrawbridge.BridgeName);
                synBridge.transform.position = new Vector3(3.875f, 0f, 2.5f);
                synBridgeMesh = MakeBoxMesh("QA_SynBridge", new Vector3(0f, 2f, 0f), new Vector3(48f, 4f, 4f));
                synBridge.AddComponent<MeshFilter>().sharedMesh = synBridgeMesh;
                synBridge.AddComponent<MeshRenderer>();

                Transform foundSyn = KaliWaypointChevrons.FindBridgeTransform(new[] { terrainGo.transform, synBridge.transform });
                Assert(foundSyn == synBridge.transform, "Guide: FindBridgeTransform resolves Jembatan Utama when Bridge_Deck is absent");
                KaliWaypointChevrons.ComputeBridgeEnds(foundSyn, out Vector3 synA, out Vector3 synB);
                Assert(KaliWaypointChevrons.IsInsidePlayableBounds(synA) && KaliWaypointChevrons.IsInsidePlayableBounds(synB),
                    "Guide: synthetic bridge ends lie inside playable bounds");
                Assert(!RiverMath.IsInRiver(synA) && !RiverMath.IsInRiver(synB),
                    $"Guide: synthetic bridge ends land outside river channel (A={synA.x:F2}, B={synB.x:F2})");
                Assert((synA.x < 0f && synB.x > 0f) || (synB.x < 0f && synA.x > 0f),
                    "Guide: synthetic bridge ends span opposite banks");

                GameObject sceneBridge = GameObject.Find(KaliDrawbridge.BridgeName);
                if (sceneBridge != null)
                {
                    Transform resolved = KaliWaypointChevrons.FindBridgeTransform();
                    Assert(resolved != null, "Guide: Main scene resolves a cross-river bridge");
                    KaliWaypointChevrons.ComputeBridgeEnds(resolved, out Vector3 scA, out Vector3 scB);
                    Assert(KaliWaypointChevrons.IsInsidePlayableBounds(scA) && KaliWaypointChevrons.IsInsidePlayableBounds(scB),
                        $"Guide: Main scene bridge ends stay inside playable bounds (A={scA}, B={scB})");
                    Assert(!RiverMath.IsInRiver(scA) && !RiverMath.IsInRiver(scB),
                        $"Guide: Main scene bridge ends clear river channel (A={scA}, B={scB})");
                }
            }
            finally
            {
                if (boundaryGo != null) UnityEngine.Object.DestroyImmediate(boundaryGo);
                if (terrainGo != null) UnityEngine.Object.DestroyImmediate(terrainGo);
                if (synBridge != null) UnityEngine.Object.DestroyImmediate(synBridge);
                if (synBridgeMesh != null) UnityEngine.Object.DestroyImmediate(synBridgeMesh);
            }
        }
    }
}
#endif
