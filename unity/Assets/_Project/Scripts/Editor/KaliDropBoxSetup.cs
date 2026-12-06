using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using KaliRiverSweeper.Core;
using KaliRiverSweeper.Player;

namespace KaliRiverSweeper.Editor
{
    /// <summary>
    /// Playtest 2026-11-29: scatters small three-bin drop sites along both banks and registers every "Kotak ..."
    /// service point with one KaliDropBoxManager. Idempotent, so it also runs on an already baked scene.
    /// </summary>
    public static class KaliDropBoxSetup
    {
        public const string ManagerName = "DropBox_Manager";
        private const float BankTopY = 1.40f;
        private const float BinSpacing = 2.2f;
        private const string BinPrefabPath = "Assets/_Project/Props/Equipment/Prefabs/PF_Prop_TongSampahKampung.prefab";
        private const string CollectorPath = "Assets/_Project/Rigging/SK_VillagerNPC.fbx";
        private const string CarryPath = "Assets/_Project/Rigging/SM_Villager_Bin.fbx";

        // Probed against the baked scene for free bank-top ground: stand x, bin x, centre z.
        // Map balance 2026-11-30: only the north-east trio is left (8 drop points with Wesley's kiosks),
        // so most deliveries walk to a station.
        public static readonly (string site, float pointX, float binX, float z)[] Sites =
        {
            ("Utara Timur", 11.08f, 13.28f, 68.5f)
        };

        private static readonly (string token, string label, Color color)[] Classes =
        {
            ("Bank Sampah", "NORMAL", new Color(0.08f, 0.42f, 0.22f)),
            ("Pos Medis", "MEDIS", new Color(0.12f, 0.35f, 0.7f)),
            ("Karantina Biohazard", "BIOHAZARD", new Color(0.45f, 0.15f, 0.55f))
        };

        public static void Setup(Transform root)
        {
            if (root == null) return;
            Transform holder = root.Find(ManagerName);
            if (holder == null)
            {
                holder = new GameObject(ManagerName).transform;
                holder.SetParent(root, false);
            }
            KaliDropBoxManager manager = holder.GetComponent<KaliDropBoxManager>();
            if (manager == null) manager = holder.gameObject.AddComponent<KaliDropBoxManager>();

            GameObject binPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BinPrefabPath);
            foreach (var site in Sites)
            {
                for (int c = 0; c < Classes.Length; c++)
                {
                    string name = $"Kotak {Classes[c].token} {site.site}";
                    // Read left to right by a player facing the bins from the river side: Normal, Medis, Biohazard
                    // (facing +X, left is +Z). Playtest 30 Nov: it was the other way round.
                    if (holder.Find(name) == null) BuildBox(holder, binPrefab, name, c, site.pointX, site.binX, site.z + (1 - c) * BinSpacing);
                }
            }

            var boxes = new List<KaliDropBoxManager.Box>();
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("Kotak ") || !t.name.EndsWith(KaliPlayerController.ServicePointSuffix)) continue;
                Transform bin = t.parent;
                int c = System.Array.FindIndex(Classes, k => bin.name.Contains(k.token));
                if (c < 0) continue;
                boxes.Add(new KaliDropBoxManager.Box { hubName = bin.name, station = (DiscardStationType)StationOf(c), bin = bin, point = t });
            }

            AnimationClip walk = AssetDatabase.LoadAllAssetsAtPath(CollectorPath).OfType<AnimationClip>().FirstOrDefault(a => a.name == "CarryBin");
            Transform boom = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.Contains("Trash Boom"));
            manager.Configure(boxes, AssetDatabase.LoadAssetAtPath<GameObject>(CollectorPath), walk,
                AssetDatabase.LoadAssetAtPath<GameObject>(CarryPath), boom);
        }

        private static DiscardStationType StationOf(int c) =>
            c == 0 ? DiscardStationType.BankSampah : c == 1 ? DiscardStationType.PosMedisB3 : DiscardStationType.KarantinaBiohazard;

        private static void BuildBox(Transform parent, GameObject binPrefab, string name, int c, float pointX, float binX, float z)
        {
            Transform box = new GameObject(name).transform;
            box.SetParent(parent, false);
            box.position = new Vector3(binX, BankTopY, z);
            float toRiver = Mathf.Sign(pointX - binX);

            if (binPrefab != null)
            {
                var bin = (GameObject)PrefabUtility.InstantiatePrefab(binPrefab, box);
                bin.transform.localPosition = Vector3.zero;
                bin.transform.localScale = Vector3.one * 1.5f;
            }

            // Coloured board with the class name behind the bin, facing the river.
            GameObject board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.name = "Papan";
            Object.DestroyImmediate(board.GetComponent<Collider>());
            board.transform.SetParent(box, false);
            board.transform.localPosition = new Vector3(-toRiver * 0.45f, 1.85f, 0f);
            board.transform.localScale = new Vector3(0.08f, 0.55f, 1.7f);
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "M_DropBoard_" + c };
            mat.color = Classes[c].color;
            board.GetComponent<MeshRenderer>().sharedMaterial = mat;

            var label = new GameObject("TMP_Label").AddComponent<TMPro.TextMeshPro>();
            label.transform.SetParent(box, false);
            label.transform.localPosition = new Vector3(-toRiver * 0.39f, 1.85f, 0f);
            label.transform.localRotation = Quaternion.Euler(0f, -toRiver * 90f, 0f);
            label.rectTransform.sizeDelta = new Vector2(1.6f, 0.5f);
            label.alignment = TMPro.TextAlignmentOptions.Center;
            label.enableAutoSizing = true;
            label.fontSizeMin = 1f;
            label.fontSizeMax = 4f;
            label.color = Color.white;
            // Wesley 6 Dec: the true price, 70% of the station rate, paid when the petugas collects.
            int titipPay = Mathf.RoundToInt(KaliStorage.PayPerBundle((WasteClass)c) * RiverGameManager.DropBoxPayShare);
            label.text = $"KOTAK TITIP {Classes[c].label}\n<size=55%>Rp {titipPay} / ikat \u00b7 dibayar saat diangkut</size>";

            GameObject sp = new GameObject(name + KaliPlayerController.ServicePointSuffix);
            sp.transform.SetParent(box, false);
            sp.transform.position = new Vector3(pointX, BankTopY, z);
            SphereCollider sphere = sp.AddComponent<SphereCollider>();
            sphere.isTrigger = true;
            sphere.radius = 2f;
        }
    }
}
