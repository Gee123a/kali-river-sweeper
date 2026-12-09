using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using B = KaliRiverSweeper.EnvEditor.EnvDressingBuilder;

namespace KaliRiverSweeper.EnvEditor
{
    /// <summary>
    /// Wesley (Environment, 2026-12-09): KALI > Environment > Build Latar Luar Map.
    /// Fills what the player sees past the play boundary with a desa/kampung that makes sense:
    ///   * a wall of coconut, banana, ketapang and bamboo right behind the boundary, so the flat field is gone;
    ///   * the kampung continuing along both banks up- and downstream (existing house meshes, no lights/colliders);
    ///   * upstream behind Gunung Sampah, PT Surya Warna Tekstil with smoking chimneys and a waste pipe into the
    ///     river: where the pollution comes from;
    ///   * terraced sawah on the hills either side, hazy volcanoes on the horizon (KALI/Env/DistantHaze);
    ///   * downstream, the village centre on a road bridge: a few ruko, masjid, gereja, vihara, laundry,
    ///     Pertamini and a BTS tower.
    /// Pieces come from blender/Scripts/wesley_env/latar_luar.py (SM_Env_LatarLuar.fbx). Heights are ray-cast on
    /// Ivan's Backdrop_RollingHills, so the scene must be open. Result: PF_Env_LatarLuar (world-space, pivot at the
    /// origin) placed under _KALI_World; Ivan's 24 box-house silhouettes are switched off because the new kampung
    /// replaces them. Nothing here has a collider: all of it is beyond the PlayBoundary walls.
    /// </summary>
    public static class EnvLatarLuarBuilder
    {
        private const string Env = "Assets/_Project/Environment/";
        private const string Fbx = Env + "Meshes/SM_Env_LatarLuar.fbx";
        private const string PrefabName = "PF_Env_LatarLuar";

        private const float PlayHalfX = 66f, PlayHalfZ = 92f;
        private static MeshCollider ground;
        private static readonly List<(float z, float x0, float x1)> river = new List<(float, float, float)>();

        [MenuItem("KALI/Environment/Build Latar Luar Map")]
        public static void Build()
        {
            Materials();
            B.RemapFbx(Fbx);

            var hills = GameObject.Find("Backdrop_RollingHills");
            if (hills == null) { Debug.LogError("[LatarLuar] open Main.unity first (needs Backdrop_RollingHills)"); return; }
            ground = hills.AddComponent<MeshCollider>();
            ReadRiver();
            try
            {
                var root = new GameObject(PrefabName);
                var rng = new System.Random(20261209);
                var used = new List<Vector4>();                  // (x, z, radius, 0) footprints already taken

                Town(root, used);
                Factory(root, used);
                Kampung(root, used, rng);
                Sawah(root, used, rng);
                TreeWall(root, used, rng);
                Volcanoes(root);

                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
                var asset = B.Save(root, PrefabName);
                PlaceInScene(asset);
                Debug.Log("[LatarLuar] built " + asset.name);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(ground);
                ground = null;
            }
        }

        // ---------------------------------------------------------------- materials

        private static void Materials()
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            Lit("M_Env_PapanLatar", lit, Color.white, 0.2f, "T_Env_PapanLatar");
            Lit("M_Env_Padi", lit, Color.white, 0.08f, "T_Env_Padi", 0.25f);
            Lit("M_Env_SawahAir", lit, new Color(0.62f, 0.74f, 0.70f), 0.62f, "T_Env_SawahAir", 0.25f);   // muddy water, sky reflection kept soft
            Lit("M_Env_KubahHijau", lit, new Color(0.10f, 0.50f, 0.32f), 0.55f, null).SetFloat("_Metallic", 0.3f);
            B.Weathered("M_Env_Aspal", "T_Env_BetonKotor", new Color(0.34f, 0.34f, 0.35f), 0.1f, 0f);
            var aspal = AssetDatabase.LoadAssetAtPath<Material>(Env + "Materials/M_Env_Aspal.mat");
            aspal.SetFloat("_WetHeight", 0f);

            var smoke = Lit("M_Env_Asap", lit, new Color(0.66f, 0.64f, 0.62f, 0.55f), 0f, null);
            smoke.SetFloat("_Surface", 1f);                        // transparent
            smoke.SetFloat("_Blend", 0f);
            smoke.SetFloat("_ZWrite", 0f);
            smoke.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            smoke.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            smoke.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            smoke.renderQueue = (int)RenderQueue.Transparent;
            smoke.SetOverrideTag("RenderType", "Transparent");

