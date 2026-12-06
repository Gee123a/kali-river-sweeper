#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;
using KaliRiverSweeper.Player;

namespace KaliRiverSweeper.Editor
{
    public static partial class KaliCoreQaTests
    {
        private readonly struct QuantizedPoint : IEquatable<QuantizedPoint>
        {
            private readonly int x, y, z;

            public QuantizedPoint(Vector3 v)
            {
                x = Mathf.RoundToInt(v.x * 10000f);
                y = Mathf.RoundToInt(v.y * 10000f);
                z = Mathf.RoundToInt(v.z * 10000f);
            }

            public bool Equals(QuantizedPoint other) => x == other.x && y == other.y && z == other.z;
            public override bool Equals(object obj) => obj is QuantizedPoint other && Equals(other);
            public override int GetHashCode()
            {
                unchecked
                {
                    int h = x;
                    h = h * 397 ^ y;
                    h = h * 397 ^ z;
                    return h;
                }
            }
        }

        private sealed class MeshComponent
        {
            public int[] triIndices; // indices into MeshData.tris (multiples of 3)
            public Vector3 localCenter;
            public Bounds localBounds;
        }

        private sealed class MeshData
        {
            public Vector3[] verts;
            public int[] tris;
            public List<MeshComponent> components;
        }

        // Runs against baked Main.unity in edit mode: checks lift axes, 75-deg swing heights, hinge gaps,
        // centred closed leaves, and logs any overlaps with nearby colliders as DRAWBRIDGE NOTE lines.
        private static void VerifyDrawbridgeGeometry()
        {
            GameObject bridge = GameObject.Find(KaliDrawbridge.BridgeName);
            Assert(bridge != null, "Drawbridge geometry: Main scene has " + KaliDrawbridge.BridgeName);

            Transform westLeaf = FindBridgeDescendant(bridge.transform, KaliDrawbridge.LeafWestName);
            Transform eastLeaf = FindBridgeDescendant(bridge.transform, KaliDrawbridge.LeafEastName);
            Assert(westLeaf != null && eastLeaf != null,
                $"Drawbridge geometry: {KaliDrawbridge.BridgeName} is missing leaves ({KaliDrawbridge.LeafWestName} / {KaliDrawbridge.LeafEastName})");

            MeshFilter bridgeMf = bridge.GetComponent<MeshFilter>();
            MeshFilter westMf = westLeaf.GetComponent<MeshFilter>();
            MeshFilter eastMf = eastLeaf.GetComponent<MeshFilter>();
            Mesh bridgeMesh = bridgeMf != null ? bridgeMf.sharedMesh : null;
            Mesh westMesh = westMf != null ? westMf.sharedMesh : null;
            Mesh eastMesh = eastMf != null ? eastMf.sharedMesh : null;
            Assert(bridgeMesh != null && westMesh != null && eastMesh != null,
                "Drawbridge geometry: bridge and both leaves must have sharedMesh");
            Assert(bridgeMesh.isReadable && westMesh.isReadable && eastMesh.isReadable,
                "Drawbridge geometry: bridge and leaf meshes must be readable for geometry checks");

            Quaternion westClosedLocalRot = westLeaf.localRotation;
            Quaternion eastClosedLocalRot = eastLeaf.localRotation;
            Quaternion westClosedWorldRot = westLeaf.rotation;
            Quaternion eastClosedWorldRot = eastLeaf.rotation;

            var tempColliders = new List<Collider>();
            var tempObjects = new List<GameObject>();

            try
            {
                Collider westCol = EnsureLeafTempMeshCollider(westLeaf, westMesh, tempColliders);
                Collider eastCol = EnsureLeafTempMeshCollider(eastLeaf, eastMesh, tempColliders);
                Physics.SyncTransforms();

                Vector3 westHingeLocal = bridge.transform.InverseTransformPoint(westLeaf.position);
                Vector3 eastHingeLocal = bridge.transform.InverseTransformPoint(eastLeaf.position);
                Vector3 hingeMidLocal = 0.5f * (westHingeLocal + eastHingeLocal);

                Assert(westHingeLocal.x < eastHingeLocal.x && Mathf.Abs(westHingeLocal.x + eastHingeLocal.x) <= 0.1f,
                    $"Drawbridge geometry: hinges symmetric around bridge X=0 (west={westHingeLocal.x:F3}, east={eastHingeLocal.x:F3})");

                MeshData bridgeData = BuildMeshData(bridgeMesh);
                MeshData westData = BuildMeshData(westMesh);
                MeshData eastData = BuildMeshData(eastMesh);

                Matrix4x4 wToB = bridge.transform.worldToLocalMatrix * westLeaf.localToWorldMatrix;
                Matrix4x4 eToB = bridge.transform.worldToLocalMatrix * eastLeaf.localToWorldMatrix;

                Bounds westBoundsLocal = TransformBounds(wToB, westData.verts);
                Bounds eastBoundsLocal = TransformBounds(eToB, eastData.verts);
                Bounds combinedLocal = westBoundsLocal;
                combinedLocal.Encapsulate(eastBoundsLocal);

                Assert(Mathf.Abs(combinedLocal.center.x - hingeMidLocal.x) <= 0.05f
                    && Mathf.Abs(combinedLocal.center.z - hingeMidLocal.z) <= 0.05f,
                    $"Drawbridge geometry: closed leaves centred between hinges (center=({combinedLocal.center.x:F3}, {combinedLocal.center.z:F3}), mid=({hingeMidLocal.x:F3}, {hingeMidLocal.z:F3}))");
                Assert(Mathf.Abs(westBoundsLocal.max.x - hingeMidLocal.x) <= 0.1f
                    && Mathf.Abs(eastBoundsLocal.min.x - hingeMidLocal.x) <= 0.1f,
                    $"Drawbridge geometry: closed leaf tips meet near midpoint (westMaxX={westBoundsLocal.max.x:F3}, eastMinX={eastBoundsLocal.min.x:F3}, midX={hingeMidLocal.x:F3})");

                // Measure deck-band X bounds (|z - midZ| <= 1.75 m, around hinge/deck Y) to isolate the deck gap from pier posts.
                MeasureDeckBandX(bridgeData.verts, Matrix4x4.identity, hingeMidLocal, westHingeLocal.x, eastHingeLocal.x,
                    out float westFixedInnerX, out float eastFixedInnerX, out float deckTopLocalY);
                MeasureLeafDeckBand(westData.verts, wToB, hingeMidLocal, out float westLeafDeckMinX, out _);
                MeasureLeafDeckBand(eastData.verts, eToB, hingeMidLocal, out _, out float eastLeafDeckMaxX);

                float westGap = westLeafDeckMinX - westFixedInnerX;
                float eastGap = eastFixedInnerX - eastLeafDeckMaxX;
                Assert(westGap >= 0.05f && westGap <= 0.5f,
                    $"Drawbridge geometry: west hinge gap should be ~0.2 m in [0.05, 0.5] (got {westGap:F3} m)");
                Assert(eastGap >= 0.05f && eastGap <= 0.5f,
                    $"Drawbridge geometry: east hinge gap should be ~0.2 m in [0.05, 0.5] (got {eastGap:F3} m)");

                float deckWorldY = bridge.transform.TransformPoint(new Vector3(0f, deckTopLocalY, 0f)).y;

                Vector3 westAxis = KaliDrawbridge.LiftAxis(westLeaf);
                Vector3 eastAxis = KaliDrawbridge.LiftAxis(eastLeaf);
                Vector3 westTipLocal = FreeTipLocal(westMesh);
                Vector3 eastTipLocal = FreeTipLocal(eastMesh);

                // Rotate both leaves to 75 degrees using the same quaternion math as KaliDrawbridge.ApplyAngle.
                westLeaf.rotation = Quaternion.AngleAxis(KaliDrawbridge.OpenAngleDeg, westAxis) * westClosedWorldRot;
                eastLeaf.rotation = Quaternion.AngleAxis(KaliDrawbridge.OpenAngleDeg, eastAxis) * eastClosedWorldRot;
                Physics.SyncTransforms();

                Vector3 westTipWorld75 = westLeaf.TransformPoint(westTipLocal);
                Vector3 eastTipWorld75 = eastLeaf.TransformPoint(eastTipLocal);
                Vector3 westMidWorld75 = westLeaf.TransformPoint(westMesh.bounds.center);
                Vector3 eastMidWorld75 = eastLeaf.TransformPoint(eastMesh.bounds.center);

                Assert(westTipWorld75.y > westLeaf.position.y + 1f,
                    $"Drawbridge geometry: west leaf lifts upward at 75 deg (tipY={westTipWorld75.y:F3}, hingeY={westLeaf.position.y:F3})");
                Assert(eastTipWorld75.y > eastLeaf.position.y + 1f,
                    $"Drawbridge geometry: east leaf lifts upward at 75 deg (tipY={eastTipWorld75.y:F3}, hingeY={eastLeaf.position.y:F3})");
                Assert(westTipWorld75.y > deckWorldY && westMidWorld75.y > deckWorldY,
                    $"Drawbridge geometry: west leaf stays above deck at 75 deg (tipY={westTipWorld75.y:F3}, midY={westMidWorld75.y:F3}, deckY={deckWorldY:F3})");
                Assert(eastTipWorld75.y > deckWorldY && eastMidWorld75.y > deckWorldY,
                    $"Drawbridge geometry: east leaf stays above deck at 75 deg (tipY={eastTipWorld75.y:F3}, midY={eastMidWorld75.y:F3}, deckY={deckWorldY:F3})");

                // Report measured geometry as DRAWBRIDGE NOTE lines.
                Debug.Log($"DRAWBRIDGE NOTE: hinges (bridge-local) West=({westHingeLocal.x:F3}, {westHingeLocal.y:F3}, {westHingeLocal.z:F3}) m, East=({eastHingeLocal.x:F3}, {eastHingeLocal.y:F3}, {eastHingeLocal.z:F3}) m");
                Debug.Log($"DRAWBRIDGE NOTE: leaf dimensions West length={westBoundsLocal.size.x:F3} m width={westBoundsLocal.size.z:F3} m; East length={eastBoundsLocal.size.x:F3} m width={eastBoundsLocal.size.z:F3} m");
                Debug.Log($"DRAWBRIDGE NOTE: hinge gap West={westGap:F3} m, East={eastGap:F3} m");
                Debug.Log($"DRAWBRIDGE NOTE: deck height bridge-local={deckTopLocalY:F3} m (world Y={deckWorldY:F3} m), hinge local Y={hingeMidLocal.y:F3} m");
                Debug.Log($"DRAWBRIDGE NOTE: at 75 deg leaf tip height West worldY={westTipWorld75.y:F3} m (+{westTipWorld75.y - westLeaf.position.y:F3} m), East worldY={eastTipWorld75.y:F3} m (+{eastTipWorld75.y - eastLeaf.position.y:F3} m)");

                // Restore to 0 deg before gathering nearby colliders and running penetration checks at 0 and 75 deg.
                westLeaf.localRotation = westClosedLocalRot;
                eastLeaf.localRotation = eastClosedLocalRot;
                Physics.SyncTransforms();

                Collider bridgeCol = bridge.GetComponent<Collider>();
                Bounds searchBounds = bridgeCol != null
                    ? bridgeCol.bounds
                    : new Bounds(bridge.transform.position, new Vector3(36f, 16f, 12f));
                searchBounds.Encapsulate(westCol.bounds);
                searchBounds.Encapsulate(eastCol.bounds);
                searchBounds.Expand(new Vector3(4f, 16f, 4f));
                Collider[] rawHits = Physics.OverlapBox(
                    searchBounds.center,
                    searchBounds.extents,
                    Quaternion.identity,
                    ~0,
                    QueryTriggerInteraction.Ignore);

                var nearbyColliders = new List<Collider>(rawHits.Length);
                var seen = new HashSet<Collider>();
                for (int i = 0; i < rawHits.Length; i++)
                {
                    Collider c = rawHits[i];
                    if (c != null && c.enabled && !c.isTrigger && seen.Add(c)) nearbyColliders.Add(c);
                }

                var meshCache = new Dictionary<Mesh, MeshData>
                {
                    [bridgeMesh] = bridgeData,
                    [westMesh] = westData,
                    [eastMesh] = eastData
                };

                float[] testAngles = { 0f, KaliDrawbridge.OpenAngleDeg };
                for (int aIdx = 0; aIdx < testAngles.Length; aIdx++)
                {
                    float angle = testAngles[aIdx];
                    westLeaf.rotation = Quaternion.AngleAxis(angle, westAxis) * westClosedWorldRot;
                    eastLeaf.rotation = Quaternion.AngleAxis(angle, eastAxis) * eastClosedWorldRot;
                    Physics.SyncTransforms();

                    MeasureLeafOverlaps(bridge.transform, westLeaf, westMesh, westCol, westData, nearbyColliders, meshCache, angle, tempObjects);
                    MeasureLeafOverlaps(bridge.transform, eastLeaf, eastMesh, eastCol, eastData, nearbyColliders, meshCache, angle, tempObjects);
                }
            }
            finally
            {
                westLeaf.localRotation = westClosedLocalRot;
                eastLeaf.localRotation = eastClosedLocalRot;
                for (int i = tempColliders.Count - 1; i >= 0; i--)
                {
                    if (tempColliders[i] != null) UnityEngine.Object.DestroyImmediate(tempColliders[i]);
                }
                for (int i = tempObjects.Count - 1; i >= 0; i--)
                {
                    if (tempObjects[i] != null) UnityEngine.Object.DestroyImmediate(tempObjects[i]);
                }
                Physics.SyncTransforms();
            }
        }

