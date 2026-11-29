using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using KaliRiverSweeper.Player;

namespace KaliRiverSweeper.Editor
{
    /// <summary>Bakes house footprints, footpaths and the trash mountains into the KaliMinimap component. Idempotent.</summary>
    public static class KaliMinimapSetup
    {
        public const string ObjectName = "Minimap";

        private static readonly Color[] Roofs =
        {
            new Color(0.76f, 0.40f, 0.27f), new Color(0.50f, 0.58f, 0.62f), new Color(0.84f, 0.62f, 0.30f),
            new Color(0.62f, 0.34f, 0.30f), new Color(0.45f, 0.55f, 0.44f)
        };

        public static void Setup(Transform root)
        {
            if (root == null) return;
            Transform holder = root.Find(ObjectName);
            if (holder == null)
            {
                holder = new GameObject(ObjectName).transform;
                holder.SetParent(root, false);
            }
            KaliMinimap map = holder.GetComponent<KaliMinimap>();
            if (map == null) map = holder.gameObject.AddComponent<KaliMinimap>();

            var prints = new List<KaliMinimap.Footprint>();
            var mountains = new List<Vector2>();
            var taken = new List<Transform>();
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (taken.Any(done => t.IsChildOf(done))) continue;
                string n = t.name.ToLowerInvariant();
                if (n.Contains("puncak gunung") || n.StartsWith("gunung sampah"))
                {
                    mountains.Add(new Vector2(t.position.x, t.position.z));
                    taken.Add(t);
                    continue;
                }
                if (t.name.EndsWith(KaliPlayerController.ServicePointSuffix)) continue;
                Color color;
                KaliMinimap.Kind kind = n.Contains("jembatan") ? KaliMinimap.Kind.Bridge
                    : n.StartsWith("dermaga") || n.Contains("jetty") ? KaliMinimap.Kind.Jetty
                    : n.Contains("warung") ? KaliMinimap.Kind.Warung
                    : n.Contains("rumah") ? KaliMinimap.Kind.House : KaliMinimap.Kind.Station;
                if (n.Contains("jembatan")) color = new Color(0.43f, 0.28f, 0.17f);
                else if (n.StartsWith("dermaga") || n.Contains("jetty") && !n.Contains("npc")) color = new Color(0.55f, 0.38f, 0.22f);
                else if (n.Contains("warung")) color = new Color(0.95f, 0.76f, 0.22f);
                else if (n.Contains("rumah")) color = Roofs[Math.Abs(t.name.GetHashCode()) % Roofs.Length];
                else if (n == "bank sampah berkah" || n == "gudang pengepul" || n.StartsWith("koperasi") || n.StartsWith("pos medis") ||
                         n.StartsWith("karantina") || n.StartsWith("kios b3") || n.StartsWith("dropoffb3")) color = new Color(0.93f, 0.91f, 0.84f);
                else continue;
                if (n.StartsWith("npc") || !TryFootprint(t, out KaliMinimap.Footprint print)) continue;
                print.color = color;
                print.kind = kind;
                prints.Add(print);
                taken.Add(t);
            }

            string json = System.IO.File.ReadAllText("Assets/_Project/Data/kali-river-map.json");
            map.paths = KaliKampungBuilder.ParseFootpathsFromJson(json)
                .Select(s => new KaliMinimap.PathLine { a = s.a, b = s.b, halfWidth = Mathf.Max(0.8f, s.halfWidthM) }).ToArray();
            map.headingFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/_Project/UI/Fonts/BarlowCondensed-Bold.ttf");
            map.monoFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/_Project/UI/Fonts/IBMPlexMono-SemiBold.ttf");
            map.footprints = prints.ToArray();
            map.mountains = mountains.ToArray();
        }

        // Bounds of all meshes in the object's own frame, so rotated houses keep their shape.
        private static bool TryFootprint(Transform t, out KaliMinimap.Footprint print)
        {
            print = default;
            bool any = false;
            Bounds local = default;
            Quaternion unyaw = Quaternion.Euler(0f, -t.eulerAngles.y, 0f);
            foreach (MeshFilter mf in t.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                Bounds b = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                    Vector3 p = unyaw * (mf.transform.TransformPoint(corner) - t.position);
                    if (!any) { local = new Bounds(p, Vector3.zero); any = true; }
                    else local.Encapsulate(p);
                }
            }
            if (!any || local.size.x > 60f || local.size.z > 60f) return false;
            Vector3 center = t.position + Quaternion.Euler(0f, t.eulerAngles.y, 0f) * local.center;
            print.center = new Vector2(center.x, center.z);
            print.halfSize = new Vector2(local.extents.x, local.extents.z);
            print.yaw = t.eulerAngles.y;
            return true;
        }
    }
}
