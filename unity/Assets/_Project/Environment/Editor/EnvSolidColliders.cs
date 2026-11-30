using UnityEditor;
using UnityEngine;

namespace KaliRiverSweeper.EnvEditor
{
    /// <summary>
    /// Wesley (Environment, playtest 30 Nov "aset jangan bisa ditembus"): KALI > Environment > Make Kampung Solid.
    /// Only grass, alang-alang and bushes may be walked through. Houses, trees, signposts and lamps are solid,
    /// and so is the space under a rumah panggung: one Rumah_Kolong box fills the stilt footprint from the
    /// ground up to the floor, so the player can no longer walk or swim between the stilts.
    /// Safe to run again: it replaces its own boxes. EnvHouseBuilder calls it after rebuilding the variants.
    /// </summary>
    public static class EnvSolidColliders
    {
        private const string Prefabs = "Assets/_Project/Environment/Prefabs/";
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
            AssetDatabase.SaveAssets();
            Debug.Log($"[EnvSolidColliders] Rumah_Kolong added to {n} stilt houses.");
        }

        /// <summary>Box under the floor over every stilt (Rumah_Tiang whose top is at or below the floor).</summary>
        public static bool AddKolong(string path)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) return false;
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                Transform old = root.transform.Find("Rumah_Kolong");
                if (old != null) Object.DestroyImmediate(old.gameObject);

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

                var go = new GameObject("Rumah_Kolong");
                go.transform.SetParent(root.transform, false);
                var box = go.AddComponent<BoxCollider>();
                float top = floorBottom - 0.02f;
                box.center = new Vector3(under.center.x, (under.min.y + top) * 0.5f, under.center.z);
                box.size = new Vector3(under.size.x, top - under.min.y, under.size.z);
                go.isStatic = true;
                PrefabUtility.SaveAsPrefabAsset(root, path);
                return true;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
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
