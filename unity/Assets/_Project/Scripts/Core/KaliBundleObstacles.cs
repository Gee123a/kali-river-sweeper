using System;
using System.Collections.Generic;
using UnityEngine;
using KaliRiverSweeper.Player;

namespace KaliRiverSweeper.Core
{
    /// <summary>
    /// Cached XZ obstacle footprints in the river channel, indexed by KaliBundleField's 2 m Z slices.
    /// Scanned once via Physics.OverlapBoxNonAlloc (or refreshed via Rebuild); Step/Add queries allocate zero heap memory.
    /// </summary>
    public static class KaliBundleObstacles
    {
        public struct Footprint
        {
            public float minX;
            public float maxX;
            public float minZ;
            public float maxZ;

            public Footprint(float minX, float maxX, float minZ, float maxZ)
            {
                this.minX = minX;
                this.maxX = maxX;
                this.minZ = minZ;
                this.maxZ = maxZ;
            }
        }

        private struct Interval
        {
            public float minLat;
            public float maxLat;
            public float minZ;
            public float maxZ;
        }

        public const float Margin = 0.25f;
        public const float RescanWaterDeltaY = 0.25f;
        private const float WaterBand = 0.3f;
        private const float WideMeshThreshold = 4f;
        private const float MeshCellSize = 0.5f;
        private const float EdgeClearanceM = 0.02f;
        private const float FullBlockLookahead = 0.30f;
        private const float ChannelHalfLimitX = 30f;

        private static bool built;
        private static bool testOverride;
        private static float lastBuiltWaterY;
        private static int rebuildCount;
        private static Footprint[] footprints = Array.Empty<Footprint>();
        private static int[][] sliceIndices;

        private static Collider[] overlapBuf = new Collider[512];
        private static readonly Collider[] probeBuf = new Collider[32];
        private static readonly Interval[] intervalBuf = new Interval[64];

        // Scratch arrays for wide concave MeshCollider decomposition (used only during Rebuild/ScanScene).
        private static bool[] gridOcc = Array.Empty<bool>();
        private static bool[] gridVisited = Array.Empty<bool>();
        private static int[] gridQueue = Array.Empty<int>();
        private static float[] gridMinX = Array.Empty<float>();
        private static float[] gridMaxX = Array.Empty<float>();
        private static float[] gridMinZ = Array.Empty<float>();
        private static float[] gridMaxZ = Array.Empty<float>();

        public static bool HasAny => footprints.Length > 0;
        public static int FootprintCount => footprints.Length;
        public static float LastBuiltWaterY => lastBuiltWaterY;
        public static int RebuildCount => rebuildCount;
        public static bool IsTestOverride => testOverride;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            testOverride = false;
            built = false;
            lastBuiltWaterY = 0f;
            rebuildCount = 0;
            footprints = Array.Empty<Footprint>();
            sliceIndices = null;
        }

        /// <summary>
        /// Clears cached scene footprints on run start or restart unless a SetFootprintsForTest override is active.
        /// </summary>
        public static void ResetForNewRun()
        {
            if (testOverride) return;
            built = false;
            lastBuiltWaterY = 0f;
            rebuildCount = 0;
            footprints = Array.Empty<Footprint>();
            ClearSliceTable();
        }

        public static void EnsureBuilt(float waterY = 0f)
        {
            if (built) return;
            testOverride = false;
            built = true;
            ScanScene(waterY);
        }

        /// <summary>
        /// Explicit scene rescan at waterY; clears any active SetFootprintsForTest override.
        /// </summary>
        public static void Rebuild(float waterY = 0f)
        {
            testOverride = false;
            built = true;
            ScanScene(waterY);
        }

        /// <summary>
        /// Edit-mode / QA hook to inject deterministic footprints without depending on a loaded Unity scene.
        /// Pass null or an empty array to clear obstacles while keeping the test override active.
        /// Automatic flood-level rescans in KaliBundleField.Step and run-reset clears do not wipe an active
        /// override; call ClearTestOverride() or Rebuild(waterY) explicitly to return to scene scanning.
        /// </summary>
        public static void SetFootprintsForTest(Footprint[] testFootprints)
        {
            testOverride = true;
            built = true;
            if (testFootprints == null || testFootprints.Length == 0)
            {
                footprints = Array.Empty<Footprint>();
                ClearSliceTable();
                return;
            }
            var list = new List<Footprint>(testFootprints.Length);
            for (int i = 0; i < testFootprints.Length; i++)
            {
                Footprint fp = testFootprints[i];
                if (fp.maxX > fp.minX && fp.maxZ > fp.minZ) list.Add(fp);
            }
            IndexFootprints(list);
        }

