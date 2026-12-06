#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using KaliRiverSweeper.Core;

namespace KaliRiverSweeper.Editor
{
    /// <summary>
    /// Village layout in parallel bands along the river (Wesley, 2026-11-30, agreed with the team):
    /// from the water inland on each bank: riverside lane (one way) - stilt houses facing the river (with the
    /// Kopdes and four warungs) - houses facing away from the river - two-way lane - houses facing the river -
    /// forest. Each band follows the curved river edge, so the rows bend with the river. Houses keep a gap
    /// so villagers (and the player) can walk between them. Data: "kampung_band" and "kampung_lane" items in
    /// kali-river-map.json; the two-way lanes are ordinary "footpaths".
    /// </summary>
    public static partial class KaliKampungBuilder
    {
        public const float PlayEdgeX = 62f;

        private const string EnvPrefabs = "Assets/_Project/Environment/Prefabs/";
        private static readonly string[] StiltPrefabs =
        {
            EnvPrefabs + "PF_Env_RumahPanggung.prefab",
            EnvPrefabs + "PF_Env_RumahPanggung_B.prefab",
            EnvPrefabs + "PF_Env_RumahPanggung_C.prefab"
        };
        private static readonly string[] GroundPrefabs =
        {
            EnvPrefabs + "PF_Env_RumahBiasa_A.prefab",
            EnvPrefabs + "PF_Env_RumahBiasa_B.prefab"
        };
        private const string LaneMatPath = "Assets/_Project/Environment/Materials/M_Env_JalanKampung.mat";

        public struct KampungBandSpec
        {
            public string id;
            public bool east;
            public bool facesRiver;
            public float near;        // metres from the water edge to the river-side edge of the houses
            public float zFrom, zTo;
            public float stiltShare;  // 0..1 stilt houses, the rest ordinary ground houses
            public float gapMin, gapMax;
            public float[] warungZ;   // warung centres (world Z) in this band
            public int seed;
        }

        public struct KampungLaneSpec
        {
            public string id;
            public bool east;
            public float near;        // centre line, metres from the water edge
            public float width;
            public float zFrom, zTo;
        }

        /// <summary>World X of the water edge on one bank at world Z.</summary>
        public static float RiverEdgeX(float worldZ, bool east)
        {
            float mapY = worldZ / RiverMath.MapScale + RiverMath.WorldH * 0.5f;
            float cx = (RiverMath.RiverCenterMapX(mapY) - RiverMath.WorldW * 0.5f) * RiverMath.MapScale;
            float hw = RiverMath.RiverHalfWidthMap(mapY) * RiverMath.MapScale;
            return east ? cx + hw : cx - hw;
        }

