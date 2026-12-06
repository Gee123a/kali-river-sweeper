using System.Reflection;
using UnityEngine;
using KaliRiverSweeper.Core;
using KaliRiverSweeper.Player;

namespace KaliRiverSweeper.Editor
{
    public static partial class KaliCoreQaTests
    {
        // Physics check 2026-11-30: frame-rate independent jump, coyote time, jump buffer and bunny hop.
        private static void VerifyMovementRules()
        {
            foreach (float fps in new[] { 20f, 60f, 300f })
            {
                float velocity = KaliPlayerController.JumpSpeed, height = 0f, top = 0f, dt = 1f / fps;
                do
                {
                    height += KaliPlayerController.FallStep(ref velocity, dt);
                    top = Mathf.Max(top, height);
                } while (height > 0f);
                AssertApprox(1.174f, top, 0.01f, $"Jump height at {fps} fps");
            }

            KaliPlayerController.JumpState j = default;
            bool Step(bool grounded, bool pressed, bool moving = true) =>
                KaliPlayerController.StepJump(ref j, grounded, pressed, moving, 0.02f);
            void Run(bool grounded, int frames) { for (int i = 0; i < frames; i++) Step(grounded, false); }

            Run(true, 20);
            Assert(Step(true, true) && j.Speed == 1f, "A first jump from the ground has no boost");
            Assert(!Step(false, true), "No second jump in the air");
            Run(false, 20);
            Assert(Step(false, true) == false, "A press high in the air does not jump yet");
            Assert(Step(true, false), "A press just before landing jumps on landing");
            AssertApprox(1f + KaliPlayerController.HopStep, j.Speed, 0.001f, "Jumping straight off a landing is a bunny hop");
            for (int hop = 0; hop < 10; hop++) { Run(false, 20); Assert(Step(true, true), "Chained hop " + hop); }
            AssertApprox(KaliPlayerController.HopMax, j.Speed, 0.001f, "The bunny hop boost is capped");
            Run(false, 20);
            Run(true, 10);
            AssertApprox(1f, j.Speed, 0.001f, "Staying on the ground drops the boost");

            Run(true, 5);
            Run(false, 2);
            Assert(Step(false, true), "Coyote time: a jump just after walking off an edge");
            j = default;
            Run(true, 5);
            Run(false, 8);
            Assert(!Step(false, true), "Too long after the edge there is no jump");

            j = default;
            Run(true, 20);
            Step(true, true);
            Run(false, 20);
            Step(true, true);
            Step(false, false, moving: false);
            AssertApprox(1f, j.Speed, 0.001f, "Letting go of movement ends the boost");

            Vector3 outside = KaliPlayerController.ChannelPointNear(new Vector3(60f, 1f, 0f));
            Assert(RiverMath.IsInRiver(outside) && outside.x < 60f, "A stranded boat is returned to the channel");
            foreach (float z in new[] { -89f, 89f })
                Assert(RiverMath.IsInRiver(KaliPlayerController.ChannelPointNear(new Vector3(-60f, 1f, z))), "Channel point at the map end " + z);

            // Stuck monitor: 6s stuck movement unlocks unstuck, standing still or moving >= StuckMaxMoveDistance resets.
            float sTimer = 0f;
            bool sUnlocked = false;
            Vector3 sAnchor = Vector3.zero;
            bool sAnchorSet = false;
            Vector3 originPos = new Vector3(2f, 1f, 10f);

            for (int i = 0; i < 10; i++)
                KaliPlayerController.StepStuckMonitor(ref sTimer, ref sUnlocked, ref sAnchor, ref sAnchorSet, originPos, Vector2.zero, true, 1f);
            Assert(!sUnlocked && sTimer == 0f, "Standing still 10s keeps stuck monitor locked at 0");

            for (int i = 0; i < 4; i++)
                KaliPlayerController.StepStuckMonitor(ref sTimer, ref sUnlocked, ref sAnchor, ref sAnchorSet, originPos, Vector2.up, true, 1f);
            Assert(sTimer > 3.9f && !sUnlocked, "Holding move for 4s accumulates stuck timer without unlocking");
            Vector3 movedFar = originPos + new Vector3(KaliPlayerController.StuckMaxMoveDistance + 0.05f, 0f, 0f);
            KaliPlayerController.StepStuckMonitor(ref sTimer, ref sUnlocked, ref sAnchor, ref sAnchorSet, movedFar, Vector2.up, true, 0.5f);
            Assert(!sUnlocked && sTimer == 0f, "Moving >= StuckMaxMoveDistance resets stuck timer");

            Vector3 smallDrift = movedFar + new Vector3(KaliPlayerController.StuckMaxMoveDistance * 0.5f, 0f, 0f);
            KaliPlayerController.StepStuckMonitor(ref sTimer, ref sUnlocked, ref sAnchor, ref sAnchorSet, smallDrift, Vector2.up, true, 5.9f);
            Assert(!sUnlocked, "Holding move < StuckMaxMoveDistance for 5.9s stays locked");

            KaliPlayerController.StepStuckMonitor(ref sTimer, ref sUnlocked, ref sAnchor, ref sAnchorSet, smallDrift, Vector2.up, true, 0.2f);
            Assert(sUnlocked, "Holding move < StuckMaxMoveDistance for >= 6.0s unlocks stuck");

            KaliPlayerController.StepStuckMonitor(ref sTimer, ref sUnlocked, ref sAnchor, ref sAnchorSet, smallDrift, Vector2.zero, true, 2f);
            Assert(sUnlocked, "Releasing movement keys keeps stuck unlocked so Pause -> Saya terjebak stays clickable");

            Vector3 unstuckMoved = smallDrift + new Vector3(0f, 0f, KaliPlayerController.StuckMaxMoveDistance + 0.05f);
            KaliPlayerController.StepStuckMonitor(ref sTimer, ref sUnlocked, ref sAnchor, ref sAnchorSet, unstuckMoved, Vector2.up, true, 0.1f);
            Assert(!sUnlocked && sTimer == 0f, "Actually moving >= StuckMaxMoveDistance afterward resets unlocked and timer");

            // TryUnstuck() integration inside QaContext.
            using (QaContext ctx = new QaContext())
            {
                GameObject playerGo = ctx.Track(new GameObject("QA_StuckPlayer"));
                playerGo.transform.position = new Vector3(60f, 1f, 0f);
                playerGo.AddComponent<CharacterController>();
                KaliPlayerController player = playerGo.AddComponent<KaliPlayerController>();
                InvokeNonPublic(player, "Awake");
                player.isInBoat = true;

                Assert(!player.IsStuckUnlocked && !player.TryUnstuck(), "TryUnstuck returns false when locked (< 6s)");

                FieldInfo unlockedField = typeof(KaliPlayerController).GetField("stuckUnlocked", BindingFlags.Instance | BindingFlags.NonPublic);
                FieldInfo timerField = typeof(KaliPlayerController).GetField("stuckTimer", BindingFlags.Instance | BindingFlags.NonPublic);
                if (unlockedField == null || timerField == null) throw new System.InvalidOperationException("Missing stuck fields on KaliPlayerController");
                timerField.SetValue(player, KaliPlayerController.StuckSecondsToUnlock);
                unlockedField.SetValue(player, true);

                Vector3 beforeUnstuck = playerGo.transform.position;
                Assert(player.TryUnstuck(), "TryUnstuck returns true once unlocked");
                Assert(Vector3.Distance(beforeUnstuck, playerGo.transform.position) > 1f, "TryUnstuck moves stranded boat player into channel");
                Assert(!player.IsStuckUnlocked && player.StuckSeconds == 0f, "TryUnstuck resets IsStuckUnlocked back to false");

                // Excavator hitbox passability rules.
                foreach (string passableName in new[] { "LampuJalan_01", "JalanSetapak_01", "LandasanEkskavator", "PagarKampung", "Pohon_Test", "NPC_Villager" })
                {
                    GameObject go = ctx.Track(new GameObject(passableName));
                    BoxCollider col = go.AddComponent<BoxCollider>();
                    Assert(KaliPlayerController.IsExcavatorPassable(col),
                        $"IsExcavatorPassable returns true for passable prop/ground {passableName}");
                }
                foreach (string solidName in new[] { "Rumah_A", "Bank Sampah Berkah", "Pintu Air Siaga 1", "Jembatan_Daun_Barat" })
                {
                    GameObject go = ctx.Track(new GameObject(solidName));
                    BoxCollider col = go.AddComponent<BoxCollider>();
                    Assert(!KaliPlayerController.IsExcavatorPassable(col),
                        $"IsExcavatorPassable returns false for solid blocker {solidName}");
                }
            }

            // KaliRiverBanks asymmetric bank sync for boat navigation.
            try
            {
                int n = KaliRiverBanks.SliceCount;
                float[] left = new float[n];
                float[] right = new float[n];
                for (int i = 0; i < n; i++)
                {
                    left[i] = -14f;
                    right[i] = 4f;
                }
                KaliRiverBanks.SetEdgesForTest(left, right, applyInset: false);

                KaliPlayerController.RiverNavEdges(0f, out float minX, out float maxX);
                AssertApprox(-13.6f, minX, 0.05f, "RiverNavEdges uses custom left bank + 0.4m");
                AssertApprox(3.6f, maxX, 0.05f, "RiverNavEdges uses custom right bank - 0.4m");

                Assert(KaliPlayerController.IsPointInBoatChannel(new Vector3(-12f, 0f, 0f)), "Asymmetric left channel point is inside boat channel");
                Assert(!KaliPlayerController.IsPointInBoatChannel(new Vector3(5.5f, 0f, 0f)), "Point outside custom right bank is outside boat channel");

                Vector3 clampedRight = KaliPlayerController.ChannelPointNear(new Vector3(10f, 1f, 0f));
                Assert(clampedRight.x <= 3.65f && clampedRight.x >= 3.55f, $"ChannelPointNear clamps to custom right bank (got {clampedRight.x:F2})");
                Vector3 keptLeft = KaliPlayerController.ChannelPointNear(new Vector3(-12f, 1f, 0f));
                AssertApprox(-12f, keptLeft.x, 0.05f, "ChannelPointNear preserves point inside custom asymmetric left bank");
            }
            finally
            {
                KaliRiverBanks.ClearTestOverride();
            }
        }
    }
}