        /// <summary>
        /// Clears any test override and forces the next EnsureBuilt/Step to re-scan the active scene.
        /// </summary>
        public static void ClearTestOverride()
        {
            testOverride = false;
            built = false;
            lastBuiltWaterY = 0f;
            rebuildCount = 0;
            footprints = Array.Empty<Footprint>();
            ClearSliceTable();
        }

        public static int SliceFootprintCount(int slice)
        {
            if (sliceIndices == null || slice < 0 || slice >= sliceIndices.Length) return 0;
            return sliceIndices[slice].Length;
        }

        public static Footprint GetSliceFootprint(int slice, int index)
        {
            return footprints[sliceIndices[slice][index]];
        }

        public static bool ContainsPoint(int slice, float x, float z)
        {
            if (!HasAny || sliceIndices == null || slice < 0 || slice >= sliceIndices.Length) return false;
            int[] idx = sliceIndices[slice];
            for (int i = 0; i < idx.Length; i++)
            {
                Footprint fp = footprints[idx[i]];
                if (x >= fp.minX && x <= fp.maxX && z >= fp.minZ && z <= fp.maxZ) return true;
            }
            return false;
        }

        internal static void ResolveSpawnPoint(float x, float z, out float outX, out float outZ)
        {
            z = Mathf.Clamp(z, KaliBundleField.SourceZ, KaliBundleField.BarrierZ - 0.01f);
            float cx0 = ChannelCenterX(z), hw0 = ChannelHalfWidth(z);
            x = Mathf.Clamp(x, cx0 - hw0, cx0 + hw0);

            if (!HasAny || !ContainsPoint(SliceOf(z), x, z))
            {
                outX = x;
                outZ = z;
                return;
            }

            // Up to 4 re-picks with small local offsets inside the channel.
            for (int attempt = 0; attempt < 4; attempt++)
            {
                float rz = Mathf.Clamp(z + (UnityEngine.Random.value - 0.5f) * 2.5f, KaliBundleField.SourceZ, KaliBundleField.BarrierZ - 0.01f);
                float rcx = ChannelCenterX(rz), rhw = ChannelHalfWidth(rz);
                float rx = Mathf.Clamp(x + (UnityEngine.Random.value - 0.5f) * 4f, rcx - rhw, rcx + rhw);
                if (!ContainsPoint(SliceOf(rz), rx, rz))
                {
                    outX = rx;
                    outZ = rz;
                    return;
                }
            }

            // Deterministic push to nearest free lateral edge at z, or upstream/downstream if full-width.
            if (TryPushOutLaterally(x, z, out outX))
            {
                outZ = z;
                return;
            }

            FindZSpanAtPoint(SliceOf(z), x, z, out float spanMinZ, out float spanMaxZ);
            float altZ = spanMinZ - 0.05f;
            if (altZ < KaliBundleField.SourceZ) altZ = Mathf.Min(KaliBundleField.BarrierZ - 0.01f, spanMaxZ + 0.05f);
            float acx = ChannelCenterX(altZ), ahw = ChannelHalfWidth(altZ);
            float ax = Mathf.Clamp(x, acx - ahw, acx + ahw);
            if (!TryPushOutLaterally(ax, altZ, out outX)) outX = ax;
            outZ = altZ;
        }

        internal static bool ResolveStep(float oldZ, float targetZ, float phase, ref float lateral, out float resolvedZ, out bool lateralChanged)
        {
            resolvedZ = targetZ;
            lateralChanged = false;
            if (!HasAny) return false;

            float lookZ = Mathf.Min(KaliBundleField.BarrierZ, resolvedZ + FullBlockLookahead);
            int startSlice = SliceOf(oldZ);
            int endSlice = SliceOf(lookZ);
            float phaseFrac = Mathf.Clamp01(phase / (Mathf.PI * 2f));
            bool blockedFullWidth = false;

            for (int s = startSlice; s <= endSlice; s++)
            {
                int[] idx = sliceIndices != null && s >= 0 && s < sliceIndices.Length ? sliceIndices[s] : null;
                if (idx == null || idx.Length == 0) continue;

                // 1. Check for any Z-plane in this slice within lookahead where merged obstacles span the whole usable width.
                if (TryFindFullWidthStopZ(idx, oldZ, resolvedZ, phaseFrac, out float stopZ))
                {
                    if (oldZ < stopZ && resolvedZ < stopZ)
                    {
                        // Not at stopZ yet; allow unobstructed drift up to stopZ.
                    }
                    else
                    {
                        resolvedZ = oldZ < stopZ ? Mathf.Min(resolvedZ, stopZ) : Mathf.Max(KaliBundleField.SourceZ, stopZ);
                        blockedFullWidth = true;
                        break;
                    }
                }

                // 2. Partial-width deflection for obstacles actually crossed between oldZ and resolvedZ.
                if (DeflectLateralInSlice(idx, oldZ, resolvedZ, phaseFrac, ref lateral))
                {
                    lateralChanged = true;
                }
            }

            // If we clamped back onto stopZ or another footprint, ensure final point is outside any footprint at resolvedZ.
            int finalSlice = SliceOf(resolvedZ);
            if (finalSlice >= 0 && sliceIndices != null && finalSlice < sliceIndices.Length)
            {
                int[] finalIdx = sliceIndices[finalSlice];
                if (finalIdx.Length > 0 && DeflectLateralInSlice(finalIdx, resolvedZ, resolvedZ, phaseFrac, ref lateral))
                {
                    lateralChanged = true;
                }
            }

            return blockedFullWidth;
        }