        private static void ExpandKampungBands(
            IReadOnlyList<KampungBandSpec> bands,
            IReadOnlyList<AvoidanceZone> avoidZones,
            IReadOnlyList<PathSegment> footpaths,
            List<ExpandedBuilding> result)
        {
            if (bands == null) return;
            int waterfrontIndex = 0;
            foreach (KampungBandSpec band in bands)
            {
                var rng = new System.Random(band.seed != 0 ? band.seed : StableHash(band.id));
                var warungs = new List<float>(band.warungZ ?? new float[0]);
                warungs.Sort();
                float dir = band.east ? 1f : -1f;
                float cursor = band.zFrom;
                int houseNo = 0;
                int guard = 0;

                while (cursor < band.zTo && guard++ < 400)
                {
                    // Draw every random value up front so a rejection never shifts the sequence.
                    double typeRoll = rng.NextDouble();
                    int variantRoll = rng.Next(1000);
                    float gap = Mathf.Lerp(band.gapMin, band.gapMax, (float)rng.NextDouble());
                    float yawJitter = (float)(rng.NextDouble() * 6.0 - 3.0);
                    float inJitter = (float)(rng.NextDouble() * 0.6 - 0.3);

                    bool warung = warungs.Count > 0 && warungs[0] - 5.4f <= cursor + 8f;
                    string type, path;
                    if (warung) { type = "warung_madura"; path = WarungPrefabPath; }
                    else if (typeRoll < band.stiltShare) { type = "rumah"; path = StiltPrefabs[(houseNo + variantRoll) % StiltPrefabs.Length]; }
                    else { type = "rumah_biasa"; path = GroundPrefabs[variantRoll % GroundPrefabs.Length]; }

                    Vector4 lf = GetHouseLocalFootprint(path);
                    float localNear = band.facesRiver ? lf.x + lf.z : -(lf.x - lf.z);   // pivot to the river-side edge
                    float pivotZ = warung ? Mathf.Max(warungs[0], cursor + lf.w) : cursor + lf.w;

                    float edgeX = RiverEdgeX(pivotZ, band.east);
                    float pivotX = edgeX + dir * (band.near + localNear + (warung ? 0f : inJitter));
                    float curMapY = pivotZ / RiverMath.MapScale + RiverMath.WorldH * 0.5f;
                    float riverYaw = ComputeRiverFacingYaw(new Vector2(pivotX, pivotZ), curMapY);
                    float yaw = (band.facesRiver ? riverYaw : riverYaw + 180f) + (warung ? 0f : yawJitter);
                    var pos = new Vector3(pivotX, BankTopY, pivotZ);

                    ComputeFootprintXZ(path, pos, yaw, out Vector2 fc, out Vector2 fh);
                    string reason = null;
                    if (fc.y + fh.y > band.zTo) break;
                    if (Mathf.Abs(fc.x) + fh.x > PlayEdgeX + 1f || fc.y - fh.y < -80f || fc.y + fh.y > 80f) reason = "bounds";
                    else if (RiverMath.IsInRiver(pos) || RiverMath.IsInRiver(new Vector3(fc.x - dir * fh.x, 0f, fc.y))) reason = "river";
                    else if (Vector2.Distance(new Vector2(pos.x, pos.z), QaSwimLaneCenterXZ) < 5.5f) reason = "swimlane";
                    else if (FirstBandBlocker(fc, avoidZones, fh) is string zone) reason = "zone:" + zone;
                    else if (!FootprintClearOfPaths(path, pos, yaw, footpaths, 0.4f)) reason = "footpath";
                    else if (OverlapsPlaced(fc, fh, result, 1.6f)) reason = "overlap";

                    if (reason != null)
                    {
                        CountReject(band.id, reason);
                        // A warung that cannot stand at its spot slides along the row, up to 8 m.
                        if (warung && pivotZ - warungs[0] > 8f) warungs.RemoveAt(0);
                        cursor += 2f;
                        continue;
                    }

                    var b = new ExpandedBuilding
                    {
                        rowId = band.id,
                        buildingType = type,
                        prefabPath = path,
                        facesRiver = band.facesRiver,
                        worldPos = pos,
                        yawDeg = yaw,
                        depthIndex = band.facesRiver && band.near < 8f ? 0 : 1,
                        isEastBank = band.east
                    };

                    // Every fourth riverside house keeps a plank jetty into the river.
                    if (band.facesRiver && band.near < 8f && !warung && ++waterfrontIndex % 4 == 1)
                    {
                        var jetty = new Vector3(edgeX - dir * 0.4f, 0f, pivotZ);
                        var jxz = new Vector2(jetty.x, jetty.z);
                        if (jetty.z >= -78f && jetty.z <= 78f && IsJettyClearOfInfra(jxz, avoidZones) &&
                            IsJettyClearOfExistingJetties(jxz, result, 5.0f))
                        {
                            b.hasJetty = true;
                            b.jettyWorldPos = jetty;
                            b.jettyYawDeg = riverYaw;
                        }
                    }

                    result.Add(b);
                    if (warung) warungs.RemoveAt(0);
                    else houseNo++;
                    cursor = fc.y + fh.y + gap;
                }
            }
        }

        // Rows sit closer to the hubs than the old scattered rows did: a 1.5 m walkway around every hub
        // (3.5 m around the spawn) instead of each zone's wide 5-6.5 m buffer, so the bands stay continuous.
        private static string FirstBandBlocker(Vector2 c, IReadOnlyList<AvoidanceZone> zones, Vector2 half)
        {
            if (zones == null) return null;
            foreach (AvoidanceZone z in zones)
            {
                float clearance = Mathf.Min(z.minClearanceM, z.name == "Player Spawn" ? 3.5f : 1.5f);
                if (DistanceToBoxXZ(c, z.worldCenter, z.halfExtentsXZ + half) < clearance) return z.name;
            }
            return null;
        }

        private static bool OverlapsPlaced(Vector2 c, Vector2 h, List<ExpandedBuilding> placed, float gap)
        {
            foreach (ExpandedBuilding o in placed)
            {
                ComputeFootprintXZ(PrefabPathOf(o), o.worldPos, o.yawDeg, out Vector2 oc, out Vector2 oh);
                if (Mathf.Abs(c.x - oc.x) < h.x + oh.x + gap && Mathf.Abs(c.y - oc.y) < h.y + oh.y + gap) return true;
            }
            return false;
        }

