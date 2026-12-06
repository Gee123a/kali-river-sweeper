using UnityEditor;
using UnityEngine;

namespace KaliRiverSweeper.EnvEditor
{
    /// <summary>
    /// Wesley (Environment, playtest 30 Nov "aset jangan bisa ditembus"): KALI > Environment > Make Kampung Solid.
    /// Only grass, alang-alang and bushes may be walked through. Houses, trees, signposts and lamps are solid.
    /// Added here: one Rumah_Kolong box under each rumah panggung (stilt footprint, ground up to the floor), and a
    /// Panah_Collider on each arrow board of the wayfinding posts, reaching down to the ground, and a box on
    /// the plain blue water drums of Rumah Biasa B and the Warung Madura, the Pos Medis bollards and the display
    /// trash at Pos Medis and Bank Sampah.
    /// Safe to run again: it replaces its own boxes. EnvHouseBuilder calls it after rebuilding the variants.
    /// </summary>
    public static class EnvSolidColliders
    {
        private const string Prefabs = "Assets/_Project/Environment/Prefabs/";
        // Arrow boards on the wayfinding posts (Pos Medis, Karantina, Bank Sampah): the post alone was solid.
        private static readonly string[] ArrowBoards =
        {
            "PF_Env_PanahMedis", "PF_Env_PanahKarantina", "PF_Env_PanahBankSampah",
        };

        // Boards hang 1.4 to 2.3 m up the post, at eye height: the box reaches down to the ground (2.1 m covers
        // the highest board), so the player cannot slip under a board and have the camera cut it.
        public const float PanahDrop = 2.1f;

        // PF_Env_PosRonda (landmark.py pos_ronda, remodelled 30 Nov): raised floor, plank walls, posts, the
        // kentongan (boxed to the ground so the camera cannot clip it) and the RT notice board.
        public static readonly (string name, Vector3 centre, Vector3 size)[] PosRondaBoxes =
        {
            ("PosRonda_BaleBale", new Vector3(0f, 0.25f, 0f), new Vector3(2.2f, 0.5f, 2.6f)),
            ("PosRonda_DindingBelakang", new Vector3(-1.07f, 0.675f, 0f), new Vector3(0.12f, 1.35f, 2.6f)),
            ("PosRonda_DindingKiri", new Vector3(0f, 0.675f, -1.27f), new Vector3(2.2f, 1.35f, 0.12f)),
            ("PosRonda_DindingKanan", new Vector3(0f, 0.675f, 1.27f), new Vector3(2.2f, 1.35f, 0.12f)),
            ("PosRonda_TiangDepanKiri", new Vector3(1.1f, 1.15f, -1.3f), new Vector3(0.16f, 2.7f, 0.16f)),
            ("PosRonda_TiangDepanKanan", new Vector3(1.1f, 1.15f, 1.3f), new Vector3(0.16f, 2.7f, 0.16f)),
            ("PosRonda_Kentongan", new Vector3(1.1f, 1.02f, 1.85f), new Vector3(0.22f, 2.05f, 0.22f)),
            ("PosRonda_PapanPengumuman", new Vector3(0.28f, 1.0f, 3.15f), new Vector3(0.2f, 2.1f, 1.7f)),
        };

