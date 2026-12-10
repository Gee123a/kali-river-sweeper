using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using KaliRiverSweeper.Core;

namespace KaliRiverSweeper.Editor
{
    /// <summary>
    /// Bakes one ink line drawing per tool from its real model, for the HUD tool rack (white line art, tinted in UI).
    /// Long tools are framed on their working end.
    /// </summary>
    public static class KaliToolIconBaker
    {
        public const string Folder = "Assets/_Project/HudArt/Tools";
        private const int Render = 576, Out = 192, Stroke = 8;
        private static readonly Color Key = new Color(1f, 0f, 1f, 1f);

        public static string PathFor(int index) => $"{Folder}/Icon_Tool_{index:00}.png";
        public static string UpgradePath(int item) => $"{Folder}/Icon_Item_{item}.png";

        // Same order as KaliShop.Items.
        private static readonly string[] UpgradePrefabs =
        {
            "Assets/_Project/Props/Equipment/Prefabs/PF_Prop_Karung.prefab",
            "Assets/_Project/Props/Equipment/Prefabs/PF_Prop_PerahuSampan.prefab",
            "Assets/_Project/Rigging/PF_ExcavatorAmfibi.prefab",
            "Assets/_Project/Props/Equipment/Prefabs/PF_Prop_TrashBoomSegment.prefab",
            "Assets/_Project/Props/Equipment/Prefabs/PF_Prop_TongSampahKampung.prefab",
            "Assets/_Project/Props/Equipment/Prefabs/PF_Prop_Gerobak.prefab",
            "Assets/_Project/Rigging/SK_VillagerNPC.fbx", // Regu Warga (7th shop card)
            "Assets/_Project/Props/Equipment/Prefabs/PF_Prop_TrukSampah.prefab" // Truk Sampah (8th, 9 Dec)
        };

        [MenuItem("KALI/HUD/Bake Shop Item Icons")]
        public static void BakeUpgrades()
        {
            var jobs = new List<(string prefab, string path)>();
            for (int i = 0; i < UpgradePrefabs.Length; i++) jobs.Add((UpgradePrefabs[i], UpgradePath(i)));
            Run(jobs, false);
        }

        [MenuItem("KALI/HUD/Bake Tool Icons")]
        public static void Bake()
        {
            var jobs = new List<(string prefab, string path)>();
            foreach (ToolDefinition tool in ToolCatalog.AllTools)
                jobs.Add(($"Assets/_Project/Props/Tools/Prefabs/{tool.PrefabName}.prefab", PathFor(tool.Index)));
            Run(jobs, true);
        }

