#if UNITY_EDITOR
using UnityEngine;
using KaliRiverSweeper.Core;
using KaliRiverSweeper.Player;

namespace KaliRiverSweeper.Editor
{
    public static partial class KaliCoreQaTests
    {
        // Read-only: inspects the baked Main.unity objects and the pure head-look math. Changes nothing.
        private static void VerifyToolSwingAndHeadLook()
        {
            KaliPlayerController player = UnityEngine.Object.FindObjectOfType<KaliPlayerController>(true);
            Assert(player != null, "Baked scene has a KaliPlayerController");
            Camera cam = player != null ? player.GetComponentInChildren<Camera>(true) : null;
            Assert(cam != null && player.toolSocket != null && player.toolSocket.IsChildOf(cam.transform),
                "Baked player toolSocket sits under the player camera");
            Animator armsAnimator = player != null && player.toolSocket != null ? player.toolSocket.GetComponentInParent<Animator>() : null;
            Assert(armsAnimator != null && player.toolSocket.name == "ToolHolder",
                "Baked toolSocket is ToolHolder under the JC arms rig Animator");
            if (armsAnimator != null)
            {
                Assert(armsAnimator.GetComponentsInChildren<Collider>(true).Length == 0, "JC arms rig carries no colliders");
            }

            int villagers = 0;
            foreach (KaliNpcInteractable npc in UnityEngine.Object.FindObjectsOfType<KaliNpcInteractable>(true))
            {
                KaliAmbientNpc ambient = npc.GetComponent<KaliAmbientNpc>();
                if (ambient != null && ambient.subBehavior == AmbientNpcSubBehavior.KidJettyJumper) continue;
                KaliHeadLook look = npc.GetComponent<KaliHeadLook>();
                Assert(look != null && look.Neck != null && look.Head != null, $"Villager {npc.name} carries KaliHeadLook with Neck and Head");
                villagers++;
            }
            Assert(villagers >= 5, $"Baked scene has at least the 5 named villagers with head look (got {villagers})");

            Vector2 right = KaliHeadLook.ClampedYawPitch(new Vector3(1f, 0f, 0f));
            AssertApprox(KaliHeadLook.YawLimitDeg, right.x, 0.01f, "Head look yaw clamps at +70 for a hard right target");
            Vector2 left = KaliHeadLook.ClampedYawPitch(new Vector3(-1f, 0f, 0f));
            AssertApprox(-KaliHeadLook.YawLimitDeg, left.x, 0.01f, "Head look yaw clamps at -70 for a hard left target");
            Vector2 down = KaliHeadLook.ClampedYawPitch(new Vector3(0f, -1f, 0.0001f));
            AssertApprox(KaliHeadLook.PitchMaxDeg, down.y, 0.01f, "Head look pitch clamps at +40 (look down)");
            Vector2 up = KaliHeadLook.ClampedYawPitch(new Vector3(0f, 1f, 0.0001f));
            AssertApprox(KaliHeadLook.PitchMinDeg, up.y, 0.01f, "Head look pitch clamps at -30 (look up)");
            Vector2 front = KaliHeadLook.ClampedYawPitch(new Vector3(0.5f, 0f, 1f));
            AssertApprox(26.565f, front.x, 0.01f, "Head look yaw is unclamped inside the limit");
            AssertApprox(0f, front.y, 0.01f, "Head look pitch is zero for a level target");

            // Left-hand hide: short tools (spoon 1, gayung 2) do not reach the left fist; poles (6, 10, 12) do.
            foreach (int idx in new[] { 1, 2 })
            {
                bool? r = ReachesShaftFromPrefab(ToolCatalog.GetTool(idx).PrefabName);
                Assert(r == false, $"Tool {idx} does not reach the left fist, so its left hand is hidden (got {r})");
            }
            foreach (int idx in new[] { 6, 10, 12 })
            {
                bool? r = ReachesShaftFromPrefab(ToolCatalog.GetTool(idx).PrefabName);
                Assert(r == true, $"Tool {idx} reaches the left fist (got {r})");
            }
        }

        private static bool? ReachesShaftFromPrefab(string prefabName)
        {
            GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Props/Tools/Prefabs/" + prefabName + ".prefab");
            if (prefab == null) return null;
            GameObject instance = UnityEngine.Object.Instantiate(prefab);
            bool reach = KaliPlayerController.ReachesShaft(instance.transform);
            UnityEngine.Object.DestroyImmediate(instance);
            return reach;
        }
    }
}
#endif
