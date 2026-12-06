#if UNITY_EDITOR
using UnityEngine;
using KaliRiverSweeper.Core;

namespace KaliRiverSweeper.Editor
{
    public static partial class KaliCoreQaTests
    {
        // Baked Main.unity (edit mode): talking chatters stand on the ground; Bu Siti's washers rest on Washer_Spot_1/2.
        private static void VerifyVillagerFeet()
        {
            Physics.SyncTransforms();
            KaliAmbientNpc[] npcs = UnityEngine.Object.FindObjectsOfType<KaliAmbientNpc>(true);

            foreach (KaliAmbientNpc npc in npcs)
            {
                Animator animator = npc.GetComponent<Animator>();
                Assert(animator == null || animator.avatar == null || !animator.avatar.isHuman,
                    $"{npc.name} has no humanoid avatar (the villager clips are plain bone animations)");
            }

            foreach (string talker in new[] { "Pak RT Agus", "Mbok Nah" })
            {
                KaliAmbientNpc npc = FindNamedNpc(npcs, talker);
                Assert(npc != null, $"Baked scene has talking chatter '{talker}'");
                AssertStandsOnGround(npc, talker);
            }

            var taken = new System.Collections.Generic.HashSet<KaliAmbientNpc>();
            foreach (string spotName in new[] { "Washer_Spot_1", "Washer_Spot_2" })
            {
                Transform spot = FindSceneTransform(spotName);
                Assert(spot != null, $"Baked scene has {spotName} on PF_Env_TanggaCuci");
                float nearest = float.MaxValue;
                KaliAmbientNpc washer = null;
                foreach (KaliAmbientNpc npc in npcs)
                {
                    if (npc.groupId != "npc_washer_west_mid" || taken.Contains(npc)) continue;
                    Vector3 offset = npc.transform.position - spot.position;
                    offset.y = 0f;
                    float distance = offset.magnitude;
                    if (distance < nearest) { nearest = distance; washer = npc; }
                }
                Assert(nearest <= 0.2f, $"Its own Bu Siti washer stands within 0.2 m of {spotName} (nearest {nearest:F3} m)");
                taken.Add(washer);
                AssertStandsOnGround(washer, "Washer on " + spotName);
            }
        }

        private static KaliAmbientNpc FindNamedNpc(KaliAmbientNpc[] npcs, string npcName)
        {
            foreach (KaliAmbientNpc npc in npcs)
            {
                KaliNpcInteractable talk = npc.GetComponent<KaliNpcInteractable>();
                if (talk != null && talk.npcName == npcName) return npc;
            }
            return null;
        }

        private static Transform FindSceneTransform(string name)
        {
            foreach (Transform t in UnityEngine.Object.FindObjectsOfType<Transform>(true))
            {
                if (t.name == name) return t;
            }
            return null;
        }

        private static void AssertStandsOnGround(KaliAmbientNpc npc, string label)
        {
            var scratch = new Mesh();
            float gap = KaliAmbientNpc.LowestSkinGap(npc.GetComponentsInChildren<SkinnedMeshRenderer>(), scratch);
            UnityEngine.Object.DestroyImmediate(scratch);
            Assert(Mathf.Abs(gap) <= 0.06f, $"{label} rests on the ground (body {gap:F3} m above it, want within 0.06)");
        }
    }
}
#endif
