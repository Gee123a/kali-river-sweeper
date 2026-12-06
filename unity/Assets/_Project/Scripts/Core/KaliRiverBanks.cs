using System;
using KaliRiverSweeper.Player;
using UnityEngine;

namespace KaliRiverSweeper.Core
{
    /// <summary>
    /// Cached real left/right waterline X edges per 2 m Z slice, measured via downward Physics.RaycastNonAlloc.
    /// Inward bank-to-water scanning ignores piers, moored boats, and overhead decks standing in the channel.
    /// </summary>
    public static class KaliRiverBanks
    {
        public const float SampleStepX = 0.25f;
        public const float SearchHalfSpanX = 20f;
        public const float RayStartOffsetY = 0.30f;
        public const float BankHeightToleranceY = 0.15f;
        public const float EdgeInsetM = 0.60f;
        public const float MinPlausibleWidth = 4f;
        public const float MaxPlausibleWidth = 40f;

        private const float DownRayMaxDist = 20f;
        private const float HighRayOffsetY = 20f;
        private const float MinUsableHalfWidth = 0.25f;

        private static bool built;
        private static bool testOverride;
        private static float lastBuiltWaterY;
        private static int rebuildCount;
        private static int edgeVersion;

        private static float[] leftEdges;
        private static float[] rightEdges;
        private static float[] rawLeftEdges;
        private static float[] rawRightEdges;
        private static bool[] sliceFallback;
        private static float[] smoothLeftScratch;
        private static float[] smoothRightScratch;

        private static readonly RaycastHit[] rayBuf = new RaycastHit[64];

        public static bool IsBuilt => built;
        public static bool IsTestOverride => testOverride;
        public static float LastBuiltWaterY => lastBuiltWaterY;
        public static int RebuildCount => rebuildCount;
        public static int EdgeVersion => edgeVersion;
        public static int SliceCount => KaliBundleField.SliceCount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            testOverride = false;
            built = false;
            lastBuiltWaterY = 0f;
            rebuildCount = 0;
            edgeVersion = 0;
            leftEdges = null;
            rightEdges = null;
            rawLeftEdges = null;
            rawRightEdges = null;
            sliceFallback = null;
            smoothLeftScratch = null;
            smoothRightScratch = null;
        }

        public static void ResetForNewRun()
        {
            if (testOverride) return;
            built = false;
            lastBuiltWaterY = 0f;
            rebuildCount = 0;
        }

        public static void EnsureBuilt(float waterY = 0f)
        {
            if (built) return;
            testOverride = false;
            built = true;
            ScanScene(waterY);
        }

        public static void Rebuild(float waterY = 0f)
        {
            testOverride = false;
            built = true;
            ScanScene(waterY);
        }

        public static void ClearTestOverride()
        {
            testOverride = false;
            built = false;
            lastBuiltWaterY = 0f;
            rebuildCount = 0;
            edgeVersion++;
        }

        /// <summary>
        /// Edit-mode / QA hook to inject deterministic edges per slice without a loaded scene.
        /// Any missing or invalid slice (NaN, null array, or right &lt;= left) falls back to the formula.
        /// </summary>
        public static void SetEdgesForTest(float[] left, float[] right, bool applyInset = true)
        {
            EnsureArrays();
            testOverride = true;
            built = true;

            int count = SliceCount;
            for (int s = 0; s < count; s++)
            {
                bool valid = left != null && right != null && s < left.Length && s < right.Length
                    && !float.IsNaN(left[s]) && !float.IsNaN(right[s]) && right[s] > left[s];
                if (!valid)
                {
                    float z = SliceCenterZ(s);
                    float cx = FormulaCenterX(z);
                    float hw = FormulaHalfWidth(z);
                    rawLeftEdges[s] = cx - hw;
                    rawRightEdges[s] = cx + hw;
                    sliceFallback[s] = true;
                    ApplyInset(s, rawLeftEdges[s], rawRightEdges[s]);
                    continue;
                }

                rawLeftEdges[s] = left[s];
                rawRightEdges[s] = right[s];
                sliceFallback[s] = false;
                if (applyInset)
                {
                    ApplyInset(s, left[s], right[s]);
                }
                else
                {
                    SetMinWidthPair(s, left[s], right[s]);
                }
            }

            edgeVersion++;
        }

        public static float SliceCenterZ(int slice) =>
            KaliBundleField.SourceZ + (slice + 0.5f) * KaliBundleField.SliceLen;

        public static float FormulaMapY(float z) =>
            z / RiverMath.MapScale + RiverMath.WorldH * 0.5f;

        public static float FormulaCenterX(float z) =>
            (RiverMath.RiverCenterMapX(FormulaMapY(z)) - RiverMath.WorldW * 0.5f) * RiverMath.MapScale;