        private static bool TryPushOutLaterally(float x, float z, out float resolvedX)
        {
            resolvedX = x;
            int slice = SliceOf(z);
            if (sliceIndices == null || slice < 0 || slice >= sliceIndices.Length) return true;
            int[] idx = sliceIndices[slice];
            if (idx.Length == 0) return true;

            int count = GatherIntervalsForZRange(idx, z, z, z);
            if (count == 0) return true;
            int merged = SortAndMergeIntervals(count);

            float cx = ChannelCenterX(z);
            float hw = Mathf.Max(0.05f, ChannelHalfWidth(z));
            float lat = Mathf.Clamp((x - cx) / hw, -1f, 1f);
            float passLat = EdgeClearanceM / hw;

            int hit = FindContainingInterval(merged, lat);
            if (hit < 0)
            {
                resolvedX = cx + lat * hw;
                return true;
            }

            if (!TryChooseEscapeLateral(merged, hit, lat, passLat, 0.25f * passLat, out float nextLat))
            {
                return false;
            }

            resolvedX = cx + nextLat * hw;
            return true;
        }

        private static bool TryFindFullWidthStopZ(int[] idx, float oldZ, float resolvedZ, float phaseFrac, out float stopZ)
        {
            stopZ = float.MaxValue;
            float maxCheckZ = Mathf.Min(KaliBundleField.BarrierZ, resolvedZ + FullBlockLookahead);
            float minCheckZ = oldZ - FullBlockLookahead;
            bool found = false;

            for (int i = 0; i < idx.Length; i++)
            {
                Footprint fp = footprints[idx[i]];
                if (fp.maxZ < oldZ || fp.minZ > maxCheckZ || fp.minZ < minCheckZ) continue;

                // Evaluate all obstacles active right at this obstacle's leading Z plane.
                float planeZ = Mathf.Clamp(fp.minZ + 0.002f, KaliBundleField.SourceZ, KaliBundleField.BarrierZ);
                int count = GatherIntervalsForZRange(idx, fp.minZ, planeZ, planeZ);
                if (count == 0) continue;
                int merged = SortAndMergeIntervals(count);

                float hw = Mathf.Max(0.05f, ChannelHalfWidth(planeZ));
                float passLat = EdgeClearanceM / hw;
                if (SpansWholeChannel(merged, passLat))
                {
                    float candidateStop = Mathf.Max(KaliBundleField.SourceZ, fp.minZ - (0.03f + phaseFrac * 0.25f));
                    if (candidateStop < stopZ)
                    {
                        stopZ = candidateStop;
                        found = true;
                    }
                }
            }

            return found;
        }

        private static bool DeflectLateralInSlice(int[] idx, float oldZ, float resolvedZ, float phaseFrac, ref float lateral)
        {
            int count = GatherIntervalsForZRange(idx, oldZ, resolvedZ, resolvedZ);
            if (count == 0) return false;
            int merged = SortAndMergeIntervals(count);

            int hit = FindContainingInterval(merged, lateral);
            if (hit < 0) return false;

            Interval iv = intervalBuf[hit];
            float evalZ = Mathf.Clamp(resolvedZ, iv.minZ, iv.maxZ);
            float hw = Mathf.Max(0.05f, ChannelHalfWidth(evalZ));
            float passLat = EdgeClearanceM / hw;
            float hugLat = (EdgeClearanceM + phaseFrac * 0.45f) / hw;

            if (!TryChooseEscapeLateral(merged, hit, lateral, passLat, hugLat, out float nextLat))
            {
                return false;
            }

            lateral = nextLat;
            return true;
        }