        // Loose props inside building meshes that had no box (the plain blue water drums, playtest 30 Nov).
        private static readonly (string prefab, string name, Vector3 centre, Vector3 size)[] PropBoxes =
        {
            ("PF_Env_RumahBiasa_B", "Rumah_Drum", new Vector3(3.1f, 0.2f, 3.05f), new Vector3(0.6f, 1.4f, 0.6f)),   // = rumah_varian.json
            ("PF_Env_WarungMadura", "Warung_Drum", new Vector3(-2.9f, 0.6f, -2.0f), new Vector3(0.64f, 0.8f, 0.64f)), // warung_madura.py back drum
            ("PF_Env_KarantinaBiohazard", "Karantina_Tugu", new Vector3(-1.5f, 3.3f, -6.4f), new Vector3(0.3f, 7.0f, 2.9f)), // karantina_biohazard.py pylon (TURN_180 off, 6 Dec)
            ("PF_Env_KarantinaBiohazard", "Karantina_ShowerKiri", new Vector3(4.3f, 1.4f, -1.3f), new Vector3(0.14f, 2.4f, 0.14f)),   // decon arch posts
            ("PF_Env_KarantinaBiohazard", "Karantina_ShowerKanan", new Vector3(4.3f, 1.4f, 1.3f), new Vector3(0.14f, 2.4f, 0.14f)),
            ("PF_Env_WarungMadura", "Warung_Kursi", new Vector3(2.7f, 0.41f, -0.8f), new Vector3(0.3f, 0.42f, 0.9f)),     // two red stools
            ("PF_Env_WarungMadura", "Warung_Krat", new Vector3(2.5f, 0.55f, 0.975f), new Vector3(0.5f, 0.7f, 0.45f)),    // bottle crate, tall enough not to step on
            ("PF_Env_RumahPanggung", "Rumah_JemuranTeras", new Vector3(2.25f, 3.0f, -2.5f), new Vector3(1.9f, 0.6f, 0.24f)), // rumah_panggung.py veranda laundry
            ("PF_Env_PosMedisB3", "Pos Medis_Bollard", new Vector3(2.05f, 0.65f, -3.7f), new Vector3(0.26f, 0.9f, 0.26f)), // pos_medis_b3.py bollards
            ("PF_Env_PosMedisB3", "Pos Medis_Bollard2", new Vector3(2.05f, 0.65f, 0.3f), new Vector3(0.26f, 0.9f, 0.26f)),
        };

        // Stations whose display trash (bags, syringe boxes, jerrycans, sacks) sits loose on the floor.
        private static readonly string[] TrashDisplays = { "PF_Env_PosMedisB3", "PF_Env_BankSampah" };

        private static readonly string[] StiltHouses =
        {
            "PF_Env_RumahPanggung", "PF_Env_RumahPanggung_B", "PF_Env_RumahPanggung_C",
        };

        [MenuItem("KALI/Environment/Make Kampung Solid")]
        public static void Run()
        {
            int n = 0;
            foreach (string name in StiltHouses)
            {
                if (AddKolong(Prefabs + name + ".prefab")) n++;
            }
            int boards = 0;
            foreach (string name in ArrowBoards)
            {
                string path = Prefabs + name + ".prefab";
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) continue;
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    if (FitBox(root, "Panah_Collider", PanahDrop))
                    {
                        PrefabUtility.SaveAsPrefabAsset(root, path);
                        boards++;
                    }
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
            int props = 0;
            var all = new System.Collections.Generic.List<(string prefab, string name, Vector3 centre, Vector3 size)>(PropBoxes);
            foreach (var r in PosRondaBoxes) all.Add(("PF_Env_PosRonda", r.name, r.centre, r.size));
            foreach (var p in all)
            {
                string path = Prefabs + p.prefab + ".prefab";
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) continue;
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    Transform old = root.transform.Find(p.name);
                    if (old != null && old.TryGetComponent(out BoxCollider was) && was.center == p.centre && was.size == p.size) continue;
                    if (old != null) Object.DestroyImmediate(old.gameObject);
                    var go = new GameObject(p.name);
                    go.transform.SetParent(root.transform, false);
                    var box = go.AddComponent<BoxCollider>();
                    box.center = p.centre;
                    box.size = p.size;
                    go.isStatic = true;
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    props++;
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
            foreach (string name in TrashDisplays)
            {
                string path = Prefabs + name + ".prefab";
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) continue;
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    bool changed = false;
                    foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
                    {
                        if (mf.sharedMesh == null || !mf.sharedMesh.name.Contains("Trash")) continue;
                        changed |= FitBoxAround(root, mf, "Solid_" + mf.name);
                    }
                    if (changed) { PrefabUtility.SaveAsPrefabAsset(root, path); props++; }
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[EnvSolidColliders] Rumah_Kolong added to {n} stilt houses, {boards} arrow boards and {props} drums made solid.");
        }

        /// <summary>Box under the floor over every stilt (Rumah_Tiang whose top is at or below the floor).</summary>
        public static bool AddKolong(string path)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) return false;
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                Transform old = root.transform.Find("Rumah_Kolong");

