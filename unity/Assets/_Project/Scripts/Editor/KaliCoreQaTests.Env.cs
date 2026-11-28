#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

namespace KaliRiverSweeper.Editor
{
    public static partial class KaliCoreQaTests
    {
        // Wesley scenery swap: baked trees, backdrop hills and jetties come from Environment/Prefabs; backdrop has no colliders.
        private static void VerifyWesleyScenery()
        {
            string[] treePrefabs =
            {
                "Assets/_Project/Environment/Prefabs/PF_Env_PohonKelapa.prefab",
                "Assets/_Project/Environment/Prefabs/PF_Env_PohonPisang.prefab",
                "Assets/_Project/Environment/Prefabs/PF_Env_PohonKetapang.prefab"
            };
            Physics.SyncTransforms();
            Transform[] all = UnityEngine.Object.FindObjectsOfType<Transform>(true);

            int trees = 0;
            foreach (Transform t in all)
            {
                if (!t.name.StartsWith("Kampung_RearTree_", StringComparison.Ordinal) &&
                    !t.name.StartsWith("Backdrop_Tree_", StringComparison.Ordinal)) continue;
                trees++;
                GameObject source = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject);
                string path = source != null ? AssetDatabase.GetAssetPath(source) : string.Empty;
                Assert(Array.IndexOf(treePrefabs, path) >= 0, $"{t.name} is a Wesley tree prefab (got '{path}')");
            }
            Assert(trees > 0, "Baked scene has trees to check");

            int hillCount = 0;
            foreach (Transform t in all)
            {
                if (t.name != "Backdrop_RollingHills") continue;
                hillCount++;
                GameObject source = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject);
                string path = source != null ? AssetDatabase.GetAssetPath(source) : string.Empty;
                Assert(path == "Assets/_Project/Environment/Prefabs/PF_Env_BackdropHills.prefab", $"Backdrop_RollingHills is the Wesley hills prefab (got '{path}')");
            }
            Assert(hillCount == 1, $"Baked scene has one Backdrop_RollingHills (got {hillCount})");

            foreach (Transform t in all)
            {
                if (t.name != "Backdrop_RollingHills" && t.name != "Backdrop_Silhouettes") continue;
                Collider[] cols = t.GetComponentsInChildren<Collider>(true);
                Assert(cols.Length == 0, $"{t.name} adds no colliders (got {cols.Length})");
            }

            int jetties = 0;
            foreach (Transform t in all)
            {
                if (!t.name.StartsWith("Kampung_Jetty_", StringComparison.Ordinal)) continue;
                jetties++;
                bool deck = false;
                foreach (BoxCollider box in t.GetComponentsInChildren<BoxCollider>(true))
                {
                    if (box.isTrigger || !box.enabled) continue;
                    // Jetty root sits at Y 0; deck top = 1.40 + 0.125 = 1.525 m, as in the procedural deck.
                    if (Mathf.Abs(box.bounds.max.y - 1.525f) <= 0.02f) deck = true;
                }
                Assert(deck, $"{t.name} has a walkable deck collider with its top at Y 1.525");
            }
            Assert(jetties > 0, "Baked scene has jetties to check");
        }
    }
}
#endif