        private static int GatherIntervalsForZRange(int[] idx, float rangeMinZ, float rangeMaxZ, float evalRefZ)
        {
            int count = 0;
            for (int i = 0; i < idx.Length && count < intervalBuf.Length; i++)
            {
                Footprint fp = footprints[idx[i]];
                if (fp.maxZ < rangeMinZ || fp.minZ > rangeMaxZ) continue;
                float evalZ = Mathf.Clamp(evalRefZ, fp.minZ, fp.maxZ);
                float cx = ChannelCenterX(evalZ);
                float hw = Mathf.Max(0.05f, ChannelHalfWidth(evalZ));
                intervalBuf[count++] = new Interval
                {
                    minLat = (fp.minX - cx) / hw,
                    maxLat = (fp.maxX - cx) / hw,
                    minZ = fp.minZ,
                    maxZ = fp.maxZ
                };
            }
            return count;
        }

        private static int SortAndMergeIntervals(int count)
        {
            for (int i = 1; i < count; i++)
            {
                Interval key = intervalBuf[i];
                int j = i - 1;
                while (j >= 0 && intervalBuf[j].minLat > key.minLat)
                {
                    intervalBuf[j + 1] = intervalBuf[j];
                    j--;
                }
                intervalBuf[j + 1] = key;
            }

            int m = 0;
            for (int i = 0; i < count; i++)
            {
                Interval cur = intervalBuf[i];
                if (m == 0 || cur.minLat > intervalBuf[m - 1].maxLat + 0.005f)
                {
                    intervalBuf[m++] = cur;
                }
                else
                {
                    Interval prev = intervalBuf[m - 1];
                    if (cur.maxLat > prev.maxLat) prev.maxLat = cur.maxLat;
                    if (cur.minZ < prev.minZ) prev.minZ = cur.minZ;
                    if (cur.maxZ > prev.maxZ) prev.maxZ = cur.maxZ;
                    intervalBuf[m - 1] = prev;
                }
            }
            return m;
        }

        private static int FindContainingInterval(int mergedCount, float lateral)
        {
            for (int i = 0; i < mergedCount; i++)
            {
                if (lateral >= intervalBuf[i].minLat && lateral <= intervalBuf[i].maxLat) return i;
            }
            return -1;
        }

        private static bool SpansWholeChannel(int mergedCount, float passLat)
        {
            float cursor = -1f;
            for (int i = 0; i < mergedCount; i++)
            {
                if (intervalBuf[i].minLat - cursor >= passLat) return false;
                if (intervalBuf[i].maxLat > cursor) cursor = intervalBuf[i].maxLat;
                if (1f - cursor < passLat) return true;
            }
            return 1f - cursor < passLat;
        }

        private static bool TryChooseEscapeLateral(int mergedCount, int hit, float lateral, float passLat, float hugLat, out float nextLat)
        {
            Interval iv = intervalBuf[hit];
            float leftBound = hit > 0 ? intervalBuf[hit - 1].maxLat + passLat : -1f;
            float rightBound = hit + 1 < mergedCount ? intervalBuf[hit + 1].minLat - passLat : 1f;
            float leftGap = iv.minLat - leftBound;
            float rightGap = rightBound - iv.maxLat;

            bool canLeft = leftGap >= passLat;
            bool canRight = rightGap >= passLat;
            if (!canLeft && !canRight)
            {
                nextLat = lateral;
                return false;
            }

            bool pickRight;
            if (canLeft && canRight)
            {
                float distLeft = lateral - iv.minLat;
                float distRight = iv.maxLat - lateral;
                if (Mathf.Abs(distLeft - distRight) <= 0.04f) pickRight = rightGap >= leftGap;
                else pickRight = distRight < distLeft;
            }
            else
            {
                pickRight = canRight;
            }

            if (pickRight)
            {
                float target = iv.maxLat + Mathf.Min(hugLat, rightGap * 0.8f);
                nextLat = Mathf.Clamp(target, iv.maxLat + passLat, rightBound);
            }
            else
            {
                float target = iv.minLat - Mathf.Min(hugLat, leftGap * 0.8f);
                nextLat = Mathf.Clamp(target, leftBound, iv.minLat - passLat);
            }
            return true;
        }

        private static void FindZSpanAtPoint(int slice, float x, float z, out float minZ, out float maxZ)
        {
            minZ = z;
            maxZ = z;
            if (sliceIndices == null || slice < 0 || slice >= sliceIndices.Length) return;
            int[] idx = sliceIndices[slice];
            for (int i = 0; i < idx.Length; i++)
            {
                Footprint fp = footprints[idx[i]];
                if (fp.maxZ < z || fp.minZ > z) continue;
                if (fp.minZ < minZ) minZ = fp.minZ;
                if (fp.maxZ > maxZ) maxZ = fp.maxZ;
            }
        }