        private static void Run(List<(string prefab, string path)> jobs, bool tools)
        {
            Directory.CreateDirectory(Folder);
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Project/HudArt/KaliIconNormals.shader");
            var material = new Material(shader);
            var rt = new RenderTexture(Render, Render, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var camGo = new GameObject("IconCam");
            Camera cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Key;
            cam.allowMSAA = false;
            cam.targetTexture = rt;
            try
            {
                foreach (var job in jobs)
                {
                    GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(job.prefab);
                    if (prefab == null) { Debug.LogWarning("[KALI] No prefab for icon: " + job.prefab); continue; }
                    BakeOne(job.path, prefab, material, cam, rt, tools);
                }
            }
            finally
            {
                cam.targetTexture = null;
                Object.DestroyImmediate(camGo);
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(material);
            }
            AssetDatabase.Refresh();
            foreach (var job in jobs)
            {
                if (!(AssetImporter.GetAtPath(job.path) is TextureImporter importer)) continue;
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.SaveAndReimport();
            }
        }

        private static void BakeOne(string path, GameObject prefab, Material material, Camera cam, RenderTexture rt, bool tool)
        {
            var at = new Vector3(0f, 800f, 0f);
            GameObject go = Object.Instantiate(prefab, at, Quaternion.identity);
            var filters = go.GetComponentsInChildren<MeshFilter>();
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
            {
                var mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = material;
                r.sharedMaterials = mats;
            }

            var points = new List<Vector3>();
            foreach (SkinnedMeshRenderer smr in go.GetComponentsInChildren<SkinnedMeshRenderer>())
                if (smr.sharedMesh != null)
                    foreach (Vector3 v in smr.sharedMesh.vertices) points.Add(go.transform.InverseTransformPoint(smr.transform.TransformPoint(v)));
            foreach (MeshFilter mf in filters)
                if (mf.sharedMesh != null)
                    foreach (Vector3 v in mf.sharedMesh.vertices) points.Add(go.transform.InverseTransformPoint(mf.transform.TransformPoint(v)));
            Bounds all = new Bounds(points[0], Vector3.zero);
            foreach (Vector3 p in points) all.Encapsulate(p);

            // Look along the thinner horizontal axis (the flat face), then lay the shaft on a diagonal.
            // Tools are drawn flat on a diagonal; boats and machines from a three-quarter view above.
            Vector3 view = !tool ? new Vector3(-0.62f, -0.45f, -0.64f).normalized : all.size.x < all.size.z ? Vector3.right : Vector3.forward;
            Quaternion tilt = tool ? Quaternion.AngleAxis(-40f, view) : Quaternion.identity;
            go.transform.rotation = tilt;

            bool longTool = tool && all.size.y > 0.7f;
            float cut = all.max.y - 0.55f;
            Vector3 right = Vector3.Cross(Vector3.up, view).normalized, up = Vector3.Cross(view, right).normalized;
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            foreach (Vector3 p in points)
            {
                if (longTool && p.y < cut) continue;
                Vector3 w = tilt * p;
                float x = Vector3.Dot(w, right), y = Vector3.Dot(w, up);
                minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x); minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y);
            }
            Vector3 center = at + right * (minX + maxX) * 0.5f + up * (minY + maxY) * 0.5f + view * Vector3.Dot(tilt * all.center, view);
            cam.orthographicSize = Mathf.Max(maxX - minX, maxY - minY) * 0.57f;
            float back = all.size.magnitude + 5f;
            cam.transform.SetPositionAndRotation(center - view * back, Quaternion.LookRotation(view, Vector3.up));
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = back * 2f + 5f;
            cam.Render();

            RenderTexture.active = rt;
            var read = new Texture2D(Render, Render, TextureFormat.RGBA32, false, true);
            read.ReadPixels(new Rect(0, 0, Render, Render), 0, 0);
            read.Apply();
            RenderTexture.active = null;
            Object.DestroyImmediate(go);

            File.WriteAllBytes(path, Ink(read.GetPixels32()).EncodeToPNG());
            Object.DestroyImmediate(read);
        }

        private static Texture2D Ink(Color32[] src)
        {
            int n = Render;
            var inside = new bool[n * n];
            for (int i = 0; i < src.Length; i++) inside[i] = !(src[i].r > 250 && src[i].g < 5 && src[i].b > 250);

            var edge = new bool[n * n];
            for (int y = 1; y < n - 1; y++)
                for (int x = 1; x < n - 1; x++)
                {
                    int i = y * n + x;
                    if (!inside[i]) continue;
                    if (!inside[i - 1] || !inside[i + 1] || !inside[i - n] || !inside[i + n]) { edge[i] = true; continue; }
                    if (Differs(src[i], src[i + 1]) || Differs(src[i], src[i + n])) edge[i] = true;
                }

            var alpha = new float[n * n];
            for (int i = 0; i < alpha.Length; i++) alpha[i] = inside[i] ? 0.14f : 0f; // faint body wash
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    if (!edge[y * n + x]) continue;
                    for (int dy = -Stroke; dy <= Stroke; dy++)
                        for (int dx = -Stroke; dx <= Stroke; dx++)
                        {
                            int px = x + dx, py = y + dy;
                            if (dx * dx + dy * dy <= Stroke * Stroke && px >= 0 && py >= 0 && px < n && py < n) alpha[py * n + px] = 1f;
                        }
                }

            int step = n / Out;
            var result = new Color32[Out * Out];
            for (int y = 0; y < Out; y++)
                for (int x = 0; x < Out; x++)
                {
                    float sum = 0f;
                    for (int j = 0; j < step; j++)
                        for (int i = 0; i < step; i++) sum += alpha[(y * step + j) * n + x * step + i];
                    result[y * Out + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255f * sum / (step * step)));
                }
            var tex = new Texture2D(Out, Out, TextureFormat.RGBA32, false);
            tex.SetPixels32(result);
            tex.Apply();
            return tex;
        }

        private static bool Differs(Color32 a, Color32 b) =>
            Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) > 90;
    }
}