        public static float FormulaHalfWidth(float z) =>
            RiverMath.RiverHalfWidthMap(FormulaMapY(z)) * RiverMath.MapScale;

        /// <summary>
        /// Usable inset bank edges at world Z, linearly interpolated between neighbouring 2 m slice centres.
        /// </summary>
        public static void GetEdges(float z, out float leftX, out float rightX)
        {
            if (!built) EnsureBuilt(lastBuiltWaterY);

            int count = SliceCount;
            float f = Mathf.Clamp((z - KaliBundleField.SourceZ) / KaliBundleField.SliceLen - 0.5f, 0f, count - 1);
            int s0 = Mathf.FloorToInt(f);
            int s1 = Mathf.Min(count - 1, s0 + 1);
            float t = f - s0;

            leftX = Mathf.Lerp(leftEdges[s0], leftEdges[s1], t);
            rightX = Mathf.Lerp(rightEdges[s0], rightEdges[s1], t);
        }

        public static void GetSliceEdges(int slice, out float leftX, out float rightX)
        {
            if (!built) EnsureBuilt(lastBuiltWaterY);
            int s = Mathf.Clamp(slice, 0, SliceCount - 1);
            leftX = leftEdges[s];
            rightX = rightEdges[s];
        }

        public static void GetRawSliceEdges(int slice, out float leftX, out float rightX)
        {
            if (!built) EnsureBuilt(lastBuiltWaterY);
            int s = Mathf.Clamp(slice, 0, SliceCount - 1);
            leftX = rawLeftEdges[s];
            rightX = rawRightEdges[s];
        }

        public static bool IsSliceFallback(int slice)
        {
            if (!built) EnsureBuilt(lastBuiltWaterY);
            int s = Mathf.Clamp(slice, 0, SliceCount - 1);
            return sliceFallback[s];
        }

        private static void ScanScene(float waterY)
        {
            EnsureArrays();

            int count = SliceCount;
            for (int s = 0; s < count; s++)
            {
                float z = SliceCenterZ(s);
                float cx = FormulaCenterX(z);
                if (TryMeasureSlice(z, cx, waterY, out float leftX, out float rightX))
                {
                    rawLeftEdges[s] = leftX;
                    rawRightEdges[s] = rightX;
                    sliceFallback[s] = false;
                }
                else
                {
                    float hw = FormulaHalfWidth(z);
                    rawLeftEdges[s] = cx - hw;
                    rawRightEdges[s] = cx + hw;
                    sliceFallback[s] = true;
                }
            }

            // 3-slice moving average smoothing avoids step-shaped bank seams.
            for (int s = 0; s < count; s++)
            {
                int prev = s > 0 ? s - 1 : 0;
                int next = s + 1 < count ? s + 1 : count - 1;
                smoothLeftScratch[s] = (rawLeftEdges[prev] + rawLeftEdges[s] + rawLeftEdges[next]) / 3f;
                smoothRightScratch[s] = (rawRightEdges[prev] + rawRightEdges[s] + rawRightEdges[next]) / 3f;
            }

            for (int s = 0; s < count; s++)
            {
                rawLeftEdges[s] = smoothLeftScratch[s];
                rawRightEdges[s] = smoothRightScratch[s];
                ApplyInset(s, rawLeftEdges[s], rawRightEdges[s]);
            }

            lastBuiltWaterY = waterY;
            rebuildCount++;
            edgeVersion++;
        }

        private static bool TryMeasureSlice(float z, float cx, float waterY, out float leftEdge, out float rightEdge)
        {
            leftEdge = 0f;
            rightEdge = 0f;

            int steps = Mathf.RoundToInt((SearchHalfSpanX * 2f) / SampleStepX) + 1;
            float xStart = cx - SearchHalfSpanX;

            if (!IsBankSample(xStart, z, waterY)) return false;

            bool foundLeft = false;
            for (int i = 1; i < steps; i++)
            {
                float x = xStart + i * SampleStepX;
                if (!IsBankSample(x, z, waterY))
                {
                    leftEdge = x;
                    foundLeft = true;
                    break;
                }
            }
            if (!foundLeft) return false;

            float xEnd = xStart + (steps - 1) * SampleStepX;
            if (!IsBankSample(xEnd, z, waterY)) return false;

            bool foundRight = false;
            for (int i = steps - 2; i >= 0; i--)
            {
                float x = xStart + i * SampleStepX;
                if (!IsBankSample(x, z, waterY))
                {
                    rightEdge = x;
                    foundRight = true;
                    break;
                }
            }
            if (!foundRight) return false;

            float width = rightEdge - leftEdge;
            if (width < MinPlausibleWidth || width > MaxPlausibleWidth) return false;
            if (leftEdge >= cx || rightEdge <= cx) return false;

            return true;
        }