        private static void ScanScene(float waterY)
        {
            KaliRiverBanks.EnsureBuilt(waterY);
            Vector3 center = new Vector3(0f, waterY, (KaliBundleField.SourceZ + KaliBundleField.BarrierZ) * 0.5f);
            Vector3 halfExtents = new Vector3(
                ChannelHalfLimitX,
                WaterBand + 0.05f,
                (KaliBundleField.BarrierZ - KaliBundleField.SourceZ) * 0.5f + 2f);

            int hitCount = Physics.OverlapBoxNonAlloc(center, halfExtents, overlapBuf, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            if (hitCount == overlapBuf.Length && overlapBuf.Length < 2048)
            {
                overlapBuf = new Collider[overlapBuf.Length * 2];
                hitCount = Physics.OverlapBoxNonAlloc(center, halfExtents, overlapBuf, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            }

            var list = new List<Footprint>(64);
            for (int i = 0; i < hitCount; i++)
            {
                Collider col = overlapBuf[i];
                overlapBuf[i] = null;
                if (!ShouldIncludeCollider(col, waterY)) continue;

                Bounds b = col.bounds;
                if (col is MeshCollider mc && !mc.convex && (b.size.x > WideMeshThreshold || b.size.z > WideMeshThreshold))
                {
                    ExtractWideMeshColliderFootprints(mc, b, waterY, list);
                }
                else
                {
                    var fp = new Footprint(b.min.x - Margin, b.max.x + Margin, b.min.z - Margin, b.max.z + Margin);
                    if (OverlapsRiverChannel(in fp)) list.Add(fp);
                }
            }

            IndexFootprints(list);
            lastBuiltWaterY = waterY;
            rebuildCount++;
        }

        private static bool ShouldIncludeCollider(Collider col, float waterY)
        {
            if (col == null || !col.enabled || !col.gameObject.activeInHierarchy || col.isTrigger) return false;
            // TerrainCollider is matched by name: the project has no Terrain Physics module reference.
            if (col is CharacterController || col.GetType().Name == "TerrainCollider") return false;

            Rigidbody rb = col.attachedRigidbody;
            if (rb != null && !rb.isKinematic) return false;

            if (col.GetComponentInParent<KaliPlayerController>() != null) return false;
            if (col.GetComponentInParent<CharacterController>() != null) return false;
            if (col.GetComponentInParent<KaliAmbientNpc>() != null) return false;
            if (col.GetComponentInParent<KaliNpcInteractable>() != null) return false;
            if (col.GetComponentInParent<RiverTrashItem>() != null) return false;
            if (col.GetComponentInParent<RiverFlowBuoyancy>() != null) return false;

            Transform t = col.transform;
            while (t != null)
            {
                string n = t.name;
                if (IsExcludedName(n)) return false;
                t = t.parent;
            }

            Bounds b = col.bounds;
            if (b.size.x <= 0.001f || b.size.z <= 0.001f) return false;
            if (b.min.y > waterY + WaterBand || b.max.y < waterY - WaterBand) return false;
            if (b.max.z < KaliBundleField.SourceZ - Margin || b.min.z > KaliBundleField.BarrierZ + Margin) return false;

            return true;
        }

        private static bool IsExcludedName(string n)
        {
            if (string.IsNullOrEmpty(n)) return false;
            if (n.StartsWith("Ground", StringComparison.OrdinalIgnoreCase)) return true;
            if (n.StartsWith("PlayBoundary", StringComparison.OrdinalIgnoreCase)) return true;
            if (n.StartsWith("PF_Tool_", StringComparison.OrdinalIgnoreCase)) return true;
            if (n.StartsWith("NPC_", StringComparison.OrdinalIgnoreCase)) return true;
            if (n.StartsWith("Jembatan_Daun_", StringComparison.OrdinalIgnoreCase)) return true;
            if (n.IndexOf("Terrain", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (n.IndexOf("Bank", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (n.IndexOf("WaterSurface", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (n.IndexOf("Gunung", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (n.IndexOf("Sampah", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (n.IndexOf("Trash", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        private static void ExtractWideMeshColliderFootprints(MeshCollider mc, Bounds b, float waterY, List<Footprint> outList)
        {
            float gx0 = Mathf.Max(b.min.x, -ChannelHalfLimitX);
            float gx1 = Mathf.Min(b.max.x, ChannelHalfLimitX);
            float gz0 = Mathf.Max(b.min.z, KaliBundleField.SourceZ - Margin);
            float gz1 = Mathf.Min(b.max.z, KaliBundleField.BarrierZ + Margin);
            if (gx1 <= gx0 || gz1 <= gz0) return;

            int cols = Mathf.Clamp(Mathf.CeilToInt((gx1 - gx0) / MeshCellSize), 1, 256);
            int rows = Mathf.Clamp(Mathf.CeilToInt((gz1 - gz0) / MeshCellSize), 1, 256);
            int total = cols * rows;
            if (total > 4096)
            {
                float scale = Mathf.Sqrt(total / 4096f);
                cols = Mathf.Max(1, Mathf.FloorToInt(cols / scale));
                rows = Mathf.Max(1, Mathf.FloorToInt(rows / scale));
                total = cols * rows;
            }

            float cellW = (gx1 - gx0) / cols;
            float cellH = (gz1 - gz0) / rows;
            EnsureGridBuffers(total);
            Array.Clear(gridOcc, 0, total);
            Array.Clear(gridVisited, 0, total);

            float bandMinY = waterY - WaterBand;
            float bandMaxY = waterY + WaterBand;

            Mesh mesh = mc.sharedMesh;
            if (mesh != null && mesh.isReadable)
            {
                FillGridFromReadableMesh(mc.transform, mesh, bandMinY, bandMaxY, gx0, gz0, cellW, cellH, cols, rows);
            }
            else
            {
                FillGridFromPhysicsProbe(mc, waterY, gx0, gz0, cellW, cellH, cols, rows);
            }

            // 8-connected flood-fill of occupied grid cells into clean axis-aligned footprints.
            for (int r0 = 0; r0 < rows; r0++)
            {
                for (int c0 = 0; c0 < cols; c0++)
                {
                    int start = r0 * cols + c0;
                    if (!gridOcc[start] || gridVisited[start]) continue;

                    gridVisited[start] = true;
                    int head = 0, tail = 0;
                    gridQueue[tail++] = start;

                    float compMinX = gridMinX[start], compMaxX = gridMaxX[start];
                    float compMinZ = gridMinZ[start], compMaxZ = gridMaxZ[start];

                    while (head < tail)
                    {
                        int cur = gridQueue[head++];
                        if (gridMinX[cur] < compMinX) compMinX = gridMinX[cur];
                        if (gridMaxX[cur] > compMaxX) compMaxX = gridMaxX[cur];
                        if (gridMinZ[cur] < compMinZ) compMinZ = gridMinZ[cur];
                        if (gridMaxZ[cur] > compMaxZ) compMaxZ = gridMaxZ[cur];

                        int cr = cur / cols;
                        int cc = cur - cr * cols;
                        for (int dr = -1; dr <= 1; dr++)
                        {
                            int nr = cr + dr;
                            if (nr < 0 || nr >= rows) continue;
                            for (int dc = -1; dc <= 1; dc++)
                            {
                                if (dr == 0 && dc == 0) continue;
                                int nc = cc + dc;
                                if (nc < 0 || nc >= cols) continue;
                                int ni = nr * cols + nc;
                                if (!gridOcc[ni] || gridVisited[ni]) continue;
                                gridVisited[ni] = true;
                                gridQueue[tail++] = ni;
                            }
                        }
                    }

                    var fp = new Footprint(compMinX - Margin, compMaxX + Margin, compMinZ - Margin, compMaxZ + Margin);
                    if (OverlapsRiverChannel(in fp)) outList.Add(fp);
                }
            }
        }

        private static void FillGridFromReadableMesh(Transform tf, Mesh mesh, float bandMinY, float bandMaxY,
            float gx0, float gz0, float cellW, float cellH, int cols, int rows)
        {
            Vector3[] verts = mesh.vertices;
            int[] tris = mesh.triangles;
            Matrix4x4 l2w = tf.localToWorldMatrix;

            for (int i = 0; i + 2 < tris.Length; i += 3)
            {
                Vector3 a = l2w.MultiplyPoint3x4(verts[tris[i]]);
                Vector3 b = l2w.MultiplyPoint3x4(verts[tris[i + 1]]);
                Vector3 c = l2w.MultiplyPoint3x4(verts[tris[i + 2]]);

                float triMinY = Mathf.Min(a.y, Mathf.Min(b.y, c.y));
                float triMaxY = Mathf.Max(a.y, Mathf.Max(b.y, c.y));
                if (triMaxY < bandMinY || triMinY > bandMaxY) continue;

                float tMinX = float.MaxValue, tMaxX = float.MinValue;
                float tMinZ = float.MaxValue, tMaxZ = float.MinValue;
                bool any = false;

                AccumulateVertexInBand(a, bandMinY, bandMaxY, ref tMinX, ref tMaxX, ref tMinZ, ref tMaxZ, ref any);
                AccumulateVertexInBand(b, bandMinY, bandMaxY, ref tMinX, ref tMaxX, ref tMinZ, ref tMaxZ, ref any);
                AccumulateVertexInBand(c, bandMinY, bandMaxY, ref tMinX, ref tMaxX, ref tMinZ, ref tMaxZ, ref any);
                AccumulateEdgeCrossings(a, b, bandMinY, bandMaxY, ref tMinX, ref tMaxX, ref tMinZ, ref tMaxZ, ref any);
                AccumulateEdgeCrossings(b, c, bandMinY, bandMaxY, ref tMinX, ref tMaxX, ref tMinZ, ref tMaxZ, ref any);
                AccumulateEdgeCrossings(c, a, bandMinY, bandMaxY, ref tMinX, ref tMaxX, ref tMinZ, ref tMaxZ, ref any);

                if (!any) continue;

                int c0 = Mathf.Clamp(Mathf.FloorToInt((tMinX - gx0) / cellW), 0, cols - 1);
                int c1 = Mathf.Clamp(Mathf.FloorToInt((tMaxX - gx0) / cellW), 0, cols - 1);
                int r0 = Mathf.Clamp(Mathf.FloorToInt((tMinZ - gz0) / cellH), 0, rows - 1);
                int r1 = Mathf.Clamp(Mathf.FloorToInt((tMaxZ - gz0) / cellH), 0, rows - 1);
                if (tMaxX < gx0 || tMinX > gx0 + cols * cellW || tMaxZ < gz0 || tMinZ > gz0 + rows * cellH) continue;

                for (int r = r0; r <= r1; r++)
                {
                    float cellZ0 = gz0 + r * cellH;
                    float cellZ1 = cellZ0 + cellH;
                    float clipMinZ = Mathf.Max(tMinZ, cellZ0);
                    float clipMaxZ = Mathf.Min(tMaxZ, cellZ1);
                    for (int colIdx = c0; colIdx <= c1; colIdx++)
                    {
                        float cellX0 = gx0 + colIdx * cellW;
                        float cellX1 = cellX0 + cellW;
                        float clipMinX = Mathf.Max(tMinX, cellX0);
                        float clipMaxX = Mathf.Min(tMaxX, cellX1);
                        MarkGridCell(r * cols + colIdx, clipMinX, clipMaxX, clipMinZ, clipMaxZ);
                    }
                }
            }
        }

        private static void FillGridFromPhysicsProbe(MeshCollider mc, float waterY,
            float gx0, float gz0, float cellW, float cellH, int cols, int rows)
        {
            Vector3 probeHalf = new Vector3(cellW * 0.52f, WaterBand, cellH * 0.52f);
            for (int r = 0; r < rows; r++)
            {
                float cz = gz0 + (r + 0.5f) * cellH;
                float cxChan = ChannelCenterX(cz);
                float hwLimit = ChannelHalfWidth(cz) + cellW + 1f;
                for (int c = 0; c < cols; c++)
                {
                    float cx = gx0 + (c + 0.5f) * cellW;
                    if (Mathf.Abs(cx - cxChan) > hwLimit) continue;

                    int n = Physics.OverlapBoxNonAlloc(new Vector3(cx, waterY, cz), probeHalf, probeBuf, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
                    for (int k = 0; k < n; k++)
                    {
                        if (probeBuf[k] == mc)
                        {
                            float x0 = gx0 + c * cellW, z0 = gz0 + r * cellH;
                            MarkGridCell(r * cols + c, x0, x0 + cellW, z0, z0 + cellH);
                            break;
                        }
                    }
                }
            }
        }

        private static void AccumulateVertexInBand(Vector3 v, float bandMinY, float bandMaxY,
            ref float minX, ref float maxX, ref float minZ, ref float maxZ, ref bool any)
        {
            if (v.y < bandMinY || v.y > bandMaxY) return;
            IncludePoint(v.x, v.z, ref minX, ref maxX, ref minZ, ref maxZ, ref any);
        }

        private static void AccumulateEdgeCrossings(Vector3 a, Vector3 b, float bandMinY, float bandMaxY,
            ref float minX, ref float maxX, ref float minZ, ref float maxZ, ref bool any)
        {
            float dy = b.y - a.y;
            if (Mathf.Abs(dy) < 1e-6f) return;

            for (int p = 0; p < 2; p++)
            {
                float planeY = p == 0 ? bandMinY : bandMaxY;
                if ((a.y < planeY && b.y > planeY) || (a.y > planeY && b.y < planeY))
                {
                    float t = (planeY - a.y) / dy;
                    IncludePoint(a.x + (b.x - a.x) * t, a.z + (b.z - a.z) * t, ref minX, ref maxX, ref minZ, ref maxZ, ref any);
                }
            }
        }

        private static void IncludePoint(float x, float z, ref float minX, ref float maxX, ref float minZ, ref float maxZ, ref bool any)
        {
            if (!any)
            {
                minX = maxX = x;
                minZ = maxZ = z;
                any = true;
                return;
            }
            if (x < minX) minX = x;
            if (x > maxX) maxX = x;
            if (z < minZ) minZ = z;
            if (z > maxZ) maxZ = z;
        }

        private static void MarkGridCell(int cellIdx, float minX, float maxX, float minZ, float maxZ)
        {
            if (!gridOcc[cellIdx])
            {
                gridOcc[cellIdx] = true;
                gridMinX[cellIdx] = minX;
                gridMaxX[cellIdx] = maxX;
                gridMinZ[cellIdx] = minZ;
                gridMaxZ[cellIdx] = maxZ;
                return;
            }
            if (minX < gridMinX[cellIdx]) gridMinX[cellIdx] = minX;
            if (maxX > gridMaxX[cellIdx]) gridMaxX[cellIdx] = maxX;
            if (minZ < gridMinZ[cellIdx]) gridMinZ[cellIdx] = minZ;
            if (maxZ > gridMaxZ[cellIdx]) gridMaxZ[cellIdx] = maxZ;
        }

        private static void EnsureGridBuffers(int total)
        {
            if (gridOcc.Length >= total) return;
            gridOcc = new bool[total];
            gridVisited = new bool[total];
            gridQueue = new int[total];
            gridMinX = new float[total];
            gridMaxX = new float[total];
            gridMinZ = new float[total];
            gridMaxZ = new float[total];
        }

        private static bool OverlapsRiverChannel(in Footprint fp)
        {
            float z0 = Mathf.Clamp(fp.minZ, KaliBundleField.SourceZ, KaliBundleField.BarrierZ);
            float z1 = Mathf.Clamp(fp.maxZ, KaliBundleField.SourceZ, KaliBundleField.BarrierZ);
            float zm = 0.5f * (z0 + z1);
            return OverlapsChannelAtZ(in fp, z0) || OverlapsChannelAtZ(in fp, zm) || OverlapsChannelAtZ(in fp, z1);
        }

        private static bool OverlapsChannelAtZ(in Footprint fp, float z)
        {
            float cx = ChannelCenterX(z);
            float hw = ChannelHalfWidth(z);
            return fp.maxX >= cx - hw && fp.minX <= cx + hw;
        }

        private static void IndexFootprints(List<Footprint> list)
        {
            footprints = list.Count > 0 ? list.ToArray() : Array.Empty<Footprint>();
            int sliceCount = SliceCount;
            if (sliceIndices == null || sliceIndices.Length != sliceCount) sliceIndices = new int[sliceCount][];

            var buckets = new List<int>[sliceCount];
            for (int s = 0; s < sliceCount; s++) buckets[s] = new List<int>(4);

            for (int i = 0; i < footprints.Length; i++)
            {
                Footprint fp = footprints[i];
                if (fp.maxZ < KaliBundleField.SourceZ || fp.minZ > KaliBundleField.BarrierZ) continue;
                int s0 = SliceOf(Mathf.Max(KaliBundleField.SourceZ, fp.minZ));
                int s1 = SliceOf(Mathf.Min(KaliBundleField.BarrierZ, fp.maxZ));
                for (int s = s0; s <= s1; s++) buckets[s].Add(i);
            }

            for (int s = 0; s < sliceCount; s++)
            {
                sliceIndices[s] = buckets[s].Count > 0 ? buckets[s].ToArray() : Array.Empty<int>();
            }
        }

        private static void ClearSliceTable()
        {
            int sliceCount = SliceCount;
            if (sliceIndices == null || sliceIndices.Length != sliceCount) sliceIndices = new int[sliceCount][];
            for (int s = 0; s < sliceCount; s++) sliceIndices[s] = Array.Empty<int>();
        }

        private static int SliceCount => KaliBundleField.SliceCount;

        private static int SliceOf(float z) => KaliBundleField.SliceOf(z);

        private static float ChannelCenterX(float z) => KaliBundleField.ChannelCenterX(z);

        private static float ChannelHalfWidth(float z) => KaliBundleField.ChannelHalfWidth(z);
    }
}
