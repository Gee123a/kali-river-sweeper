using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using KaliRiverSweeper.Core;

namespace KaliRiverSweeper.Editor
{
    // Called by MapJsonImporter after the map is built. Creates (or reuses) one "Quest_Manager" child under root,
    // instantiates the "!" marker prefab and stores the giver NPC transforms on the manager so they survive scene save.
    public static class KaliQuestSetup
    {
        public const string ManagerName = "Quest_Manager";
        private const string MarkerName = "QuestMarker";
        private const string MarkerPrefabPath = "Assets/_Project/Props/Equipment/Prefabs/PF_Prop_QuestMarker.prefab";

        public static void Setup(Transform root)
        {
            if (root == null) return;

            Transform holder = root.Find(ManagerName);
            if (holder == null)
            {
                holder = new GameObject(ManagerName).transform;
                holder.SetParent(root, false);
            }
            KaliQuestManager manager = holder.GetComponent<KaliQuestManager>();
            if (manager == null) manager = holder.gameObject.AddComponent<KaliQuestManager>();

            Transform markerTf = holder.Find(MarkerName);
            if (markerTf == null)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MarkerPrefabPath);
                if (prefab == null)
                {
                    Debug.LogWarning($"[KALI] Quest marker prefab missing: {MarkerPrefabPath}");
                }
                else
                {
                    markerTf = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, holder)).transform;
                    markerTf.name = MarkerName;
                    markerTf.gameObject.SetActive(false);
                }
            }

            if (markerTf != null) markerTf.localScale = Vector3.one * 2f; // readable from across the river

            var groups = new List<string>();
            foreach (KaliQuestDef def in KaliQuestCatalog.All)
            {
                if (!groups.Contains(def.GiverGroup)) groups.Add(def.GiverGroup);
            }

            KaliAmbientNpc[] npcs = root.GetComponentsInChildren<KaliAmbientNpc>(true);
            var anchors = new Transform[groups.Count];
            for (int g = 0; g < groups.Count; g++)
            {
                for (int n = 0; n < npcs.Length; n++)
                {
                    if (npcs[n].groupId == groups[g])
                    {
                        anchors[g] = npcs[n].transform;
                        break;
                    }
                }
            }

            manager.Configure(groups.ToArray(), anchors, markerTf != null ? markerTf.gameObject : null);
        }
    }
}
