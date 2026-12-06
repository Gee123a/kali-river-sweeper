#if UNITY_EDITOR
using System.Reflection;
using UnityEditor;
using UnityEngine;
using KaliRiverSweeper.Core;

namespace KaliRiverSweeper.Editor
{
    public static partial class KaliCoreQaTests
    {
        private static void VerifyCrewWorkers()
        {
            try
            {
                int sliceCount = KaliRiverBanks.SliceCount;
                float[] synLeft = new float[sliceCount];
                float[] synRight = new float[sliceCount];
                for (int s = 0; s < sliceCount; s++)
                {
                    synLeft[s] = -10f;
                    synRight[s] = 10f;
                }
                KaliRiverBanks.SetEdgesForTest(synLeft, synRight, applyInset: true);

                // Block the default West slot-0 bank spot to prove stand placement steers clear of obstacle footprints.
                KaliBundleObstacles.SetFootprintsForTest(new[]
                {
                    new KaliBundleObstacles.Footprint(-12f, -9f, 70f, 73.5f)
                });

                using (QaContext ctx = new QaContext())
                {
                    RiverGameManager gm = ctx.Manager;
                    gm.monsoonCountdownRemaining = 100000f;

                    KaliCrewWorkers workers = ctx.Track(new GameObject("QA_CrewWorkers")).AddComponent<KaliCrewWorkers>();
                    InvokeNonPublic(workers, "Awake");
                    workers.InitializeForManager(gm);

                    // (a) Level progression: 0 -> 2 -> 4 -> 6 workers.
                    Assert(gm.crewLevel == 0 && workers.ActiveWorkerCount == 0, "CrewWorkers starts with 0 workers at level 0");

                    gm.rupiah = 5000000;
                    gm.apd = 2000;
                    gm.communityTrust = 80;

                    Assert(gm.BuyCrew() && gm.crewLevel == 1 && workers.ActiveWorkerCount == 2 && workers.VisibleWorkerCount == 2,
                        $"CrewWorkers Lv 1 spawns 2 visible workers (got {workers.ActiveWorkerCount}/{workers.VisibleWorkerCount})");
                    Assert(gm.BuyCrew() && gm.crewLevel == 2 && workers.ActiveWorkerCount == 4 && workers.VisibleWorkerCount == 4,
                        $"CrewWorkers Lv 2 spawns 4 visible workers (got {workers.ActiveWorkerCount}/{workers.VisibleWorkerCount})");
                    Assert(gm.BuyCrew() && gm.crewLevel == 3 && workers.ActiveWorkerCount == 6 && workers.VisibleWorkerCount == 6,
                        $"CrewWorkers Lv 3 spawns 6 visible workers (got {workers.ActiveWorkerCount}/{workers.VisibleWorkerCount})");

                    // (b) Component stripping and stand point rules (bank outside water, clear of obstacles, >= 2.5 m spaced).
                    for (int i = 0; i < 6; i++)
                    {
                        GameObject go = workers.GetWorkerObject(i);
                        Assert(go != null && go.name == $"Crew_Worker_{i + 1}", $"Worker {i} named Crew_Worker_{i + 1}");
                        Assert(go.GetComponentsInChildren<Collider>(true).Length == 0, $"Crew_Worker_{i + 1} has zero Colliders");
                        Assert(go.GetComponentsInChildren<Rigidbody>(true).Length == 0, $"Crew_Worker_{i + 1} has zero Rigidbodies");
                        Assert(go.GetComponentsInChildren<KaliNpcInteractable>(true).Length == 0, $"Crew_Worker_{i + 1} has no KaliNpcInteractable");
                        Assert(go.GetComponentsInChildren<KaliAmbientNpc>(true).Length == 0, $"Crew_Worker_{i + 1} has no KaliAmbientNpc");
                        Assert(go.GetComponentsInChildren<KaliHitStagger>(true).Length == 0, $"Crew_Worker_{i + 1} has no KaliHitStagger");

                        Vector3 sp = workers.GetWorkerStandPoint(i);
                        Assert(sp.z >= KaliCrewWorkers.MinStandZ && sp.z <= KaliCrewWorkers.MaxStandZ,
                            $"Crew_Worker_{i + 1} stands near gate z in [56, 73] (z={sp.z:F2})");
                        KaliRiverBanks.GetEdges(sp.z, out float edgeL, out float edgeR);
                        float bankClearance = sp.x < edgeL ? edgeL - sp.x : sp.x - edgeR;
                        Assert(KaliCrewWorkers.MinBankOffsetM >= 2.40f && bankClearance >= KaliCrewWorkers.MinBankOffsetM - 0.01f,
                            $"Crew_Worker_{i + 1} stands >= {KaliCrewWorkers.MinBankOffsetM:F2} m outside water edges [{edgeL:F2}, {edgeR:F2}] (x={sp.x:F2}, clearance={bankClearance:F2})");
                        if (GameObject.Find("SM_Env_RiverValleyTerrain") != null
                            && Physics.Raycast(new Vector3(sp.x, sp.y + 2f, sp.z), Vector3.down, out RaycastHit groundHit, 5f, ~0, QueryTriggerInteraction.Ignore))
                        {
                            Assert(groundHit.normal.y >= 0.85f,
                                $"Crew_Worker_{i + 1} stands on flat bank top (normal.y={groundHit.normal.y:F2})");
                        }
                        Assert(!KaliBundleObstacles.ContainsPoint(KaliBundleField.SliceOf(sp.z), sp.x, sp.z),
                            $"Crew_Worker_{i + 1} stand point clears obstacle footprints");

                        for (int j = 0; j < i; j++)
                        {
                            Vector3 prev = workers.GetWorkerStandPoint(j);
                            float dist = Vector2.Distance(new Vector2(sp.x, sp.z), new Vector2(prev.x, prev.z));
                            Assert(dist >= 2.49f, $"Crew_Worker_{i + 1} spaced >= 2.5 m from Crew_Worker_{j + 1} (got {dist:F2} m)");
                        }
                    }

                    // (c) Events fire once per active second when taken > 0, spawn pooled flights, and do not fire on an empty river.
                    gm.RestartRun();
                    gm.monsoonCountdownRemaining = 100000f;
                    gm.rupiah = 2000000;
                    gm.apd = 500;
                    gm.communityTrust = 80;
                    Assert(gm.BuyCrew() && gm.BuyCrew() && gm.crewLevel == 2, "Re-hired Lv 2 crew after restart");

                    int workedEvents = 0;
                    int lastTaken = 0;
                    int takeEvents = 0;
                    gm.OnCrewWorked += (taken, _) => { workedEvents++; lastTaken = taken; };
                    gm.OnCrewTake += _ => takeEvents++;

                    int pullsBefore = workers.TotalPullsTriggered;
                    for (int s = 0; s < 3; s++) InvokeNonPublic(gm, "Tick", 1f);
                    Assert(workedEvents == 3 && lastTaken == 3,
                        $"OnCrewWorked fires once per working second with taken=3 at Lv 2 (events={workedEvents}, last={lastTaken})");
                    Assert(takeEvents == 9 && workers.TotalPullsTriggered == pullsBefore + 9,
                        $"OnCrewTake fires for up to 3 bundles/sec (takeEvents={takeEvents}, pulls={workers.TotalPullsTriggered - pullsBefore})");
                    Assert(workers.ActiveFlightCount > 0 && workers.ActiveFlightCount <= KaliCrewWorkers.MaxFlights,
                        $"Pooled bundle flights active after pulls (count={workers.ActiveFlightCount})");

                    workers.StepWorkers(1.5f);
                    Assert(workers.ActiveFlightCount == 0, "Flights finish and return to pool after duration");

                    QaField.Clear();
                    int workedAtEmpty = workedEvents;
                    int takeAtEmpty = takeEvents;
                    int pullsAtEmpty = workers.TotalPullsTriggered;
                    // Not Tick: the manager pours new bundles into an emptied river every second, which the crew would then take.
                    InvokeNonPublic(gm, "RemoveForCrew", 3);
                    InvokeNonPublic(gm, "RemoveForCrew", 3);
                    Assert(workedEvents == workedAtEmpty && takeEvents == takeAtEmpty && workers.TotalPullsTriggered == pullsAtEmpty,
                        "No crew events or pulls fire when river has no Normal bundles");

                    // (d) Stopped crew (low trust or unpaid upkeep) triggers zero pulls.
                    gm.ResetRiver();
                    gm.monsoonCountdownRemaining = 100000f;
                    gm.communityTrust = 10;
                    int pullsLowTrust = workers.TotalPullsTriggered;
                    for (int s = 0; s < 3; s++) InvokeNonPublic(gm, "Tick", 1f);
                    workers.StepWorkers(0.1f);
                    Assert(!gm.CrewActive && workers.TotalPullsTriggered == pullsLowTrust && workers.ActiveFlightCount == 0,
                        "Stopped crew (low trust) triggers no pulls or bundle flights");

                    gm.communityTrust = 80;
                    gm.crewLevel = 1;
                    gm.rupiah = 0;
                    for (int s = 0; s < 610; s++) InvokeNonPublic(gm, "Tick", 0.5f);
                    Assert(gm.CrewStatusLabel == "berhenti (upkeep belum dibayar)", "Crew enters unpaid-upkeep stop");
                    workers.StepWorkers(1.5f);
                    int pullsUnpaid = workers.TotalPullsTriggered;
                    for (int s = 0; s < 3; s++) InvokeNonPublic(gm, "Tick", 1f);
                    workers.StepWorkers(0.1f);
                    Assert(workers.TotalPullsTriggered == pullsUnpaid && workers.ActiveFlightCount == 0,
                        "Stopped crew (unpaid upkeep) triggers no pulls or bundle flights");

                    // (e) Monsoon storm hides workers after inland walk and shows them again when the storm clears.
                    gm.rupiah = 1000000; // Gotong Royong costs Rp 750.000 and 200 APD
                    gm.apd = 500;
                    gm.communityTrust = 80;
                    Assert(gm.BuyCrew() && gm.crewLevel == 2 && workers.ActiveWorkerCount == 4 && workers.VisibleWorkerCount == 4,
                        "Lv 2 crew active and visible before storm");

                    gm.SetWeather(true);
                    for (int s = 0; s < 8; s++) workers.StepWorkers(0.5f);
                    Assert(workers.VisibleWorkerCount == 0 && workers.ActiveFlightCount == 0,
                        $"Storm hides all crew workers once inland (visible={workers.VisibleWorkerCount})");

                    gm.SetWeather(false);
                    workers.StepWorkers(0.5f);
                    workers.StepWorkers(0.5f);
                    Assert(workers.VisibleWorkerCount == 4,
                        $"End of storm restores all 4 crew workers (visible={workers.VisibleWorkerCount})");

                    // High floodwater (waterY >= 1.35 m) retreats and hides workers instead of hovering over water.
                    gm.currentWaterLevelY = 1.40f;
                    for (int s = 0; s < 8; s++) workers.StepWorkers(0.5f);
                    Assert(workers.VisibleWorkerCount == 0 && workers.ActiveFlightCount == 0,
                        $"High floodwater (waterY >= 1.35 m) retreats workers onto dry ground (visible={workers.VisibleWorkerCount})");
                    gm.currentWaterLevelY = 0f;
                    workers.StepWorkers(0.5f);
                    workers.StepWorkers(0.5f);
                    Assert(workers.VisibleWorkerCount == 4,
                        $"Receding floodwater restores all 4 crew workers (visible={workers.VisibleWorkerCount})");

                    // (f) Restart removes workers; ApplySave restores crew count.
                    gm.RestartRun();
                    Assert(gm.crewLevel == 0 && workers.ActiveWorkerCount == 0 && workers.VisibleWorkerCount == 0,
                        "RestartRun resets crewLevel to 0 and removes workers");

                    KaliSaveData save = gm.CaptureSave();
                    save.crewLevel = 2;
                    save.riverNormal = 1000;
                    gm.ApplySave(save);
                    Assert(gm.crewLevel == 2 && workers.ActiveWorkerCount == 4,
                        $"ApplySave with crewLevel=2 creates 4 workers (got {workers.ActiveWorkerCount})");

                    // (g) HUD rate suffix formatting keeps CrewStatusLabel intact.
                    Assert(KaliCrewWorkers.FormatHudLine(0, string.Empty) == string.Empty, "HUD crew line empty at level 0");
                    Assert(KaliCrewWorkers.FormatHudLine(2, "aktif") == "Regu Lv 2: aktif (3/dtk)",
                        "HUD crew line appends rate suffix when active");
                    Assert(KaliCrewWorkers.FormatHudLine(2, "berhenti (badai)") == "Regu Lv 2: berhenti (badai)",
                        "HUD crew line preserves stop reason unchanged");

                    // (h) SK_VillagerNPC.fbx exports PullFromRiver + Walk, and KaliCrewWorkers uses PullFromRiver forward.
                    Object[] npcAssets = AssetDatabase.LoadAllAssetsAtPath("Assets/_Project/Rigging/SK_VillagerNPC.fbx");
                    bool hasPullClip = false, hasWalkClip = false;
                    for (int i = 0; i < npcAssets.Length; i++)
                    {
                        if (npcAssets[i] is AnimationClip clip)
                        {
                            if (clip.name == "PullFromRiver") hasPullClip = true;
                            else if (clip.name == "Walk") hasWalkClip = true;
                        }
                    }
                    Assert(hasPullClip, "SK_VillagerNPC.fbx exports PullFromRiver clip");
                    Assert(hasWalkClip, "SK_VillagerNPC.fbx exports Walk clip");

                    KaliAmbientNpc[] sceneNpcs = Object.FindObjectsOfType<KaliAmbientNpc>(true);
                    if (sceneNpcs.Length > 0)
                    {
                        bool anyWired = false;
                        for (int i = 0; i < sceneNpcs.Length; i++)
                        {
                            KaliAmbientNpc npc = sceneNpcs[i];
                            if (npc != null && npc.pullFromRiverClip != null && npc.pullFromRiverClip.name == "PullFromRiver"
                                && npc.walkClip != null && npc.walkClip.name == "Walk")
                            {
                                anyWired = true;
                                break;
                            }
                        }
                        Assert(anyWired, "Baked ambient NPC has pullFromRiverClip (PullFromRiver) and walkClip (Walk) wired");

                        FieldInfo pullClipField = typeof(KaliCrewWorkers).GetField("pullClip", BindingFlags.Instance | BindingFlags.NonPublic);
                        FieldInfo walkClipField = typeof(KaliCrewWorkers).GetField("walkClip", BindingFlags.Instance | BindingFlags.NonPublic);
                        FieldInfo pullReverseField = typeof(KaliCrewWorkers).GetField("pullPlayReverse", BindingFlags.Instance | BindingFlags.NonPublic);
                        AnimationClip resolvedPull = pullClipField?.GetValue(workers) as AnimationClip;
                        AnimationClip resolvedWalk = walkClipField?.GetValue(workers) as AnimationClip;
                        bool reversed = pullReverseField != null && (bool)pullReverseField.GetValue(workers);
                        Assert(resolvedPull != null && resolvedPull.name == "PullFromRiver", "KaliCrewWorkers resolves PullFromRiver clip");
                        Assert(resolvedWalk != null && resolvedWalk.name == "Walk", "KaliCrewWorkers resolves Walk clip");
                        Assert(!reversed, "KaliCrewWorkers plays PullFromRiver forward (pullPlayReverse == false)");
                    }
                }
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