        // The house's real (rotated) rectangle, sampled at corners, edge midpoints and centre.
        private static bool FootprintClearOfPaths(string path, Vector3 pos, float yaw, IReadOnlyList<PathSegment> paths, float clearance)
        {
            if (paths == null) return true;
            Vector4 lf = GetHouseLocalFootprint(path);
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            for (int ix = -1; ix <= 1; ix++)
            {
                for (int iz = -1; iz <= 1; iz++)
                {
                    Vector3 p = pos + rot * new Vector3(lf.x + ix * lf.z, 0f, lf.y + iz * lf.w);
                    var xz = new Vector2(p.x, p.z);
                    foreach (PathSegment s in paths)
                        if (DistanceToSegmentXZ(xz, s.a, s.b) < s.halfWidthM + clearance) return false;
                }
            }
            return true;
        }

        private static string PrefabPathOf(ExpandedBuilding b)
        {
            if (!string.IsNullOrEmpty(b.prefabPath)) return b.prefabPath;
            return b.buildingType == "warung_madura" ? WarungPrefabPath : RumahPrefabPath;
        }

        // ---------------- lanes ----------------

        /// <summary>Flat lane ribbons on the bank top: the riverside lanes and every JSON footpath. Parts over
        /// the water are left out, so a lane stops at the bank and does not float over the river.</summary>
        internal static int SpawnLaneRibbons(Transform parent, IReadOnlyList<KampungLaneSpec> lanes, IReadOnlyList<PathSegment> footpaths)
        {
            if (parent == null) return 0;
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(LaneMatPath);
            var group = new GameObject("Kampung_Lanes");
            group.transform.SetParent(parent, false);
            int count = 0;

            if (lanes != null)
            {
                foreach (KampungLaneSpec lane in lanes)
                {
                    var line = new List<Vector2>();
                    for (float z = lane.zFrom; z <= lane.zTo + 0.01f; z += 0.5f)
                        line.Add(new Vector2(RiverEdgeX(z, lane.east) + (lane.east ? 1f : -1f) * lane.near, z));
                    if (AddRibbon(group.transform, "Lane_" + lane.id, line, lane.width * 0.5f, 1.415f, mat)) count++;
                }
            }

            if (footpaths != null)
            {
                for (int i = 0; i < footpaths.Count; i++)
                {
                    PathSegment s = footpaths[i];
                    float len = Vector2.Distance(s.a, s.b);
                    int n = Mathf.Max(1, Mathf.CeilToInt(len / 0.5f));
                    var line = new List<Vector2>();
                    for (int k = 0; k <= n; k++) line.Add(Vector2.Lerp(s.a, s.b, k / (float)n));
                    // Joints overlap a little; stagger the height so they never z-fight.
                    if (AddRibbon(group.transform, $"Footpath_{i + 1:00}", line, s.halfWidthM, 1.42f + (i % 3) * 0.002f, mat)) count++;
                }
            }

            KaliMapBackdropBuilder.MarkStaticDecor(group, includeOccluder: false);
            return count;
        }

        // Jembatan Utama footprint (jembatan.py: centre map (551, 740) = world (3.875, 2.5), span + ramps 2 x 22.875 m,
        // deck 3.8 m wide plus the posts). Paths stop at the gapura foundations and under the ramps (solid there).
        // Wesley 6 Dec: under the deck itself the bank walkway is open, so the riverside lanes run through underneath.
        private static readonly Vector2 BridgeCentre = new Vector2(3.875f, 2.5f);
        private const float BridgeHalfLength = 22.9f;
        private const float BridgeHalfWidth = 2.7f;
        private const float BridgeOpenHalf = 13.75f;   // gapura foundation starts here (EnvSolidColliders)

        private static bool UnderBridge(Vector2 p)
        {
            float dx = Mathf.Abs(p.x - BridgeCentre.x);
            return dx >= BridgeOpenHalf && dx < BridgeHalfLength && Mathf.Abs(p.y - BridgeCentre.y) < BridgeHalfWidth;
        }

