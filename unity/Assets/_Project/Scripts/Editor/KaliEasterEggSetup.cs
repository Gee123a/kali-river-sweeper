using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using KaliRiverSweeper.Core;

namespace KaliRiverSweeper.Editor
{
    // Called by MapJsonImporter after the map is built. Places the 3 easter-egg prefabs on bank ground at the
    // downstream foot of Gunung Sampah (map-space x/y from kali-river-map.json, converted by RiverMath).
    public static class KaliEasterEggSetup
    {
        public const string GroupName = "EasterEggs";
        private const string PrefabFolder = "Assets/_Project/Props/Equipment/Prefabs/";
        private const float BankTopY = 1.40f; // MapJsonImporter.BankTopY

        // Spots checked against river (IsInRiver false), mountain footprints (>= 2.7 m), trees/buildings and kampung rows.
        // Two on the west bank, one on the east bank.
        // mark = Wesley's EasterEggSpot_N (R4-W1); the map position is the fallback without his landmarks.
        private static readonly (string tool, int toolIndex, int mark, float mapX, float mapY)[] Spots =
        {
            ("EmberCat5L", 5, 3, 300f, 262f),          // nearest to the kampung
            ("BlokMagnet50kg", 16, 1, 190f, 300f),     // the remote west corner for the strongest find
            ("PenebasGergajiGanda", 19, 2, 800f, 262f) // east bank
        };

        public static void Setup(Transform root)
        {
            Transform old = root.Find(GroupName);
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);

            GameObject group = new GameObject(GroupName);
            group.transform.SetParent(root, false);

            var eggs = new List<KaliEasterEgg>();
            foreach (var spot in Spots)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFolder + "PF_EasterEgg_" + spot.tool + ".prefab");
                if (prefab == null)
                {
                    Debug.LogWarning("[KALI] Easter egg prefab missing: " + spot.tool + " (build props first).");
                    continue;
                }

                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group.transform);
                Transform mark = null;
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == "EasterEggSpot_" + spot.mark) { mark = t; break; }
                instance.transform.position = mark != null ? mark.position : RiverMath.ToWorld3D(spot.mapX, spot.mapY, BankTopY);

                KaliEasterEgg egg = instance.GetComponent<KaliEasterEgg>();
                if (egg == null) egg = instance.AddComponent<KaliEasterEgg>();
                egg.toolIndex = spot.toolIndex;
                eggs.Add(egg);
            }

            KaliEasterEggKeeper keeper = group.AddComponent<KaliEasterEggKeeper>();
            keeper.eggs = eggs.ToArray();
        }
    }
}
