#if UNITY_EDITOR
using UnityEngine;
using KaliRiverSweeper.Core;

namespace KaliRiverSweeper.Editor
{
    public static partial class KaliCoreQaTests
    {
        private static void VerifyRiverBanksAndWidth()
        {
            try
            {
                int count = KaliRiverBanks.SliceCount;

                // (a) Synthetic asymmetric edges: 3000 seeded bundles reach both inset banks and never escape them.
                using (QaContext ctx = new QaContext())
                {
                    KaliBundleField field = QaField;
                    KaliBundleObstacles.SetFootprintsForTest(null);

                    float[] synLeft = new float[count];
                    float[] synRight = new float[count];
                    for (int s = 0; s < count; s++)
                    {
                        synLeft[s] = -4f;
                        synRight[s] = 16f;
                    }
                    KaliRiverBanks.SetEdgesForTest(synLeft, synRight, applyInset: true);

                    float insetL = -4f + KaliRiverBanks.EdgeInsetM;
                    float insetR = 16f - KaliRiverBanks.EdgeInsetM;
                    AssertApprox(6f, KaliBundleField.ChannelCenterX(10f), 0.001f, "ChannelCenterX reflects asymmetric synthetic banks");
                    AssertApprox(9.4f, KaliBundleField.ChannelHalfWidth(10f), 0.001f, "ChannelHalfWidth reflects inset width");
                    AssertApprox(insetL, KaliBundleField.XOfLateral01(10f, 0f), 0.001f, "XOfLateral01(0) hits inset left bank");
                    AssertApprox(insetR, KaliBundleField.XOfLateral01(10f, 1f), 0.001f, "XOfLateral01(1) hits inset right bank");
                    AssertApprox(-1f, KaliBundleField.LateralOfX(10f, insetL), 0.001f, "LateralOfX maps inset left edge to -1");
                    AssertApprox(1f, KaliBundleField.LateralOfX(10f, insetR), 0.001f, "LateralOfX maps inset right edge to +1");

                    field.Clear();
                    field.SeedRiver(2400, 300, 300);
                    Assert(field.Count == 3000, $"Seeded 3000 bundles across synthetic channel (got {field.Count})");
                    Assert(!field.AnyBundleOutsideBanks(0.001f), "Seeded bundles never lie outside inset edges");

                    int probeSlice = KaliBundleField.SliceOf(10f);
                    field.GetSliceXBoundsForTest(probeSlice, out float minX, out float maxX, out int sliceCount);
                    Assert(sliceCount >= 20, $"Slice {probeSlice} received expected sample density (got {sliceCount})");
                    Assert(minX <= insetL + 0.75f && maxX >= insetR - 0.75f,
                        $"Slice {probeSlice} reaches within 0.75 m of both inset edges ([{minX:F2}, {maxX:F2}] vs [{insetL:F2}, {insetR:F2}])");

                    field.AddAt(WasteClass.Normal, new Vector3(-50f, 0f, 10f), 12);
                    field.AddAt(WasteClass.Normal, new Vector3(50f, 0f, 10f), 12);
                    Assert(!field.AnyBundleOutsideBanks(0.001f), "AddAt clamps far-out dumps inside real bank edges");
                }

                // (b) Fallback slice: missing/NaN slice falls back cleanly to RiverMath formula without throwing.
                using (QaContext ctx = new QaContext())
                {
                    float[] partialLeft = new float[count];
                    float[] partialRight = new float[count];
                    for (int s = 0; s < count; s++)
                    {
                        partialLeft[s] = -8f;
                        partialRight[s] = 12f;
                    }
                    int badSlice = 20;
                    partialLeft[badSlice] = float.NaN;
                    partialRight[badSlice] = float.NaN;

                    KaliRiverBanks.SetEdgesForTest(partialLeft, partialRight, applyInset: true);
                    Assert(KaliRiverBanks.IsSliceFallback(badSlice), "NaN slice marks IsSliceFallback true");
                    Assert(!KaliRiverBanks.IsSliceFallback(21), "Valid neighbour slice stays non-fallback");

                    float zBad = KaliRiverBanks.SliceCenterZ(badSlice);
                    float expCx = KaliRiverBanks.FormulaCenterX(zBad);
                    float expHw = KaliRiverBanks.FormulaHalfWidth(zBad) - KaliRiverBanks.EdgeInsetM;
                    KaliRiverBanks.GetSliceEdges(badSlice, out float gotL, out float gotR);
                    AssertApprox(expCx - expHw, gotL, 0.001f, "Fallback slice left edge matches formula with fill 1.0 minus inset");
                    AssertApprox(expCx + expHw, gotR, 0.001f, "Fallback slice right edge matches formula with fill 1.0 minus inset");

                    KaliRiverBanks.SetEdgesForTest(null, null, applyInset: true);
                    Assert(KaliRiverBanks.IsSliceFallback(0) && KaliRiverBanks.IsSliceFallback(count - 1),
                        "Null edge arrays fall back across all slices without throwing");

                    KaliRiverBanks.ClearTestOverride();
                    KaliRiverBanks.Rebuild(50f);
                    Assert(KaliRiverBanks.IsSliceFallback(0), "Flood above all scene geometry falls back without throwing");
                }

                // (c) Flood rebuild cadence and jammed bundle re-projection when banks widen.
                using (QaContext ctx = new QaContext())
                {
                    KaliBundleField field = QaField;
                    KaliRiverBanks.ClearTestOverride();
                    KaliBundleObstacles.ClearTestOverride();

                    field.Step(0.1f, 0f, 1f);
                    int initialBuilds = KaliRiverBanks.RebuildCount;
                    int initialVersion = KaliRiverBanks.EdgeVersion;
                    Assert(initialBuilds == 1, $"Initial Step builds river banks once (got {initialBuilds})");

                    field.Step(0.1f, 0.1f, 1f);
                    field.Step(0.1f, 0.2f, 1f);
                    Assert(KaliRiverBanks.RebuildCount == initialBuilds,
                        $"Small water deltas stay below threshold without rebuilding banks (got {KaliRiverBanks.RebuildCount})");

                    field.Step(0.1f, 0.3f, 1f);
                    Assert(KaliRiverBanks.RebuildCount == initialBuilds + 1 && KaliRiverBanks.EdgeVersion > initialVersion,
                        $"Crossing 0.25 m rebuilds banks once and bumps EdgeVersion (builds={KaliRiverBanks.RebuildCount})");
                    AssertApprox(0.3f, KaliRiverBanks.LastBuiltWaterY, 0.0001f, "LastBuiltWaterY updates to 0.3");

                    field.Step(0.1f, 0.3f, 1f);
                    Assert(KaliRiverBanks.RebuildCount == initialBuilds + 1, "Constant flood level causes no per-frame bank rebuild");

                    // Re-projection of jammed bundles at Pintu Air when banks widen.
                    KaliBundleObstacles.SetFootprintsForTest(null);
                    float[] narrowL = new float[count];
                    float[] narrowR = new float[count];
                    float[] wideL = new float[count];
                    float[] wideR = new float[count];
                    for (int s = 0; s < count; s++)
                    {
                        narrowL[s] = -5f;
                        narrowR[s] = 5f;
                        wideL[s] = -10f;
                        wideR[s] = 10f;
                    }

                    KaliRiverBanks.SetEdgesForTest(narrowL, narrowR, applyInset: true);
                    field.Clear();
                    for (int i = 0; i < 20; i++) field.AddAt(WasteClass.Normal, new Vector3(-6f, 0f, 75.8f), 1);
                    for (int i = 0; i < 20; i++) field.AddAt(WasteClass.Normal, new Vector3(6f, 0f, 75.8f), 1);
                    for (int s = 0; s < 3; s++) field.Step(10f, 0f, 1f);

                    int lastSlice = count - 1;
                    Assert(field.JamCount == field.Count && field.Count == 40,
                        $"All 40 test bundles jammed at barrier (jam={field.JamCount}, count={field.Count})");
                    field.GetSliceXBoundsForTest(lastSlice, out float narrowMinX, out float narrowMaxX, out int narrowCount);
                    Assert(narrowCount == 40 && narrowMinX <= -3.5f && narrowMaxX >= 3.5f,
                        $"Jammed bundles span narrow inset width (count={narrowCount}, min={narrowMinX:F2}, max={narrowMaxX:F2})");

                    int verBeforeWiden = KaliRiverBanks.EdgeVersion;
                    KaliRiverBanks.SetEdgesForTest(wideL, wideR, applyInset: true);
                    Assert(KaliRiverBanks.EdgeVersion > verBeforeWiden, "Widening edges increments EdgeVersion");

                    field.Step(0.016f, 0f, 1f);
                    field.GetSliceXBoundsForTest(lastSlice, out float wideMinX, out float wideMaxX, out int wideCount);
                    Assert(field.JamCount == 40 && wideCount == 40, "Jammed bundles remain jammed across re-projection step");
                    Assert(!field.AnyBundleOutsideBanks(0.001f), "Re-projected jammed bundles remain inside widened banks");
                    Assert(wideMinX <= narrowMinX - 2f && wideMaxX >= narrowMaxX + 2f,
                        $"Jammed bundles re-project outward when edges widen (old=[{narrowMinX:F2}, {narrowMaxX:F2}], new=[{wideMinX:F2}, {wideMaxX:F2}])");
                }
            }
            finally
            {
                KaliRiverBanks.ClearTestOverride();
                KaliBundleObstacles.ClearTestOverride();
            }
        }