            var haze = Shader.Find("KALI/Env/DistantHaze");
            Haze("M_Env_GunungApi", haze, new Color(0.30f, 0.38f, 0.40f), new Color(0.50f, 0.50f, 0.54f), 0.70f);
            Haze("M_Env_GunungApiJauh", haze, new Color(0.36f, 0.42f, 0.46f), new Color(0.58f, 0.56f, 0.60f), 0.82f);
            AssetDatabase.SaveAssets();
        }

        private static Material Lit(string name, Shader sh, Color c, float smooth, string tex, float tile = 1f)
        {
            var m = B.LoadOrCreate(name, sh);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            if (tex != null)
            {
                m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Env + "Textures/" + tex + ".png"));
                m.SetTextureScale("_BaseMap", new Vector2(tile, tile));
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        private static void Haze(string name, Shader sh, Color foot, Color peak, float haze)
        {
            var m = B.LoadOrCreate(name, sh);
            m.SetColor("_BaseColor", foot);
            m.SetColor("_TopColor", peak);
            m.SetFloat("_Haze", haze);
            m.SetFloat("_Shade", 0.4f);
            m.SetFloat("_PeakY", 1f);
            EditorUtility.SetDirty(m);
        }

        // ---------------------------------------------------------------- ground + river

        private static float GroundY(float x, float z)
        {
            return ground.Raycast(new Ray(new Vector3(x, 400f, z), Vector3.down), out var hit, 1000f) ? hit.point.y : 1.5f;
        }

