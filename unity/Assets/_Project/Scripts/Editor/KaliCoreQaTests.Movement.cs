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
        }
    }
}