        private static Transform FindBridgeDescendant(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name) return t;
            }
            return null;
        }

        private static Collider EnsureLeafTempMeshCollider(Transform leaf, Mesh mesh, List<Collider> tempColliders)
        {
            Collider existing = leaf.GetComponent<Collider>();
            if (existing != null) return existing;
            MeshCollider mc = leaf.gameObject.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
            tempColliders.Add(mc);
            return mc;
        }

        private static Vector3 FreeTipLocal(Mesh mesh)
        {
            Bounds b = mesh.bounds;
            return new Vector3(b.center.x >= 0f ? b.max.x : b.min.x, 0f, 0f);
        }

        private static Bounds TransformBounds(Matrix4x4 mat, Vector3[] verts)
        {
            if (verts == null || verts.Length == 0) return new Bounds();
            Bounds b = new Bounds(mat.MultiplyPoint3x4(verts[0]), Vector3.zero);
            for (int i = 1; i < verts.Length; i++) b.Encapsulate(mat.MultiplyPoint3x4(verts[i]));
            return b;
        }

        private static void MeasureDeckBandX(Vector3[] verts, Matrix4x4 toBridge, Vector3 mid, float westHingeX, float eastHingeX,
            out float westFixedInnerX, out float eastFixedInnerX, out float deckTopLocalY)
        {
            westFixedInnerX = float.MinValue;
            eastFixedInnerX = float.MaxValue;
            deckTopLocalY = float.MinValue;
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 p = toBridge.MultiplyPoint3x4(verts[i]);
                if (p.y < mid.y - 0.05f || p.y > mid.y + 0.35f) continue;
                float dz = Mathf.Abs(p.z - mid.z);
                if (dz <= 1.75f)
                {
                    if (p.x < westHingeX && p.x > westFixedInnerX) westFixedInnerX = p.x;
                    if (p.x > eastHingeX && p.x < eastFixedInnerX) eastFixedInnerX = p.x;
                }
                // Deck plank corner vertices sit around |z| ~ 1.8..2.07 m, outside the +-1.75 m stringer band.
                if (dz <= 2.1f && Mathf.Abs(p.x - mid.x) <= 12f && p.y > deckTopLocalY) deckTopLocalY = p.y;
            }
            Assert(westFixedInnerX > float.MinValue && eastFixedInnerX < float.MaxValue,
                "Drawbridge geometry: found fixed deck inner edges near hinges");
            Assert(deckTopLocalY > mid.y,
                $"Drawbridge geometry: found fixed deck planks above hinge (deckY={deckTopLocalY:F3}, hingeY={mid.y:F3})");
        }

        private static void MeasureLeafDeckBand(Vector3[] verts, Matrix4x4 toBridge, Vector3 mid, out float minX, out float maxX)
        {
            minX = float.MaxValue;
            maxX = float.MinValue;
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 p = toBridge.MultiplyPoint3x4(verts[i]);
                if (Mathf.Abs(p.z - mid.z) > 1.75f || p.y < mid.y - 0.05f || p.y > mid.y + 0.35f) continue;
                if (p.x < minX) minX = p.x;
                if (p.x > maxX) maxX = p.x;
            }
            Assert(minX < maxX, "Drawbridge geometry: found leaf deck-band X bounds");
        }

        private static void MeasureLeafOverlaps(
            Transform bridgeTf,
            Transform leafTf,
            Mesh leafMesh,
            Collider leafCol,
            MeshData leafData,
            List<Collider> nearbyColliders,
            Dictionary<Mesh, MeshData> meshCache,
            float angleDeg,
            List<GameObject> tempObjects)
        {
            Bounds leafWorldBounds = leafCol.bounds;
            for (int i = 0; i < nearbyColliders.Count; i++)
            {
                Collider other = nearbyColliders[i];
                if (other == leafCol) continue;
                if (!BoundsOverlap(leafWorldBounds, other.bounds, out Vector3 boundsOverlap)) continue;

                if (IsConvexCollider(other))
                {
                    if (TryComputeConvexPenetration(leafTf, leafMesh, other, tempObjects, out float depth))
                    {
                        if (depth > 0.002f)
                        {
                            Debug.Log($"DRAWBRIDGE NOTE: overlap {leafTf.name} vs {other.name} at {angleDeg:0} deg: penetrationDepth={depth:F3} m, boundsOverlap=({boundsOverlap.x:F3}, {boundsOverlap.y:F3}, {boundsOverlap.z:F3}) m");
                        }
                    }
                    continue;
                }

                Mesh otherMesh = ExtractReadableMesh(other);
                if (otherMesh != null)
                {
                    if (!meshCache.TryGetValue(otherMesh, out MeshData otherData))
                    {
                        otherData = BuildMeshData(otherMesh);
                        meshCache[otherMesh] = otherData;
                    }
                    LogMeshComponentOverlaps(bridgeTf, leafTf, leafData, other, otherData, angleDeg);
                }
                else if (LeafObbHitsCollider(leafTf, leafMesh, other))
                {
                    Debug.Log($"DRAWBRIDGE NOTE: bounds overlap {leafTf.name} vs {other.name} at {angleDeg:0} deg: size=({boundsOverlap.x:F3}, {boundsOverlap.y:F3}, {boundsOverlap.z:F3}) m");
                }
            }
        }

        private static bool LeafObbHitsCollider(Transform leafTf, Mesh leafMesh, Collider target)
        {
            if (leafMesh == null) return true;
            Bounds mb = leafMesh.bounds;
            Vector3 scale = leafTf.lossyScale;
            Vector3 half = new Vector3(
                Mathf.Max(0.001f, mb.extents.x * Mathf.Abs(scale.x)),
                Mathf.Max(0.001f, mb.extents.y * Mathf.Abs(scale.y)),
                Mathf.Max(0.001f, mb.extents.z * Mathf.Abs(scale.z)));
            Collider[] hits = Physics.OverlapBox(
                leafTf.TransformPoint(mb.center),
                half,
                leafTf.rotation,
                ~0,
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i] == target) return true;
            }
            return false;
        }

        private static bool IsConvexCollider(Collider c)
        {
            if (c is BoxCollider || c is SphereCollider || c is CapsuleCollider) return true;
            return c is MeshCollider mc && mc.convex;
        }

        private static Mesh ExtractReadableMesh(Collider c)
        {
            Mesh m = c is MeshCollider mc ? mc.sharedMesh : null;
            if (m == null)
            {
                MeshFilter mf = c.GetComponent<MeshFilter>();
                if (mf != null) m = mf.sharedMesh;
            }
            return m != null && m.isReadable ? m : null;
        }

        private static bool TryComputeConvexPenetration(
            Transform leafTf,
            Mesh leafMesh,
            Collider other,
            List<GameObject> tempObjects,
            out float depth)
        {
            depth = 0f;
            if (leafMesh == null) return false;

            var helper = new GameObject("QA_TempConvexLeaf");
            tempObjects.Add(helper);
            helper.transform.SetParent(leafTf, false);
            MeshCollider convexCol = helper.AddComponent<MeshCollider>();
            convexCol.sharedMesh = leafMesh;
            convexCol.convex = true;
            Physics.SyncTransforms();

            bool hit = Physics.ComputePenetration(
                convexCol, helper.transform.position, helper.transform.rotation,
                other, other.transform.position, other.transform.rotation,
                out _, out depth);

            UnityEngine.Object.DestroyImmediate(helper);
            tempObjects.Remove(helper);
            return hit;
        }

        private static void LogMeshComponentOverlaps(
            Transform bridgeTf,
            Transform leafTf,
            MeshData leafData,
            Collider other,
            MeshData otherData,
            float angleDeg)
        {
            Matrix4x4 leafToWorld = leafTf.localToWorldMatrix;
            Matrix4x4 otherToWorld = other.transform.localToWorldMatrix;

            Vector3[] leafWorldVerts = TransformAllVerts(leafToWorld, leafData.verts);
            Vector3[] otherWorldVerts = TransformAllVerts(otherToWorld, otherData.verts);

            var leafWorldBounds = new Bounds[leafData.components.Count];
            for (int li = 0; li < leafData.components.Count; li++)
            {
                leafWorldBounds[li] = ComponentWorldBounds(leafData.components[li], leafData.tris, leafWorldVerts);
            }

            bool isFixedBridge = other.gameObject == bridgeTf.gameObject;
            bool isOtherLeaf = other.name == KaliDrawbridge.LeafWestName || other.name == KaliDrawbridge.LeafEastName;
            for (int oi = 0; oi < otherData.components.Count; oi++)
            {
                MeshComponent oComp = otherData.components[oi];
                Bounds oBounds = ComponentWorldBounds(oComp, otherData.tris, otherWorldVerts);

                bool anyHit = false;
                Vector3 maxOverlap = Vector3.zero;
                for (int li = 0; li < leafData.components.Count; li++)
                {
                    if (!BoundsOverlap(leafWorldBounds[li], oBounds, out Vector3 ov)) continue;
                    if (ComponentsPenetrate(leafData.components[li], leafData.tris, leafWorldVerts, oComp, otherData.tris, otherWorldVerts))
                    {
                        anyHit = true;
                        maxOverlap = Vector3.Max(maxOverlap, ov);
                    }
                }

                if (!anyHit) continue;
                string part = isFixedBridge
                    ? ClassifyFixedBridgePart(oComp.localBounds)
                    : (isOtherLeaf ? "leaf_part" : other.name);
                float minAxis = Mathf.Min(maxOverlap.x, Mathf.Min(maxOverlap.y, maxOverlap.z));
                Debug.Log($"DRAWBRIDGE NOTE: overlap {leafTf.name} vs {other.name} ({part}) at {angleDeg:0} deg: size=({maxOverlap.x:F3}, {maxOverlap.y:F3}, {maxOverlap.z:F3}) m, minDepth={minAxis:F3} m");
            }
        }

        private static string ClassifyFixedBridgePart(Bounds local)
        {
            Vector3 c = local.center;
            string zSide = c.z >= 0f ? "N" : "S";
            if (Mathf.Abs(c.x) > 13.5f) return $"gapura_or_ramp_{zSide}";
            if (Mathf.Abs(Mathf.Abs(c.x) - 7.2f) < 0.8f && Mathf.Abs(c.z) > 1.7f && local.max.y > 3.8f)
                return local.min.y >= 4.9f ? $"pier_cap_{zSide}" : $"pier_post_{zSide}";
            if (local.max.y <= 3.4f) return "pier_bent";
            if (local.min.y >= 4.2f && Mathf.Abs(c.z) > 1.8f) return $"fixed_rope_rail_{zSide}";
            return "fixed_deck";
        }

        private static Vector3[] TransformAllVerts(Matrix4x4 m, Vector3[] src)
        {
            var dst = new Vector3[src.Length];
            for (int i = 0; i < src.Length; i++) dst[i] = m.MultiplyPoint3x4(src[i]);
            return dst;
        }

        private static Bounds ComponentWorldBounds(MeshComponent comp, int[] tris, Vector3[] worldVerts)
        {
            int[] idx = comp.triIndices;
            Bounds b = new Bounds(worldVerts[tris[idx[0]]], Vector3.zero);
            for (int k = 0; k < idx.Length; k++)
            {
                int t = idx[k];
                b.Encapsulate(worldVerts[tris[t]]);
                b.Encapsulate(worldVerts[tris[t + 1]]);
                b.Encapsulate(worldVerts[tris[t + 2]]);
            }
            return b;
        }

        private static bool BoundsOverlap(Bounds a, Bounds b, out Vector3 size)
        {
            Vector3 ov = Vector3.Min(a.max, b.max) - Vector3.Max(a.min, b.min);
            size = ov;
            return ov.x > 0.002f && ov.y > 0.002f && ov.z > 0.002f;
        }

        private static bool ComponentsPenetrate(
            MeshComponent a, int[] aTris, Vector3[] aVerts,
            MeshComponent b, int[] bTris, Vector3[] bVerts)
        {
            const float pad = 1e-4f;
            for (int ia = 0; ia < a.triIndices.Length; ia++)
            {
                int ta = a.triIndices[ia];
                Vector3 a0 = aVerts[aTris[ta]], a1 = aVerts[aTris[ta + 1]], a2 = aVerts[aTris[ta + 2]];
                float aMinX = Mathf.Min(a0.x, Mathf.Min(a1.x, a2.x)) - pad;
                float aMaxX = Mathf.Max(a0.x, Mathf.Max(a1.x, a2.x)) + pad;
                float aMinY = Mathf.Min(a0.y, Mathf.Min(a1.y, a2.y)) - pad;
                float aMaxY = Mathf.Max(a0.y, Mathf.Max(a1.y, a2.y)) + pad;
                float aMinZ = Mathf.Min(a0.z, Mathf.Min(a1.z, a2.z)) - pad;
                float aMaxZ = Mathf.Max(a0.z, Mathf.Max(a1.z, a2.z)) + pad;
                for (int ib = 0; ib < b.triIndices.Length; ib++)
                {
                    int tb = b.triIndices[ib];
                    Vector3 b0 = bVerts[bTris[tb]], b1 = bVerts[bTris[tb + 1]], b2 = bVerts[bTris[tb + 2]];
                    if (Mathf.Max(b0.x, Mathf.Max(b1.x, b2.x)) < aMinX || Mathf.Min(b0.x, Mathf.Min(b1.x, b2.x)) > aMaxX) continue;
                    if (Mathf.Max(b0.y, Mathf.Max(b1.y, b2.y)) < aMinY || Mathf.Min(b0.y, Mathf.Min(b1.y, b2.y)) > aMaxY) continue;
                    if (Mathf.Max(b0.z, Mathf.Max(b1.z, b2.z)) < aMinZ || Mathf.Min(b0.z, Mathf.Min(b1.z, b2.z)) > aMaxZ) continue;
                    if (TriTriPenetrates(a0, a1, a2, b0, b1, b2)) return true;
                }
            }
            return false;
        }

        private static bool TriTriPenetrates(
            Vector3 p1, Vector3 q1, Vector3 r1,
            Vector3 p2, Vector3 q2, Vector3 r2)
        {
            Vector3 e10 = q1 - p1, e11 = r1 - q1, e12 = p1 - r1;
            Vector3 e20 = q2 - p2, e21 = r2 - q2, e22 = p2 - r2;
            Vector3 n1 = Vector3.Cross(e10, e11);
            Vector3 n2 = Vector3.Cross(e20, e21);

            if (!AxisOverlaps(n1, p1, q1, r1, p2, q2, r2)) return false;
            if (!AxisOverlaps(n2, p1, q1, r1, p2, q2, r2)) return false;

            if (!AxisOverlaps(Vector3.Cross(e10, e20), p1, q1, r1, p2, q2, r2)) return false;
            if (!AxisOverlaps(Vector3.Cross(e10, e21), p1, q1, r1, p2, q2, r2)) return false;
            if (!AxisOverlaps(Vector3.Cross(e10, e22), p1, q1, r1, p2, q2, r2)) return false;
            if (!AxisOverlaps(Vector3.Cross(e11, e20), p1, q1, r1, p2, q2, r2)) return false;
            if (!AxisOverlaps(Vector3.Cross(e11, e21), p1, q1, r1, p2, q2, r2)) return false;
            if (!AxisOverlaps(Vector3.Cross(e11, e22), p1, q1, r1, p2, q2, r2)) return false;
            if (!AxisOverlaps(Vector3.Cross(e12, e20), p1, q1, r1, p2, q2, r2)) return false;
            if (!AxisOverlaps(Vector3.Cross(e12, e21), p1, q1, r1, p2, q2, r2)) return false;
            if (!AxisOverlaps(Vector3.Cross(e12, e22), p1, q1, r1, p2, q2, r2)) return false;

            if (Vector3.Cross(n1, n2).sqrMagnitude < 1e-10f)
            {
                if (!AxisOverlaps(Vector3.Cross(n1, e10), p1, q1, r1, p2, q2, r2)) return false;
                if (!AxisOverlaps(Vector3.Cross(n1, e11), p1, q1, r1, p2, q2, r2)) return false;
                if (!AxisOverlaps(Vector3.Cross(n1, e12), p1, q1, r1, p2, q2, r2)) return false;
                if (!AxisOverlaps(Vector3.Cross(n2, e20), p1, q1, r1, p2, q2, r2)) return false;
                if (!AxisOverlaps(Vector3.Cross(n2, e21), p1, q1, r1, p2, q2, r2)) return false;
                if (!AxisOverlaps(Vector3.Cross(n2, e22), p1, q1, r1, p2, q2, r2)) return false;
            }
            return true;
        }

        private static bool AxisOverlaps(Vector3 ax, Vector3 p1, Vector3 q1, Vector3 r1, Vector3 p2, Vector3 q2, Vector3 r2)
        {
            float l2 = ax.sqrMagnitude;
            if (l2 < 1e-12f) return true;
            float eps = 1e-4f * Mathf.Sqrt(l2);

            float d1a = Vector3.Dot(p1, ax), d1b = Vector3.Dot(q1, ax), d1c = Vector3.Dot(r1, ax);
            float min1 = Mathf.Min(d1a, Mathf.Min(d1b, d1c));
            float max1 = Mathf.Max(d1a, Mathf.Max(d1b, d1c));

            float d2a = Vector3.Dot(p2, ax), d2b = Vector3.Dot(q2, ax), d2c = Vector3.Dot(r2, ax);
            float min2 = Mathf.Min(d2a, Mathf.Min(d2b, d2c));
            float max2 = Mathf.Max(d2a, Mathf.Max(d2b, d2c));

            return !(max1 <= min2 + eps || max2 <= min1 + eps);
        }

        private static MeshData BuildMeshData(Mesh mesh)
        {
            Vector3[] verts = mesh.vertices;
            int[] tris = mesh.triangles;
            int triCount = tris.Length / 3;

            var vertToTris = new Dictionary<QuantizedPoint, List<int>>(verts.Length);
            for (int t = 0; t < triCount; t++)
            {
                int baseIdx = t * 3;
                for (int k = 0; k < 3; k++)
                {
                    var qp = new QuantizedPoint(verts[tris[baseIdx + k]]);
                    if (!vertToTris.TryGetValue(qp, out List<int> list))
                    {
                        list = new List<int>(6);
                        vertToTris[qp] = list;
                    }
                    list.Add(baseIdx);
                }
            }

            var visited = new bool[triCount];
            var queue = new Queue<int>();
            var components = new List<MeshComponent>();

            for (int t0 = 0; t0 < triCount; t0++)
            {
                if (visited[t0]) continue;
                visited[t0] = true;
                queue.Enqueue(t0 * 3);

                var compTris = new List<int>(12);
                Vector3 vFirst = verts[tris[t0 * 3]];
                Bounds b = new Bounds(vFirst, Vector3.zero);

                while (queue.Count > 0)
                {
                    int baseIdx = queue.Dequeue();
                    compTris.Add(baseIdx);
                    for (int k = 0; k < 3; k++)
                    {
                        Vector3 v = verts[tris[baseIdx + k]];
                        b.Encapsulate(v);
                        var qp = new QuantizedPoint(v);
                        List<int> neighbors = vertToTris[qp];
                        for (int n = 0; n < neighbors.Count; n++)
                        {
                            int nbBase = neighbors[n];
                            int nbTri = nbBase / 3;
                            if (!visited[nbTri])
                            {
                                visited[nbTri] = true;
                                queue.Enqueue(nbBase);
                            }
                        }
                    }
                }

                components.Add(new MeshComponent
                {
                    triIndices = compTris.ToArray(),
                    localCenter = b.center,
                    localBounds = b
                });
            }

            return new MeshData
            {
                verts = verts,
                tris = tris,
                components = components
            };
        }
    }
}
#endif
