#if UNITY_EDITOR
using UnityEngine;
using KaliRiverSweeper.Player;

namespace KaliRiverSweeper.Editor
{
    public static partial class KaliCoreQaTests
    {
        private static void VerifyDrawbridge()
        {
            // Open decision: aboard within 14 m along the river, hold to 17 m once open, closed when nobody is aboard.
            Assert(KaliDrawbridge.ShouldOpen(false, true, 10f, false), "Drawbridge: aboard at 10 m opens");
            Assert(!KaliDrawbridge.ShouldOpen(false, true, 15f, false), "Drawbridge: aboard at 15 m stays closed");
            Assert(KaliDrawbridge.ShouldOpen(true, true, 15f, false), "Drawbridge: open holds at 15 m");
            Assert(!KaliDrawbridge.ShouldOpen(true, true, 18f, false), "Drawbridge: open closes beyond 17 m");
            Assert(!KaliDrawbridge.ShouldOpen(true, false, 5f, false), "Drawbridge: nobody aboard closes it");
            Assert(KaliDrawbridge.ShouldOpen(false, true, 5f, true), "Drawbridge: lifting is not held back by the excavator");
            Assert(KaliDrawbridge.ShouldOpen(true, false, 5f, true), "Drawbridge: does not close on what is under it");
            Assert(!KaliDrawbridge.ShouldOpen(false, false, 5f, true), "Drawbridge: blocked and nobody aboard stays closed");
            Assert(Mathf.Approximately(KaliDrawbridge.AlongRiverM(new Vector3(1f, 0f, -12f), new Vector3(3.875f, 0f, 2.5f)), 14.5f),
                "Drawbridge: distance along the river is measured on Z");

            // Angle: 75 degrees in 3 s, clamped at both ends.
            Assert(Mathf.Approximately(KaliDrawbridge.StepAngle(0f, true, 1f), 25f), "Drawbridge: 25 degrees per second");
            Assert(Mathf.Approximately(KaliDrawbridge.StepAngle(0f, true, 3f), 75f), "Drawbridge: fully open after 3 s");
            Assert(Mathf.Approximately(KaliDrawbridge.StepAngle(70f, true, 1f), 75f), "Drawbridge: angle clamps at 75");
            Assert(Mathf.Approximately(KaliDrawbridge.StepAngle(75f, false, 1f), 50f), "Drawbridge: closing steps down");
            Assert(Mathf.Approximately(KaliDrawbridge.StepAngle(10f, false, 1f), 0f), "Drawbridge: closing clamps at 0");

            // Footprint overlap (XZ, bridge-local): leaf AABB centred at x = -3.6, half (3.6, 2.25).
            Vector2 leafC = new Vector2(-3.6f, 0f), leafH = new Vector2(3.6f, 2.25f);
            Assert(KaliDrawbridge.OverlapXZ(leafC, leafH, Vector2.zero, Vector2.up, 4.65f, Vector2.right, 2.4f),
                "Drawbridge: excavator at the leaf's inner end overlaps");
            Assert(!KaliDrawbridge.OverlapXZ(leafC, leafH, new Vector2(10f, 0f), Vector2.up, 4.65f, Vector2.right, 2.4f),
                "Drawbridge: excavator 10 m out clears the leaf");
            Assert(!KaliDrawbridge.OverlapXZ(leafC, leafH, new Vector2(0f, 8.5f), Vector2.up, 4.65f, Vector2.right, 2.4f),
                "Drawbridge: excavator beside the leaf end clears it");
            Assert(KaliDrawbridge.OverlapXZ(leafC, leafH, Vector2.zero, Vector2.right, 4.65f, Vector2.up, 2.4f),
                "Drawbridge: rotated excavator still overlaps");
        }
    }
}
#endif