        private static bool AddRibbon(Transform parent, string name, List<Vector2> line, float half, float y, Material mat)
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            float dist = 0f;
            for (int i = 0; i + 1 < line.Count; i++)
            {
                Vector2 a = line[i], b = line[i + 1];
                Vector2 t = (b - a).normalized;
                var nrm = new Vector2(-t.y, t.x) * half;
                Vector2 a0 = a - nrm, a1 = a + nrm, b0 = b - nrm, b1 = b + nrm;
                float seg = Vector2.Distance(a, b);
                if (RiverMath.IsInRiver(new Vector3(a.x, 0f, a.y)) || RiverMath.IsInRiver(new Vector3(b.x, 0f, b.y)) ||
                    UnderBridge((a + b) * 0.5f))
                {
                    dist += seg;
                    continue;
                }
                int v = verts.Count;
                verts.Add(new Vector3(a0.x, y, a0.y)); verts.Add(new Vector3(a1.x, y, a1.y));
                verts.Add(new Vector3(b0.x, y, b0.y)); verts.Add(new Vector3(b1.x, y, b1.y));
                uvs.Add(new Vector2(0f, dist / 2f)); uvs.Add(new Vector2(half, dist / 2f));
                uvs.Add(new Vector2(0f, (dist + seg) / 2f)); uvs.Add(new Vector2(half, (dist + seg) / 2f));
                tris.AddRange(new[] { v, v + 1, v + 2, v + 2, v + 1, v + 3 });
                dist += seg;
            }
            if (tris.Count == 0) return false;

            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            // Triangle order flips with the walking direction; keep the face up.
            Vector3[] n = mesh.normals;
            if (n.Length > 0 && n[0].y < 0f)
            {
                for (int i = 0; i < tris.Count; i += 3) (tris[i + 1], tris[i + 2]) = (tris[i + 2], tris[i + 1]);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateNormals();
            }

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return true;
        }

        // ---------------- forest behind the last row ----------------

        private static int SpawnBandForest(
            IReadOnlyList<ExpandedBuilding> buildings,
            Transform treesGroup,
            KaliMapBackdropBuilder.SceneAssetCache cache,
            IReadOnlyList<AvoidanceZone> avoidZones,
            IReadOnlyList<PathSegment> footpaths,
            System.Random rng)
        {
            var placed = new List<Vector2>();
            int count = 0;
            for (int side = 0; side < 2; side++)
            {
                bool east = side == 1;
                float dir = east ? 1f : -1f;
                for (float z = -60f; z <= 80f; z += 3.5f + (float)rng.NextDouble() * 1.5f)
                {
                    // Start behind the furthest house near this Z (its rear edge), or 44 m in from the water.
                    float inner = RiverEdgeX(z, east) + dir * 44f;
                    foreach (ExpandedBuilding b in buildings)
                    {
                        if (b.isEastBank != east) continue;
                        ComputeFootprintXZ(PrefabPathOf(b), b.worldPos, b.yawDeg, out Vector2 c, out Vector2 h);
                        if (Mathf.Abs(c.y - z) > h.y + 3f) continue;
                        float rear = c.x + dir * (h.x + 2.5f);
                        if (dir * rear > dir * inner) inner = rear;
                    }
                    const float outer = 64f;
                    if (dir * inner > outer - 1.5f) continue;

                    int trees = rng.Next(6, 11);
                    for (int t = 0; t < trees; t++)
                    {
                        float tx = Mathf.Lerp(inner, dir * outer, (float)rng.NextDouble());
                        float tz = z + (float)(rng.NextDouble() * 5.0 - 2.5);
                        float yaw = (float)(rng.NextDouble() * 360.0);
                        float scale = (float)(0.9 + rng.NextDouble() * 0.55);
                        float tilt = (float)(rng.NextDouble() * 8.0 - 4.0);
                        bool alt = rng.NextDouble() < 0.45;
                        var xz = new Vector2(tx, tz);
                        var p = new Vector3(tx, BankTopY, tz);
                        if (RiverMath.IsInRiver(p) || Mathf.Abs(tx) > 64.5f || tz < -84f || tz > 84f) continue;
                        if (!IsClearOfAvoidZones(xz, avoidZones, 4.0f, Vector2.zero) || !IsClearOfFootpaths(xz, footpaths, 0.8f)) continue;
                        bool tooClose = false;
                        foreach (Vector2 q in placed) if ((q - xz).sqrMagnitude < 2.4f * 2.4f) { tooClose = true; break; }
                        if (tooClose) continue;
                        bool inHouse = false;
                        foreach (ExpandedBuilding b in buildings)
                        {
                            ComputeFootprintXZ(PrefabPathOf(b), b.worldPos, b.yawDeg, out Vector2 c, out Vector2 h);
                            if (Mathf.Abs(xz.x - c.x) < h.x + 1.5f && Mathf.Abs(xz.y - c.y) < h.y + 1.5f) { inHouse = true; break; }
                        }
                        if (inHouse) continue;

                        placed.Add(xz);
                        count++;
                        KaliMapBackdropBuilder.CreateLowPolyTree(treesGroup, cache, p, yaw, scale, tilt,
                            $"Kampung_RearTree_{count:00}", alt, addCollider: true, isStatic: true);
                    }
                }
            }
            return count;
        }
    }
}
#endif