                // Floor: the lowest Rumah_Lantai box (stilt houses have one deck at stilt height).
                float floorBottom = float.MaxValue;
                foreach (BoxCollider b in root.GetComponentsInChildren<BoxCollider>(true))
                {
                    if (!b.name.StartsWith("Rumah_Lantai")) continue;
                    Bounds w = LocalBounds(root.transform, b);
                    floorBottom = Mathf.Min(floorBottom, w.min.y);
                }
                if (floorBottom == float.MaxValue) return false;

                bool any = false;
                var under = new Bounds();
                foreach (BoxCollider b in root.GetComponentsInChildren<BoxCollider>(true))
                {
                    if (!b.name.StartsWith("Rumah_Tiang")) continue;
                    Bounds w = LocalBounds(root.transform, b);
                    if (w.max.y > floorBottom + 0.1f) continue;   // veranda posts above the floor
                    if (!any) { under = w; any = true; }
                    else under.Encapsulate(w);
                }
                if (!any) return false;

                float top = floorBottom - 0.02f;
                var center = new Vector3(under.center.x, (under.min.y + top) * 0.5f, under.center.z);
                var size = new Vector3(under.size.x, top - under.min.y, under.size.z);
                // Same box already there: leave the prefab untouched (no new file IDs in git).
                if (old != null && old.TryGetComponent(out BoxCollider was) && was.center == center && was.size == size) return true;
                if (old != null) Object.DestroyImmediate(old.gameObject);

                var go = new GameObject("Rumah_Kolong");
                go.transform.SetParent(root.transform, false);
                var box = go.AddComponent<BoxCollider>();
                box.center = center;
                box.size = size;
                go.isStatic = true;
                PrefabUtility.SaveAsPrefabAsset(root, path);
                return true;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // Jembatan Utama (jembatan.py, bridge-local metres): deck top 3.8, ramps from |x| 14.375 down to the 1.4 m bank
        // at |x| 22.875, deck 3.8 m wide. Under the deck over the bank there is 1.9-2.2 m, enough for the 1.8 m player to
        // walk under the bridge (Wesley 6 Dec: keep that open). Under the ramps the gap shrinks to nothing and the player
        // got wedged there running and jumping (Niki), so 1 m steps fill the ramps from where the gap drops under 2 m.
        // Each step's top sits under the ramp at its lower end, leaving at most ~0.3 m, too small for the 0.4 m capsule.
        private const float BridgeHalfSpan = 14.375f, BridgeRampLen = 8.5f, BridgeDeckTop = 3.8f, BridgeBankY = 1.4f;
        private const float BridgeHalfW = 2.1f, BridgeStepFrom = 14.9f, BridgeUnderRamp = 0.55f;
        private const float BridgeGapuraFrom = 13.75f, BridgeGapuraTop = 3.15f;  // gapura foundation (posts + footings), up to the sill beam
        // Deck truss (Wesley 6 Dec): a triangle web under each stringer line from the river pier to the bank edge.
        // One solid wall per truss so nobody gets caught between the diagonals.
        private const float BridgePierX = 7.2f, BridgeTrussEndX = 10.6f, BridgeStringerZ = 1.55f, BridgeStringerBottom = 3.36f;

        /// <summary>Adds (or refreshes) the Jembatan_Kolong steps under both ramps of the bridge instance.</summary>
        public static void AddBridgeKolong(Transform bridge)
        {
            if (bridge == null) return;
            for (int i = bridge.childCount - 1; i >= 0; i--)
                if (bridge.GetChild(i).name.StartsWith("Jembatan_Kolong")) Object.DestroyImmediate(bridge.GetChild(i).gameObject);

            float slope = (BridgeDeckTop - BridgeBankY) / BridgeRampLen;
            float foot = BridgeHalfSpan + BridgeRampLen;
            const float bottom = BridgeBankY - 1f;                         // sunk 1 m into the bank
            foreach (int s in new[] { -1, 1 })
            {
                string side = s < 0 ? "Barat" : "Timur";
                // Gapura foundation: the tall gate posts now stand on footings; one block covers posts, footings and sill.
                SetBox(bridge, $"Jembatan_Kolong_{side}_Gapura", new Vector3(s * (BridgeGapuraFrom + BridgeStepFrom) * 0.5f, (BridgeGapuraTop + bottom) * 0.5f, 0f),
                    Quaternion.identity, new Vector3(BridgeStepFrom - BridgeGapuraFrom, BridgeGapuraTop - bottom, BridgeHalfW * 2f + 1.4f));
                const float trussBottom = -2.5f;                           // below the riverbed
                foreach (int zs in new[] { -1, 1 })
                    SetBox(bridge, $"Jembatan_Kolong_{side}_Rangka_{(zs < 0 ? "Kiri" : "Kanan")}",
                        new Vector3(s * (BridgePierX + BridgeTrussEndX) * 0.5f, (BridgeStringerBottom + trussBottom) * 0.5f, zs * BridgeStringerZ),
                        Quaternion.identity, new Vector3(BridgeTrussEndX - BridgePierX, BridgeStringerBottom - trussBottom, 0.4f));
                int n = 0;
                for (float x0 = BridgeStepFrom; x0 < foot - 0.01f; x0 += 1f, n++)
                {
                    float x1 = Mathf.Min(x0 + 1f, foot);
                    float top = BridgeDeckTop - slope * (x1 - BridgeHalfSpan) - BridgeUnderRamp;
                    SetBox(bridge, $"Jembatan_Kolong_{side}_{n}", new Vector3(s * (x0 + x1) * 0.5f, (top + bottom) * 0.5f, 0f),
                        Quaternion.identity, new Vector3(x1 - x0, top - bottom, BridgeHalfW * 2f));
                }
            }
        }

