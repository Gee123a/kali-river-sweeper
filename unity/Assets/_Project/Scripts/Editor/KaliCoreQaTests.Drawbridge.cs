#if UNITY_EDITOR
using System.Reflection;
using UnityEditor;
using UnityEngine;
using KaliRiverSweeper.Core;
using KaliRiverSweeper.Player;

namespace KaliRiverSweeper.Editor
{
    public static partial class KaliCoreQaTests
    {
        private static void VerifyDrawbridge()
        {
            // Open decision: aboard within 20 m along the river, hold to 24 m once open, closed when nobody is aboard.
            Assert(KaliDrawbridge.ShouldOpen(false, true, 10f, false), "Drawbridge: aboard at 10 m opens");
            Assert(KaliDrawbridge.ShouldOpen(false, true, 19f, false), "Drawbridge: aboard at 19 m opens");
            Assert(!KaliDrawbridge.ShouldOpen(false, true, 21f, false), "Drawbridge: aboard at 21 m stays closed");
            Assert(KaliDrawbridge.ShouldOpen(true, true, 22f, false), "Drawbridge: open holds at 22 m");
            Assert(!KaliDrawbridge.ShouldOpen(true, true, 25f, false), "Drawbridge: open closes beyond 24 m");
            Assert(!KaliDrawbridge.ShouldOpen(true, false, 5f, false), "Drawbridge: nobody aboard closes it");
            Assert(KaliDrawbridge.ShouldOpen(false, true, 5f, true), "Drawbridge: lifting is not held back by the excavator");
            Assert(KaliDrawbridge.ShouldOpen(true, false, 5f, true), "Drawbridge: does not close on what is under it");
            Assert(!KaliDrawbridge.ShouldOpen(false, false, 5f, true), "Drawbridge: blocked and nobody aboard stays closed");
            Assert(Mathf.Approximately(KaliDrawbridge.AlongRiverM(new Vector3(1f, 0f, -12f), new Vector3(3.875f, 0f, 2.5f)), 14.5f),
                "Drawbridge: distance along the river is measured on Z");

            // Angle: 75 degrees in 2 s (37.5 deg/s), clamped at both ends.
            Assert(Mathf.Approximately(KaliDrawbridge.StepAngle(0f, true, 1f), 37.5f), "Drawbridge: 37.5 degrees per second");
            Assert(Mathf.Approximately(KaliDrawbridge.StepAngle(0f, true, 2f), 75f), "Drawbridge: fully open after 2 s");
            Assert(Mathf.Approximately(KaliDrawbridge.StepAngle(70f, true, 1f), 75f), "Drawbridge: angle clamps at 75");
            Assert(Mathf.Approximately(KaliDrawbridge.StepAngle(75f, false, 1f), 37.5f), "Drawbridge: closing steps down");
            Assert(Mathf.Approximately(KaliDrawbridge.StepAngle(10f, false, 1f), 0f), "Drawbridge: closing clamps at 0");

            // Baked scene leaves and their renderable children must not be static-batched (StaticEditorFlags == 0).
            GameObject sceneBridge = GameObject.Find(KaliDrawbridge.BridgeName);
            Assert(sceneBridge != null, $"Drawbridge: Main scene has {KaliDrawbridge.BridgeName}");
            foreach (string leafName in new[] { KaliDrawbridge.LeafWestName, KaliDrawbridge.LeafEastName })
            {
                Transform leaf = FindBridgeDescendant(sceneBridge.transform, leafName);
                Assert(leaf != null, $"Drawbridge: {KaliDrawbridge.BridgeName} has {leafName}");
                Assert(GameObjectUtility.GetStaticEditorFlags(leaf.gameObject) == 0,
                    $"Drawbridge: {leafName} has StaticEditorFlags == 0");
                foreach (Renderer r in leaf.GetComponentsInChildren<Renderer>(true))
                {
                    Assert(GameObjectUtility.GetStaticEditorFlags(r.gameObject) == 0,
                        $"Drawbridge: renderable child {r.gameObject.name} of {leafName} has StaticEditorFlags == 0");
                }
            }

            // Footprint overlap (XZ, bridge-local): leaf AABB centred at x = -3.6, half (3.6, 2.25).
            Vector2 leafC = new Vector2(-3.6f, 0f), leafH = new Vector2(3.6f, 2.25f);
            Assert(KaliDrawbridge.OverlapXZ(leafC, leafH, Vector2.zero, Vector2.up, 4.65f, Vector2.right, 2.4f),
                "Drawbridge: excavator at the leaf's inner end overlaps");
            Assert(!KaliDrawbridge.OverlapXZ(leafC, leafH, new Vector2(10f, 0f), Vector2.up, 4.65f, Vector2.right, 2.4f),
                "Drawbridge: excavator 10 m out clears the leaf");
            Assert(!KaliDrawbridge.OverlapXZ(leafC, leafH, new Vector2(0f, 8.5f), Vector2.up, 4.65f, Vector2.right, 2.4f),
                "Drawbridge: excavator beside the leaf end clears it");
            Assert(KaliDrawbridge.OverlapXZ(leafC, leafH, Vector2.zero, Vector2.right, 4.65f, Vector2.up, 2.4f),
                "Drawbridge: rotated excavator still overlaps");

            // LiftAxis: null-safe fallback, X-span lift up for both sides, and Z-span (!widthIsZ) lift up.
            Assert(KaliDrawbridge.LiftAxis(null) == Vector3.forward, "Drawbridge: LiftAxis(null) returns safe fallback");
            Mesh westMesh = null, eastMesh = null, zSpanMesh = null;
            try
            {
                westMesh = MakeBoxMesh("QA_LeafWest", new Vector3(3.6f, 0.5f, 0f), new Vector3(7.2f, 1.5f, 4.4f));
                eastMesh = MakeBoxMesh("QA_LeafEast", new Vector3(-3.6f, 0.5f, 0f), new Vector3(7.2f, 1.5f, 4.4f));
                zSpanMesh = MakeBoxMesh("QA_LeafZSpan", new Vector3(0f, 0.5f, 3.6f), new Vector3(4.4f, 1.5f, 7.2f));

                using (QaContext ctx = new QaContext())
                {
                    GameObject bridgeGo = ctx.Track(new GameObject("QA_Drawbridge"));
                    GameObject wGo = new GameObject(KaliDrawbridge.LeafWestName);
                    wGo.transform.SetParent(bridgeGo.transform, false);
                    wGo.transform.localPosition = new Vector3(-7.2f, 3.66f, 6f);
                    wGo.AddComponent<MeshFilter>().sharedMesh = westMesh;

                    GameObject eGo = new GameObject(KaliDrawbridge.LeafEastName);
                    eGo.transform.SetParent(bridgeGo.transform, false);
                    eGo.transform.localPosition = new Vector3(7.2f, 3.66f, 6f);
                    eGo.AddComponent<MeshFilter>().sharedMesh = eastMesh;

                    GameObject zGo = ctx.Track(new GameObject("QA_ZSpanLeaf"));
                    zGo.AddComponent<MeshFilter>().sharedMesh = zSpanMesh;

                    Vector3 wAxis = KaliDrawbridge.LiftAxis(wGo.transform);
                    Vector3 eAxis = KaliDrawbridge.LiftAxis(eGo.transform);
                    Vector3 zAxis = KaliDrawbridge.LiftAxis(zGo.transform);
                    Assert((Quaternion.AngleAxis(75f, wAxis) * Vector3.right).y > 0.9f,
                        "Drawbridge: LiftAxis raises +X free end upward");
                    Assert((Quaternion.AngleAxis(75f, eAxis) * Vector3.left).y > 0.9f,
                        "Drawbridge: LiftAxis raises -X free end upward");
                    Assert((Quaternion.AngleAxis(75f, zAxis) * Vector3.forward).y > 0.9f,
                        "Drawbridge: LiftAxis raises +Z free end upward when !widthIsZ");

                    // LeafFootprint Z center uses full hinge.z (not half), and RestartRun from Paused closes the bridge.
                    KaliDrawbridge db = bridgeGo.AddComponent<KaliDrawbridge>();
                    InvokeNonPublic(db, "Awake"); // edit mode does not run Awake: find the leaves and hinge axes by hand
                    InvokeNonPublic(db, "Start");
                    MethodInfo isBlocked = typeof(KaliDrawbridge).GetMethod("IsBlocked", BindingFlags.Instance | BindingFlags.NonPublic);
                    Assert((bool)isBlocked.Invoke(db, new object[] { new Vector3(-3.6f, 3.8f, 6f), null }),
                        "Drawbridge: IsBlocked detects player at non-zero hinge.z");
                    Assert(!(bool)isBlocked.Invoke(db, new object[] { new Vector3(-3.6f, 3.8f, 3f), null }),
                        "Drawbridge: IsBlocked does not shift leaf footprint to hinge.z * 0.5");

                    FieldInfo angleField = typeof(KaliDrawbridge).GetField("angle", BindingFlags.Instance | BindingFlags.NonPublic);
                    FieldInfo cmdField = typeof(KaliDrawbridge).GetField("commandOpen", BindingFlags.Instance | BindingFlags.NonPublic);
                    angleField.SetValue(db, KaliDrawbridge.OpenAngleDeg);
                    cmdField.SetValue(db, true);
                    InvokeNonPublic(db, "ApplyAngle");
                    Assert(Quaternion.Angle(wGo.transform.rotation, Quaternion.identity) > 70f,
                        "Drawbridge: open leaf is rotated ~75 degrees before paused restart");

                    ctx.Manager.SetState(KaliGameState.Paused);
                    ctx.Manager.RestartRun();
                    Assert(Quaternion.Angle(wGo.transform.rotation, Quaternion.identity) < 0.01f
                        && (float)angleField.GetValue(db) == 0f
                        && !(bool)cmdField.GetValue(db),
                        "Drawbridge: RestartRun from Paused closes leaves back to 0 degrees");
                }
            }
            finally
            {
                if (westMesh != null) UnityEngine.Object.DestroyImmediate(westMesh);
                if (eastMesh != null) UnityEngine.Object.DestroyImmediate(eastMesh);
                if (zSpanMesh != null) UnityEngine.Object.DestroyImmediate(zSpanMesh);
            }
        }

        private static Mesh MakeBoxMesh(string name, Vector3 center, Vector3 size)
        {
            Vector3 e = size * 0.5f;
            var mesh = new Mesh { name = name };
            mesh.vertices = new[]
            {
                center + new Vector3(-e.x, -e.y, -e.z), center + new Vector3(e.x, -e.y, -e.z),
                center + new Vector3(e.x,  e.y, -e.z), center + new Vector3(-e.x,  e.y, -e.z),
                center + new Vector3(-e.x, -e.y,  e.z), center + new Vector3(e.x, -e.y,  e.z),
                center + new Vector3(e.x,  e.y,  e.z), center + new Vector3(-e.x,  e.y,  e.z)
            };
            mesh.triangles = new[]
            {
                0, 2, 1, 0, 3, 2, 4, 5, 6, 4, 6, 7,
                0, 1, 5, 0, 5, 4, 2, 3, 7, 2, 7, 6,
                0, 4, 7, 0, 7, 3, 1, 2, 6, 1, 6, 5
            };
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
#endif