        private static bool IsBankSample(float x, float z, float waterY)
        {
            float rayY = waterY + RayStartOffsetY;
            float thresholdY = waterY - BankHeightToleranceY;

            // Primary ray downward from waterY + 0.30 m: bridge/gapura/jetty decks above rayY are skipped.
            int hitCount = Physics.RaycastNonAlloc(
                new Vector3(x, rayY, z), Vector3.down, rayBuf, DownRayMaxDist, ~0, QueryTriggerInteraction.Ignore);

            bool hitSubmergedTerrain = false;
            for (int i = 0; i < hitCount; i++)
            {
                Collider col = rayBuf[i].collider;
                if (!IsValidSampleCollider(col)) continue;

                if (rayBuf[i].point.y >= thresholdY) return true;
                if (IsTerrainOrGroundCollider(col)) hitSubmergedTerrain = true;
            }

            // Secondary high downward ray handles single-sided upward terrain meshes above rayY and solid bank boxes enclosing rayY.
            int highCount = Physics.RaycastNonAlloc(
                new Vector3(x, waterY + HighRayOffsetY, z), Vector3.down, rayBuf, HighRayOffsetY + 2f, ~0, QueryTriggerInteraction.Ignore);

            Vector3 probe = new Vector3(x, rayY, z);
            for (int i = 0; i < highCount; i++)
            {
                Collider col = rayBuf[i].collider;
                if (!IsValidSampleCollider(col) || rayBuf[i].point.y < thresholdY) continue;

                if (!hitSubmergedTerrain && IsTerrainOrGroundCollider(col)) return true;

                if (SupportsClosestPoint(col) && col.bounds.Contains(probe))
                {
                    if ((col.ClosestPoint(probe) - probe).sqrMagnitude <= 1e-6f) return true;
                }
            }

            return false;
        }

        private static bool IsValidSampleCollider(Collider col)
        {
            if (col == null || !col.enabled || !col.gameObject.activeInHierarchy || col.isTrigger) return false;
            if (col is CharacterController) return false;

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
                if (!string.IsNullOrEmpty(n))
                {
                    if (n.IndexOf("WaterSurface", StringComparison.OrdinalIgnoreCase) >= 0) return false;
                    if (n.StartsWith("PlayBoundary", StringComparison.OrdinalIgnoreCase)) return false;
                    if (n.StartsWith("PF_Tool_", StringComparison.OrdinalIgnoreCase)) return false;
                    if (n.StartsWith("NPC_", StringComparison.OrdinalIgnoreCase)) return false;
                    if (n.IndexOf("Gunung", StringComparison.OrdinalIgnoreCase) >= 0) return false;
                    if (n.IndexOf("Sampah", StringComparison.OrdinalIgnoreCase) >= 0) return false;
                    if (n.IndexOf("Trash", StringComparison.OrdinalIgnoreCase) >= 0) return false;
                }
                t = t.parent;
            }

            return true;
        }

        private static bool IsTerrainOrGroundCollider(Collider col)
        {
            // TerrainCollider is matched by name: the project has no Terrain Physics module reference.
            if (col.GetType().Name == "TerrainCollider") return true;

            Transform t = col.transform;
            while (t != null)
            {
                string n = t.name;
                if (!string.IsNullOrEmpty(n))
                {
                    if (n.IndexOf("Terrain", StringComparison.OrdinalIgnoreCase) >= 0) return true;
                    if (n.StartsWith("Ground", StringComparison.OrdinalIgnoreCase)) return true;
                    if (n.IndexOf("Talud", StringComparison.OrdinalIgnoreCase) >= 0) return true;
                    if (n.IndexOf("Tanggul", StringComparison.OrdinalIgnoreCase) >= 0) return true;
                }
                t = t.parent;
            }

            return false;
        }

        private static bool SupportsClosestPoint(Collider col)
        {
            if (col is BoxCollider || col is SphereCollider || col is CapsuleCollider) return true;
            if (col is MeshCollider mc) return mc.convex;
            return false;
        }

        private static void ApplyInset(int slice, float rawLeft, float rawRight)
        {
            SetMinWidthPair(slice, rawLeft + EdgeInsetM, rawRight - EdgeInsetM);
        }

        private static void SetMinWidthPair(int slice, float l, float r)
        {
            if (r - l < MinUsableHalfWidth * 2f)
            {
                float mid = 0.5f * (l + r);
                l = mid - MinUsableHalfWidth;
                r = mid + MinUsableHalfWidth;
            }
            leftEdges[slice] = l;
            rightEdges[slice] = r;
        }

        private static void EnsureArrays()
        {
            int count = SliceCount;
            if (leftEdges != null && leftEdges.Length == count) return;
            leftEdges = new float[count];
            rightEdges = new float[count];
            rawLeftEdges = new float[count];
            rawRightEdges = new float[count];
            sliceFallback = new bool[count];
            smoothLeftScratch = new float[count];
            smoothRightScratch = new float[count];
        }
    }
}