        private static void SetBox(Transform parent, string name, Vector3 localPos, Quaternion localRot, Vector3 size)
        {
            Transform t = parent.Find(name);
            if (t == null)
            {
                t = new GameObject(name).transform;
                t.SetParent(parent, false);
                t.gameObject.isStatic = true;
            }
            t.localPosition = localPos;
            t.localRotation = localRot;
            t.localScale = Vector3.one;
            BoxCollider box = t.GetComponent<BoxCollider>();
            if (box == null) box = t.gameObject.AddComponent<BoxCollider>();
            box.center = Vector3.zero;
            box.size = size;
        }

        /// <summary>One box around all meshes under root (in root space), replacing an earlier box of the same name.</summary>
        public static bool FitBox(GameObject root, string name, float extendDown = 0f)
        {
            Transform old = root.transform.Find(name);
            bool any = false;
            var b = new Bounds();
            foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                Bounds m = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = m.center + Vector3.Scale(m.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 p = root.transform.InverseTransformPoint(mf.transform.TransformPoint(corner));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                    else b.Encapsulate(p);
                }
            }
            if (!any) return false;
            if (extendDown > 0f) b.Encapsulate(b.min - Vector3.up * extendDown);
            Vector3 size = Vector3.Max(b.size, new Vector3(0.06f, 0.06f, 0.06f));
            if (old != null && old.TryGetComponent(out BoxCollider was) && was.center == b.center && was.size == size) return false;
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            var box = go.AddComponent<BoxCollider>();
            box.center = b.center;
            box.size = size;
            go.isStatic = true;
            return true;
        }

        /// <summary>Box in root space around one mesh (a display trash piece), named so a rerun finds it again.</summary>
        private static bool FitBoxAround(GameObject root, MeshFilter mf, string name)
        {
            Bounds m = mf.sharedMesh.bounds;
            var b = new Bounds(root.transform.InverseTransformPoint(mf.transform.TransformPoint(m.center)), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                var corner = m.center + Vector3.Scale(m.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                b.Encapsulate(root.transform.InverseTransformPoint(mf.transform.TransformPoint(corner)));
            }
            Transform old = root.transform.Find(name);
            if (old != null && old.TryGetComponent(out BoxCollider was) && (was.center - b.center).sqrMagnitude < 1e-6f && (was.size - b.size).sqrMagnitude < 1e-6f) return false;
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            var box = go.AddComponent<BoxCollider>();
            box.center = b.center;
            box.size = b.size;
            go.isStatic = true;
            return true;
        }

        // Collider box in the prefab root's space (house children are unrotated and unscaled, but do not assume it).
        private static Bounds LocalBounds(Transform root, BoxCollider b)
        {
            Vector3 c = b.center, e = b.size * 0.5f;
            var bounds = new Bounds(root.InverseTransformPoint(b.transform.TransformPoint(c)), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z);
                bounds.Encapsulate(root.InverseTransformPoint(b.transform.TransformPoint(c + corner)));
            }
            return bounds;
        }
    }
}