        private static void VerifyRiverBanksRealScene()
        {
            Assert(GameObject.Find("SM_Env_RiverValleyTerrain") != null,
                "RiverBanks real scene: Main.unity must be open (SM_Env_RiverValleyTerrain not found)");

            try
            {
                KaliRiverBanks.ClearTestOverride();
                KaliBundleObstacles.ClearTestOverride();
                Physics.SyncTransforms();

                KaliRiverBanks.Rebuild(0f);
                KaliBundleObstacles.Rebuild(0f);

                int count = KaliRiverBanks.SliceCount;
                Assert(Mathf.Approximately(KaliBundleField.SourceZ, -60f) && Mathf.Approximately(KaliBundleField.BarrierZ, 78f),
                    $"RiverBanks real scene uses SourceZ=-60 and BarrierZ=78 (got {KaliBundleField.SourceZ}..{KaliBundleField.BarrierZ})");
                Assert(count == Mathf.CeilToInt((KaliBundleField.BarrierZ - KaliBundleField.SourceZ) / 2f),
                    $"RiverBanks SliceCount ({count}) matches 2 m span over [-60, 78]");
                int fallbackCount = 0;
                int toeFallbackCount = 0;
                float rawWidthSum0 = 0f;

                for (int s = 0; s < count; s++)
                {
                    float z = KaliRiverBanks.SliceCenterZ(s);
                    float cx = KaliRiverBanks.FormulaCenterX(z);
                    float old85W = KaliRiverBanks.FormulaHalfWidth(z) * 2f * 0.85f;
                    KaliRiverBanks.GetRawSliceEdges(s, out float rawL, out float rawR);
                    KaliRiverBanks.GetSliceEdges(s, out float inL, out float inR);

                    float rawW = rawR - rawL;
                    float usableW = inR - inL;
                    rawWidthSum0 += rawW;
                    bool fb = KaliRiverBanks.IsSliceFallback(s);
                    if (fb)
                    {
                        fallbackCount++;
                        if (z >= -60f && z <= -52f) toeFallbackCount++;
                    }

                    Assert(rawW >= KaliRiverBanks.MinPlausibleWidth && rawW <= KaliRiverBanks.MaxPlausibleWidth,
                        $"Real scene slice {s} z={z:F1} has plausible raw width (got {rawW:F2} m)");
                    Assert(usableW > 0f && rawL < cx && rawR > cx,
                        $"Real scene slice {s} z={z:F1} straddles centre {cx:F2} (raw=[{rawL:F2}, {rawR:F2}], in=[{inL:F2}, {inR:F2}])");

                    if (s % 8 == 0 || s == count - 1)
                    {
                        Debug.Log($"TRASH WIDTH NOTE s={s} z={z:F1} left={inL:F2} right={inR:F2} measuredW={rawW:F2} usableW={usableW:F2} old85W={old85W:F2} fallback={fb}");
                    }
                }

                Assert(toeFallbackCount == 0, $"Real scene measured Gunung Sampah toe slices [-60, -52] without fallback (toeFallbacks={toeFallbackCount})");
                Assert(fallbackCount == 0, $"Real scene measured all {count} slices without fallback (fallbacks={fallbackCount})");

                using (QaContext ctx = new QaContext())
                {
                    KaliBundleField field = QaField;
                    KaliRiverBanks.Rebuild(0f);
                    KaliBundleObstacles.Rebuild(0f);
                    field.Clear();
                    field.SeedRiver(2400, 300, 300);

                    Assert(field.Count == 3000, $"Real scene SeedRiver spawned 3000 bundles (got {field.Count})");
                    Assert(!field.AnyBundleOutsideBanks(0.01f), "Real scene seeded bundles stay inside measured banks");

                    float usedSum = 0f;
                    float usableSum = 0f;
                    for (int s = 0; s < count; s++)
                    {
                        field.GetSliceXBoundsForTest(s, out float minX, out float maxX, out int sliceN);
                        if (sliceN < 2) continue;
                        KaliRiverBanks.GetSliceEdges(s, out float inL, out float inR);
                        usedSum += Mathf.Max(0f, maxX - minX);
                        usableSum += Mathf.Max(0.1f, inR - inL);
                    }

                    float usedFraction = usableSum > 0f ? usedSum / usableSum : 0f;
                    Debug.Log($"TRASH WIDTH NOTE summary slices={count} fallbacks={fallbackCount} meanUsedW={usedSum / count:F2} meanUsableW={usableSum / count:F2} coverage={usedFraction * 100f:F1}%");
                    Assert(usedFraction >= 0.90f,
                        $"Real scene seeded bundles cover >= 90% of measured usable width (got {usedFraction * 100f:F1}%)");
                }

                // Verify rising flood level on the 45-degree talud widens measured water surface.
                KaliRiverBanks.Rebuild(1.0f);
                float rawWidthSumFlood = 0f;
                for (int s = 0; s < count; s++)
                {
                    KaliRiverBanks.GetRawSliceEdges(s, out float rl, out float rr);
                    rawWidthSumFlood += (rr - rl);
                }
                float mean0 = rawWidthSum0 / count;
                float meanFlood = rawWidthSumFlood / count;
                Debug.Log($"TRASH WIDTH NOTE flood water0MeanW={mean0:F2} water1mMeanW={meanFlood:F2}");
                Assert(meanFlood > mean0 + 0.5f,
                    $"Flood water at 1.0 m widens measured water width (0m={mean0:F2}, 1m={meanFlood:F2})");
            }
            finally
            {
                KaliRiverBanks.ClearTestOverride();
                KaliBundleObstacles.ClearTestOverride();
            }
        }
    }
}
#endif