        /// <summary>Lowest of a few samples around (x, z): a building sits on its downhill side, skirts hide the rest.</summary>
        private static float GroundMin(float x, float z, float r)
        {
            float y = GroundY(x, z);
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                y = Mathf.Min(y, GroundY(x + Mathf.Cos(a) * r, z + Mathf.Sin(a) * r));
            }
            return y;
        }

        private static void ReadRiver()
        {
            river.Clear();
            var bands = new SortedDictionary<int, Vector2>();
            foreach (var n in new[] { "Backdrop_RiverUpstream", "Backdrop_RiverDownstream" })
            {
                var go = GameObject.Find(n);
                if (go == null) continue;
                foreach (var v in go.GetComponent<MeshFilter>().sharedMesh.vertices)
                {
                    var p = go.transform.TransformPoint(v);
                    int k = Mathf.RoundToInt(p.z / 10f) * 10;
                    bands[k] = bands.TryGetValue(k, out var b) ? new Vector2(Mathf.Min(b.x, p.x), Mathf.Max(b.y, p.x)) : new Vector2(p.x, p.x);
                }
            }
            foreach (var kv in bands) river.Add((kv.Key, kv.Value.x, kv.Value.y));
        }

        /// <summary>River water edges (x0, x1) at z; inside the map the channel is ~[-22, 22].</summary>
        private static Vector2 RiverAt(float z)
        {
            if (river.Count == 0 || Mathf.Abs(z) < PlayHalfZ) return new Vector2(-22f, 22f);
            (float z, float x0, float x1) best = river[0];
            foreach (var r in river) if (Mathf.Abs(r.z - z) < Mathf.Abs(best.z - z)) best = r;
            return new Vector2(best.x0, best.x1);
        }

        private static bool Free(List<Vector4> used, float x, float z, float r)
        {
            if (Mathf.Abs(x) < PlayHalfX + r && Mathf.Abs(z) < PlayHalfZ + r) return false;
            var rv = RiverAt(z);
            if (x > rv.x - r - 3f && x < rv.y + r + 3f) return false;
            foreach (var u in used)
                if ((x - u.x) * (x - u.x) + (z - u.y) * (z - u.y) < (r + u.z) * (r + u.z)) return false;
            return true;
        }

        // ---------------------------------------------------------------- placing

        private static GameObject Piece(GameObject root, string mesh, Vector3 pos, float yaw, float scale = 1f, bool shadows = true)
        {
            var go = B.MeshObject(Fbx, mesh, mesh.Replace("SM_Env_Latar_", ""));
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;
            if (!shadows) go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        /// <summary>Yaw that turns a front axis (-Z for latar pieces, +X for kampung houses) towards target.</summary>
        private static float Face(Vector3 from, Vector3 to, bool frontIsPlusX = false)
        {
            var d = to - from;
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            return frontIsPlusX ? yaw - 90f : yaw + 180f;
        }

        /// <summary>Visual copy of a prefab: only its renderers (no lights, colliders, lamps or light pools).</summary>
        private static GameObject Visual(GameObject root, string prefab, string name, Vector3 pos, float yaw, float scale)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(Env + "Prefabs/" + prefab + ".prefab");
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;
            foreach (var mf in src.GetComponentsInChildren<MeshFilter>(true))
            {
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr == null || mf.sharedMesh == null) continue;
                if (mr.sharedMaterial != null && mr.sharedMaterial.name.Contains("LightPool")) continue;
                var c = new GameObject(mf.name);
                c.transform.SetParent(go.transform, false);
                var rel = src.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                c.transform.localPosition = rel.GetColumn(3);
                c.transform.localRotation = rel.rotation;
                c.transform.localScale = rel.lossyScale;
                c.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                var r = c.AddComponent<MeshRenderer>();
                r.sharedMaterials = mr.sharedMaterials;
                r.lightProbeUsage = LightProbeUsage.Off;
            }
            return go;
        }

        // ---------------------------------------------------------------- the pieces

        private static void Town(GameObject root, List<Vector4> used)
        {
            var g = new GameObject("PusatDesa_Hilir");
            g.transform.SetParent(root.transform, false);
            const float roadZ = 180f;
            var rv = RiverAt(roadZ);
            float cx = (rv.x + rv.y) * 0.5f;
            Piece(g, "SM_Env_Latar_Jembatan", new Vector3(cx, 5.4f, roadZ), 0f);
            used.Add(new Vector4(cx, roadZ, 38f, 0));
            for (int s = -1; s <= 1; s += 2)                       // village road leaves the bridge both ways
            {
                for (float x = cx + s * 41f; Mathf.Abs(x) < 175f; x += s * 10f)
                {
                    float y = Mathf.Max(GroundY(x, roadZ), 0.3f) + 0.15f;
                    Piece(g, "SM_Env_Latar_Jalan", new Vector3(x, y, roadZ), 0f);
                }
                // ramp from the bridge abutment down to the road
                float ramp = GroundY(cx + s * 41f, roadZ) + 0.15f;
                var rampGo = Piece(g, "SM_Env_Latar_Jalan", new Vector3(cx + s * 38.5f, (5.4f + ramp) * 0.5f, roadZ), 0f);
                rampGo.transform.localRotation = Quaternion.Euler(0f, 0f, s * Mathf.Atan2(5.4f - ramp, 6f) * Mathf.Rad2Deg);
                rampGo.name = "Jalan_Tanjakan";
            }
            Vector3 map = new Vector3(0f, 0f, 60f);
            void Building(string mesh, float x, float z, float r, bool faceRoad = true)
            {
                float y = GroundMin(x, z, r * 0.6f);
                var p = new Vector3(x, y, z);
                Piece(g, mesh, p, faceRoad ? 0f : Face(p, map));
                used.Add(new Vector4(x, z, r, 0));
            }
            // north side of the road, fronts on -Z (the road, and the map behind it)
            Building("SM_Env_Latar_Pertamini", cx + 44f, roadZ + 7.5f, 4f);
            Building("SM_Env_Latar_Ruko_A", cx + 62f, roadZ + 7f, 12f);
            Building("SM_Env_Latar_Ruko_B", cx - 64f, roadZ + 7f, 12f);
            Building("SM_Env_Latar_Laundry", cx - 84f, roadZ + 7f, 7f);
            Building("SM_Env_Latar_Masjid", cx + 96f, roadZ + 22f, 15f);
            Building("SM_Env_Latar_Gereja", cx - 108f, roadZ + 18f, 12f);
            Building("SM_Env_Latar_Vihara", cx + 132f, roadZ + 14f, 11f);
            Building("SM_Env_Latar_MenaraBTS", cx - 140f, roadZ + 40f, 7f, false);
        }

        private static void Factory(GameObject root, List<Vector4> used)
        {
            var g = new GameObject("Pabrik_Hulu");
            g.transform.SetParent(root.transform, false);
            float x = 98f, z = -196f;
            var p = new Vector3(x, GroundMin(x, z, 30f) - 0.2f, z);
            float yaw = Face(p, new Vector3(35f, 0f, -60f));        // billboard towards the south-east of the map
            var fab = Piece(g, "SM_Env_Latar_Pabrik", p, yaw);
            used.Add(new Vector4(x, z, 52f, 0));
            var rot = fab.transform.localRotation;
            var s1 = Piece(g, "SM_Env_Latar_Asap", p + rot * new Vector3(-8f, 44.4f, 26f), 90f, 1f, false);
            s1.name = "Asap_Cerobong1";
            var s2 = Piece(g, "SM_Env_Latar_Asap", p + rot * new Vector3(8f, 34.4f, 28f), 75f, 0.75f, false);
            s2.name = "Asap_Cerobong2";
            // waste pipe: from the factory wall straight west to just past the river's east edge
            var rv = RiverAt(z + 6f);
            float startX = x - 46f, endX = rv.y - 4f;
            float len = startX - endX;
            var pipe = Piece(g, "SM_Env_Latar_PipaLimbah", new Vector3(startX, GroundY(startX, z + 6f), z + 6f), 180f);
            pipe.transform.localScale = new Vector3(len / 70f, 1f, 1f);
            used.Add(new Vector4((startX + endX) * 0.5f, z + 6f, len * 0.5f, 0));
        }

        private static readonly string[] Houses =
            { "PF_Env_RumahBiasa_A", "PF_Env_RumahBiasa_B", "PF_Env_RumahPanggung", "PF_Env_RumahPanggung_B", "PF_Env_RumahPanggung_C" };

        private static void Kampung(GameObject root, List<Vector4> used, System.Random rng)
        {
            var g = new GameObject("Kampung_Lanjut");
            g.transform.SetParent(root.transform, false);
            int n = 0;
            void Row(float z0, float z1, int side, float off)
            {
                for (float z = z0; z < z1; z += 11f + (float)rng.NextDouble() * 3f)
                {
                    var rv = RiverAt(z);
                    float edge = side < 0 ? rv.x : rv.y;
                    float x = edge + side * (off + (float)rng.NextDouble() * 3f);
                    if (!Free(used, x, z, 5.5f)) continue;
                    var p = new Vector3(x, GroundMin(x, z, 3f), z);
                    var tgt = new Vector3((rv.x + rv.y) * 0.5f, 0f, z);
                    Visual(g, Houses[rng.Next(Houses.Length)], "Rumah_" + n++, p, Face(p, tgt, true) + (float)(rng.NextDouble() - 0.5) * 16f, 1f);
                    used.Add(new Vector4(x, z, 5.5f, 0));
                }
            }
            foreach (int side in new[] { -1, 1 })
            {
                Row(96f, 165f, side, 12f);                          // downstream, before the bridge
                Row(96f, 165f, side, 26f);
                Row(196f, 260f, side, 14f);                         // behind the village centre
                Row(-175f, -96f, side, 12f);                        // upstream, behind Gunung Sampah
                Row(-175f, -96f, side, 26f);
            }
            for (int i = 0; i < 40 && n < 90; i++)                  // scattered houses among the trees on the sides
            {
                int side = rng.Next(2) == 0 ? -1 : 1;
                float x = side * (78f + (float)rng.NextDouble() * 32f), z = -140f + (float)rng.NextDouble() * 280f;
                if (!Free(used, x, z, 6f)) continue;
                var p = new Vector3(x, GroundMin(x, z, 3f), z);
                Visual(g, Houses[rng.Next(Houses.Length)], "Rumah_" + n++, p, Face(p, new Vector3(0f, 0f, z), true) + (float)(rng.NextDouble() - 0.5) * 40f, 1f);
                used.Add(new Vector4(x, z, 6f, 0));
            }
        }

        private static void Sawah(GameObject root, List<Vector4> used, System.Random rng)
        {
            var g = new GameObject("Sawah");
            g.transform.SetParent(root.transform, false);
            int n = 0;
            foreach (int side in new[] { -1, 1 })
            {
                for (float z = -150f; z <= 150f; z += 34f)
                {
                    for (float d = 128f; d <= 250f; d += 44f)
                    {
                        float x = side * d + (float)(rng.NextDouble() - 0.5) * 4f;
                        float zz = z + (float)(rng.NextDouble() - 0.5) * 4f;
                        if (!Free(used, x, zz, 22f)) continue;
                        // terraces step down along local -X, which must point back towards the river
                        float yaw = side > 0 ? 0f : 180f;
                        var right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
                        float y = GroundY(x + right.x * 12f, zz) - 0.1f;
                        float lo = GroundY(x - right.x * 18f, zz);
                        if (y - lo > 6.5f || y - lo < -3f) continue;       // too steep for a paddy
                        string mesh = rng.NextDouble() < 0.6 ? "SM_Env_Latar_Sawah_A" : "SM_Env_Latar_Sawah_B";
                        Piece(g, mesh, new Vector3(x, y, zz), yaw).name = "Sawah_" + n++;
                        used.Add(new Vector4(x, zz, 21f, 0));
                    }
                }
            }
        }

        private static readonly (string prefab, float weight, float scaleMin, float scaleMax)[] Trees =
        {
            ("PF_Env_PohonKelapa", 0.34f, 0.9f, 1.4f),
            ("PF_Env_PohonPisang", 0.22f, 0.9f, 1.3f),
            ("PF_Env_PohonKetapang", 0.26f, 0.9f, 1.5f),
            ("PF_Env_Bambu", 0.12f, 0.8f, 1.2f),
            ("PF_Env_Semak", 0.06f, 1.0f, 1.6f),
        };

        private static void TreeWall(GameObject root, List<Vector4> used, System.Random rng)
        {
            var g = new GameObject("PagarPohon");
            g.transform.SetParent(root.transform, false);
            int n = 0;
            for (int tries = 0; tries < 9000 && n < 420; tries++)
            {
                // denser right behind the boundary, thinning out towards the sawah
                float band = (float)Math.Pow(rng.NextDouble(), 1.6) * 46f;
                float x, z;
                int pick = rng.Next(10);
                if (pick < 7)
                {
                    x = (rng.Next(2) == 0 ? -1 : 1) * (PlayHalfX + 1f + band);
                    z = -160f + (float)rng.NextDouble() * 320f;
                }
                else
                {
                    x = -PlayHalfX + (float)rng.NextDouble() * PlayHalfX * 2f;
                    z = (rng.Next(2) == 0 ? -1 : 1) * (PlayHalfZ + 1f + band * 0.7f);
                }
                float r = 2.6f + (float)rng.NextDouble() * 1.2f;
                if (!Free(used, x, z, r)) continue;
                if (z > 150f && Mathf.Abs(x) < 190f) continue;        // keep the view to the village centre open
                double w = rng.NextDouble(), acc = 0;
                var t = Trees[0];
                foreach (var tr in Trees) { acc += tr.weight; if (w <= acc) { t = tr; break; } }
                float s = Mathf.Lerp(t.scaleMin, t.scaleMax, (float)rng.NextDouble());
                Visual(g, t.prefab, "Pohon_" + n++, new Vector3(x, GroundY(x, z) - 0.15f, z), (float)rng.NextDouble() * 360f, s);
                used.Add(new Vector4(x, z, r * 0.8f, 0));
            }
        }

        private static void Volcanoes(GameObject root)
        {
            var g = new GameObject("GunungApi");
            g.transform.SetParent(root.transform, false);
            void Cone(string name, Vector3 pos, float radius, float height, string mat)
            {
                var go = Piece(g, "SM_Env_Latar_GunungApi", pos, 0f, 1f, false);
                go.name = name;
                go.transform.localScale = new Vector3(radius, height, radius);
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Env + "Materials/" + mat + ".mat");
                r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off;
            }
            Cone("Gunung_Hulu", new Vector3(-180f, -30f, -760f), 440f, 240f, "M_Env_GunungApi");          // behind the factory
            Cone("Gunung_Hulu_Kecil", new Vector3(170f, -30f, -700f), 300f, 150f, "M_Env_GunungApiJauh");
            Cone("Gunung_Timur", new Vector3(720f, -30f, -120f), 360f, 180f, "M_Env_GunungApiJauh");
            Cone("Gunung_Barat", new Vector3(-700f, -30f, 180f), 400f, 210f, "M_Env_GunungApi");
            Cone("Gunung_Hilir", new Vector3(260f, -30f, 760f), 330f, 160f, "M_Env_GunungApiJauh");
        }

        // ---------------------------------------------------------------- scene

        private static void PlaceInScene(GameObject asset)
        {
            var world = GameObject.Find("_KALI_World");
            var old = world.transform.Find(PrefabName);
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(asset, world.transform);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            var sil = GameObject.Find("Backdrop_Silhouettes");
            if (sil != null)
                foreach (Transform t in sil.transform)
                    if (t.name.StartsWith("Backdrop_House")) t.gameObject.SetActive(false);
            EditorSceneManager.MarkSceneDirty(world.scene);
        }
    }
}
