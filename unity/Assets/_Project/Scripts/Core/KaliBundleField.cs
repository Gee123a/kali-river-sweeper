using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace KaliRiverSweeper.Core
{
    /// <summary>
    /// Every floating trash bundle in the river. Plain structs, no GameObjects or colliders. Bundles drift
    /// downstream, jam per 2 m slice and at Pintu Air, and are drawn with instanced meshes.
    /// </summary>
    public sealed class KaliBundleField : MonoBehaviour
    {
        [System.Serializable]
        public struct Variant
        {
            public Mesh mesh;
            public Material material;
            public WasteClass wasteClass;
            public float scale;
        }

        public static KaliBundleField Instance { get; private set; }

        public Variant[] variants;
        public int maxDrawn = 2500;
        public int Capacity = 8000; // used for jam density per 2 m slice

        public const float SourceZ = -60f; // pour point inside southern skirts/basin foot of Gunung Sampah
        public const float BarrierZ = 78f; // inside PintuAirPile_Zone
        public const float DefaultDriftSpeed = 0.55f;

        internal const float SliceLen = 2f;
        internal const float DriftSpeed = DefaultDriftSpeed;
        private const float FloatOffset = 0.06f;
        private const float BobAmplitude = 0.08f;
        private const float BobSpeed = 2f;
        private const float NearDrawDist = 45f;
        private const int BatchSize = 1023;
        internal static readonly int SliceCount = Mathf.CeilToInt((BarrierZ - SourceZ) / SliceLen);

        private struct Bundle
        {
            public Vector3 pos; // y unused: height comes from the last Step's water level
            public float lateral;
            public float yaw;
            public float phase;
            public float scale;
            public int variant; // -1 when no drawable variant exists for its class
            public int edgeVersion;
            public WasteClass wasteClass;
            public bool jammed;
        }

        private List<Bundle> items;
        private int[] sliceCount;
        private int[] classCount;
        private int jamCount;
        private float lastWaterY;
        private Plane[] planes;
        private Matrix4x4[][] buffers;
        private int[] fills;
        private float[] grabDist; // Grab scratch, reused
        private int[] grabIndex;
        private readonly float[] peekDist = new float[8];
        private readonly int[] peekIndex = new int[8];

        public int Count
        {
            get { EnsureInit(); return items.Count; }
        }

        public int JamCount => jamCount;

        public int CountOf(WasteClass c)
        {
            EnsureInit();
            return classCount[(int)c];
        }

        private void Awake()
        {
            Instance = this;
            EnsureInit();
            lastWaterY = 0f;
            KaliRiverBanks.ResetForNewRun();
            KaliBundleObstacles.ResetForNewRun();
        }

        private void OnEnable()
        {
            Instance = this;
        }

        /// <summary>Wesley 7 Dec: the camera the river trash is culled for while a cutscene films with its own camera
        /// (null = Camera.main). Hidden = draw no trash at all (the clean river of the victory cutscene).</summary>
        public static Camera ViewCamera;
        public static bool Hidden;

        private void LateUpdate()
        {
            if (Hidden) return;
            Draw(ViewCamera != null ? ViewCamera : Camera.main);
        }

        private void EnsureInit()
        {
            if (items != null) return;
            items = new List<Bundle>(4096);
            sliceCount = new int[SliceCount];
            classCount = new int[3];
            planes = new Plane[6];
        }

        public void Clear()
        {
            EnsureInit();
            items.Clear();
            System.Array.Clear(sliceCount, 0, sliceCount.Length);
            System.Array.Clear(classCount, 0, classCount.Length);
            jamCount = 0;
            lastWaterY = 0f;
            KaliRiverBanks.ResetForNewRun();
            KaliBundleObstacles.ResetForNewRun();
        }

        // Spread organically along the whole river, SourceZ..BarrierZ, with a random class mix and full-width coverage.
        public void SeedRiver(int normal, int medical, int biohazard)
        {
            EnsureInit();
            KaliRiverBanks.EnsureBuilt(lastWaterY);
            int[] rem = { normal, medical, biohazard };
            int total = normal + medical + biohazard;
            int slices = SliceCount;
            float clusterLat = Random.value;
            for (int i = 0; i < total; i++)
            {
                int r = Random.Range(0, total - i);
                int c = 0;
                while (r >= rem[c]) { r -= rem[c]; c++; }
                rem[c]--;

                int slice = i % slices;
                float sliceStart = SourceZ + slice * SliceLen;
                float z = Mathf.Clamp(sliceStart + Random.value * SliceLen + (Random.value - 0.5f) * 0.4f, SourceZ, BarrierZ - 0.01f);

                float lateral01;
                if (total >= slices * 2 && i < slices)
                {
                    lateral01 = Random.Range(0f, 0.035f);
                }
                else if (total >= slices * 2 && i < slices * 2)
                {
                    lateral01 = Random.Range(0.965f, 1f);
                }
                else if (Random.value < 0.25f)
                {
                    if (Random.value < 0.15f) clusterLat = Random.value;
                    lateral01 = Mathf.Clamp01(clusterLat + (Random.value - 0.5f) * 0.16f);
                }
                else
                {
                    lateral01 = Random.value;
                }

                Add((WasteClass)c, ChannelPoint(z, lateral01));
            }
        }

        // Appears at the mountain foot source, scattered organically across SourceZ..SourceZ+6.5f without horizontal waves.
        public void Pour(WasteClass c, int n)
        {
            EnsureInit();
            KaliRiverBanks.EnsureBuilt(lastWaterY);
            float maxPourZ = Mathf.Min(BarrierZ - 0.01f, SourceZ + 6.5f);
            float clusterLat = Random.value;
            for (int i = 0; i < n; i++)
            {
                float u = Random.value * Random.value;
                float z = Mathf.Clamp(SourceZ + u * 6.5f + (Random.value - 0.5f) * 0.6f, SourceZ, maxPourZ);
                if (Random.value < 0.2f) clusterLat = Random.value;
                float lateral01 = Random.value < 0.45f
                    ? Mathf.Clamp01(clusterLat + (Random.value - 0.5f) * 0.28f)
                    : Random.value;
                Add(c, ChannelPoint(z, lateral01));
            }
        }

        // Dump: clamp into the channel near worldPos.
        public void AddAt(WasteClass c, Vector3 worldPos, int n)
        {
            EnsureInit();
            KaliRiverBanks.EnsureBuilt(lastWaterY);
            for (int i = 0; i < n; i++)
            {
                float z = Mathf.Clamp(worldPos.z + (Random.value - 0.5f) * 3f, SourceZ, BarrierZ - 0.01f);
                KaliRiverBanks.GetEdges(z, out float left, out float right);
                float x = Mathf.Clamp(worldPos.x + (Random.value - 0.5f) * 3f, left, right);
                Add(c, new Vector3(x, 0f, z));
            }
        }

        // Removes up to maxCount bundles of class c within radius (XZ), nearest first. Returns how many were removed.
        public int Grab(Vector3 center, float radius, WasteClass c, int maxCount, bool jammedOnly = false,
            Vector3 player = default, float reach = float.PositiveInfinity)
        {
            EnsureInit();
            if (maxCount <= 0) return 0;
            // One pass collects every match, so a lift of 200 does not scan the whole river 200 times.
            if (grabDist == null || grabDist.Length < items.Count)
            {
                grabDist = new float[items.Capacity];
                grabIndex = new int[items.Capacity];
            }
            int found = 0;
            for (int i = 0; i < items.Count; i++)
            {
                if (!Matches(items[i], center, c, radius * radius, jammedOnly, player, reach * reach, out float d2)) continue;
                grabDist[found] = d2;
                grabIndex[found++] = i;
            }
            System.Array.Sort(grabDist, grabIndex, 0, found);
            int got = Mathf.Min(found, maxCount);
            System.Array.Sort(grabIndex, 0, got);
            // Highest index first: swap-remove then only moves bundles that are not waiting to be removed.
            for (int i = got - 1; i >= 0; i--) Remove(grabIndex[i]);
            return got;
        }

        private static bool Matches(in Bundle b, Vector3 from, WasteClass? only, float radiusSqr, bool jammedOnly,
            Vector3 player, float reachSqr, out float d2)
        {
            float dx = b.pos.x - from.x, dz = b.pos.z - from.z;
            d2 = dx * dx + dz * dz;
            if ((only.HasValue && b.wasteClass != only.Value) || (jammedOnly && !b.jammed) || d2 > radiusSqr) return false;
            float px = b.pos.x - player.x, pz = b.pos.z - player.z;
            return px * px + pz * pz <= reachSqr;
        }

        public bool TryFindNearest(Vector3 from, out Vector3 pos, out WasteClass c, WasteClass? only = null,
            float radius = float.PositiveInfinity, bool jammedOnly = false, Vector3 player = default,
            float reach = float.PositiveInfinity)
        {
            EnsureInit();
            int best = FindNearest(from, only, radius, jammedOnly, player, reach);
            pos = Vector3.zero;
            c = WasteClass.Normal;
            if (best < 0) return false;

            Bundle found = items[best];
            pos = new Vector3(found.pos.x, lastWaterY + FloatOffset, found.pos.z);
            c = found.wasteClass;
            return true;
        }

        // Captures up to maxPositions nearest bundle world positions into dest without heap allocations or side effects.
        public int PeekNearestPositions(Vector3 from, WasteClass c, Vector3[] dest, int maxPositions, bool jammedFirst = true)
        {
            EnsureInit();
            if (dest == null || maxPositions <= 0 || dest.Length == 0 || items.Count == 0) return 0;

            int cap = Mathf.Min(maxPositions, Mathf.Min(dest.Length, peekDist.Length));
            int written = 0;

            if (jammedFirst)
            {
                int k = CollectNearestIndices(from, c, true, false, cap);
                for (int i = 0; i < k; i++)
                {
                    Bundle b = items[peekIndex[i]];
                    dest[written++] = new Vector3(b.pos.x, lastWaterY + FloatOffset, b.pos.z);
                }
            }

            if (written < cap)
            {
                int k = CollectNearestIndices(from, c, false, jammedFirst, cap - written);
                for (int i = 0; i < k; i++)
                {
                    Bundle b = items[peekIndex[i]];
                    dest[written++] = new Vector3(b.pos.x, lastWaterY + FloatOffset, b.pos.z);
                }
            }

            return written;
        }

        private int CollectNearestIndices(Vector3 from, WasteClass c, bool requireJammed, bool excludeJammed, int limit)
        {
            int count = 0;
            for (int i = 0; i < items.Count; i++)
            {
                Bundle b = items[i];
                if (b.wasteClass != c) continue;
                if (requireJammed && !b.jammed) continue;
                if (excludeJammed && b.jammed) continue;

                float dx = b.pos.x - from.x, dz = b.pos.z - from.z;
                float d2 = dx * dx + dz * dz;
                if (count == limit && d2 >= peekDist[count - 1]) continue;

                int insert = count < limit ? count++ : limit - 1;
                while (insert > 0 && peekDist[insert - 1] > d2)
                {
                    peekDist[insert] = peekDist[insert - 1];
                    peekIndex[insert] = peekIndex[insert - 1];
                    insert--;
                }
                peekDist[insert] = d2;
                peekIndex[insert] = i;
            }
            return count;
        }

        private int FindNearest(Vector3 from, WasteClass? only, float radius, bool jammedOnly, Vector3 player, float reach)
        {
            int best = -1;
            float bestD = float.MaxValue;
            float radiusSqr = radius * radius, reachSqr = reach * reach;
            for (int i = 0; i < items.Count; i++)
            {
                if (!Matches(items[i], from, only, radiusSqr, jammedOnly, player, reachSqr, out float d2) || d2 >= bestD) continue;
                bestD = d2;
                best = i;
            }
            return best;
        }

        // Drift +Z; a bundle stops before a full slice, before a full-width obstacle, and at Pintu Air (jammed),
        // steers around partial obstacles, and resumes when there is room.
        public void Step(float dt, float waterY, float flowMultiplier)
        {
            EnsureInit();
            lastWaterY = waterY;
            KaliRiverBanks.EnsureBuilt(waterY);
            KaliBundleObstacles.EnsureBuilt(waterY);
            bool rebuildBanks = !KaliRiverBanks.IsTestOverride &&
                Mathf.Abs(waterY - KaliRiverBanks.LastBuiltWaterY) >= KaliBundleObstacles.RescanWaterDeltaY;
            bool rebuildObs = !KaliBundleObstacles.IsTestOverride &&
                Mathf.Abs(waterY - KaliBundleObstacles.LastBuiltWaterY) >= KaliBundleObstacles.RescanWaterDeltaY;
            if (rebuildBanks) KaliRiverBanks.Rebuild(waterY);
            if (rebuildObs) KaliBundleObstacles.Rebuild(waterY);

            int curEdgeVersion = KaliRiverBanks.EdgeVersion;
            float drift = DriftSpeed * flowMultiplier * dt;
            int cap = SliceCap;
            jamCount = 0;
            for (int i = 0; i < items.Count; i++)
            {
                Bundle b = items[i];
                int from = SliceOf(b.pos.z);
                float bankSlow = Mathf.Lerp(1.22f, 0.68f, Mathf.Abs(b.lateral));
                float bundleVar = Mathf.Lerp(0.85f, 1.15f, b.phase / (Mathf.PI * 2f));
                float target = Mathf.Min(BarrierZ, b.pos.z + drift * bankSlow * bundleVar);
                int to = SliceOf(target);
                int blockedIn = -1;
                for (int next = from + 1; next <= to; next++)
                {
                    if (sliceCount[next] < cap) continue;
                    blockedIn = next - 1;
                    break;
                }

                if (blockedIn < 0 && from == to && from + 1 < SliceCount && sliceCount[from + 1] >= cap)
                    blockedIn = from;
                if (blockedIn < 0 && (target >= BarrierZ || (b.jammed && from == SliceCount - 1)))
                    blockedIn = SliceCount - 1;
                if (blockedIn >= 0)
                {
                    to = blockedIn;
                    float sliceMin = SourceZ + to * SliceLen;
                    float sliceMax = Mathf.Min(BarrierZ, sliceMin + SliceLen - 0.01f);
                    float slotZ = Mathf.Lerp(sliceMin + 0.08f, sliceMax, b.phase / (Mathf.PI * 2f));
                    // Upstream of the gate slice a packed bundle eases back to its slot, so jams spread evenly instead of
                    // piling at the slice edge (which draws as a row every 2 m).
                    float hold = to < SliceCount - 1 ? Mathf.Max(slotZ, b.pos.z - drift) : Mathf.Max(b.pos.z, slotZ);
                    target = Mathf.Clamp(Mathf.Min(target, hold), sliceMin + 0.001f, sliceMax);
                }

                float prevLat = b.lateral;
                if (blockedIn < 0)
                {
                    float swirl = Mathf.Sin(b.pos.z * 0.14f + b.phase * 1.7f) * 0.055f * dt * flowMultiplier;
                    b.lateral = Mathf.Clamp(b.lateral + swirl, -1f, 1f);
                }

                bool hitObstacle = KaliBundleObstacles.ResolveStep(b.pos.z, target, b.phase, ref b.lateral, out float obsZ, out bool latChanged);
                if (hitObstacle)
                {
                    target = obsZ;
                    to = SliceOf(target);
                    blockedIn = to;
                }

                if (to != from)
                {
                    sliceCount[from]--;
                    sliceCount[to]++;
                }
                bool edgeChanged = b.edgeVersion != curEdgeVersion;
                bool swirlChanged = b.lateral != prevLat;
                if (target != b.pos.z || latChanged || swirlChanged || edgeChanged)
                {
                    b.pos = ChannelPoint(target, b.lateral * 0.5f + 0.5f);
                    b.edgeVersion = curEdgeVersion;
                }
                b.jammed = blockedIn >= 0;
                if (b.jammed) jamCount++;
                items[i] = b;
            }
            if (Time.time < pushUntil) ApplyHullPush();
        }

        // Wesley 7 Dec: the sampan's hull shoves floating bundles aside instead of sailing through them.
        // The player sets the hull as a capsule (bow, stern, radius) each frame it rides; it lapses 0.2 s later.
        private static Vector3 pushBow, pushStern;
        private static float pushRadius, pushUntil = -1f;

        public static void PushFromHull(Vector3 bow, Vector3 stern, float radius)
        {
            pushBow = bow;
            pushStern = stern;
            pushRadius = radius;
            pushUntil = Time.time + 0.2f;
        }

        private void ApplyHullPush()
        {
            Vector2 a = new Vector2(pushBow.x, pushBow.z);
            Vector2 ab = new Vector2(pushStern.x - pushBow.x, pushStern.z - pushBow.z);
            float len2 = Mathf.Max(0.0001f, ab.sqrMagnitude);
            Vector2 side = new Vector2(-ab.y, ab.x).normalized;
            int edgeVersion = KaliRiverBanks.EdgeVersion;
            for (int i = 0; i < items.Count; i++)
            {
                Bundle b = items[i];
                Vector2 p = new Vector2(b.pos.x, b.pos.z);
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
                Vector2 d = p - (a + ab * t);
                float dist = d.magnitude;
                if (dist >= pushRadius) continue;
                d = dist > 0.001f ? d / dist : side * (b.phase < Mathf.PI ? 1f : -1f); // dead centre: pick a side
                Vector2 q = p + d * (pushRadius - dist);
                float z = Mathf.Clamp(q.y, SourceZ, BarrierZ);
                int from = SliceOf(b.pos.z), to = SliceOf(z);
                if (from != to)
                {
                    sliceCount[from]--;
                    sliceCount[to]++;
                }
                b.lateral = LateralOfX(z, q.x); // clamps at the bank, so trash never leaves the water
                b.pos = ChannelPoint(z, b.lateral * 0.5f + 0.5f);
                b.edgeVersion = edgeVersion;
                items[i] = b;
            }
        }

        // Instanced draw for one camera (null = Camera.main). Near bundles first, then an even sample of visible far bundles.
        public void Draw(Camera cam)
        {
            EnsureInit();
            if (cam == null) cam = Camera.main;
            if (cam == null || variants == null || items.Count == 0) return;

            if (buffers == null || buffers.Length != variants.Length)
            {
                buffers = new Matrix4x4[variants.Length][];
                for (int v = 0; v < variants.Length; v++) buffers[v] = new Matrix4x4[BatchSize];
                fills = new int[variants.Length];
            }
            System.Array.Clear(fills, 0, fills.Length);

            GeometryUtility.CalculateFrustumPlanes(cam, planes);
            Vector3 camPos = cam.transform.position;
            float nearSqr = NearDrawDist * NearDrawDist;
            float farSqr = cam.farClipPlane * cam.farClipPlane;
            float time = Time.time;
            int cap = Mathf.Max(1, SliceCap);
            int drawn = 0, visibleFar = 0, farSample = 0;

            for (int pass = 0; pass < 2 && drawn < maxDrawn; pass++)
            {
                int farBudget = Mathf.Min(visibleFar, maxDrawn - drawn);
                if (pass == 1 && farBudget == 0) break;
                for (int i = 0; i < items.Count; i++)
                {
                    if (drawn >= maxDrawn) break;
                    Bundle b = items[i];
                    if (b.variant < 0 || b.variant >= variants.Length) continue;

                    float dx = b.pos.x - camPos.x, dz = b.pos.z - camPos.z;
                    float d2 = dx * dx + dz * dz;
                    if (d2 > farSqr) continue;
                    bool near = d2 <= nearSqr;
                    if (near && pass == 1) continue;

                    float pack = sliceCount != null ? SmoothPack(b.pos.z, cap) : 0f;
                    float nearGate = Mathf.Clamp01((b.pos.z - (BarrierZ - 8f)) / 8f);
                    float mound = (pack > 0.35f || nearGate > 0.01f)
                        ? Mathf.Max(pack * 0.6f, nearGate) * 0.60f * Mathf.Abs(Mathf.Sin(b.phase * 3.7f))
                        : 0f;
                    float tiltScale = mound > 0f ? Mathf.Clamp01(mound / 0.35f) : 0f;
                    float pitch = tiltScale > 0f ? Mathf.Sin(b.phase * 2.3f) * 14f * tiltScale : 0f;
                    float roll = tiltScale > 0f ? Mathf.Cos(b.phase * 3.1f) * 14f * tiltScale : 0f;

                    Vector3 p = new Vector3(
                        b.pos.x,
                        lastWaterY + FloatOffset + mound + Mathf.Sin(time * BobSpeed + b.phase) * BobAmplitude,
                        b.pos.z);
                    if (!GeometryUtility.TestPlanesAABB(planes, new Bounds(p, Vector3.one * b.scale * 2f))) continue;
                    if (!near)
                    {
                        if (pass == 0) { visibleFar++; continue; }
                        farSample += farBudget;
                        if (farSample < visibleFar) continue;
                        farSample -= visibleFar;
                    }

                    int v = b.variant;
                    buffers[v][fills[v]++] = Matrix4x4.TRS(p, Quaternion.Euler(pitch, b.yaw, roll), Vector3.one * b.scale);
                    drawn++;
                    if (fills[v] == BatchSize)
                    {
                        Flush(v, BatchSize);
                        fills[v] = 0;
                    }
                }
            }

            for (int v = 0; v < variants.Length; v++)
            {
                if (fills[v] > 0) Flush(v, fills[v]);
            }
        }

        // Fill blended between neighbouring slice centres, so the heap height does not step every 2 m.
        private float SmoothPack(float z, int cap)
        {
            float u = (z - SourceZ) / SliceLen - 0.5f;
            int s0 = Mathf.Clamp(Mathf.FloorToInt(u), 0, SliceCount - 1), s1 = Mathf.Min(s0 + 1, SliceCount - 1);
            return Mathf.Clamp01(Mathf.Lerp(sliceCount[s0], sliceCount[s1], Mathf.Clamp01(u - s0)) / cap);
        }

        private void Flush(int v, int count)
        {
            Variant vr = variants[v];
            Graphics.DrawMeshInstanced(vr.mesh, 0, vr.material, buffers[v], count, null, ShadowCastingMode.Off, false, 0, null);
        }

        private void Add(WasteClass c, Vector3 p)
        {
            KaliRiverBanks.EnsureBuilt(lastWaterY);
            KaliBundleObstacles.EnsureBuilt(lastWaterY);
            KaliBundleObstacles.ResolveSpawnPoint(p.x, p.z, out float sx, out float sz);
            p = new Vector3(sx, 0f, sz);

            int v = PickVariant(c);
            items.Add(new Bundle
            {
                pos = p,
                lateral = LateralOfX(p.z, p.x),
                yaw = Random.value * 360f,
                phase = Random.value * Mathf.PI * 2f,
                scale = v >= 0 ? variants[v].scale * Random.Range(0.9f, 1.1f) : 1f,
                variant = v,
                edgeVersion = KaliRiverBanks.EdgeVersion,
                wasteClass = c,
            });
            sliceCount[SliceOf(p.z)]++;
            classCount[(int)c]++;
        }

        public void GetSliceXBoundsForTest(int slice, out float minX, out float maxX, out int count)
        {
            EnsureInit();
            minX = float.MaxValue;
            maxX = float.MinValue;
            count = 0;
            for (int i = 0; i < items.Count; i++)
            {
                Bundle b = items[i];
                if (SliceOf(b.pos.z) != slice) continue;
                float x = b.pos.x;
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                count++;
            }
        }

        public bool AnyBundleOutsideBanks(float tolerance = 0.01f)
        {
            EnsureInit();
            for (int i = 0; i < items.Count; i++)
            {
                Bundle b = items[i];
                KaliRiverBanks.GetEdges(b.pos.z, out float left, out float right);
                if (b.pos.x < left - tolerance || b.pos.x > right + tolerance) return true;
            }
            return false;
        }

        public bool AnyBundleInsideObstacle()
        {
            EnsureInit();
            for (int i = 0; i < items.Count; i++)
            {
                Bundle b = items[i];
                if (KaliBundleObstacles.ContainsPoint(SliceOf(b.pos.z), b.pos.x, b.pos.z)) return true;
            }
            return false;
        }

        public void GetZBoundsForTest(out float minZ, out float maxZ, out int countInBand, float bandMinZ, float bandMaxZ)
        {
            EnsureInit();
            minZ = float.MaxValue;
            maxZ = float.MinValue;
            countInBand = 0;
            for (int i = 0; i < items.Count; i++)
            {
                float z = items[i].pos.z;
                if (z < minZ) minZ = z;
                if (z > maxZ) maxZ = z;
                if (z >= bandMinZ && z <= bandMaxZ) countInBand++;
            }
        }

        private void Remove(int index)
        {
            Bundle taken = items[index];
            sliceCount[SliceOf(taken.pos.z)]--;
            classCount[(int)taken.wasteClass]--;
            if (taken.jammed) jamCount--;
            int last = items.Count - 1;
            items[index] = items[last];
            items.RemoveAt(last);
        }

        // Reservoir sampling over matching variants: no allocation.
        private int PickVariant(WasteClass c)
        {
            if (variants == null) return -1;
            int n = 0, pick = -1;
            for (int v = 0; v < variants.Length; v++)
            {
                if (variants[v].wasteClass != c || variants[v].mesh == null || variants[v].material == null) continue;
                n++;
                if (Random.Range(0, n) == 0) pick = v;
            }
            return pick;
        }

        private int SliceCap => Mathf.CeilToInt(Capacity / (float)SliceCount);

        public static int SliceOf(float z) => Mathf.Clamp(Mathf.FloorToInt((z - SourceZ) / SliceLen), 0, SliceCount - 1);

        public static float XOfLateral01(float z, float lateral01)
        {
            KaliRiverBanks.GetEdges(z, out float left, out float right);
            return Mathf.Lerp(left, right, lateral01);
        }

        public static float LateralOfX(float z, float x)
        {
            KaliRiverBanks.GetEdges(z, out float left, out float right);
            float hw = Mathf.Max(0.05f, (right - left) * 0.5f);
            float cx = (left + right) * 0.5f;
            return Mathf.Clamp((x - cx) / hw, -1f, 1f);
        }

        public static float ChannelCenterX(float z)
        {
            KaliRiverBanks.GetEdges(z, out float left, out float right);
            return (left + right) * 0.5f;
        }

        public static float ChannelHalfWidth(float z)
        {
            KaliRiverBanks.GetEdges(z, out float left, out float right);
            return Mathf.Max(0.05f, (right - left) * 0.5f);
        }

        private static Vector3 ChannelPoint(float z, float lateral01) =>
            new Vector3(XOfLateral01(z, lateral01), 0f, z);
    }
}
