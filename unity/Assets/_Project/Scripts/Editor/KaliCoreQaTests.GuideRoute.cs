#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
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
            Assert(around.Count > 1 && around[around.Count - 1] == to, "Guide: the route still ends at the target");

            var sealedIn = new List<Vector3>();
            KaliGuideRoute.Append(sealedIn, from, to, c => Mathf.Max(Mathf.Abs(c.x - 10), Mathf.Abs(c.y)) <= 1);
            Assert(sealedIn[sealedIn.Count - 1] == to, "Guide: an unreachable target still gets a path");
        }
    }
}
#endif
