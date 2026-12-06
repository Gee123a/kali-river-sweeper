#if UNITY_EDITOR
using UnityEngine;
using KaliRiverSweeper.Core;

namespace KaliRiverSweeper.Editor
{
    public static partial class KaliCoreQaTests
    {
        private static void VerifyBundleObstacles()
        {
            try
            {
                // (a) Middle-band obstacle: bundles steer around it and continue downstream with zero overlap.
                using (QaContext ctx = new QaContext())
                {
                    KaliBundleField field = QaField;
                    float midX = QaCenter(10f).x;
                    KaliBundleObstacles.SetFootprintsForTest(new[]
                    {
                        new KaliBundleObstacles.Footprint(midX - 2.5f, midX + 2.5f, 8f, 12f)
                    });

                    field.Clear();
                    for (int i = 0; i < 200; i++)
                    {
                        float z = Mathf.Lerp(-4f, 6f, i / 199f);
                        float x = QaCenter(z).x + Mathf.Lerp(-4f, 4f, (i % 17) / 16f);
                        field.AddAt(WasteClass.Normal, new Vector3(x, 0f, z), 1);
                    }
                    Assert(field.Count == 200, "Seeded 200 bundles upstream of middle obstacle");
                    Assert(!field.AnyBundleInsideObstacle(), "Spawned bundles do not overlap middle obstacle");

                    for (int s = 0; s < 40; s++) field.Step(0.5f, 0f, 1f);
                    Assert(!field.AnyBundleInsideObstacle(), "Bundles traversing middle obstacle never lie inside footprint");

                    for (int s = 0; s < 160; s++) field.Step(0.5f, 0f, 1f);
                    Assert(!field.AnyBundleInsideObstacle(), "Bundles remain clear of middle obstacle after passing");
                    field.GetZBoundsForTest(out _, out float maxZAfterMid, out int stuckInside, 8f, 12f);
                    Assert(maxZAfterMid > 12f && stuckInside >= 0, $"Bundles steer past middle obstacle downstream (maxZ={maxZAfterMid:0.00})");
                }

                // (b) Full-width obstacle + (d) removal resumes flow.
                using (QaContext ctx = new QaContext())
                {
                    KaliBundleField field = QaField;
                    float wallX = QaCenter(21f).x;
                    KaliBundleObstacles.SetFootprintsForTest(new[]
                    {
                        new KaliBundleObstacles.Footprint(wallX - 25f, wallX + 25f, 20f, 22f)
                    });

                    field.Clear();
                    for (int i = 0; i < 60; i++)
                    {
                        float z = Mathf.Lerp(14f, 18f, i / 59f);
                        field.AddAt(WasteClass.Normal, QaCenter(z), 1);
                    }

                    for (int s = 0; s < 100; s++) field.Step(0.5f, 0f, 1f);
                    field.GetZBoundsForTest(out _, out float maxZBlocked, out _, 20f, 22f);
                    Assert(!field.AnyBundleInsideObstacle(), "Blocked bundles never enter full-width obstacle");
                    Assert(maxZBlocked < 20f, $"Full-width obstacle stops bundles upstream (maxZ={maxZBlocked:0.00})");
                    Assert(field.JamCount > 0, $"Full-width obstacle increments JamCount (got {field.JamCount})");

                    for (int s = 0; s < 10; s++) field.Step(0.016f, 0f, 1f);
                    field.GetZBoundsForTest(out _, out float maxZSmallSteps, out _, 20f, 22f);
                    Assert(maxZSmallSteps < 20f && field.JamCount == 60,
                        $"Small steps stay jammed upstream of full-width obstacle (jam={field.JamCount}, maxZ={maxZSmallSteps:0.00})");

                    // (d) Removing the obstacle resumes downstream flow and clears JamCount.
                    KaliBundleObstacles.SetFootprintsForTest(null);
                    for (int s = 0; s < 80; s++) field.Step(0.5f, 0f, 1f);
                    field.GetZBoundsForTest(out _, out float maxZResumed, out _, 20f, 22f);
                    Assert(maxZResumed > 22f && field.JamCount == 0,
                        $"Clearing obstacle lets bundles resume downstream (maxZ={maxZResumed:0.00}, jam={field.JamCount})");
                }

                // (c) All spawn paths (SeedRiver, Pour, AddAt) avoid obstacles.
                using (QaContext ctx = new QaContext())
                {
                    KaliBundleField field = QaField;
                    float srcX = QaCenter(-50f).x;
                    float midX = QaCenter(12f).x;
                    KaliBundleObstacles.SetFootprintsForTest(new[]
                    {
                        new KaliBundleObstacles.Footprint(srcX - 4f, srcX + 4f, -51.5f, -49f),
                        new KaliBundleObstacles.Footprint(midX - 5f, midX + 5f, 10f, 14f)
                    });

                    field.Clear();
                    field.SeedRiver(200, 50, 50);
                    field.Pour(WasteClass.Normal, 80);
                    field.AddAt(WasteClass.Normal, QaCenter(12f), 80);
                    Assert(field.Count == 460, $"All spawn paths preserve total count (got {field.Count})");
                    Assert(!field.AnyBundleInsideObstacle(), "SeedRiver, Pour and AddAt never place a bundle inside an obstacle");
                }

                // (e) Scene collider filter rules via Rebuild(0f).
                using (QaContext ctx = new QaContext())
                {
                    GameObject pole = ctx.Track(new GameObject("QA_WaterPole"));
                    pole.transform.position = new Vector3(QaCenter(30f).x, 0f, 30f);
                    pole.AddComponent<BoxCollider>().size = new Vector3(1f, 4f, 1f);

                    GameObject highDeck = ctx.Track(new GameObject("QA_HighDeck"));
                    highDeck.transform.position = new Vector3(QaCenter(30f).x + 5f, 3.8f, 30f);
                    highDeck.AddComponent<BoxCollider>().size = new Vector3(2f, 0.3f, 2f);

                    GameObject trig = ctx.Track(new GameObject("QA_TriggerBox"));
                    trig.transform.position = new Vector3(QaCenter(35f).x, 0f, 35f);
                    BoxCollider trigCol = trig.AddComponent<BoxCollider>();
                    trigCol.isTrigger = true;
                    trigCol.size = new Vector3(2f, 2f, 2f);

                    GameObject dyn = ctx.Track(new GameObject("QA_DynamicBody"));
                    dyn.transform.position = new Vector3(QaCenter(38f).x, 0f, 38f);
                    dyn.AddComponent<BoxCollider>().size = new Vector3(2f, 2f, 2f);
                    Rigidbody rb = dyn.AddComponent<Rigidbody>();
                    rb.isKinematic = false;
                    rb.useGravity = false;

                    GameObject ground = ctx.Track(new GameObject("Ground_QA_Ignored"));
                    ground.transform.position = new Vector3(QaCenter(42f).x, 0f, 42f);
                    ground.AddComponent<BoxCollider>().size = new Vector3(2f, 2f, 2f);

                    Physics.SyncTransforms();
                    KaliBundleObstacles.Rebuild(0f);

                    Assert(KaliBundleObstacles.ContainsPoint(KaliBundleField.SliceOf(30f), QaCenter(30f).x, 30f),
                        "Rebuild includes solid waterline pole");
                    Assert(!KaliBundleObstacles.ContainsPoint(KaliBundleField.SliceOf(30f), QaCenter(30f).x + 5f, 30f),
                        "Rebuild ignores high bridge deck above water");
                    Assert(!KaliBundleObstacles.ContainsPoint(KaliBundleField.SliceOf(35f), QaCenter(35f).x, 35f),
                        "Rebuild ignores trigger colliders");
                    Assert(!KaliBundleObstacles.ContainsPoint(KaliBundleField.SliceOf(38f), QaCenter(38f).x, 38f),
                        "Rebuild ignores non-kinematic Rigidbody colliders");
                    Assert(!KaliBundleObstacles.ContainsPoint(KaliBundleField.SliceOf(42f), QaCenter(42f).x, 42f),
                        "Rebuild ignores Ground* colliders");
                }
            }
            finally
            {
                KaliBundleObstacles.ClearTestOverride();
            }
        }
    }
}
#endif
