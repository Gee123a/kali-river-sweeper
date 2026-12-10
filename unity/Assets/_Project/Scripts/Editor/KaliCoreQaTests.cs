#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using KaliRiverSweeper.Core;
using KaliRiverSweeper.Player;

namespace KaliRiverSweeper.Editor
{
    public static partial class KaliCoreQaTests
    {
        private sealed class QaContext : IDisposable
        {
            public readonly RiverGameManager Manager;
            private readonly RiverGameManager prevInstance;
            private readonly List<GameObject> tempObjects = new List<GameObject>();
            private readonly List<(GunungNodeController node, float health, Vector3 scale, Vector3 pos, bool active)> savedNodes =
                new List<(GunungNodeController, float, Vector3, Vector3, bool)>();

            // RestartRun() reaches scene objects via FindObjectOfType (player teleport, Gunung restore), so snapshot them all.
            private readonly List<(Transform t, Vector3 pos, Quaternion rot)> savedPlayers = new List<(Transform, Vector3, Quaternion)>();

            public QaContext(bool isolateSceneGunungNodes = false)
            {
                prevInstance = RiverGameManager.Instance;
                SetManagerInstance(null);

                foreach (GunungNodeController node in UnityEngine.Object.FindObjectsOfType<GunungNodeController>(true))
                {
                    savedNodes.Add((node, node.nodeHealth, node.transform.localScale, node.transform.position, node.gameObject.activeSelf));
                    if (isolateSceneGunungNodes) node.nodeHealth = 0f;
                }
                foreach (KaliPlayerController player in UnityEngine.Object.FindObjectsOfType<KaliPlayerController>(true))
                {
                    savedPlayers.Add((player.transform, player.transform.position, player.transform.rotation));
                }

                Track(new GameObject("QA_BundleField")).AddComponent<KaliBundleField>(); // Awake/OnEnable make it KaliBundleField.Instance
                GameObject go = Track(new GameObject("QA_RiverGameManager"));
                Manager = go.AddComponent<RiverGameManager>();
                InvokeNonPublic(Manager, "Awake");
                Manager.SetState(KaliGameState.Playing); // spec I: Tick only runs in Playing (the scene starts in Title)
                Manager.ResetRiver(); // what Start() does in a real run
            }

            public GameObject Track(GameObject go)
            {
                tempObjects.Add(go);
                return go;
            }

            public void Dispose()
            {
                for (int i = tempObjects.Count - 1; i >= 0; i--)
                {
                    if (tempObjects[i] != null) UnityEngine.Object.DestroyImmediate(tempObjects[i]);
                }

                for (int i = 0; i < savedNodes.Count; i++)
                {
                    var s = savedNodes[i];
                    if (s.node == null) continue;
                    s.node.nodeHealth = s.health;
                    s.node.transform.localScale = s.scale;
                    s.node.transform.position = s.pos;
                    s.node.gameObject.SetActive(s.active);
                }

                for (int i = 0; i < savedPlayers.Count; i++)
                {
                    var s = savedPlayers[i];
                    if (s.t == null) continue;
                    s.t.SetPositionAndRotation(s.pos, s.rot);
                }

                SetManagerInstance(prevInstance);
                Time.timeScale = 1f; // pause / ending / shop set it to 0 in edit mode too
            }

            private static void SetManagerInstance(RiverGameManager value)
            {
                PropertyInfo prop = typeof(RiverGameManager).GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
                prop?.SetValue(null, value);
            }
        }

        [MenuItem("KALI/QA/Run Core Verification")]
        public static void RunCoreVerification()
        {
            Action[] suite = new Action[]
            {
                VerifyRiverWaterLevelsAndFlood,
                VerifyRiverSeedSpanAndPourConservation,
                VerifyGrabFromRiverRolesAndDump,
                VerifyBundleJamAndFlowResume,
                VerifyMountainHpWinAndRestart,
                VerifyWastePickupStationsFinesAndPengepul,
                VerifyBiohazardDotAndHealthFail,
                VerifyToolCatalogAndUnlocks,
                VerifyEventsGunungBreachAndFourEndings,
                VerifyRiverMathAndComponents,
                VerifyChildColliderLookupAndSingleEndingGuard,
                VerifyPrefabHitboxProportions,
                VerifyDermagaRiverPortLimits,
                VerifyTask4dAnd4fUxContracts,
                VerifySwimmingStaminaAndDrowning,
                VerifyDayNightCycle,
                VerifyKampungRowsAndMapEdge,
                VerifyAmbientRiverNpcs,
                VerifyObjectiveChain,
                VerifyToolRolesAndPickupRules,
                VerifyGameStatesAndRestartReseed,
                VerifyWaypointChevronTokensAndMaterials,
                VerifyNpcPickLineAndEsTehPurchase,
                VerifyNpcFacingTalkRule,
                VerifyBakedSceneVillagersAndDirector,
                VerifyBakedEnvDressingClearance,
                VerifyMonsoonStormCycle,
                VerifyLiftTableAndScoopRadius,
                VerifyStorageLevelsAndHolders,
                VerifyTrukSampah,
                VerifyPayTrustFinesAndPrick,
                VerifyBakedDropBoxes,
                VerifyExcavatorUnloadRepeatsAndBeatsHub,
                VerifyAudio,
                VerifySettingsAndAchievements,
                VerifyQuests,
                VerifyGuideRoute,
                VerifyEasterEggs,
                VerifyVillagerFeet,
                VerifyVillagerDialogue,
                VerifyToolSwingAndHeadLook,
                VerifyWesleyScenery,
                VerifyDropBoxPickupAndMap,
                VerifyHudAdviceAndStationSheet,
                VerifyShop,
                VerifyMaterialsAndCrew,
                VerifyMovementRules,
                VerifyDrawbridge,
                VerifyDrawbridgeGeometry,
                VerifySave,
                VerifyBundleObstacles,
                VerifyRiverBanksAndWidth,
                VerifyRiverBanksRealScene,
                VerifyCrewWorkers,
                VerifyNpcRiverStages,
                VerifyMoneySaturates,
                VerifyBakedSceneContentAndProps
            };

            assertCount = 0;
            for (int i = 0; i < suite.Length; i++)
            {
                suite[i]();
            }

            Debug.Log($"[KALI QA] PASS: {suite.Length}/{suite.Length} core verification suites passed ({assertCount} Assert calls).");
        }

        [MenuItem("KALI/QA/Run Main Scene Core Verification")]
        public static void RunMainSceneCoreVerification()
        {
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Project/Scenes/Main.unity");
            RunCoreVerification();
        }

        // Spec e: water 0 at 3000 bundles, linear to 2.45 m at 8000; a full river floods. Storm rain adds 0.55 m.
        private static void VerifyRiverWaterLevelsAndFlood()
        {
            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                AssertApprox(0f, gm.currentWaterLevelY, 0.0001f, "Run start water is 0 at 3000 bundles");
                AssertApprox(0.55f, RiverGameManager.MaxRainRiseY, 0.0001f, "Storm rain rises 0.55 m");
                Assert(!gm.IsBankOverflowing && !gm.IsSellLocked, "Start water must not overflow or lock sell");

                QaFillRiverTo(gm, 5500);
                AssertApprox(1.225f, gm.currentWaterLevelY, 0.001f, "5500 bundles -> 1.225 m");
                QaFillRiverTo(gm, 5858);
                Assert(gm.IsBankOverflowing && !gm.IsSellLocked, "5858 bundles (>= 1.40 m) only overflows the bank");
                QaFillRiverTo(gm, 6776);
                Assert(gm.IsSellLocked, "6776 bundles (>= 1.85 m) locks sell");
                QaFillRiverTo(gm, 7999);
                Assert(gm.activeEnding == GameEnding.None && gm.currentWaterLevelY < gm.fatalFloodWaterY, "7999 bundles stays under the fatal 2.45 m");
                QaFillRiverTo(gm, 8000);
                Assert(gm.activeEnding == GameEnding.FloodFail, "8000 bundles floods (FloodFail)");
            }

            // Storm rain (0.55 m) cuts the headroom: the flood now comes at about 6900 bundles.
            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                gm.rainRiseY = RiverGameManager.MaxRainRiseY;
                QaFillRiverTo(gm, 6850);
                Assert(gm.activeEnding == GameEnding.None, "6850 bundles with full storm rain is still safe");
                QaFillRiverTo(gm, 6900);
                Assert(gm.activeEnding == GameEnding.FloodFail, "6900 bundles with full storm rain floods");
            }
        }

        // Spec a: ResetRiver seeds 3000 bundles across the whole river from a full mountain (HP = 20 x (stock + river)).
        // Spec b: pouring moves stock into the river, leaves HP alone and stops at zero stock.
        private static void VerifyRiverSeedSpanAndPourConservation()
        {
            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                KaliBundleField field = QaField;
                Assert(gm.mountainHp == RiverGameManager.MountainHpStart, "ResetRiver: mountain HP 1,000,000");
                Assert(field.Count == RiverGameManager.RiverStartBundles && gm.TotalTrashInRiver == 3000, "ResetRiver: 3000 bundles in the river");
                Assert(gm.MountainStock == 47000 && gm.mountainHp / RiverGameManager.HpPerBundle == gm.MountainStock + field.Count, "stock + river == HP / 20 at start");
                foreach (float z in new[] { KaliBundleField.SourceZ, 12f, KaliBundleField.BarrierZ })
                {
                    Vector3 near = QaNearest(QaCenter(z));
                    Assert(Mathf.Abs(near.z - z) <= 20f, $"A bundle lies within 20 m of z={z} (nearest z={near.z:0.0})");
                }

                Vector3 aim = QaNearest(QaCenter(20f), WasteClass.Normal);
                Assert(gm.GrabFromRiver(aim, 0.01f, aim) == 1, "One grab drops the river below the floor");
                int stockBefore = gm.MountainStock, hpBefore = gm.mountainHp, countBefore = field.Count;
                InvokeNonPublic(gm, "TickRiver", 1f);
                Assert(field.Count == countBefore + 30 && gm.MountainStock == stockBefore - 30, "Below the floor the mountain pours at the base 30 bundles/s");
                Assert(gm.mountainHp == hpBefore && gm.MountainStock + field.Count == hpBefore / RiverGameManager.HpPerBundle,
                    "Pouring conserves stock + river == HP / 20");
                gm.ResetRiver();
                gm.kampungBinsInstalled = false;

                int hp0 = gm.mountainHp, river0 = field.Count;
                InvokeNonPublic(gm, "Tick", 1f);
                // At or above the floor the pour follows the best tool: spoon 30 * 0.102 = 3.06/s (whole bundles only).
                Assert(field.Count == river0 + 3 && gm.mountainHp == hp0, "At the floor with only the spoon the pour is gentle (3 bundles in 1 s) without changing HP");
                Assert(gm.MountainStock + field.Count == gm.mountainHp / RiverGameManager.HpPerBundle, "Pour conserves stock + river == HP / 20");

                gm.stockNormal = 5; gm.stockMedical = 0; gm.stockBiohazard = 0;
                InvokeNonPublic(gm, "Tick", 10f);
                Assert(gm.MountainStock == 0 && field.Count == river0 + 3 + 5 && gm.mountainHp == hp0, "Pour stops at zero stock and leaves HP alone");
            }
        }

        // Spec c: a grab costs 20 HP per bundle and respects role and cargo. Spec d: dump restores HP; station deposit touches neither.
        private static void VerifyGrabFromRiverRolesAndDump()
        {
            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                gm.cargoCapacity = 30;
                Vector3 anywhere = QaCenter(20f);
                int hp0 = gm.mountainHp;

                gm.SelectSlot(0); // Serok #01: batch of Normal
                int serokBatch = ToolCatalog.GetTool(1).BatchCount;
                Vector3 aim = QaNearest(anywhere, WasteClass.Normal);
                Vector3 beyondReach = aim + Vector3.right * (gm.ScoopReach(false) + 1f);
                Assert(!gm.TryGetScoopTarget(aim, 0.01f, beyondReach, false, out _)
                    && gm.GrabFromRiver(aim, 0.01f, beyondReach) == 0, "Preview and grab both reject bundles outside player reach");
                Assert(gm.TryGetScoopTarget(aim, 0.01f, aim, false, out WasteClass previewClass)
                    && previewClass == WasteClass.Normal, "Preview selects the in-reach Normal bundle");
                int taken = gm.GrabFromRiver(aim, 1000f, aim);
                Assert(taken == Mathf.Min(serokBatch, 30) && gm.normalCargo == taken && gm.cargoCount == taken, $"Serok grabs its batch of Normal ({taken}/{serokBatch})");
                Assert(gm.mountainHp == hp0 - taken * RiverGameManager.HpPerBundle, "Each grabbed bundle costs 20 HP");

                gm.hotbar[1] = 3; gm.SelectSlot(1); // #03 Capit: Medical only
                int space = gm.cargoCapacity - gm.cargoCount;
                int capitBatch = ToolCatalog.GetTool(3).BatchCount;
                int normalBefore = gm.normalCargo;
                Vector3 medicalAt = QaNearest(anywhere, WasteClass.Medical);
                int medTaken = gm.GrabFromRiver(medicalAt, 1000f, medicalAt);
                Assert(medTaken == Mathf.Min(capitBatch, space) && gm.medicalCargo == medTaken && gm.normalCargo == normalBefore, $"Capit grabs Medical only ({medTaken}/{capitBatch})");

                gm.hotbar[2] = 8; gm.SelectSlot(2); // #08 Ganco: Biohazard only
                space = gm.cargoCapacity - gm.cargoCount;
                int ganBatch = ToolCatalog.GetTool(8).BatchCount;
                Vector3 biohazardAt = QaNearest(anywhere, WasteClass.Biohazard);
                int bioTaken = gm.GrabFromRiver(biohazardAt, 1000f, biohazardAt);
                Assert(bioTaken == Mathf.Min(ganBatch, space) && gm.biohazardCargo == bioTaken, $"Ganco grabs Biohazard only ({bioTaken}/{ganBatch})");

                // A wrong role takes at most one Normal (no Medical at the aim point).
                gm.SelectSlot(1);
                Vector3 normalAt = QaNearest(QaCenter(-30f), WasteClass.Normal);
                int nBefore = gm.normalCargo, mBefore = gm.medicalCargo;
                int stray = gm.GrabFromRiver(normalAt, 0.01f, normalAt);
                Assert(stray == 1 && gm.normalCargo == nBefore + 1 && gm.medicalCargo == mBefore, "A wrong-role grab takes at most one Normal");

                // Refill to the 3000 floor from stock (conservation holds) so the dump visibly raises the water.
                int missing = Mathf.Max(0, RiverGameManager.RiverStartBundles - gm.TotalTrashInRiver);
                gm.stockNormal -= missing;
                QaField.Pour(WasteClass.Normal, missing);
                InvokeNonPublic(gm, "TickRiver", 0f);
                Assert(!gm.IsSellLocked, "Water is below Sell-Lock before the dump");
                int cargo = gm.cargoCount, riverBefore = gm.TotalTrashInRiver, hpBefore = gm.mountainHp;
                int expectedTrust = Mathf.Max(0, gm.communityTrust + KaliStorage.TrustDelta(gm.medicalCargo + gm.biohazardCargo, false));
                float clarityBefore = gm.waterClarity;
                bool notifiedWithUpdatedWater = false;
                gm.OnStateChanged += () => notifiedWithUpdatedWater = gm.waterClarity < clarityBefore;
                int dropped = gm.DumpCargoOnHighGround();
                Assert(dropped == cargo && gm.cargoCount == 0 && gm.TotalTrashInRiver == riverBefore + cargo && gm.mountainHp == hpBefore + cargo * RiverGameManager.HpPerBundle, "Dump returns cargo to the river and restores HP");
                Assert(gm.MountainStock + gm.TotalTrashInRiver == gm.mountainHp / RiverGameManager.HpPerBundle, "stock + river == HP / 20 after grabs and dump");
                Assert(notifiedWithUpdatedWater && gm.communityTrust == expectedTrust,
                    "Dump notifies with updated water and clarity and takes the capped trust penalty");

                // A huge load dumped into a nearly full river must not flood; the overflow returns to the mountain.
                int fillUp = 6700 - gm.TotalTrashInRiver;
                gm.stockNormal -= fillUp;
                QaField.Pour(WasteClass.Normal, fillUp);
                gm.normalCargo = 2000;
                InvokeNonPublic(gm, "SyncCargoTotal");
                hpBefore = gm.mountainHp;
                int heldBefore = gm.MountainStock + gm.TotalTrashInRiver;
                Assert(gm.DumpCargoOnHighGround() == 2000 && !gm.IsSellLocked && gm.activeEnding == GameEnding.None, "A large dump stays below Sell-Lock");
                Assert(gm.mountainHp == hpBefore + 2000 * RiverGameManager.HpPerBundle && gm.MountainStock + gm.TotalTrashInRiver == heldBefore + 2000,
                    "Overflow from a dump returns to the mountain with its HP");

                gm.excavatorUnlocked = true;
                gm.rupiah = 5000;
                Assert(!gm.BuyUpgrade(UpgradeTier.Gerobak) && gm.rupiah == 5000, "No gerobak before the sack, even with the excavator owned");
                gm.excavatorUnlocked = false;

                // Station deposit changes neither HP nor the river.
                gm.SelectSlot(0);
                normalAt = QaNearest(anywhere, WasteClass.Normal);
                gm.GrabFromRiver(normalAt, 0.01f, normalAt);
                int hpS = gm.mountainHp, riverS = gm.TotalTrashInRiver;
                int sold = gm.DiscardWasteAtStation(DiscardStationType.BankSampah, WasteClass.Normal);
                Assert(sold > 0 && gm.mountainHp == hpS && gm.TotalTrashInRiver == riverS, "Station deposit changes neither HP nor the river");
            }
        }

        // Spec g: the river jams from the full gate slice upstream; the scoop takes jammed bundles; flow resumes after the gate drains.
        private static void VerifyBundleJamAndFlowResume()
        {
            Assert(Mathf.Approximately(KaliBundleField.SourceZ, -60f),
                $"SourceZ is -60 inside Gunung Sampah toe (got {KaliBundleField.SourceZ})");
            Assert(Mathf.Approximately(KaliBundleField.BarrierZ, 78f),
                $"BarrierZ is 78 inside PintuAirPile_Zone (got {KaliBundleField.BarrierZ})");
            Assert(KaliBundleField.DefaultDriftSpeed >= 0.50f && Mathf.Approximately(KaliBundleField.DefaultDriftSpeed, 0.55f),
                $"DefaultDriftSpeed is 0.55 m/s (>= 0.50, got {KaliBundleField.DefaultDriftSpeed})");

            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                KaliBundleField field = QaField;

                // Poured batch scatters organically across Z (no single-row horizontal wave).
                field.Clear();
                field.Pour(WasteClass.Normal, 60);
                field.GetZBoundsForTest(out float pourMinZ, out float pourMaxZ, out _, KaliBundleField.SourceZ, KaliBundleField.BarrierZ);
                Assert(pourMaxZ - pourMinZ > 2.5f,
                    $"Poured batch Z span > 2.5 m (got {pourMaxZ - pourMinZ:F2} m from {pourMinZ:F2} to {pourMaxZ:F2})");

                field.Clear();
                field.AddAt(WasteClass.Biohazard, QaCenter(77.5f), 200); // fills the last 2 m slice [76, 78) past its cap
                field.AddAt(WasteClass.Normal, QaCenter(70f), 1);      // several slices upstream of the gate
                field.Step(30f, 0f, 1f); // 16.5 m at 0.55 m/s
                Vector3 blocked = QaNearest(QaCenter(76f), WasteClass.Normal);
                Assert(field.JamCount == 201 && blocked.z >= 74f && blocked.z < 76f,
                    $"A large step stops the upstream bundle before the full [76, 78) gate slice (z={blocked.z:F2}, jam={field.JamCount})");

                // Jammed bundles never snap backward across repeated Step(1f, 0f, 1f) calls while gate slice is full.
                field.GetZBoundsForTest(out float prevMinZ, out float prevMaxZ, out _, KaliBundleField.SourceZ, KaliBundleField.BarrierZ);
                float prevBlockedZ = blocked.z;
                for (int step = 0; step < 5; step++)
                {
                    field.Step(1f, 0f, 1f);
                    field.GetZBoundsForTest(out float curMinZ, out float curMaxZ, out _, KaliBundleField.SourceZ, KaliBundleField.BarrierZ);
                    float curBlockedZ = QaNearest(QaCenter(76f), WasteClass.Normal).z;
                    Assert(curMinZ >= prevMinZ - 0.001f && curMaxZ >= prevMaxZ - 0.001f && curBlockedZ >= prevBlockedZ - 0.001f,
                        $"Jammed bundles never snap backward on step {step + 1} (minZ {prevMinZ:F3}->{curMinZ:F3}, maxZ {prevMaxZ:F3}->{curMaxZ:F3}, normalZ {prevBlockedZ:F3}->{curBlockedZ:F3})");
                    prevMinZ = curMinZ;
                    prevMaxZ = curMaxZ;
                    prevBlockedZ = curBlockedZ;
                }

                int drained = field.Grab(QaCenter(77.5f), 1000f, WasteClass.Biohazard, 100);
                Assert(drained == 100, "Grab removes 100 gate bundles");
                field.Step(20f, 0f, 1f);
                Vector3 resumed = QaNearest(QaCenter(77.5f), WasteClass.Normal);
                Assert(resumed.z >= 76f && resumed.z > blocked.z,
                    $"The blocked bundle advances into the drained [76, 78) gate slice (z={resumed.z:F2})");

                gm.SelectSlot(0);
                Assert(field.TryFindNearest(resumed, out _, out _, WasteClass.Normal, 0.01f, true), "The bundle at the gate is jammed");
                Assert(gm.TryGetScoopTarget(resumed, 0.01f, resumed, false, out WasteClass gate) && gate == WasteClass.Normal,
                    "The scoop previews the bundle at the gate");
                Assert(gm.GrabFromRiver(resumed, 0.01f, resumed) == 1 && gm.normalCargo == 1, "The scoop takes a Normal from the gate");
                Assert(!field.TryFindNearest(resumed, out _, out _, WasteClass.Normal, 0.01f, true), "The jammed bundle is gone");
            }
        }

        // Spec f: mountain HP 0 wins. Spec h: RestartRun resets HP, stock, river, water and the run.
        private static void VerifyMountainHpWinAndRestart()
        {
            using (QaContext ctx = new QaContext(isolateSceneGunungNodes: true))
            {
                RiverGameManager gm = ctx.Manager;
                GameEnding ending = GameEnding.None;
                gm.OnEndingTriggered += e => ending = e;
                gm.mountainHp = RiverGameManager.HpPerBundle;
                gm.SelectSlot(0);
                Vector3 aim = QaNearest(QaCenter(20f), WasteClass.Normal);
                int taken = gm.GrabFromRiver(aim, 0.01f, aim);
                Assert(taken > 0 && gm.mountainHp == 0 && gm.activeEnding == GameEnding.TrueSdgVictory && ending == GameEnding.TrueSdgVictory, "Mountain HP 0 wins (TrueSdgVictory)");
                Assert(gm.TotalTrashInRiver == 0 && gm.MountainStock == 0, "Clean breach empties the river and the mountain");
            }

            using (QaContext ctx = new QaContext(isolateSceneGunungNodes: true))
            {
                RiverGameManager gm = ctx.Manager;
                gm.SelectSlot(0);
                Vector3 aim = QaNearest(QaCenter(20f), WasteClass.Normal);
                gm.GrabFromRiver(aim, 0.01f, aim);
                QaFillRiverTo(gm, 8000);
                Assert(gm.activeEnding == GameEnding.FloodFail, "Flood ends the run before restart");
                gm.RestartRun();
                Assert(gm.activeEnding == GameEnding.None && gm.State == KaliGameState.Playing, "RestartRun clears the ending");
                Assert(gm.mountainHp == RiverGameManager.MountainHpStart && gm.MountainStock == 47000 && gm.TotalTrashInRiver == 3000, "RestartRun resets HP, stock and the 3000-bundle river");
                AssertApprox(0f, gm.currentWaterLevelY, 0.0001f, "RestartRun resets the water to 0");
                Assert(gm.cargoCount == 0 && gm.mountainHp / RiverGameManager.HpPerBundle == gm.MountainStock + gm.TotalTrashInRiver, "RestartRun clears cargo and keeps stock + river == HP / 20");
            }
        }

        private static void VerifyWastePickupStationsFinesAndPengepul()
        {
            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                Assert(RiverTrashItem.InferWasteClassFromName("PF_Trash_AquaBottle_600ml") == WasteClass.Normal, "Infer Normal");
                Assert(RiverTrashItem.InferWasteClassFromName("PF_Trash_MedicalBag") == WasteClass.Medical, "Infer Medical");
                Assert(RiverTrashItem.InferWasteClassFromName("PF_Trash_BiohazardDrum") == WasteClass.Biohazard, "Infer Biohazard");

                gm.cargoCapacity = 8;
                Assert(QaPickup(gm, WasteClass.Normal, 2), "Pickup 2 Normal");
                Assert(QaPickup(gm, WasteClass.Biohazard, 1), "Pickup 1 Biohazard");
                Assert(gm.cargoCount == 3 && gm.normalCargo == 2 && gm.biohazardCargo == 1, "3-class cargo split");

                // Correct Normal at BankSampah (Rp 200 * 2 = 400)
                int payoutNormal = gm.DiscardWasteAtStation(DiscardStationType.BankSampah, WasteClass.Normal);
                Assert(payoutNormal == 400 && gm.rupiah == 400 && gm.recycledKg == 10, "BankSampah normal payout");

                // Spec B auto-sort: [E] at Bank Sampah never touches Biohazard and never fines
                int trustBefore = gm.communityTrust;
                string preview = gm.GetDepositPreview(DiscardStationType.BankSampah);
                Assert(preview.Contains("Bank Sampah menerima: Normal") && preview.Contains("Biohazard ×1 → bawa ke Karantina"), "Deposit preview tells truth: " + preview);
                QaPickup(gm, WasteClass.Normal, 1); // keep trust < 70 so later payouts stay at 1.0x
                Assert(gm.GetDepositPreview(DiscardStationType.BankSampah).StartsWith("Bank Sampah menerima: Normal ×1 → Rp 200"), "Deposit preview shows qty and Rp");
                int legalOut = gm.DiscardLegalAtStation(DiscardStationType.BankSampah);
                Assert(legalOut == 200 && gm.normalCargo == 0 && gm.biohazardCargo == 1, "Deposit takes only Normal, Biohazard stays in cargo");
                Assert(gm.totalFinesPaid == 0 && gm.wrongDiscardCount == 0 && gm.communityTrust > trustBefore, "Auto-sort deposit has no fine or trust loss");
                Assert(gm.DiscardLegalAtStation(DiscardStationType.BankSampah) == 0 && gm.biohazardCargo == 1 && gm.totalFinesPaid == 0, "Deposit with nothing accepted is a no-op, no fine");
                gm.biohazardCargo = 0;
                InvokeNonPublic(gm, "SyncCargoTotal");

                // Correct Normal at BankSampah (Rp 200)
                gm.trashBoomActive = true;
                QaPickup(gm, WasteClass.Normal, 1);
                Assert(gm.DiscardWasteAtStation(DiscardStationType.BankSampah, WasteClass.Normal) == 200, "BankSampah single normal payout");

                // Correct Karantina Biohazard (Rp 700)
                QaPickup(gm, WasteClass.Biohazard, 1);
                gm.biohazardExposureTimer = 5f;
                int payoutBio = gm.DiscardWasteAtStation(DiscardStationType.KarantinaBiohazard, WasteClass.Biohazard);
                Assert(payoutBio == 700 && gm.biohazardWasteSecured == 1 && gm.biohazardExposureTimer == 0f, "Karantina Biohazard payout & timer reset");

                // Correct Pos Medis B3 (Rp 450 + 10 HP heal)
                gm.playerHealth = 70f;
                QaPickup(gm, WasteClass.Medical, 1);
                float hpBeforeHeal = gm.playerHealth;
                int payoutMed = gm.DiscardWasteAtStation(DiscardStationType.PosMedisB3, WasteClass.Medical);
                Assert(payoutMed == 450 && gm.medicalWasteSecured == 1, "Pos Medis B3 payout");
                AssertApprox(hpBeforeHeal + 10f, gm.playerHealth, 0.01f, "Pos Medis B3 +10 HP heal");

                // Pengepul bulk sell: flat Rp 100 per bundle, 100 + 100 + 100 = 300, -1 Trust (2 hazard bundles, minimum 1)
                QaPickup(gm, WasteClass.Normal, 1);
                QaPickup(gm, WasteClass.Medical, 1);
                QaPickup(gm, WasteClass.Biohazard, 1);
                int trustBeforePengepul = gm.communityTrust;
                int pengepulPay = gm.SellAllAtPengepul();
                Assert(pengepulPay == 300 && gm.pengepulHazardDumped == 2, "SellAllAtPengepul payout & hazard counter");
                Assert(gm.communityTrust == trustBeforePengepul - 1 && gm.cargoCount == 0, "SellAllAtPengepul trust penalty & cargo clear");
                QaPickup(gm, WasteClass.Medical, 1);
                Assert(gm.GetDepositPreview(DiscardStationType.GudangPengepul).Contains("-1 Trust"), "Pengepul preview warns about hazard trust loss");
                Assert(gm.DiscardLegalAtStation(DiscardStationType.GudangPengepul) == 100 && gm.cargoCount == 0, "Pengepul still sells all");
            }
        }

        private static void VerifyBiohazardDotAndHealthFail()
        {
            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;

                // #10 Capitan Ular guarantees 0% medical prick risk once bought & equipped
                InvokeNonPublic(gm, "AddEarnings", 80000);
                Assert(gm.equippedToolIndex == 1, "AddEarnings does not auto-equip #10 Capitan Ular");
                Assert(gm.GrantTool(ToolCatalog.SnakeGrabberIndex) && gm.equippedToolIndex == ToolCatalog.SnakeGrabberIndex, "GrantTool #10 Capitan Ular equips it");
                AssertApprox(0f, gm.EquippedTool.MedicalPrickChance, 0.0001f, "#10 Capitan Ular 0% prick chance");

                gm.cargoCapacity = 25;
                Assert(QaPickup(gm, WasteClass.Medical, 20), "Pickup 20 medical with Capitan Ular");
                Assert(gm.infectionIncidents == 0 && gm.playerHealth == gm.maxPlayerHealth, "Zero pricks with Capitan Ular");
                gm.DumpCargoOnHighGround();

                // SecureMedicalWaste contract
                int trustBefore = gm.communityTrust;
                Assert(gm.SecureMedicalWaste(true) && gm.medicalWasteSecured == 1 && gm.communityTrust == trustBefore + 12, "SecureMedicalWaste(true)");
                Assert(!gm.SecureMedicalWaste(false) && gm.infectionIncidents == 1, "SecureMedicalWaste(false) causes prick");

                // Spec E: prick 4 HP; biohazard 30 s grace, DoT 1.5 + 0.5 per extra drum (cap 4), running in the boat too.
                AssertApprox(4f, gm.medicalPrickDamage, 0.001f, "medicalPrickDamage = 4");
                AssertApprox(30f, gm.biohazardGraceSeconds, 0.001f, "biohazardGraceSeconds = 30");
                AssertApprox(1.5f, RiverGameManager.BiohazardDotPerSecond(1), 0.001f, "DoT 1 drum = 1.5 HP/s");
                AssertApprox(2.5f, RiverGameManager.BiohazardDotPerSecond(3), 0.001f, "DoT 3 drums = 2.5 HP/s");
                AssertApprox(4f, RiverGameManager.BiohazardDotPerSecond(12), 0.001f, "DoT capped at 4 HP/s");
                QaPickup(gm, WasteClass.Biohazard, 2);
                gm.biohazardExposureTimer = 29.5f;
                Assert(!gm.IsBiohazardDotActive, "DoT inactive before 30s grace");
                AssertApprox(0.5f, gm.BiohazardGraceRemaining, 0.001f, "BiohazardGraceRemaining = 0.5s");

                gm.isPlayerInBoat = true;
                InvokeNonPublic(gm, "Tick", 0.5f);
                AssertApprox(30f, gm.biohazardExposureTimer, 0.001f, "Grace timer runs in the boat too");
                Assert(gm.IsBiohazardDotActive, "DoT active aboard the boat after the grace");
                gm.isPlayerInBoat = false;

                gm.biohazardExposureTimer = 30.0f;
                Assert(gm.IsBiohazardDotActive, "DoT active at >= 30s grace");
                AssertApprox(0f, gm.BiohazardGraceRemaining, 0.001f, "BiohazardGraceRemaining = 0s");
                float hpBeforeDot = gm.playerHealth;
                InvokeNonPublic(gm, "Tick", 1f);
                AssertApprox(hpBeforeDot - RiverGameManager.BiohazardDotPerSecond(2), gm.playerHealth, 0.01f, "2 drums deal 2.0 HP/s after the grace");

                GameEnding healthEnding = GameEnding.None;
                gm.OnEndingTriggered += e => healthEnding = e;
                InvokeNonPublic(gm, "ApplyPlayerDamage", gm.playerHealth + 1f, true);
                Assert(gm.playerHealth == 0f && gm.activeEnding == GameEnding.HealthFail && healthEnding == GameEnding.HealthFail, "HealthFail triggered at 0 HP");
            }
        }

        private static void VerifyToolCatalogAndUnlocks()
        {
            var tools = ToolCatalog.AllTools;
            Assert(tools.Count == 20, "ToolCatalog must have exactly 20 tools");
            for (int i = 0; i < tools.Count; i++)
            {
                ToolDefinition t = tools[i];
                Assert(t.Index == i + 1, $"Tool index sequential at {i + 1}");
                bool dredger = t.Role == ToolRole.Ganco && t.Index >= 13;
                Assert(dredger == t.GunungDamagePerSwing > 0f, $"#{t.Index}: only Ganco #13+ can chip Gunung");
                Assert(t.Role == ToolRole.Capit || t.MedicalPrickChance == 0f, $"#{t.Index}: prick risk only on Capit tools");
            }

            Assert(ToolCatalog.GetHighestUnlockedIndex(0) == 1, "Threshold 0 -> #01");
            Assert(ToolCatalog.GetHighestUnlockedIndex(2999) == 1, "Threshold 2,999 -> #01");
            Assert(ToolCatalog.GetHighestUnlockedIndex(6000) == 8, "Threshold 6,000 -> #08 (all three starters open)");
            Assert(ToolCatalog.GetHighestUnlockedIndex(6999000) == 20, "Threshold 6,999,000 -> #20");

            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                int unlockedCount = 0;
                int equipChangedCount = 0;
                gm.OnToolUnlocked += _ => unlockedCount++;
                gm.OnEquippedToolChanged += _ => equipChangedCount++;

                InvokeNonPublic(gm, "AddEarnings", 140000);
                Assert(gm.IsToolUnlocked(7) && !gm.IsToolUnlocked(9) && gm.equippedToolIndex == 1 && gm.galahUnlocked, "140k unlocks up to #07 + galah without auto-equip");
                Assert(unlockedCount == 8 && equipChangedCount == 0, $"OnToolUnlocked fires once per tool whose price was crossed (got {unlockedCount})");

                Assert(gm.BuyTool(6) && gm.equippedToolIndex == 6 && gm.hotbar[0] == 6 && gm.activeSlot == 0, "BuyTool #06 (Serok) replaces #01 in slot 1");
                Assert(gm.rupiah == 140000 - 57000, "Trading in #01 (Rp 0) credits nothing");
                Assert(!gm.BuyTool(6), "BuyTool blocks duplicate purchase");
                Assert(!gm.BuyTool(20), "BuyTool blocks a tool the player cannot pay for");
                Assert(gm.BuyTool(3) && gm.hotbar[1] == 3 && gm.activeSlot == 1, "BuyTool #03 Capit goes into slot 2");
                Assert(gm.rupiah == 78000 && gm.cumulativeEarnings == 140000, "Buying tools spends rupiah only");

                Assert(gm.SelectTool(6) && gm.equippedToolIndex == 6, "SelectTool #06");
                Assert(!gm.SelectTool(20) && gm.equippedToolIndex == 6, "SelectTool rejects unowned tool #20");
                gm.CycleTool(-1);
                Assert(gm.equippedToolIndex == 3 && gm.activeSlot == 1, "CycleTool wraps backwards over non-empty slots");
                gm.CycleTool(1);
                Assert(gm.equippedToolIndex == 6 && gm.activeSlot == 0, "CycleTool wraps forwards to slot 1");
                int hotbarEvents = 0;
                gm.OnHotbarChanged += () => hotbarEvents++;
                Assert(gm.SelectSlot(1) && gm.equippedToolIndex == 3 && hotbarEvents == 1, "SelectSlot(1) equips #03 and fires OnHotbarChanged");
                Assert(!gm.SelectSlot(2) && !gm.SelectSlot(4) && gm.equippedToolIndex == 3, "SelectSlot rejects empty / out-of-range slots");
                Assert(gm.lastStatusMessage.Contains("GANCO") && gm.lastStatusMessage.Contains("Kopdes"), "Empty role slot says buy at Kopdes");

                InvokeNonPublic(gm, "AddEarnings", 100000);
                Assert(gm.BuyKampungBins() && gm.kampungBinsInstalled, "Spend 100k on Kampung Bins");
            }

            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                // Task 4L: Trash Boom pays rupiah only (no milestone progress); its pull costs 20 HP per bundle
                gm.stockNormal = gm.stockMedical = gm.stockBiohazard = 0; // no pour: only the boom moves the river
                int cumBefore = gm.cumulativeEarnings;
                int hpBefore = gm.mountainHp, riverBefore = gm.TotalTrashInRiver;
                gm.trashBoomActive = true;
                int before = gm.rupiah;
                InvokeNonPublic(gm, "Tick", RiverGameManager.BoomIntervalSeconds + 0.01f);
                Assert(gm.rupiah - before == RiverGameManager.BoomPayoutRupiah && gm.cumulativeEarnings == cumBefore, "Trash Boom payout is rupiah-only");
                int pulled = riverBefore - gm.TotalTrashInRiver;
                Assert(pulled >= 0 && pulled <= 5 && gm.mountainHp == hpBefore - pulled * RiverGameManager.HpPerBundle, "Trash Boom pulls up to 5 jammed bundles and HP follows");
            }

            // Shop / economy API
            Assert(RiverGameManager.KampungBinsCost == 100000, "Kampung Bins cost is 100,000");
            Assert(RiverGameManager.GetUpgradeCost(UpgradeTier.Galah4m) == 20000, "Galah 4m upgrade cost 20,000");
            Assert(RiverGameManager.GetUpgradeCost(UpgradeTier.WoodenSampan) == 166000, "Wooden Sampan upgrade cost 166,000");
            Assert(RiverGameManager.GetUpgradeCost(UpgradeTier.TrashBoom) == 499000, "Trash Boom upgrade cost 499,000");
            Assert(RiverGameManager.GetUpgradeCost(UpgradeTier.AmphibiousExcavator) == 1589000, "Amphibious Excavator upgrade cost 1,589,000");

            using (QaContext shopCtx = new QaContext())
            {
                RiverGameManager gm = shopCtx.Manager;
                Assert(gm.IsToolUnlocked(1) && !gm.IsToolUnlocked(20), "IsToolUnlocked: #01 open, #20 locked at 0 earnings");

                Vector3 kopdesPos = new Vector3(6000f, 6000f, 6000f);
                MakeStation(shopCtx, "Koperasi Desa (Kopdes)", kopdesPos);

                GameObject shopPlayerGo = shopCtx.Track(new GameObject("QA_ShopPlayer"));
                shopPlayerGo.AddComponent<CharacterController>();
                KaliPlayerController shopPlayer = shopPlayerGo.AddComponent<KaliPlayerController>();
                PlaceAtServicePoint(shopPlayerGo, kopdesPos);

                gm.rupiah = 50000;
                int shopEvents = 0;
                int shopClosed = 0;
                shopPlayer.OnShopRequested += () => shopEvents++;
                shopPlayer.OnShopClosed += () => shopClosed++;
                InvokeNonPublic(shopPlayer, "TryInteractWithNearbyHub");
                Assert(shopEvents == 1 && shopPlayer.IsShopOpen && gm.rupiah == 50000, "Kopdes [E] at service point opens the shop without spending rupiah");
                AssertApprox(0f, Time.timeScale, 0.0001f, "Open shop freezes time (timeScale 0)");
                shopPlayer.CloseShop();
                Assert(!shopPlayer.IsShopOpen && shopClosed == 1, "CloseShop closes and fires OnShopClosed");
                AssertApprox(1f, Time.timeScale, 0.0001f, "Closing the shop in Playing resumes time");
            }
        }

        private static void VerifyEventsGunungBreachAndFourEndings()
        {
            // 1. OnWaterSplash and OnGunungTierBreached (fired by the grab path)
            using (QaContext ctx = new QaContext(isolateSceneGunungNodes: true))
            {
                RiverGameManager gm = ctx.Manager;
                Vector3 splashPos = Vector3.zero;
                int splashCount = 0;
                gm.OnWaterSplash += p => { splashCount++; splashPos = p; };
                Vector3 expectedSplash = new Vector3(1.5f, -0.17f, -12f);
                gm.NotifyWaterSplash(expectedSplash);
                Assert(splashCount == 1 && splashPos == expectedSplash, "OnWaterSplash forwards worldPos");

                // Create one isolated GunungNodeController
                GameObject gunungGo = ctx.Track(new GameObject("QA_GunungNode"));
                gunungGo.transform.position = new Vector3(0f, 5f, -70f);
                gunungGo.transform.localScale = new Vector3(10f, 10f, 10f);
                GunungNodeController node = gunungGo.AddComponent<GunungNodeController>();
                InvokeNonPublic(node, "Awake");
                AssertApprox(0f, node.baseY, 0.001f, "GunungNode baseY anchored at 0");

                int tierBreaches = 0;
                Vector3 lastBreachPos = Vector3.zero;
                gm.OnGunungTierBreached += p => { tierBreaches++; lastBreachPos = p; };
                gm.mountainHp = 750010; // one bundle (20 HP) drops it under 75% (tier 4 -> 3)
                gm.SelectSlot(0);
                Vector3 aim = QaNearest(QaCenter(20f), WasteClass.Normal);
                Assert(gm.GrabFromRiver(aim, 0.01f, aim) == 1, "Serok grabs the bundle under the aim point");
                Assert(tierBreaches == 1 && lastBreachPos == aim, "OnGunungTierBreached fires with the grab point on tier drop");
            }

            // 2. CompromisedOceanFlush ending
            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                GameEnding flushEnding = GameEnding.None;
                gm.OnEndingTriggered += e => flushEnding = e;
                QaFillRiverTo(gm, 6800); // 1.86 m (Sell-Lock)
                gm.TriggerEmergencyFlush(confirmed: true);
                Assert(gm.activeEnding == GameEnding.CompromisedOceanFlush && flushEnding == GameEnding.CompromisedOceanFlush, "CompromisedOceanFlush ending");
                Assert(gm.flushedKg > 0 && gm.TotalTrashInRiver == 0 && gm.gunungSampahHealth == 0f, "Emergency flush clears river and records flushedKg");
            }

            // 3. Weather trigger & Monsoon Survival TrueSdgVictory via Update
            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                bool weatherFlag = false;
                int weatherEvents = 0;
                gm.OnWeatherChanged += w => { weatherEvents++; weatherFlag = w; };
                gm.SetWeather(true);
                Assert(weatherEvents == 1 && weatherFlag && gm.isMonsoonStorm, "OnWeatherChanged fires on storm toggle");

                GameEnding firedEnding = GameEnding.None;
                gm.OnEndingTriggered += e => firedEnding = e;
                gm.monsoonCountdownRemaining = 0.0001f; // storm ends on the next tick
                InvokeNonPublic(gm, "Tick", 0.1f);
                Assert(gm.activeEnding == GameEnding.None && firedEnding == GameEnding.None && !gm.isMonsoonStorm, "Storm end with Gunung intact does not end the run");
                Assert(weatherEvents == 2 && !weatherFlag && gm.stormsSurvived == 1, "Storm end fires OnWeatherChanged(false) and counts the storm");
            }
        }

        private static void VerifyRiverMathAndComponents()
        {
            AssertApprox(-65f, RiverMath.MinWorldX, 0.001f, "RiverMath MinWorldX");
            AssertApprox(65f, RiverMath.MaxWorldX, 0.001f, "RiverMath MaxWorldX");
            AssertApprox(-90f, RiverMath.MinWorldZ, 0.001f, "RiverMath MinWorldZ");
            AssertApprox(90f, RiverMath.MaxWorldZ, 0.001f, "RiverMath MaxWorldZ");
            AssertApprox(0f, RiverMath.ToWorld3D(520f, 720f).x, 0.001f, "RiverMath center X");
            AssertApprox(0f, RiverMath.ToWorld3D(520f, 720f).z, 0.001f, "RiverMath center Z");
            Vector3 midChannel = RiverMath.ToWorld3D(RiverMath.RiverCenterMapX(720f), 720f);
            Assert(RiverMath.IsInRiver(midChannel), "Centerline point is in river");
            Assert(!RiverMath.IsInRiver(new Vector3(-55f, 0f, 0f)), "Far west bank is outside river");

            // Spec E spawn mix 80/14/6 (shared roll for the pour's class pick).
            Assert(RiverGameManager.RollWasteClass(0.799f) == WasteClass.Normal && RiverGameManager.RollWasteClass(0.80f) == WasteClass.Medical, "Normal share = 80%");
            Assert(RiverGameManager.RollWasteClass(0.939f) == WasteClass.Medical && RiverGameManager.RollWasteClass(0.94f) == WasteClass.Biohazard, "Medical share = 14%, Biohazard = 6%");
            AssertApprox(0.5f, ToolCatalog.PrickChanceScale, 0.0001f, "Prick chance halved");
            AssertApprox(0.25f, ToolCatalog.GetTool(3).MedicalPrickChance, 0.0001f, "#3 Centong (Capit starter) prick 50% -> 25%");
        }

        private static void VerifyChildColliderLookupAndSingleEndingGuard()
        {
            // 1. Child-collider hierarchy matching for hubs and GunungNodeController
            using (QaContext ctx = new QaContext(isolateSceneGunungNodes: true))
            {
                RiverGameManager gm = ctx.Manager;
                InvokeNonPublic(gm, "AddEarnings", 140000);
                Assert(gm.GrantTool(13), "GrantTool #13 Ganco Ganda Winch");

                Vector3 isolatedPos = new Vector3(5000f, 5000f, 5000f);
                GameObject hubRoot = MakeStation(ctx, "Bank Sampah Berkah", isolatedPos);
                GameObject hubChild = ctx.Track(new GameObject("SM_Env_BankSampah_Mesh"));
                hubChild.transform.SetParent(hubRoot.transform, false);
                hubChild.transform.localScale = new Vector3(6f, 4f, 6f);
                hubChild.AddComponent<BoxCollider>();
                GameObject playerGo = ctx.Track(new GameObject("QA_Player"));
                playerGo.transform.position = isolatedPos;
                playerGo.AddComponent<CharacterController>();
                KaliPlayerController player = playerGo.AddComponent<KaliPlayerController>();

                GameObject gunungRoot = ctx.Track(new GameObject("Puncak Gunung Sampah"));
                gunungRoot.transform.position = new Vector3(0f, 5f, -70f);
                GunungNodeController node = gunungRoot.AddComponent<GunungNodeController>();
                InvokeNonPublic(node, "Awake");
                GameObject gunungChild = ctx.Track(new GameObject("SM_Env_Gunung_Child"));
                gunungChild.transform.SetParent(gunungRoot.transform, false);
                BoxCollider gunungCol = gunungChild.AddComponent<BoxCollider>();

                Physics.SyncTransforms();

                MethodInfo findHub = typeof(KaliPlayerController).GetMethod("TryFindNearestHub", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(DiscardStationType).MakeByRefType(), typeof(bool).MakeByRefType() }, null);
                if (findHub == null) throw new InvalidOperationException("Missing KaliPlayerController.TryFindNearestHub");
                object[] hubArgs = new object[] { DiscardStationType.GudangPengepul, false };
                Assert(!(bool)findHub.Invoke(player, hubArgs), "Touching the building (outside its service point) does not enable the station");
                PlaceAtServicePoint(playerGo, isolatedPos);
                bool foundHub = (bool)findHub.Invoke(player, hubArgs);
                Assert(foundHub && (DiscardStationType)hubArgs[0] == DiscardStationType.BankSampah, "Service point resolves to Bank Sampah");
                playerGo.transform.rotation = Quaternion.LookRotation(Vector3.right);
                Assert(!(bool)findHub.Invoke(player, hubArgs), "Facing away from the counter is not valid");
                PlaceAtServicePoint(playerGo, isolatedPos);
                player.isSwimming = true;
                Assert(!(bool)findHub.Invoke(player, hubArgs), "Swimming player cannot use a station");
                player.isSwimming = false;

                // Pure service-point math (spec A): radius + 0.3 slack, facing dot >= 0.5
                Vector3 pt = new Vector3(4f, 0f, 0f);
                Assert(KaliPlayerController.IsAtServicePoint(new Vector3(6.25f, 1f, 0f), Vector3.left, pt, 2f, Vector3.zero, false), "Inside r+0.3 (2.25 m) facing counter is valid");
                Assert(!KaliPlayerController.IsAtServicePoint(new Vector3(6.4f, 1f, 0f), Vector3.left, pt, 2f, Vector3.zero, false), "Beyond r+0.3 (2.4 m) is invalid");
                Assert(!KaliPlayerController.IsAtServicePoint(new Vector3(5f, 1f, 0f), new Vector3(0f, 0f, 1f), pt, 2f, Vector3.zero, false), "Facing sideways (dot 0) is invalid");
                Assert(!KaliPlayerController.IsAtServicePoint(new Vector3(5f, 1f, 0f), Vector3.left, pt, 2f, Vector3.zero, true), "Swimming is invalid");

                // Every hub token in HubRules resolves to its station + shop flag (hubs spaced 50m apart so each is the only one in range)
                (string name, DiscardStationType station, bool isKopdes)[] allHubs =
                {
                    ("Pos Medis B3", DiscardStationType.PosMedisB3, false),
                    ("Karantina Biohazard", DiscardStationType.KarantinaBiohazard, false),
                    ("Gudang Pengepul", DiscardStationType.GudangPengepul, false),
                    ("Koperasi Desa (Kopdes)", DiscardStationType.BankSampah, true),
                    ("Kopdes", DiscardStationType.BankSampah, true)
                };
                for (int h = 0; h < allHubs.Length; h++)
                {
                    Vector3 hubPos = isolatedPos + new Vector3(0f, 0f, 50f * (h + 1)); // along Z so the +X hub-exit check below stays empty
                    MakeStation(ctx, allHubs[h].name, hubPos);
                    PlaceAtServicePoint(playerGo, hubPos);

                    object[] extraArgs = new object[] { DiscardStationType.GudangPengepul, false };
                    bool foundExtra = (bool)findHub.Invoke(player, extraArgs);
                    Assert(foundExtra && (DiscardStationType)extraArgs[0] == allHubs[h].station && (bool)extraArgs[1] == allHubs[h].isKopdes,
                        $"Hub '{allHubs[h].name}' resolves to {allHubs[h].station} (kopdes={allHubs[h].isKopdes})");
                }
                PlaceAtServicePoint(playerGo, isolatedPos);

                int hubEvents = 0;
                bool lastNear = false;
                string lastHubName = string.Empty;
                player.OnNearbyHubChanged += (near, st, kopdes, hubName) => { hubEvents++; lastNear = near; lastHubName = hubName; };
                player.RefreshNearbyHub();
                Assert(hubEvents == 1 && lastNear && player.HasNearbyHub && lastHubName == "Bank Sampah Berkah", "OnNearbyHubChanged emits on hub enter");
                player.RefreshNearbyHub();
                Assert(hubEvents == 1, "OnNearbyHubChanged does not spam when unchanged");
                playerGo.transform.position = isolatedPos + new Vector3(100f, 0f, 0f);
                Physics.SyncTransforms();
                player.RefreshNearbyHub();
                Assert(hubEvents == 2 && !lastNear && !player.HasNearbyHub && lastHubName == string.Empty, "OnNearbyHubChanged emits on hub exit");

                MethodInfo hasName = typeof(KaliPlayerController).GetMethod("HasHierarchyName", BindingFlags.Static | BindingFlags.NonPublic);
                if (hasName == null) throw new InvalidOperationException("Missing KaliPlayerController.HasHierarchyName");
                Assert((bool)hasName.Invoke(null, new object[] { gunungChild.transform, "Gunung Sampah" }), "HasHierarchyName finds ancestor token");
            }

            // 2. Single-ending guard: HealthFail must not be overwritten by FloodFail in Update()
            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;

                int endingCount = 0;
                GameEnding lastEnding = GameEnding.None;
                gm.OnEndingTriggered += e => { endingCount++; lastEnding = e; };

                InvokeNonPublic(gm, "ApplyPlayerDamage", gm.playerHealth + 1f, true);
                Assert(gm.activeEnding == GameEnding.HealthFail, "HealthFail set before flood check");

                QaFillRiverTo(gm, 8000); // 8000 bundles = 2.45 m (fatalFloodWaterY)
                Assert(gm.currentWaterLevelY >= gm.fatalFloodWaterY, "Flood threshold active");
                InvokeNonPublic(gm, "Tick", 0.1f);

                Assert(endingCount == 1 && gm.activeEnding == GameEnding.HealthFail && lastEnding == GameEnding.HealthFail, "HealthFail is not overwritten by FloodFail");
            }
        }

        private static void VerifyPrefabHitboxProportions()
        {
            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Project/Props", "Assets/_Project/Rigging" });
            Assert(guids.Length > 0, "Hitbox audit finds Props/Rigging prefabs");

            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                string prefabName = System.IO.Path.GetFileNameWithoutExtension(path);
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert(prefab != null, $"Load prefab {path}");

                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                try
                {
                    Physics.SyncTransforms();
                    Collider[] colliders = instance.GetComponentsInChildren<Collider>(true);
                    // Visual-only prefabs: instanced river bundles (drawn by KaliBundleField) and first-person rigs.
                    if (prefabName.StartsWith("PF_Trash_InstBundle_", StringComparison.Ordinal) || prefabName == "PF_PlayerArms" || prefabName == "PF_ToolHolderRig")
                    {
                        Assert(colliders.Length == 0, $"{prefabName} is visual-only and must have no collider");
                        continue;
                    }
                    Assert(colliders.Length > 0, $"{prefabName} has at least one collider");

                    Bounds colliderBounds = colliders[0].bounds;
                    bool anyNonTrigger = false;
                    for (int c = 0; c < colliders.Length; c++)
                    {
                        colliderBounds.Encapsulate(colliders[c].bounds);
                        if (!colliders[c].isTrigger) anyNonTrigger = true;
                    }

                    bool hasRenderer = false;
                    Bounds rendererBounds = default;
                    Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
                    for (int r = 0; r < renderers.Length; r++)
                    {
                        if (renderers[r] is ParticleSystemRenderer) continue;
                        if (!hasRenderer)
                        {
                            rendererBounds = renderers[r].bounds;
                            hasRenderer = true;
                        }
                        else
                        {
                            rendererBounds.Encapsulate(renderers[r].bounds);
                        }
                    }
                    Assert(hasRenderer, $"{prefabName} has a renderer to measure");

                    for (int axis = 0; axis < 3; axis++)
                    {
                        float rendererSize = rendererBounds.size[axis];
                        if (rendererSize < 0.0001f) continue;
                        float ratio = colliderBounds.size[axis] / rendererSize;
                        Assert(ratio >= 0.8f && ratio <= 1.25f, $"{prefabName} collider/renderer ratio on axis {axis} is {ratio:F2}, expected 0.80-1.25");
                    }

                    if (prefabName.StartsWith("PF_Tool_", StringComparison.Ordinal))
                    {
                        for (int c = 0; c < colliders.Length; c++)
                        {
                            Assert(colliders[c].isTrigger, $"{prefabName} collider must be a trigger");
                        }
                    }
                    else if (prefabName.StartsWith("PF_Trash_", StringComparison.Ordinal))
                    {
                        Assert(anyNonTrigger, $"{prefabName} needs a solid (non-trigger) collider");
                        Assert(instance.GetComponent<RiverTrashItem>() != null, $"{prefabName} needs RiverTrashItem");
                        Assert(instance.GetComponent<RiverFlowBuoyancy>() != null, $"{prefabName} needs RiverFlowBuoyancy");
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(instance);
                }
            }
        }

        private static void VerifyDermagaRiverPortLimits()
        {
            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                // Place isolated Dermaga on West bank at Z = 45m (mapY = 1080, clear of Main.unity Dermaga Awal Z=61.25 and Dermaga Tengah Z=-13.125)
                const float testMapY = 1080f;
                float cx = RiverMath.RiverCenterMapX(testMapY);
                float hw = RiverMath.RiverHalfWidthMap(testMapY);
                Vector3 dockCenter = RiverMath.ToWorld3D(cx - hw, testMapY, 0.625f);

                GameObject dockGo = ctx.Track(new GameObject("Dermaga QA Port"));
                dockGo.transform.position = dockCenter;
                BoxCollider dockBox = dockGo.AddComponent<BoxCollider>();
                dockBox.size = new Vector3(9f, 1.25f, 4.5f);

                GameObject playerGo = ctx.Track(new GameObject("QA_DermagaPlayer"));
                playerGo.AddComponent<CharacterController>();
                KaliPlayerController player = playerGo.AddComponent<KaliPlayerController>();

                MethodInfo toggleBoat = typeof(KaliPlayerController).GetMethod("TryToggleBoat", BindingFlags.Instance | BindingFlags.NonPublic);
                MethodInfo resolveFoot = typeof(KaliPlayerController).GetMethod("ResolvePermittedMoveOnFoot", BindingFlags.Instance | BindingFlags.NonPublic);
                if (toggleBoat == null || resolveFoot == null) throw new InvalidOperationException("Missing Dermaga methods on KaliPlayerController");

                // 1. Off-dock bank edge (Z = 25m, far from any Dermaga): boarding MUST be blocked
                Vector3 offDockBank = RiverMath.ToWorld3D(RiverMath.RiverCenterMapX(920f) - RiverMath.RiverHalfWidthMap(920f) - 12f, 920f, 2.4f);
                playerGo.transform.position = offDockBank;
                Physics.SyncTransforms();
                bool offDockBoard = (bool)toggleBoat.Invoke(player, new object[] { gm });
                Assert(!offDockBoard && !player.isInBoat, "Cannot board boat off-dock along riverbank");

                // 2. Foot entry into river: walking or jumping off bank into RiverMath.IsInRiver IS permitted (triggers swimming instead of invisible wall)
                Vector3 stepIntoRiver = new Vector3(5.0f, 0f, 0f);
                Vector3 permittedStep = (Vector3)resolveFoot.Invoke(player, new object[] { offDockBank, stepIntoRiver, gm });
                Assert(permittedStep.x > 4.9f, "Foot movement can enter river off-dock to swim");

                Vector3 midAirOffDock = new Vector3(offDockBank.x, 3.5f, offDockBank.z);
                Vector3 jumpStep = (Vector3)resolveFoot.Invoke(player, new object[] { midAirOffDock, stepIntoRiver, gm });
                Assert(jumpStep.x > 4.9f, "Jumping off-dock bank can enter river to swim");

                // 2b. Jembatan crossing: walking across an elevated bridge over RiverMath.IsInRiver IS permitted
                const float bridgeMapY = 740f;
                Vector3 bridgeCenter = RiverMath.ToWorld3D(RiverMath.RiverCenterMapX(bridgeMapY), bridgeMapY, 3.6f);
                GameObject bridgeGo = ctx.Track(new GameObject("Jembatan QA Bridge"));
                bridgeGo.transform.position = bridgeCenter;
                BoxCollider bridgeCol = bridgeGo.AddComponent<BoxCollider>();
                bridgeCol.size = new Vector3(28f, 0.45f, 8f);
                Physics.SyncTransforms();

                Vector3 onBridgePos = new Vector3(bridgeCenter.x - 2.0f, 4.7f, bridgeCenter.z);
                Vector3 bridgeStep = (Vector3)resolveFoot.Invoke(player, new object[] { onBridgePos, stepIntoRiver, gm });
                Assert(bridgeStep.x > 4.9f, "Foot movement across Jembatan over river is permitted");

                // 2c. Dermaga pier: walking on pier AND stepping off pier into water on foot is permitted (boats remain Dermaga-only)
                Vector3 onPierPos = new Vector3(dockCenter.x + 3.5f, 2.25f, dockCenter.z);
                Vector3 stepToPierTip = new Vector3(0.5f, 0f, 0f);
                Vector3 stepPastPier = new Vector3(4.0f, 0f, 0f);
                Vector3 ontoPierStep = (Vector3)resolveFoot.Invoke(player, new object[] { onPierPos, stepToPierTip, gm });
                Vector3 offPierStep = (Vector3)resolveFoot.Invoke(player, new object[] { onPierPos, stepPastPier, gm });
                Assert(ontoPierStep.x > 0.4f, "Walking onto Dermaga pier is permitted");
                Assert(offPierStep.x > 3.9f, "Walking off Dermaga pier into river to swim is permitted");

                // 2d. Swimming beside the pier and jumping at it must NOT lift onto the dock (playtest: "glitch naik ke dermaga")
                playerGo.transform.position = new Vector3(dockCenter.x + 5.2f, gm.currentWaterLevelY + player.swimSurfaceOffset, dockCenter.z);
                Physics.SyncTransforms();
                InvokeNonPublic(player, "StepMovement", new Vector2(-1f, 0f), false, true, 0.15f);
                Assert(player.isSwimming && playerGo.transform.position.y < dockBox.bounds.max.y,
                    "Jumping from the water at a Dermaga does not climb onto the dock");

                // 3. On Dermaga: OnNearbyDermagaChanged emits and boarding succeeds into RiverMath.IsInRiver
                int dockEvents = 0;
                bool lastNearDock = false;
                bool lastBoatState = false;
                player.OnNearbyDermagaChanged += (near, inBoat, name) => { dockEvents++; lastNearDock = near; lastBoatState = inBoat; };

                playerGo.transform.position = new Vector3(dockCenter.x, 2.25f, dockCenter.z);
                Physics.SyncTransforms();
                player.RefreshNearbyHub();
                Assert(dockEvents == 1 && lastNearDock && !lastBoatState && player.HasNearbyDermaga, "OnNearbyDermagaChanged emits on Dermaga approach");

                bool onDockBoard = (bool)toggleBoat.Invoke(player, new object[] { gm });
                Assert(onDockBoard && player.isInBoat && RiverMath.IsInRiver(playerGo.transform.position), "Boarding at Dermaga places boat inside river channel");
                Assert(lastBoatState && player.NearbyDermagaIsInBoat, "Dermaga prompt updates to in-boat state after boarding");

                // 4. Mid-river far from any Dermaga: disembarking MUST be blocked
                playerGo.transform.position = new Vector3(0f, gm.currentWaterLevelY + player.boatRideHeight, 25f);
                Physics.SyncTransforms();
                bool offDockDisembark = (bool)toggleBoat.Invoke(player, new object[] { gm });
                Assert(!offDockDisembark && player.isInBoat, "Cannot disembark in mid-river away from Dermaga");

                // 5. Return to Dermaga: disembarking succeeds onto dry bank above BankTopY
                playerGo.transform.position = new Vector3(dockCenter.x + 5.5f, gm.currentWaterLevelY + player.boatRideHeight, dockCenter.z);
                Physics.SyncTransforms();
                bool onDockDisembark = (bool)toggleBoat.Invoke(player, new object[] { gm });
                Assert(onDockDisembark && !player.isInBoat && !RiverMath.IsInRiver(playerGo.transform.position) && playerGo.transform.position.y >= 1.40f,
                    "Disembarking at Dermaga lifts player onto dry land above BankTopY");
            }
            VerifyBakedBoardingSpots();
        }

        private static void VerifyTask4dAnd4fUxContracts()
        {
            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                Assert(!gm.IsToolUnlocked(0) && gm.IsToolUnlocked(1), "IsToolUnlocked must be 1-based");

                // 1. #11-#20 Medical prick safety lock once #10 Capitan Ular is unlocked
                QaPickup(gm, WasteClass.Normal, 2);
                for (int i = 0; i < 20; i++)
                {
                    QaPickup(gm, WasteClass.Normal, 1);
                    gm.DiscardLegalAtStation(DiscardStationType.BankSampah);
                }
                // Bring cumulative earnings past #13 Ganco Ganda Winch (Rp 543,000)
                InvokeNonPublic(gm, "AddEarnings", 600000);
                Assert(gm.IsToolUnlocked(13), "Earnings reach the #13 milestone");
                AssertApprox(0f, gm.GetEffectiveMedicalPrickChance(), 0.0001f, "Non-Capit roles carry no medical prick risk");

                // 2. Duplicate BuyUpgrade guard
                int preRupiah = gm.rupiah;
                bool firstBuy = gm.BuyUpgrade(UpgradeTier.WoodenSampan);
                int postFirst = gm.rupiah;
                bool secondBuy = gm.BuyUpgrade(UpgradeTier.WoodenSampan);
                Assert(firstBuy && !secondBuy && postFirst == preRupiah - RiverGameManager.GetUpgradeCost(UpgradeTier.WoodenSampan) && gm.rupiah == postFirst,
                    "BuyUpgrade must block duplicate purchase spend");

                // 3. Safe [E] DiscardLegalAtStation leaves Medical/Biohazard untouched with 0 fines
                int receipts = 0;
                gm.OnStationAuditReceipt += _ => receipts++;
                QaPickup(gm, WasteClass.Normal, 2);
                QaPickup(gm, WasteClass.Medical, 1);
                int legalOut = gm.DiscardLegalAtStation(DiscardStationType.BankSampah);
                Assert(legalOut > 0 && gm.normalCargo == 0 && gm.medicalCargo == 1 && gm.wrongDiscardCount == 0 && receipts > 0,
                    "DiscardLegalAtStation deposits only legal class with 0 accidental fines and emits audit receipt");

                // 4. EmergencyFlush Sell-Lock + confirm guard
                Assert(!gm.TriggerEmergencyFlush(confirmed: true), "EmergencyFlush blocked when not Sell-Locked");
                QaFillRiverTo(gm, 6800); // 1.86 m >= 1.85m
                Assert(gm.IsSellLocked, "120+ trash triggers Sell-Lock");
                Assert(!gm.TriggerEmergencyFlush(confirmed: false), "EmergencyFlush blocked without confirmation");

                // 5. ComputeSdgScorecard + RestartRun full reset
                SdgScorecard card = gm.ComputeSdgScorecard();
                Assert(!string.IsNullOrEmpty(card.Rank), "ComputeSdgScorecard returns valid rank");
                Assert(gm.TriggerEmergencyFlush(confirmed: true) && gm.activeEnding == GameEnding.CompromisedOceanFlush,
                    "Confirmed EmergencyFlush during Sell-Lock triggers CompromisedOceanFlush");

                gm.RestartRun();
                Assert(gm.TotalTrashInRiver == RiverGameManager.RiverStartBundles && gm.mountainHp == RiverGameManager.MountainHpStart, "RestartRun re-seeds the 3000-bundle river and full HP");
                Assert(gm.activeEnding == GameEnding.None && gm.rupiah == 0 && gm.wrongDiscardCount == 0 && gm.unpaidFineDebt == 0 && gm.communityTrust == 40,
                    "RestartRun resets ending, economy, audit debt, and trust");
            }
        }

        private static void VerifySwimmingStaminaAndDrowning()
        {
            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                AssertApprox(gm.maxSwimStamina, gm.swimStamina, 0.001f, "Initial swimStamina is full");
                Assert(!gm.IsSwimming && !gm.IsDrowning, "Initially not swimming or drowning");

                // 1. Setup dry bank ground and player controller
                GameObject bankGo = ctx.Track(new GameObject("QA_DryBank"));
                bankGo.transform.position = new Vector3(-45f, 0.9f, 0f);
                BoxCollider bankCol = bankGo.AddComponent<BoxCollider>();
                bankCol.size = new Vector3(30f, 1.0f, 40f); // top at Y = 1.40f

                GameObject playerGo = ctx.Track(new GameObject("QA_SwimPlayer"));
                playerGo.transform.position = new Vector3(-45f, 2.30f, 0f);
                CharacterController cc = playerGo.AddComponent<CharacterController>();
                cc.height = 1.8f;
                cc.radius = 0.4f;
                KaliPlayerController player = playerGo.AddComponent<KaliPlayerController>();
                InvokeNonPublic(player, "Awake");
                Physics.SyncTransforms();

                int swimEvents = 0;
                bool lastSwimEvent = false;
                player.OnSwimStateChanged += sw => { swimEvents++; lastSwimEvent = sw; };

                // 2. Walking & sprinting on dry land preserves running/sprinting and never drains swimStamina
                Vector3 beforeLandWalk = playerGo.transform.position;
                InvokeNonPublic(player, "StepMovement", new Vector2(0f, 1f), true, false, 0.2f);
                Assert(!player.isSwimming && !gm.IsSwimming, "Sprinting on dry bank stays out of swim mode");
                Assert(playerGo.transform.position.z > beforeLandWalk.z + 1.5f, "Running/sprinting moves player along dry bank");
                InvokeNonPublic(gm, "Tick", 1.0f);
                AssertApprox(gm.maxSwimStamina, gm.swimStamina, 0.001f, "Dry land sprinting does not drain swimStamina");

                // 3. Entering open river water at surface triggers surface-only swimming + OnSwimStateChanged
                Vector3 riverCenter = RiverMath.ToWorld3D(RiverMath.RiverCenterMapX(720f), 720f);
                float expectedSurfaceY = gm.currentWaterLevelY + player.swimSurfaceOffset;
                playerGo.transform.position = new Vector3(riverCenter.x, expectedSurfaceY - 0.5f, riverCenter.z);
                Physics.SyncTransforms();

                InvokeNonPublic(player, "StepMovement", new Vector2(0f, 1f), false, true, 0.1f);
                Assert(player.isSwimming && gm.IsSwimming && swimEvents == 1 && lastSwimEvent,
                    "Entering RiverMath.IsInRiver off-bridge/dock triggers surface swimming and OnSwimStateChanged(true)");
                Assert(playerGo.transform.position.y >= expectedSurfaceY - 0.06f,
                    "Surface-only swimming clamps swimmer up to water surface (never underwater)");

                // Pressing jump mid-river is a surface hop: up about 0.4 m, back down, never out of the water or below surface
                float zBeforeSwim = playerGo.transform.position.z;
                InvokeNonPublic(player, "StepMovement", Vector2.zero, false, true, 0.25f);
                Assert(player.isSwimming && playerGo.transform.position.y <= expectedSurfaceY + 0.45f && playerGo.transform.position.y >= expectedSurfaceY - 0.06f,
                    "Mid-river Space hop arcs about 0.4 m over the surface and stays swimming");
                InvokeNonPublic(player, "StepMovement", Vector2.zero, false, false, 0.25f);
                Assert(player.isSwimming && playerGo.transform.position.y <= expectedSurfaceY + 0.1f,
                    "Space hop lands back on the surface, still swimming");
                Assert(playerGo.transform.position.z > zBeforeSwim, "River current drifts surface swimmer toward +Z downstream");

                // Shore climb-out assist near bank exits swim state cleanly and lifts swimmer toward bank top
                float westShoreX = (RiverMath.RiverCenterMapX(720f) - RiverMath.RiverHalfWidthMap(720f) - RiverMath.WorldW * 0.5f) * RiverMath.MapScale + 0.5f;
                playerGo.transform.position = new Vector3(westShoreX, expectedSurfaceY, 0f);
                Physics.SyncTransforms();
                InvokeNonPublic(player, "StepMovement", new Vector2(-1f, 0f), false, true, 0.15f);
                Assert(!player.isSwimming && playerGo.transform.position.y > expectedSurfaceY + 0.3f,
                    "Pressing jump while swimming into shoreline triggers climb-out lift");
                for (int step = 0; step < 6; step++)
                {
                    InvokeNonPublic(player, "StepMovement", new Vector2(-1f, 0f), false, false, 0.12f);
                }
                Assert(!RiverMath.IsInRiver(playerGo.transform.position) && !player.isSwimming,
                    "Climb-out finishes onto riverbank out of swim state");

                // 4. Swim stamina drain rates: treading (4/s), moving (8/s), sprinting (16/s)
                gm.swimStamina = 100f;
                gm.SetPlayerSwimming(true, movingInWater: false, sprintingInWater: false);
                InvokeNonPublic(gm, "Tick", 1.0f);
                AssertApprox(96f, gm.swimStamina, 0.01f, "Treading water drains 4 swimStamina/s");

                gm.SetPlayerSwimming(true, movingInWater: true, sprintingInWater: false);
                InvokeNonPublic(gm, "Tick", 1.0f);
                AssertApprox(88f, gm.swimStamina, 0.01f, "Swimming drains 8 swimStamina/s");

                gm.SetPlayerSwimming(true, movingInWater: true, sprintingInWater: true);
                InvokeNonPublic(gm, "Tick", 2.0f);
                AssertApprox(56f, gm.swimStamina, 0.01f, "Sprint-swimming drains 16 swimStamina/s");

                // 5. Exiting water onto dry land/bridge/Dermaga/boat recovers swimStamina
                playerGo.transform.position = new Vector3(-45f, 2.30f, 0f);
                Physics.SyncTransforms();
                InvokeNonPublic(player, "StepMovement", Vector2.zero, false, false, 0.1f);
                Assert(!player.isSwimming && !gm.IsSwimming && !lastSwimEvent, "Returning to dry bank exits swimming");
                float staminaBeforeRegen = gm.swimStamina;
                InvokeNonPublic(gm, "Tick", 2.0f);
                AssertApprox(Mathf.Min(gm.maxSwimStamina, staminaBeforeRegen + 36f), gm.swimStamina, 0.01f,
                    "Swim stamina regenerates at 18/s out of water");

                // Boarding a boat while swimming clears swim state immediately
                playerGo.transform.position = new Vector3(riverCenter.x, expectedSurfaceY, riverCenter.z);
                Physics.SyncTransforms();
                InvokeNonPublic(player, "StepMovement", new Vector2(0f, 1f), false, false, 0.1f);
                Assert(player.isSwimming, "Back in river swimming before boarding boat");
                Vector3 dockPos = RiverMath.ToWorld3D(RiverMath.RiverCenterMapX(1000f) - RiverMath.RiverHalfWidthMap(1000f), 1000f, 0.625f);
                GameObject swimDock = ctx.Track(new GameObject("Dermaga SwimQA"));
                swimDock.transform.position = dockPos;
                swimDock.AddComponent<BoxCollider>().size = new Vector3(8f, 1.25f, 4f);
                playerGo.transform.position = new Vector3(dockPos.x + 2f, expectedSurfaceY, dockPos.z);
                Physics.SyncTransforms();
                MethodInfo toggleBoat = typeof(KaliPlayerController).GetMethod("TryToggleBoat", BindingFlags.Instance | BindingFlags.NonPublic);
                bool boarded = (bool)toggleBoat.Invoke(player, new object[] { gm });
                Assert(boarded && player.isInBoat && !player.isSwimming && !gm.IsSwimming,
                    "Boarding boat at Dermaga clears swimming state");
                InvokeNonPublic(player, "StepMovement", Vector2.zero, false, false, 0.1f);
                Assert(!player.isSwimming && !gm.IsSwimming, "Boat ride stays non-swimming");

                // 6. Exhausting swim stamina triggers drowning alerts, blocks passive HP regen, and causes HealthFail with drowning diagnosis
                player.ResetToInitialSpawn();
                gm.swimStamina = 10f;
                gm.playerHealth = 50f;
                int dangerAlerts = 0;
                string lastAlert = string.Empty;
                gm.OnHazardOrAlert += (msg, danger) => { if (danger) { dangerAlerts++; lastAlert = msg; } };
                gm.SetPlayerSwimming(true, movingInWater: true, sprintingInWater: true); // drains 16/s
                InvokeNonPublic(gm, "Tick", 1.0f); // 10 - 16 -> 0 stamina
                Assert(gm.swimStamina == 0f && gm.IsDrowning && dangerAlerts >= 1,
                    "Exhausting swim stamina triggers IsDrowning and danger alert");
                Assert(lastAlert.Contains("TENGGELAM"), "Drowning alert warns player");

                // Subsequent tick deals drowning damage (14 HP/s) without passive HP recovery
                InvokeNonPublic(gm, "Tick", 2.0f); // 50 - 28 = 22 HP
                AssertApprox(22f, gm.playerHealth, 0.05f, "Drowning deals 14 HP/s without passive HP regen");

                InvokeNonPublic(gm, "Tick", 2.0f); // 22 - 28 -> 0 HP -> HealthFail
                Assert(gm.playerHealth == 0f && gm.activeEnding == GameEnding.HealthFail,
                    "Drowning to 0 HP triggers HealthFail");
                Assert(gm.LastEndingDiagnosis.Contains("tenggelam"),
                    "HealthFail caused by drowning records drowning-specific diagnosis");

                // 7. RestartRun restores full swimStamina and clears swim/drowning state
                gm.RestartRun();
                AssertApprox(gm.maxSwimStamina, gm.swimStamina, 0.001f, "RestartRun restores full swimStamina");
                Assert(!gm.IsSwimming && !gm.IsDrowning, "RestartRun clears swimming and drowning state");
            }
        }

        private static void VerifyDayNightCycle()
        {
            KaliDayNightCycle prevCycle = KaliDayNightCycle.Instance;
            PropertyInfo cycleInstProp = typeof(KaliDayNightCycle).GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
            cycleInstProp?.SetValue(null, null);

            try
            {
                using (QaContext ctx = new QaContext())
                {
                    RiverGameManager gm = ctx.Manager;
                    GameObject rig = ctx.Track(new GameObject("QA_DayNightRig"));
                    GameObject sunGo = ctx.Track(new GameObject("Sun"));
                    sunGo.transform.SetParent(rig.transform, false);
                    sunGo.AddComponent<Light>().type = LightType.Directional;
                    KaliDayNightCycle cycle = rig.AddComponent<KaliDayNightCycle>();
                    InvokeNonPublic(cycle, "Awake");

                    // 1. Sunrise (+Z) and Noon elevation
                    cycle.SetHour(6f);
                    Assert(Mathf.Abs(cycle.SunDirection.y) < 0.1f && cycle.SunDirection.z > 0.9f,
                        "Hour 6 sun sits near horizon toward +Z (Pintu Air)");

                    cycle.SetHour(12f);
                    Assert(cycle.SunDirection.y > 0.9f * Mathf.Sin(72f * Mathf.Deg2Rad),
                        "Hour 12 sun reaches high noon elevation");

                    // 2. StartHour (evening golden hour) toward -Z at 3.5-7.5 deg
                    cycle.SetHour(cycle.startHour);
                    float elevDeg = Mathf.Asin(Mathf.Clamp(cycle.SunDirection.y, -1f, 1f)) * Mathf.Rad2Deg;
                    Assert(cycle.SunDirection.z < 0f && elevDeg >= 3.5f && elevDeg <= 7.5f,
                        $"StartHour {cycle.startHour:F2} sun sits toward -Z at 3.5-7.5 deg (got {elevDeg:F2} deg)");

                    // 3. Night moonlit sky & stars
                    cycle.SetHour(23f);
                    Assert(cycle.MoonDirection.y > 0.1f && cycle.CurrentStars > 0.5f,
                        "Hour 23 moon is above horizon and stars are visible");

                    // 4. ClockText formatting & proportional Step + 24h wrap
                    cycle.SetHour(17.4f);
                    Assert(cycle.ClockText == "17:24", $"Expected ClockText 17:24, got {cycle.ClockText}");

                    cycle.Step(cycle.dayLengthSeconds * 0.25f);
                    AssertApprox(23.4f, cycle.CurrentHour, 0.01f, "Step(0.25 day) advances +6h");
                    cycle.Step(cycle.dayLengthSeconds);
                    AssertApprox(23.4f, cycle.CurrentHour, 0.02f, "Step(1.0 day) wraps cleanly modulo 24h");

                    // 5. SkipToNextPhase sequence from startHour: Dusk -> Night -> Dawn -> Noon -> Golden Hour
                    cycle.SetHour(cycle.startHour);
                    cycle.SkipToNextPhase();
                    AssertApprox(18f + 40f / 60f, cycle.CurrentHour, 0.02f, "Skip 1 -> Dusk 18:40");
                    cycle.SkipToNextPhase();
                    AssertApprox(22f, cycle.CurrentHour, 0.02f, "Skip 2 -> Night 22:00");
                    cycle.SkipToNextPhase();
                    AssertApprox(5f + 50f / 60f, cycle.CurrentHour, 0.02f, "Skip 3 -> Dawn 05:50");
                    cycle.SkipToNextPhase();
                    AssertApprox(12f, cycle.CurrentHour, 0.02f, "Skip 4 -> Noon 12:00");
                    cycle.SkipToNextPhase();
                    AssertApprox(cycle.startHour, cycle.CurrentHour, 0.02f, "Skip 5 -> Golden Hour");

                    // 6. Storm blend (~6s smoothing -> ~1 within 10s) and Smog curve
                    gm.isMonsoonStorm = true;
                    cycle.Step(10f);
                    Assert(cycle.StormBlend >= 0.99f, $"StormBlend reaches ~1 after 10s (got {cycle.StormBlend:F3})");
                    gm.isMonsoonStorm = false;
                    cycle.Step(10f);
                    Assert(cycle.StormBlend <= 0.01f, $"StormBlend clears after 10s (got {cycle.StormBlend:F3})");

                    gm.waterClarity = 0.65f;
                    cycle.Step(0.1f);
                    AssertApprox(0f, cycle.SmogFactor, 0.001f, "Smog is 0 at waterClarity 0.65");
                    gm.waterClarity = 0.12f;
                    cycle.Step(0.1f);
                    Assert(cycle.SmogFactor > 0.8f, $"Smog > 0.8 at waterClarity 0.12 (got {cycle.SmogFactor:F3})");

                    // Playtest 30 Nov: midday stays clear however dirty the river is; golden hour keeps the haze.
                    AssertApprox(0f, KaliDayNightCycle.VisibleSmog(1f, 12f), 0.001f, "No smog in the sky at noon");
                    AssertApprox(1f, KaliDayNightCycle.VisibleSmog(1f, 17.4f), 0.001f, "Full pollution haze at golden hour");
                    cycle.SetHour(14f);
                    Assert(RenderSettings.fogDensity <= 0.0015f, $"Midday air is thin over a dirty river (fog {RenderSettings.fogDensity:F4})");
                    KaliDayNightCycle saved = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                        "Assets/_Project/Lighting/Prefabs/PF_LightingRig.prefab").GetComponent<KaliDayNightCycle>();
                    Assert(Array.Exists(saved.keyframes, k => k.hour == 14.5f && k.fogDensity <= 0.0015f),
                        "The saved lighting rig has the clear midday settings (KALI > Lighting > Build Sky & Lighting Rig)");
                }
            }
            finally
            {
                cycleInstProp?.SetValue(null, prevCycle);
            }
        }

        private static void VerifyKampungRowsAndMapEdge()
        {
            AssertApprox(1040f, RiverMath.WorldW, 0.0001f, "RiverMath.WorldW");
            AssertApprox(1440f, RiverMath.WorldH, 0.0001f, "RiverMath.WorldH");
            AssertApprox(0.125f, RiverMath.MapScale, 0.0001f, "RiverMath.MapScale");

            var runA = MapJsonImporter.ExpandDefaultMapKampungRows();
            var runB = MapJsonImporter.ExpandDefaultMapKampungRows();

            // 2026-11-30 village bands: houses keep walk-through gaps and the hubs sit in the rows, so ~45 instead of 60+.
            Assert(runA.Count >= 40, $"kampung expansion produces >= 40 buildings (got {runA.Count})");
            Assert(runA.Count == runB.Count, $"kampung_row expansion count is deterministic ({runA.Count} vs {runB.Count})");

            Vector2[] protectedMapPoints = new Vector2[]
            {
                new Vector2(195f, 1185f), // Bank Sampah
                new Vector2(315.3f, 1040f), // Koperasi Desa (riverside row since 2026-11-30)
                new Vector2(285f, 1280f), // Gudang Pengepul
                new Vector2(220f, 720f),  // Pos Medis B3
                new Vector2(760f, 475f),  // Karantina Biohazard
                new Vector2(378f, 1210f), // Dermaga Awal
                new Vector2(645f, 615f),  // Dermaga Tengah
                new Vector2(310f, 1210f)  // Spawn
            };
            Vector2[] protectedWorldXZ = new Vector2[protectedMapPoints.Length];
            for (int p = 0; p < protectedMapPoints.Length; p++)
            {
                Vector3 wp = RiverMath.ToWorld3D(protectedMapPoints[p].x, protectedMapPoints[p].y, 0f);
                protectedWorldXZ[p] = new Vector2(wp.x, wp.z);
            }

            int westCount = 0;
            int eastCount = 0;

            for (int i = 0; i < runA.Count; i++)
            {
                KaliKampungBuilder.ExpandedBuilding a = runA[i];
                KaliKampungBuilder.ExpandedBuilding b = runB[i];

                Assert(a.rowId == b.rowId, $"Deterministic rowId at index {i}");
                Assert(a.buildingType == b.buildingType, $"Deterministic buildingType at index {i}");
                Assert(Vector3.Distance(a.worldPos, b.worldPos) < 0.0001f, $"Deterministic worldPos at index {i}");
                Assert(Mathf.Abs(a.yawDeg - b.yawDeg) < 0.0001f, $"Deterministic yawDeg at index {i}");
                Assert(a.hasJetty == b.hasJetty, $"Deterministic hasJetty at index {i}");

                Assert(!RiverMath.IsInRiver(a.worldPos), $"Expanded building {i} ({a.rowId}) must not be inside river");

                if (a.isEastBank) eastCount++;
                else westCount++;

                float mapY = a.worldPos.z / RiverMath.MapScale + RiverMath.WorldH * 0.5f;
                float riverCxWorld = (RiverMath.RiverCenterMapX(mapY) - RiverMath.WorldW * 0.5f) * RiverMath.MapScale;
                Vector2 toRiver = new Vector2(riverCxWorld - a.worldPos.x, 0f).normalized;
                float yawRad = a.yawDeg * Mathf.Deg2Rad;
                Vector2 localPlusX = new Vector2(Mathf.Cos(yawRad), -Mathf.Sin(yawRad));
                float dot = Vector2.Dot(localPlusX, toRiver);
                if (a.facesRiver) Assert(dot > 0.70f, $"Building {i} ({a.rowId}) must face river (dot={dot:F3})");
                else Assert(dot < -0.70f, $"Building {i} ({a.rowId}) must turn its back to the river (dot={dot:F3})");

                Vector2 posXZ = new Vector2(a.worldPos.x, a.worldPos.z);
                for (int p = 0; p < protectedWorldXZ.Length; p++)
                {
                    float dist = Vector2.Distance(posXZ, protectedWorldXZ[p]);
                    Assert(dist >= 6.0f, $"Building {i} ({a.rowId}) too close to protected hub/dermaga/spawn #{p} ({dist:F2}m < 6.0m)");
                }
            }

            Assert(westCount >= 15 && eastCount >= 20, $"Both banks populated (west={westCount}, east={eastCount})");
        }

        private static void VerifyAmbientRiverNpcs()
        {
            var runA = MapJsonImporter.ExpandDefaultMapNpcGroups();
            var runB = MapJsonImporter.ExpandDefaultMapNpcGroups();

            Assert(runA.Count > 0, "npc_group expansion produces ambient NPCs");
            Assert(runA.Count == runB.Count, $"npc_group expansion count is deterministic ({runA.Count} vs {runB.Count})");

            int kidsCount = 0;
            int fisherCount = 0;
            int washerCount = 0;
            int chatterCount = 0;

            Vector2[] protectedMapPoints = new Vector2[]
            {
                new Vector2(195f, 1185f), // Bank Sampah
                new Vector2(315.3f, 1040f), // Koperasi Desa (riverside row since 2026-11-30)
                new Vector2(285f, 1280f), // Gudang Pengepul
                new Vector2(220f, 720f),  // Pos Medis B3
                new Vector2(760f, 475f),  // Karantina Biohazard
                new Vector2(378f, 1210f), // Dermaga Awal
                new Vector2(645f, 615f),  // Dermaga Tengah
                new Vector2(310f, 1210f)  // Spawn
            };
            Vector2[] protectedWorldXZ = new Vector2[protectedMapPoints.Length];
            for (int p = 0; p < protectedMapPoints.Length; p++)
            {
                Vector3 wp = RiverMath.ToWorld3D(protectedMapPoints[p].x, protectedMapPoints[p].y, 0f);
                protectedWorldXZ[p] = new Vector2(wp.x, wp.z);
            }

            for (int i = 0; i < runA.Count; i++)
            {
                KaliNpcBuilder.ExpandedNpc a = runA[i];
                KaliNpcBuilder.ExpandedNpc b = runB[i];

                Assert(a.groupId == b.groupId, $"Deterministic NPC groupId at index {i}");
                Assert(a.role == b.role, $"Deterministic NPC role at index {i}");
                Assert(a.subBehavior == b.subBehavior, $"Deterministic NPC subBehavior at index {i}");
                Assert(Vector3.Distance(a.worldPos, b.worldPos) < 0.0001f, $"Deterministic NPC worldPos at index {i}");
                Assert(Mathf.Abs(a.yawDeg - b.yawDeg) < 0.0001f, $"Deterministic NPC yawDeg at index {i}");
                Assert(Mathf.Abs(a.uniformScale - b.uniformScale) < 0.0001f, $"Deterministic NPC scale at index {i}");

                switch (a.role)
                {
                    case AmbientNpcRole.Kids:
                        kidsCount++;
                        Assert(a.uniformScale >= 0.58f && a.uniformScale <= 0.72f, $"Kid uniform scale in ~0.6-0.7 range (got {a.uniformScale:F2})");
                        if (a.subBehavior == AmbientNpcSubBehavior.KidWader)
                        {
                            Assert(!a.onJetty, $"KidWader {a.groupId} must be in shallow water, not on dry jetty deck");
                        }
                        if (a.subBehavior == AmbientNpcSubBehavior.KidJettyJumper)
                        {
                            Assert(!KaliNpcBuilder.IsInBoatLane(a.jumpWaterPos), $"KidJettyJumper {a.groupId} jumpWaterPos must stay clear of boat lane");
                        }
                        if (a.subBehavior == AmbientNpcSubBehavior.KidChaser)
                        {
                            Vector3 pPlus = a.worldPos + a.chaseAxisWorld * a.chaseRadius;
                            Vector3 pMinus = a.worldPos - a.chaseAxisWorld * a.chaseRadius;
                            Assert(!KaliNpcBuilder.IsInBoatLane(pPlus) && !KaliNpcBuilder.IsInBoatLane(pMinus),
                                $"KidChaser {a.groupId} run track must stay out of boat lane");
                        }
                        if (!a.onJetty)
                        {
                            float mapX = a.worldPos.x / RiverMath.MapScale + RiverMath.WorldW * 0.5f;
                            float mapY = a.worldPos.z / RiverMath.MapScale + RiverMath.WorldH * 0.5f;
                            float cx = RiverMath.RiverCenterMapX(mapY);
                            float hw = RiverMath.RiverHalfWidthMap(mapY);
                            Assert(Mathf.Abs(mapX - cx) >= hw - 8f, $"Shallow kid {a.groupId} must stay near shallow edge, not deep channel");
                        }
                        break;
                    case AmbientNpcRole.Fisher:
                        fisherCount++;
                        break;
                    case AmbientNpcRole.Washer:
                        washerCount++;
                        break;
                    case AmbientNpcRole.Chatter:
                        chatterCount++;
                        break;
                }

                if (!a.onJetty && !a.onWasherSpot) // washer spots are fixed on Wesley's steps
                {
                    Assert(!KaliNpcBuilder.IsInBoatLane(a.worldPos), $"NPC {i} ({a.groupId}) must not sit inside boat lane");
                }

                Vector2 posXZ = new Vector2(a.worldPos.x, a.worldPos.z);
                for (int p = 0; p < protectedWorldXZ.Length; p++)
                {
                    float dist = Vector2.Distance(posXZ, protectedWorldXZ[p]);
                    Assert(dist >= 4.0f, $"NPC {i} ({a.groupId}) too close to protected hub/dermaga/spawn #{p} ({dist:F2}m < 4.0m)");
                }
            }

            Assert(kidsCount >= 6 && kidsCount <= 10, $"Kids count 6-10 (got {kidsCount})");
            Assert(fisherCount >= 4 && fisherCount <= 6, $"Fisher count 4-6 (got {fisherCount})");
            Assert(washerCount >= 4 && washerCount <= 6, $"Washer count 4-6 (got {washerCount})");
            // 2026-11-30: + one es teh seller at each new riverside warung (3 more groups of one).
            Assert(chatterCount >= 3 && chatterCount <= 9, $"Chatter count 3-9 (got {chatterCount})");

            // Scene validation when _KALI_World/NPCs is baked
            GameObject npcsRoot = GameObject.Find("_KALI_World/NPCs");
            if (npcsRoot != null)
            {
                KaliAmbientNpc[] sceneNpcs = npcsRoot.GetComponentsInChildren<KaliAmbientNpc>(true);
                Assert(sceneNpcs.Length == runA.Count, $"Scene NPC count matches expansion ({sceneNpcs.Length} vs {runA.Count})");
                for (int i = 0; i < sceneNpcs.Length; i++)
                {
                    Collider[] cols = sceneNpcs[i].GetComponentsInChildren<Collider>(true);
                    for (int c = 0; c < cols.Length; c++)
                    {
                        Assert(cols[c].isTrigger, $"NPC {sceneNpcs[i].name} must not have blocking collider ({cols[c].name})");
                    }
                    Animator anim = sceneNpcs[i].GetComponent<Animator>();
                    if (anim != null)
                    {
                        Assert(anim.cullingMode == AnimatorCullingMode.CullUpdateTransforms, $"NPC {sceneNpcs[i].name} must use CullUpdateTransforms");
                    }
                    if (sceneNpcs[i].role == AmbientNpcRole.Fisher && sceneNpcs[i].rodBobber != null)
                    {
                        Vector3 bobPos = sceneNpcs[i].rodBobber.position;
                        Assert(bobPos.y >= -0.35f && bobPos.y <= 0.05f,
                            $"Fisher {sceneNpcs[i].name} bobber must rest on water surface (got y={bobPos.y:F2})");
                        Assert(RiverMath.IsInRiver(bobPos),
                            $"Fisher {sceneNpcs[i].name} bobber must hang over river water (got {bobPos:F2})");
                    }
                }
            }

            // Runtime day/night walk home + monsoon evacuation verification (villagers walk, never shrink)
            KaliDayNightCycle prevCycle = KaliDayNightCycle.Instance;
            PropertyInfo cycleInstProp = typeof(KaliDayNightCycle).GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
            cycleInstProp?.SetValue(null, null);
            try
            {
                using (QaContext ctx = new QaContext())
                {
                    RiverGameManager gm = ctx.Manager;
                    GameObject rig = ctx.Track(new GameObject("QA_NpcDayNightRig"));
                    GameObject sunGo = ctx.Track(new GameObject("Sun"));
                    sunGo.transform.SetParent(rig.transform, false);
                    sunGo.AddComponent<Light>().type = LightType.Directional;
                    KaliDayNightCycle cycle = rig.AddComponent<KaliDayNightCycle>();
                    InvokeNonPublic(cycle, "Awake");

                    GameObject kidGo = ctx.Track(GameObject.CreatePrimitive(PrimitiveType.Capsule));
                    UnityEngine.Object.DestroyImmediate(kidGo.GetComponent<Collider>());
                    Renderer kidR = kidGo.GetComponent<Renderer>();
                    KaliAmbientNpc kidNpc = kidGo.AddComponent<KaliAmbientNpc>();
                    kidNpc.role = AmbientNpcRole.Kids;
                    kidNpc.subBehavior = AmbientNpcSubBehavior.KidWader;
                    kidNpc.anchorWorldPos = Vector3.zero;
                    kidNpc.anchorWorldRot = Quaternion.identity;
                    kidNpc.baseUniformScale = 0.65f;
                    InvokeNonPublic(kidNpc, "Awake");

                    GameObject washerGo = ctx.Track(GameObject.CreatePrimitive(PrimitiveType.Capsule));
                    UnityEngine.Object.DestroyImmediate(washerGo.GetComponent<Collider>());
                    Renderer washerR = washerGo.GetComponent<Renderer>();
                    KaliAmbientNpc washerNpc = washerGo.AddComponent<KaliAmbientNpc>();
                    washerNpc.role = AmbientNpcRole.Washer;
                    washerNpc.subBehavior = AmbientNpcSubBehavior.CrouchedWasher;
                    washerNpc.anchorWorldPos = Vector3.zero;
                    washerNpc.anchorWorldRot = Quaternion.identity;
                    washerNpc.baseUniformScale = 1f;
                    InvokeNonPublic(washerNpc, "Awake");

                    GameObject fisherGo = ctx.Track(GameObject.CreatePrimitive(PrimitiveType.Capsule));
                    UnityEngine.Object.DestroyImmediate(fisherGo.GetComponent<Collider>());
                    Renderer fisherR = fisherGo.GetComponent<Renderer>();
                    KaliAmbientNpc fisherNpc = fisherGo.AddComponent<KaliAmbientNpc>();
                    fisherNpc.role = AmbientNpcRole.Fisher;
                    fisherNpc.subBehavior = AmbientNpcSubBehavior.StandingFisher;
                    fisherNpc.anchorWorldPos = Vector3.zero;
                    fisherNpc.anchorWorldRot = Quaternion.identity;
                    fisherNpc.baseUniformScale = 1f;
                    InvokeNonPublic(fisherNpc, "Awake");

                    cycle.SetHour(12f);
                    for (int step = 0; step < 90; step++)
                    {
                        kidNpc.StepSimulation(1f);
                        washerNpc.StepSimulation(1f);
                        fisherNpc.StepSimulation(1f);
                    }
                    Assert(kidR.enabled && washerR.enabled && fisherR.enabled, "Ambient NPCs stay visible at noon");
                    Assert(Mathf.Approximately(kidGo.transform.localScale.x, 0.65f), "Villagers keep their size (no shrink at dusk)");

                    cycle.SetHour(22.5f);
                    for (int step = 0; step < 90; step++)
                    {
                        kidNpc.StepSimulation(1f);
                        washerNpc.StepSimulation(1f);
                        fisherNpc.StepSimulation(1f);
                    }
                    Assert(!kidR.enabled && !washerR.enabled && !fisherR.enabled, "Ambient NPCs are inside their houses at night (22:30)");

                    cycle.SetHour(12f);
                    for (int step = 0; step < 90; step++)
                    {
                        kidNpc.StepSimulation(1f);
                        washerNpc.StepSimulation(1f);
                        fisherNpc.StepSimulation(1f);
                    }
                    Assert(kidR.enabled && washerR.enabled && fisherR.enabled, "Ambient NPCs return in daytime");

                    gm.isMonsoonStorm = true;
                    for (int step = 0; step < 90; step++)
                    {
                        kidNpc.StepSimulation(1f);
                        washerNpc.StepSimulation(1f);
                        fisherNpc.StepSimulation(1f);
                    }
                    Assert(!kidR.enabled && !washerR.enabled, "Kids and washers leave water during monsoon storm");
                    Assert(fisherR.enabled, "Bank/jetty fisher stays outside monsoon water evacuation rule");
                }
            }
            finally
            {
                cycleInstProp?.SetValue(null, prevCycle);
            }
        }

        // Station root at pos with its <name>_ServicePoint (r = 2 m trigger) 4 m out on +X, like MapJsonImporter.
        private static GameObject MakeStation(QaContext ctx, string name, Vector3 pos)
        {
            GameObject root = ctx.Track(new GameObject(name));
            root.transform.position = pos;
            GameObject sp = new GameObject(name + KaliPlayerController.ServicePointSuffix);
            sp.transform.SetParent(root.transform, false);
            sp.transform.localPosition = new Vector3(4f, 0f, 0f);
            SphereCollider sc = sp.AddComponent<SphereCollider>();
            sc.isTrigger = true;
            sc.radius = 2f;
            Physics.SyncTransforms();
            return root;
        }

        // Stands the player just inside the service point, facing the station counter (-X).
        private static void PlaceAtServicePoint(GameObject playerGo, Vector3 stationPos)
        {
            playerGo.transform.position = stationPos + new Vector3(5f, 1f, 0f);
            playerGo.transform.rotation = Quaternion.LookRotation(Vector3.left);
            Physics.SyncTransforms();
        }

        private static void VerifyObjectiveChain()
        {
            // Spec F: the objective chain advances on real events; the storm overrides; restart resets it.
            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                string[] steps = RiverGameManager.ObjectiveSteps;
                string lastEvent = null;
                gm.OnObjectiveChanged += o => lastEvent = o;
                Assert(steps.Length == 5 && gm.CurrentObjective == steps[0], "Objective starts at step 1 (pick up trash)");

                Assert(QaPickup(gm, WasteClass.Normal, 1), "Objective pickup");
                Assert(gm.CurrentObjective == steps[1] && lastEvent == steps[1], "First pickup -> step 2 (Bank Sampah)");

                gm.DiscardWasteAtStation(DiscardStationType.BankSampah, WasteClass.Normal);
                Assert(gm.CurrentObjective == steps[2], "First correct deposit -> step 3 (medis / biohazard)");

                InvokeNonPublic(gm, "Tick", 60f);
                Assert(gm.CurrentObjective == steps[2], "Step 3 holds before 90 s");
                InvokeNonPublic(gm, "Tick", 31f);
                Assert(gm.CurrentObjective == steps[3], "Step 3 times out after 90 s -> step 4 (Kopdes)");

                InvokeNonPublic(gm, "AddEarnings", 10000);
                Assert(gm.BuyTool(2), "Objective tool purchase");
                Assert(gm.CurrentObjective == RiverGameManager.ObjectiveBeforeStorm, "First tool bought -> pre-storm filler");

                gm.SetWeather(true);
                Assert(gm.CurrentObjective == steps[4] && lastEvent == steps[4], "Storm -> step 5 (Pintu Air)");

                gm.RestartRun();
                Assert(gm.CurrentObjective == steps[0], "RestartRun resets the objective chain");

                QaPickup(gm, WasteClass.Normal, 1);
                QaPickup(gm, WasteClass.Medical, 1);
                gm.DiscardWasteAtStation(DiscardStationType.PosMedisB3, WasteClass.Medical);
                Assert(gm.CurrentObjective == steps[3], "A correct medical deposit completes steps 2 and 3 at once");
            }
        }

        // Unity null check, not ??: after Play Mode the static Instance can be a destroyed field.
        private static KaliBundleField QaField => KaliBundleField.Instance != null ? KaliBundleField.Instance : UnityEngine.Object.FindObjectOfType<KaliBundleField>();

        // Channel centre-line point at world z (same mapping as RiverGameManager.GateCenter).
        private static Vector3 QaCenter(float z)
        {
            float mapY = z / RiverMath.MapScale + RiverMath.WorldH * 0.5f;
            return RiverMath.ToWorld3D(RiverMath.RiverCenterMapX(mapY), mapY, 0f);
        }

        // Exact position of the nearest bundle (of class c when given) to from.
        private static Vector3 QaNearest(Vector3 from, WasteClass? c = null)
        {
            Assert(QaField.TryFindNearest(from, out Vector3 pos, out _, c), "Expected a bundle in the river");
            return pos;
        }

        // Test shortcut for Pour: moves stock into the river (HP/50 == stock + river still holds), then recomputes water and checks flood.
        private static void QaFillRiverTo(RiverGameManager gm, int target)
        {
            int k = target - gm.TotalTrashInRiver;
            if (k > 0)
            {
                gm.stockNormal -= k;
                QaField.Pour(WasteClass.Normal, k);
            }
            InvokeNonPublic(gm, "RecalculateWaterMetrics"); // Tick returns early once an ending is set
            InvokeNonPublic(gm, "Tick", 0f);                // flood check
        }

        // Equips the role a waste class needs (QA gives #10 / #08 if that slot is empty), then grabs real bundles of that class.
        private static bool QaPickup(RiverGameManager gm, WasteClass wc, int amount = 1)
        {
            int slot = (int)ToolCatalog.RoleFor(wc);
            if (gm.hotbar[slot] == 0) gm.hotbar[slot] = wc == WasteClass.Medical ? ToolCatalog.SnakeGrabberIndex : 8;
            gm.SelectSlot(slot);
            int got = 0;
            while (got < amount && QaField.TryFindNearest(Vector3.zero, out Vector3 at, out _, wc))
            {
                int n = gm.GrabFromRiver(at, 0.01f, at); // exact spot: that one bundle only
                if (n == 0) break;
                got += n;
            }
            return got > 0;
        }

        private static void VerifyToolRolesAndPickupRules()
        {
            // Spec C2: role ladders, cheap starters, slot = role, auto trade-in, role-gated pickups.
            int[] starters = new int[3];
            foreach (ToolDefinition t in ToolCatalog.AllTools)
            {
                int r = (int)t.Role;
                if (t.Tier == 0 && t.UnlockRupiah <= 6000 && (starters[r] == 0 || t.UnlockRupiah < ToolCatalog.GetTool(starters[r]).UnlockRupiah)) starters[r] = t.Index;
            }
            Assert(starters[0] == 1 && starters[1] == 3 && starters[2] == 8, "Tier-0 starter <= Rp 6.000 per role: #01 Serok, #03 Capit, #08 Ganco");
            Assert(ToolCatalog.GetTool(10).Role == ToolRole.Capit && ToolCatalog.GetTool(10).MedicalPrickChance == 0f, "#10 Capitan Ular is Capit with 0% prick");
            Assert(ToolCatalog.GetTool(13).Role == ToolRole.Ganco, "#13 is a Ganco");
            foreach (int i in new[] { 2, 5, 6, 7, 9, 12, 14 }) Assert(ToolCatalog.GetTool(i).Role == ToolRole.Serok, $"#{i} is Serok");
            foreach (int i in new[] { 4, 15, 18, 20 }) Assert(ToolCatalog.GetTool(i).Role == ToolRole.Capit, $"#{i} is Capit");
            foreach (int i in new[] { 11, 16, 17, 19 }) Assert(ToolCatalog.GetTool(i).Role == ToolRole.Ganco, $"#{i} is Ganco");
            for (int r = 0; r < RiverGameManager.HotbarSize; r++)
            {
                int prevPrice = -1, prevBatch = 0;
                List<ToolDefinition> ladder = new List<ToolDefinition>();
                foreach (ToolDefinition t in ToolCatalog.AllTools) if ((int)t.Role == r) ladder.Add(t);
                ladder.Sort((a, b) => a.UnlockRupiah.CompareTo(b.UnlockRupiah));
                foreach (ToolDefinition t in ladder)
                {
                    // Spec 2026-12 prices put #17 (and so #16) below #19 in price but not in lift: the lift order is exempt there.
                    bool liftExempt = t.Index == 16 || t.Index == 17;
                    Assert(t.UnlockRupiah > prevPrice && (liftExempt || t.BatchCount >= prevBatch), $"{ToolCatalog.RoleName((ToolRole)r)} ladder climbs at #{t.Index}");
                    prevPrice = t.UnlockRupiah;
                    prevBatch = t.BatchCount;
                }
            }

            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                Assert(gm.hotbar[0] == 1 && gm.hotbar[1] == 0 && gm.hotbar[2] == 0, "Run starts with only the Serok starter in slot 1");
                gm.cargoCapacity = 30;

                // Medical needs Capit, Biohazard needs Ganco: blocked with a clear hint, nothing taken.
                Vector3 medicalAt = QaNearest(QaCenter(20f), WasteClass.Medical);
                Assert(gm.GrabFromRiver(medicalAt, 0.01f, medicalAt) == 0 && gm.medicalCargo == 0, "Medical blocked without Capit");
                Assert(gm.lastStatusMessage.Contains("CAPIT (slot 2)") && gm.lastStatusMessage.Contains("Kopdes"), "Medical hint names CAPIT slot 2: " + gm.lastStatusMessage);
                Vector3 biohazardAt = QaNearest(QaCenter(20f), WasteClass.Biohazard);
                Assert(gm.GrabFromRiver(biohazardAt, 0.01f, biohazardAt) == 0 && gm.biohazardCargo == 0, "Biohazard blocked without Ganco");
                Assert(gm.lastStatusMessage.Contains("GANCO (slot 3)"), "Biohazard hint names GANCO slot 3: " + gm.lastStatusMessage);

                // Buy Capit: a Normal grab takes one at most; Medical is picked up.
                gm.plastik = gm.apd = gm.logam = 100000; // materials granted so these buys test Rupiah and the trade-in
                InvokeNonPublic(gm, "AddEarnings", 200000);
                Assert(gm.BuyTool(3) && gm.hotbar[1] == 3 && gm.equippedToolIndex == 3, "#03 Capit -> slot 2");
                Vector3 normalAt = QaNearest(QaCenter(30f), WasteClass.Normal);
                Assert(gm.GrabFromRiver(normalAt, 0.01f, normalAt) == 1 && gm.normalCargo == 1, "Non-Serok takes one Normal per scoop");
                Assert(QaPickup(gm, WasteClass.Medical, 2) && gm.medicalCargo == 2, "Capit picks up Medical");
                Assert(gm.GrabFromRiver(biohazardAt, 0.01f, biohazardAt) == 0 && gm.biohazardCargo == 0, "Capit cannot haul Biohazard");
                Assert(gm.BuyTool(8) && gm.hotbar[2] == 8, "#08 Ganco -> slot 3");
                Assert(QaPickup(gm, WasteClass.Biohazard, 1) && gm.biohazardCargo == 1, "Ganco hauls Biohazard");
                AssertApprox(0f, gm.GetEffectiveMedicalPrickChance(), 0.0001f, "Ganco has no prick risk");
                Assert(gm.BuyTool(11) && gm.hotbar[2] == 11, "#11 Arit upgrades the Ganco in slot 3");
                Assert(gm.RoleBlockReason(ToolRole.Capit, "limbah medis").Contains("Ganti ke CAPIT [2]"), "Owned role hint says switch to [2]");

                // Auto trade-in: buying shop #04 replaces #03 in slot 2 for 50% credit of #03's catalog price.
                SelectAndAssert(gm, 0);
                int heldCredit = Mathf.RoundToInt(ToolCatalog.GetTool(3).UnlockRupiah * RiverGameManager.ToolTradeInCredit);
                int expectedPrice = ToolCatalog.GetTool(4).UnlockRupiah - heldCredit;
                Assert(gm.GetTradeInCredit(4) == heldCredit && gm.GetToolPrice(4) == expectedPrice, "GetToolPrice(#04) is net of the 50% trade-in of #03");
                int before = gm.rupiah;
                Assert(gm.BuyTool(4) && before - gm.rupiah == expectedPrice, "Trade-in charges price minus credit");
                Assert(gm.hotbar[1] == 4 && !gm.IsToolOwned(3) && gm.activeSlot == 1, "#03 removed, #04 equipped in slot 2");

                // Quest tools are sold in the shop since the 2026-11-29 rebalance; egg tools stay free finds with no resale.
                foreach (int index in new[] { 10, 12, 13, 18 })
                    Assert(ToolCatalog.SourceOf(index) == ToolSource.Shop, $"Tool #{index} is sold at Kopdes");
                Assert(gm.GrantTool(16) && gm.hotbar[2] == 16, "Granted egg tool #16 takes slot 3");
                Assert(gm.GrantTool(ToolCatalog.SnakeGrabberIndex) && gm.hotbar[1] == ToolCatalog.SnakeGrabberIndex, "Granted #10 Capitan Ular takes slot 2");
                AssertApprox(0f, gm.GetEffectiveMedicalPrickChance(), 0.0001f, "#10 Capitan Ular 0% prick");
                int beforeShop = gm.rupiah;
                Assert(gm.GetTradeInCredit(8) == 0 && gm.BuyTool(8) && beforeShop - gm.rupiah == ToolCatalog.GetTool(8).UnlockRupiah, "Shop buy while holding egg tool #16 gets no trade-in credit");

                // Playtest 2026-11-29: money alone decides, and the water presses harder only as the scoop improves.
                for (int slot = 0; slot < RiverGameManager.HotbarSize; slot++) gm.hotbar[slot] = slot == 0 ? 1 : 0;
                Assert(Mathf.Approximately(gm.PourAboveFloorScale, RiverGameManager.PourStartScale), "Spoon only: the gentlest pour");
                gm.rupiah = 10000000;
                int earned = gm.cumulativeEarnings;
                Assert(!gm.IsToolUnlocked(20) && gm.BuyTool(20) && gm.cumulativeEarnings == earned, "Cash buys the best tool without any earnings lock");
                Assert(Mathf.Approximately(gm.PourAboveFloorScale, RiverGameManager.PourStartScale), "A bigger grabber alone does not speed the river up");
                Assert(gm.BuyTool(2) && gm.PourAboveFloorScale > RiverGameManager.PourStartScale
                    && gm.PourAboveFloorScale < RiverGameManager.PourFullScale, "A better scoop raises the pour a little");
                Assert(gm.BuyTool(14) && Mathf.Approximately(gm.PourAboveFloorScale, RiverGameManager.PourFullScale), "A 300-lift scoop brings full pour pressure");
            }
        }

        private static void SelectAndAssert(RiverGameManager gm, int slot)
        {
            gm.SelectSlot(slot);
            Assert(gm.activeSlot == slot, $"Selected slot {slot + 1}");
        }

        private static void VerifyGameStatesAndRestartReseed()
        {
            // Spec I: Title -> Playing <-> Paused -> Ended; Tick only in Playing; pause / ending freeze time.
            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                KaliGameState lastState = KaliGameState.Playing;
                int stateEvents = 0;
                gm.OnGameStateChanged += st => { lastState = st; stateEvents++; };
                int runResets = 0;
                gm.OnRunReset += () => runResets++;

                gm.ReturnToTitle();
                Assert(gm.State == KaliGameState.Title && lastState == KaliGameState.Title, "ReturnToTitle -> Title");
                Assert(runResets == 1, "ReturnToTitle raises OnRunReset once");
                float countdown = gm.monsoonCountdownRemaining;
                InvokeNonPublic(gm, "Tick", 5f);
                AssertApprox(countdown, gm.monsoonCountdownRemaining, 0.0001f, "Title freezes gameplay Tick");
                gm.TogglePause();
                Assert(gm.State == KaliGameState.Title, "Esc does nothing on the title screen");

                gm.StartRun();
                Assert(gm.State == KaliGameState.Playing && lastState == KaliGameState.Playing, "StartRun -> Playing");
                InvokeNonPublic(gm, "Tick", 5f);
                AssertApprox(countdown - 5f, gm.monsoonCountdownRemaining, 0.0001f, "Playing runs Tick");

                gm.TogglePause();
                Assert(gm.State == KaliGameState.Paused, "TogglePause -> Paused");
                AssertApprox(0f, Time.timeScale, 0.0001f, "Paused sets timeScale 0");
                InvokeNonPublic(gm, "Tick", 5f);
                AssertApprox(countdown - 5f, gm.monsoonCountdownRemaining, 0.0001f, "Paused freezes Tick");
                gm.TogglePause();
                Assert(gm.State == KaliGameState.Playing, "TogglePause resumes Playing");
                AssertApprox(1f, Time.timeScale, 0.0001f, "Resume sets timeScale 1");

                QaFillRiverTo(gm, 8000); // 2.45 m: flood ends the run
                InvokeNonPublic(gm, "Tick", 1f);
                Assert(gm.activeEnding == GameEnding.FloodFail && gm.State == KaliGameState.Ended, "Ending -> Ended");
                AssertApprox(0f, Time.timeScale, 0.0001f, "Ended freezes time");
                gm.TogglePause();
                Assert(gm.State == KaliGameState.Ended, "Esc does not leave Ended");

                // RestartRun -> Playing and re-seeds the river (3000 bundles) with a full mountain.
                gm.RestartRun();
                Assert(gm.State == KaliGameState.Playing && gm.activeEnding == GameEnding.None, "RestartRun -> Playing");
                AssertApprox(1f, Time.timeScale, 0.0001f, "RestartRun resumes time");
                Assert(gm.TotalTrashInRiver == RiverGameManager.RiverStartBundles && gm.mountainHp == RiverGameManager.MountainHpStart, "RestartRun re-seeds the 3000-bundle river and full mountain HP");
                Assert(stateEvents >= 6, $"OnGameStateChanged fired per transition (got {stateEvents})");
            }
        }

        private static void VerifyWaypointChevronTokensAndMaterials()
        {
            // Target token priority: storm > biohazard > medical > full or normal cargo > objective step.
            using (QaContext ctx = new QaContext())
            {
                ctx.Manager.isMonsoonStorm = true;
                Assert(KaliWaypointChevrons.PickTargetToken(ctx.Manager) == "PintuAir", "Storm -> PintuAir token");
            }
            using (QaContext ctx = new QaContext())
            {
                ctx.Manager.biohazardCargo = 1;
                Assert(KaliWaypointChevrons.PickTargetToken(ctx.Manager) == "Karantina Biohazard", "Biohazard cargo -> Karantina token");
            }
            using (QaContext ctx = new QaContext())
            {
                ctx.Manager.medicalCargo = 1;
                ctx.Manager.cargoCount = 1;
                Assert(KaliWaypointChevrons.PickTargetToken(ctx.Manager) == "Pos Medis", "Medical cargo -> Pos Medis token");
            }
            using (QaContext ctx = new QaContext())
            {
                ctx.Manager.normalCargo = ctx.Manager.cargoCapacity;
                ctx.Manager.cargoCount = ctx.Manager.cargoCapacity;
                Assert(KaliWaypointChevrons.PickTargetToken(ctx.Manager) == "Bank Sampah", "Full normal cargo -> Bank Sampah token");
            }
            using (QaContext ctx = new QaContext())
            {
                Assert(KaliWaypointChevrons.PickTargetToken(ctx.Manager) == "Trash", "Objective step 0 -> Trash token");
            }
            using (QaContext ctx = new QaContext())
            {
                // Same event chain as VerifyObjectiveChainAndSeededTrash: pickup, first deposit, then 90 s hazard timeout.
                RiverGameManager gm = ctx.Manager;
                QaPickup(gm, WasteClass.Normal, 1);
                gm.DiscardWasteAtStation(DiscardStationType.BankSampah, WasteClass.Normal);
                InvokeNonPublic(gm, "Tick", 60f);
                InvokeNonPublic(gm, "Tick", 31f);
                Assert(gm.CurrentObjective == RiverGameManager.ObjectiveSteps[3], "Chain reaches objective step 3 (Kopdes)");
                Assert(KaliWaypointChevrons.PickTargetToken(gm) == "Kopdes", "Objective step 3 -> Kopdes token");
                Assert(KaliWaypointChevrons.StationTokenFor(gm) == null, "Kopdes step leads to no station path (quest objective only)");
            }
            using (QaContext ctx = new QaContext())
            {
                ctx.Manager.medicalCargo = 1;
                Assert(KaliWaypointChevrons.StationTokenFor(ctx.Manager) == "Pos Medis", "Carrying medis -> path to Pos Medis station");
                Assert(KaliWaypointChevrons.StationTokenFor(ctx.Manager) != "Trash", "Trash step never leads to a station");
            }

            // Importer output: the loaded Main scene carries one chevron component with both materials assigned.
            KaliWaypointChevrons[] chevrons = UnityEngine.Object.FindObjectsOfType<KaliWaypointChevrons>(true);
            Assert(chevrons.Length == 1, $"Main scene has one KaliWaypointChevrons (got {chevrons.Length})");
            Assert(chevrons[0].idleMaterial != null && chevrons[0].activeMaterial != null, "Chevrons have idle and active materials assigned");
        }

        private static void VerifyNpcPickLineAndEsTehPurchase()
        {
            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                // PickLine priority: storm > trust < 30 > clarity < 0.4 > trust >= 70 > default.
                gm.waterClarity = 0.9f; gm.communityTrust = 50; gm.isMonsoonStorm = false;
                Assert(KaliNpcInteractable.PickLine(gm) == "Airnya mulai jernih, Nak!", "PickLine default line");
                gm.communityTrust = 80;
                Assert(KaliNpcInteractable.PickLine(gm) == "Ini dia pahlawan kali kita.", "PickLine high trust line");
                gm.waterClarity = 0.2f;
                Assert(KaliNpcInteractable.PickLine(gm) == "Bau sekali sungainya...", "PickLine clarity beats high trust");
                gm.communityTrust = 10;
                Assert(KaliNpcInteractable.PickLine(gm) == "Jangan buang limbah ke Pengepul lagi ya.", "PickLine low trust beats clarity");
                gm.isMonsoonStorm = true;
                Assert(KaliNpcInteractable.PickLine(gm) == "Cepat naik! Banjir!", "PickLine storm beats everything");

                gm.rupiah = 6000; gm.playerHealth = 50f;
                Assert(gm.TryBuyEsTeh() && gm.rupiah == 1000 && gm.playerHealth == 50f + RiverGameManager.EsTehHeal, "Es Teh pays Rp 5000 and heals");
                gm.rupiah = 6000; gm.playerHealth = gm.maxPlayerHealth;
                Assert(!gm.TryBuyEsTeh() && gm.rupiah == 6000, "Es Teh refused at full HP without charge");
                gm.rupiah = 4999; gm.playerHealth = 50f;
                Assert(!gm.TryBuyEsTeh() && gm.rupiah == 4999 && gm.playerHealth == 50f, "Es Teh refused when poor without charge or heal");

                GameObject pakRtGo = ctx.Track(new GameObject("QA_PakRtAgus"));
                pakRtGo.transform.position = new Vector3(410f, 0f, 410f);
                KaliNpcInteractable pakRt = pakRtGo.AddComponent<KaliNpcInteractable>();
                pakRt.npcName = "Pak RT Agus";
                InvokeNonPublic(pakRt, "OnEnable");
                try
                {
                    gm.totalScooped = 0;
                    Assert(pakRt.TryTriggerSpawnGreeting(gm), "Pak RT Agus spawn greeting triggers once at start of run");
                    var speeches = new List<(Vector3 at, string words)>();
                    KaliNpcInteractable.GetSpeech(speeches);
                    bool hasGreeting = false;
                    for (int i = 0; i < speeches.Count; i++)
                    {
                        if (speeches[i].words.Contains(KaliNpcInteractable.PakRtSpawnGreeting))
                        {
                            hasGreeting = true;
                            break;
                        }
                    }
                    Assert(hasGreeting, "Pak RT Agus active speech contains PakRtSpawnGreeting");
                    Assert(!pakRt.TryTriggerSpawnGreeting(gm), "Pak RT Agus spawn greeting fires only once per run");
                    KaliNpcInteractable.ResetSpawnGreetings();
                    Assert(pakRt.TryTriggerSpawnGreeting(gm), "Pak RT Agus spawn greeting triggers again after ResetSpawnGreetings");
                }
                finally
                {
                    InvokeNonPublic(pakRt, "OnDisable");
                }
            }
        }

        private static void VerifyNpcFacingTalkRule()
        {
            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                gm.isMonsoonStorm = false;
                gm.rupiah = 0; gm.playerHealth = gm.maxPlayerHealth;
                // Far from every baked villager so only the QA NPC is in range.
                GameObject playerGo = ctx.Track(new GameObject("QA_TalkPlayer"));
                playerGo.transform.position = new Vector3(400f, 0f, 400f);
                playerGo.transform.rotation = Quaternion.LookRotation(Vector3.forward);
                GameObject npcGo = ctx.Track(new GameObject("QA_TalkNpc"));
                npcGo.transform.position = new Vector3(400f, 0f, 401.5f);
                KaliNpcInteractable npc = npcGo.AddComponent<KaliNpcInteractable>();
                npc.npcName = "QA";
                InvokeNonPublic(npc, "OnEnable"); // Edit Mode does not run OnEnable, so register the QA NPC by hand
                System.Action<KaliNpcInteractable, string> onSpoke = null;
                try
                {
                    Assert(KaliNpcInteractable.TryTalkNearest(playerGo.transform), "Villager ahead of the player is talkable");
                    playerGo.transform.rotation = Quaternion.LookRotation(Vector3.back);
                    Assert(!KaliNpcInteractable.TryTalkNearest(playerGo.transform), "Villager behind the player is not talkable (E boards the boat)");
                    playerGo.transform.rotation = Quaternion.LookRotation(Vector3.right);
                    Assert(!KaliNpcInteractable.TryTalkNearest(playerGo.transform), "Side-on villager (dot 0) is not talkable");

                    // Es Teh failure line states the reason.
                    npc.isEsTehSeller = true;
                    playerGo.transform.rotation = Quaternion.LookRotation(Vector3.forward);
                    string spoke = null;
                    onSpoke = (who, line) => { if (who == npc) spoke = line; };
                    KaliNpcInteractable.OnSpoke += onSpoke;
                    gm.rupiah = 6000; gm.playerHealth = gm.maxPlayerHealth;
                    KaliNpcInteractable.TryTalkNearest(playerGo.transform);
                    Assert(spoke == "Kamu masih segar, Nak. Simpan uangmu.", "Es Teh refused at full HP says why");
                    gm.rupiah = 100; gm.playerHealth = 50f; spoke = null;
                    KaliNpcInteractable.TryTalkNearest(playerGo.transform);
                    Assert(spoke == "Uangmu kurang, es teh Rp 5.000.", "Es Teh refused when poor says why");
                }
                finally
                {
                    if (onSpoke != null) KaliNpcInteractable.OnSpoke -= onSpoke;
                    InvokeNonPublic(npc, "OnDisable");
                }
            }
        }

        private static void VerifyBakedSceneVillagersAndDirector()
        {
            string[] expected = { "Pak RT Agus", "Bu Siti", "Pak Darto", "Raka", "Mbok Nah" };
            KaliNpcInteractable[] npcs = UnityEngine.Object.FindObjectsOfType<KaliNpcInteractable>(true);
            foreach (string name in expected)
            {
                int count = 0;
                foreach (KaliNpcInteractable npc in npcs) if (npc.npcName == name) count++;
                Assert(count == 1, $"Baked scene has exactly one villager named {name} (got {count})");
            }

            // 2026-11-30: one es teh seller per riverside warung (4 warungs).
            var esTehSellers = new HashSet<string>();
            int esTeh = 0;
            foreach (KaliNpcInteractable npc in npcs)
            {
                if (!npc.isEsTehSeller) continue;
                esTeh++;
                esTehSellers.Add(npc.npcName);
            }
            bool sellersOk = esTeh == 4 && esTehSellers.SetEquals(new[] { "Mbok Nah", "Bu Ijah", "Pak Udin", "Mak Ros" });
            Assert(sellersOk, $"The four warung sellers sell Es Teh (got {esTeh}: {string.Join(", ", esTehSellers)})");

            KaliPlayerController player = UnityEngine.Object.FindObjectOfType<KaliPlayerController>(true);
            Assert(player != null && player.boatVisualPrefab != null, "Baked player has boatVisualPrefab");
            Assert(UnityEngine.Object.FindObjectsOfType<KaliRiverSweeper.Audio.KaliAudioDirector>(true).Length == 1, "Baked scene has exactly one audio director");
        }

        private static void VerifyBakedEnvDressingClearance()
        {
            string[] names = { "PF_Env_KampungDressing", "PF_Env_QuestLandmarks" };
            var roots = new List<Transform>();
            foreach (string n in names)
            {
                int count = 0;
                foreach (Transform t in UnityEngine.Object.FindObjectsOfType<Transform>(true))
                {
                    if (t.name != n) continue;
                    count++;
                    roots.Add(t);
                }
                Assert(count == 1, $"Baked scene has exactly one {n} (got {count})");
            }

            var points = new List<Bounds>();
            foreach (Transform t in UnityEngine.Object.FindObjectsOfType<Transform>(true))
            {
                if (t.name.EndsWith(KaliPlayerController.ServicePointSuffix)) points.Add(new Bounds(t.position, Vector3.zero));
                else if (t.name == "Player_Rig") points.Add(new Bounds(t.position, Vector3.zero));
                else if (t.name.StartsWith("Dermaga ") && t.parent != null && t.parent.name == "Infrastructure")
                {
                    // boarding side = the walk-on deck and steps (Lantai + Tangga), not the pontoon/river end
                    bool any = false;
                    Bounds b = new Bounds();
                    foreach (Collider c in t.GetComponentsInChildren<Collider>(true))
                    {
                        if (c.isTrigger || (c.name != "Dermaga_Lantai" && c.name != "Dermaga_Tangga")) continue;
                        if (!any) b = c.bounds; else b.Encapsulate(c.bounds);
                        any = true;
                    }
                    Assert(any, $"{t.name} has a boarding deck collider");
                    points.Add(b);
                }
            }
            Assert(points.Count >= 5, $"Found service points, player spawn and docks to protect (got {points.Count})");

            foreach (Transform root in roots)
            {
                foreach (Collider c in root.GetComponentsInChildren<Collider>(true))
                {
                    if (c.isTrigger || !c.enabled) continue;
                    Bounds cb = c.bounds;
                    foreach (Bounds p in points)
                    {
                        Vector3 flat = p.center;
                        flat.y = cb.center.y;
                        Bounds pb = new Bounds(flat, new Vector3(p.size.x, 0f, p.size.z));
                        pb.Expand(new Vector3(3f, 0f, 3f)); // +1.5 m on each side
                        Bounds cf = new Bounds(cb.center, new Vector3(cb.size.x, 0f, cb.size.z));
                        Assert(!pb.Intersects(cf), $"{c.transform.name} (in {root.name}) is within 1.5 m of a protected spot at {p.center}");
                    }
                }
            }
        }

        // Monsoon: storms start at 180 s, last 45 s, repeat every 300 s start to start. Only flood, health, mountain HP 0 or flush end a run.
        private static void VerifyMonsoonStormCycle()
        {
            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                gm.stockNormal = gm.stockMedical = gm.stockBiohazard = 0; // no pour: this block checks timing and an idle low river
                Assert(!gm.isMonsoonStorm && gm.monsoonCountdownRemaining == 180f, "Calm run starts with the first storm 180 s away");
                RunSeconds(gm, 150);
                Assert(!gm.isMonsoonStorm && gm.lastStatusMessage.Contains("30 detik"), "30 s warning alert at 150 s");
                RunSeconds(gm, 30);
                Assert(gm.isMonsoonStorm && gm.monsoonCountdownRemaining == 45f, "First storm starts at 180 s");
                RunSeconds(gm, 45);
                Assert(!gm.isMonsoonStorm && gm.stormsSurvived == 1 && gm.lastStatusMessage == "Badai reda - air surut.", "First storm ends at 225 s with the end alert");
                RunSeconds(gm, 25);
                AssertApprox(0f, gm.rainRiseY, 0.001f, "Rain drained to 0 by ~250 s");
                RunSeconds(gm, 230);
                Assert(gm.isMonsoonStorm, "Second storm starts at 480 s (300 s start to start)");
                RunSeconds(gm, 45);
                Assert(!gm.isMonsoonStorm && gm.stormsSurvived == 2 && gm.activeEnding == GameEnding.None, "Second storm ends at 525 s and the run continues");
                Assert(gm.currentWaterLevelY < gm.fatalFloodWaterY, "Idle low-water run survives two storms");
            }

            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                RunSeconds(gm, 180);
                QaFillRiverTo(gm, 8000);
                RunSeconds(gm, 1);
                Assert(gm.isMonsoonStorm && gm.activeEnding == GameEnding.FloodFail, "Flood still ends the run during a storm");
            }

            using (QaContext ctx = new QaContext(isolateSceneGunungNodes: true))
            {
                RiverGameManager gm = ctx.Manager;
                RunSeconds(gm, 180);
                Assert(gm.isMonsoonStorm, "Storm is running at 180 s");
                gm.mountainHp = RiverGameManager.HpPerBundle;
                gm.SelectSlot(0);
                Vector3 aim = QaNearest(QaCenter(20f), WasteClass.Normal);
                gm.GrabFromRiver(aim, 0.01f, aim);
                Assert(gm.activeEnding == GameEnding.TrueSdgVictory, "Mountain HP 0 during a storm still wins");
            }

            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                RunSeconds(gm, 225);
                gm.RestartRun();
                Assert(!gm.isMonsoonStorm && gm.stormsSurvived == 0 && gm.monsoonCountdownRemaining == 180f && gm.rainRiseY == 0f, "RestartRun resets storm state");
                RunSeconds(gm, 180);
                Assert(gm.isMonsoonStorm, "Storm cycle restarts at 180 s after RestartRun");
            }
        }

        // R2-I1: lift per click and a scoop radius wide enough to fill a big tool.
        private static void VerifyLiftTableAndScoopRadius()
        {
            int[,] table =
            {
                { 1, 1 }, { 2, 6 }, { 5, 16 }, { 6, 24 }, { 7, 40 }, { 9, 60 }, { 12, 120 }, { 14, 300 },
                { 3, 4 }, { 4, 8 }, { 10, 16 }, { 15, 30 }, { 18, 60 }, { 20, 120 },
                { 8, 4 }, { 11, 10 }, { 13, 20 }, { 16, 32 }, { 19, 48 }, { 17, 80 }
            };
            for (int i = 0; i < table.GetLength(0); i++)
                Assert(ToolCatalog.GetTool(table[i, 0]).BatchCount == table[i, 1], $"#{table[i, 0]} lifts {table[i, 1]}");

            AssertApprox(2f, RiverGameManager.ScoopRadiusFor(1), 0.001f, "Radius lift 1 clamps to 2 m");
            AssertApprox(2.618f, RiverGameManager.ScoopRadiusFor(20), 0.001f, "Radius lift 20 = 1.5 + sqrt(20) / 4");
            AssertApprox(4.5619f, RiverGameManager.ScoopRadiusFor(150), 0.001f, "Radius lift 150");
            AssertApprox(5f, RiverGameManager.ScoopRadiusFor(200), 0.001f, "Radius lift 200 clamps to 5 m");

            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                KaliBundleField field = QaField;
                gm.hotbar[0] = 14; gm.SelectSlot(0);
                AssertApprox(5f, gm.ScoopRadius, 0.001f, "ScoopRadius follows the equipped tool");

                // One grab takes the nearest first and keeps the river bookkeeping straight.
                field.Clear();
                field.AddAt(WasteClass.Normal, QaCenter(20f), 30);  // all within 2.2 m of the centre
                field.AddAt(WasteClass.Normal, QaCenter(25f), 50);  // all beyond 3.4 m
                field.AddAt(WasteClass.Medical, QaCenter(20f), 5);
                Assert(field.Grab(QaCenter(20f), 20f, WasteClass.Normal, 30) == 30, "Grab takes exactly maxCount");
                Assert(QaNearest(QaCenter(20f), WasteClass.Normal).z >= 23f, "Grab removed the 30 nearest bundles");
                Assert(field.CountOf(WasteClass.Normal) == 50 && field.CountOf(WasteClass.Medical) == 5 && field.Count == 55, "Grab keeps the class counts");
                Assert(field.Grab(QaCenter(25f), 20f, WasteClass.Normal, 200) == 50 && field.Count == 5, "Grab stops at the bundles in reach");
            }
        }

        // R2-I2: 100 / 500 / 1200 / 3000, each holder keeps its own load, grab = min(lift, free, reach).
        private static void VerifyStorageLevelsAndHolders()
        {
            Assert(KaliStorage.Capacity(KaliStorage.Holder.Hands) == 100 && KaliStorage.Capacity(KaliStorage.Holder.Sack) == 500
                && KaliStorage.Capacity(KaliStorage.Holder.Sampan) == 1200 && KaliStorage.Capacity(KaliStorage.Holder.Excavator) == 3000
                && KaliStorage.Capacity(KaliStorage.Holder.Gerobak) == 1000, "Capacity per level");
            Assert((int)UpgradeTier.Sack == 5 && RiverGameManager.GetUpgradeCost(UpgradeTier.Sack) == 3000, "Sack is tier 5 at Rp 3,000");
            Assert((int)UpgradeTier.Gerobak == 6 && RiverGameManager.GetUpgradeCost(UpgradeTier.Gerobak) == 400000, "Gerobak is tier 6 at Rp 400,000");

            using (QaContext ctx = new QaContext(isolateSceneGunungNodes: true))
            {
                RiverGameManager gm = ctx.Manager;
                KaliBundleField field = QaField;
                field.Clear();
                Vector3 at = QaCenter(20f);
                field.AddAt(WasteClass.Normal, at, 3000);
                gm.hotbar[0] = 14; gm.SelectSlot(0); // lift 300
                Assert(gm.CargoHolder == KaliStorage.Holder.Hands && gm.cargoCapacity == 100, "A run starts with hands (100)");
                int hp = gm.mountainHp;
                Assert(gm.GrabFromRiver(at, 20f, at) == 100 && gm.cargoCount == 100 && gm.mountainHp == hp - 100 * RiverGameManager.HpPerBundle, "Grab clamps to free hand space");
                Assert(gm.GrabFromRiver(at, 20f, at) == 0 && field.Count == 2900, "Full hands take nothing");

                gm.rupiah = 2999;
                Assert(!gm.BuyUpgrade(UpgradeTier.Sack) && gm.cargoCapacity == 100, "Sack refused when short");
                gm.rupiah = 2000000;
                Assert(gm.BuyUpgrade(UpgradeTier.Sack) && gm.rupiah == 1997000 && gm.sackOwned, "Sack bought for Rp 3,000");
                Assert(gm.CargoHolder == KaliStorage.Holder.Sack && gm.cargoCapacity == 500 && gm.normalCargo == 100, "The sack replaces hands and takes the load");
                Assert(!gm.BuyUpgrade(UpgradeTier.Sack) && gm.rupiah == 1997000, "No second sack");
                Assert(gm.GrabFromRiver(at, 20f, at) == 300 && gm.cargoCount == 400, "A grab takes the whole lift into the sack");
                Assert(gm.GrabFromRiver(at, 20f, at) == 100 && gm.cargoCount == 500, "Grab fills the sack to 500");

                gm.isPlayerInBoat = true;
                Assert(gm.CargoHolder == KaliStorage.Holder.Sack, "Without a sampan the boat hold is the sack");
                gm.isPlayerInBoat = false;
                Assert(gm.BuyUpgrade(UpgradeTier.WoodenSampan) && gm.CargoHolder == KaliStorage.Holder.Sack && gm.cargoCount == 500, "Sampan hold is not used on foot");
                gm.isPlayerInBoat = true;
                Assert(gm.CargoHolder == KaliStorage.Holder.Sampan && gm.cargoCapacity == 1200 && gm.cargoCount == 0, "In the boat the empty 1200 sampan hold is active");
                Assert(gm.GrabFromRiver(at, 20f, at) == 300 && gm.cargoCount == 300, "Grab clamps to the lift");
                gm.isPlayerInBoat = false;
                Assert(gm.CargoHolder == KaliStorage.Holder.Sack && gm.cargoCount == 500, "Leaving the boat restores the sack load");
                gm.isPlayerInBoat = true;
                Assert(gm.cargoCount == 300 && gm.normalCargo == 300, "The load stayed in the boat");
                gm.isPlayerInBoat = false;

                Assert(gm.BuyUpgrade(UpgradeTier.AmphibiousExcavator) && gm.CargoHolder == KaliStorage.Holder.Sack
                    && gm.cargoCapacity == 500 && gm.cargoCount == 500, "Owning the excavator leaves the foot load alone");
                float footReach = gm.ScoopReach(false);
                gm.isPlayerAboardExcavator = true;
                Assert(gm.CargoHolder == KaliStorage.Holder.Excavator && gm.cargoCapacity == 3000 && gm.cargoCount == 0, "Aboard, the empty 3000 excavator hold is active");
                Assert(gm.ScoopReach(false) == RiverGameManager.ExcavatorScoopReach && gm.ScoopRadius == RiverGameManager.ExcavatorScoopRadius,
                    "Aboard the scoop reaches 12 m with a 6 m radius");
                gm.isPlayerAboardExcavator = false;
                Assert(gm.CargoHolder == KaliStorage.Holder.Sack && gm.cargoCount == 500 && gm.ScoopReach(false) == footReach, "Stepping off restores the sack load and the normal reach");
                gm.isPlayerInBoat = true;
                Assert(gm.CargoHolder == KaliStorage.Holder.Sampan && gm.cargoCount == 300, "Sampan keeps its own load beside the excavator");

                field.Clear();
                field.AddAt(WasteClass.Normal, at, 7);
                Assert(gm.GrabFromRiver(at, 20f, at) == 7 && gm.cargoCount == 307, "Grab clamps to the bundles in reach");

                gm.RestartRun();
                Assert(!gm.sackOwned && !gm.isPlayerInBoat && gm.CargoHolder == KaliStorage.Holder.Hands && gm.cargoCapacity == 100 && gm.cargoCount == 0, "RestartRun returns to empty hands");
                gm.rupiah = 2000000;
                gm.BuyUpgrade(UpgradeTier.WoodenSampan);
                gm.isPlayerInBoat = true;
                Assert(gm.cargoCount == 0, "RestartRun empties the boat hold");
                gm.isPlayerInBoat = false;
                gm.BuyUpgrade(UpgradeTier.AmphibiousExcavator);
                Assert(gm.cargoCount == 0, "RestartRun empties every foot and excavator hold");

                // R3-I1: [E] at a jetty carries the sampan load ashore, as much as fits.
                gm.RestartRun();
                gm.rupiah = 2000000;
                gm.BuyUpgrade(UpgradeTier.WoodenSampan);
                gm.hotbar[0] = 14; gm.SelectSlot(0);
                field.Clear();
                field.AddAt(WasteClass.Normal, at, 400);
                gm.isPlayerInBoat = true;
                Assert(gm.GrabFromRiver(at, 20f, at) == 300 && gm.GrabFromRiver(at, 20f, at) == 100 && gm.BoatLoad == 400, "The sampan holds the catch");
                Assert(gm.UnloadBoat() == 0 && gm.cargoCount == 400, "No unloading while aboard");
                gm.isPlayerInBoat = false;
                Assert(gm.cargoCount == 0 && gm.BoatLoad == 400, "Ashore the load is still in the sampan");
                Assert(gm.UnloadBoat() == 100 && gm.cargoCount == 100 && gm.BoatLoad == 300, "Hands take 100, the rest waits in the sampan");
                Assert(gm.UnloadBoat() == 0 && gm.BoatLoad == 300, "Full hands take nothing more");
                gm.BuyUpgrade(UpgradeTier.Sack);
                Assert(gm.UnloadBoat() == 300 && gm.normalCargo == 400 && gm.BoatLoad == 0, "The sack takes the rest");
            }

            // The gerobak comes after the sack, replaces both on-foot holders and takes their load.
            using (QaContext ctx = new QaContext(isolateSceneGunungNodes: true))
            {
                RiverGameManager gm = ctx.Manager;
                KaliBundleField field = QaField;
                field.Clear();
                Vector3 at = QaCenter(20f);
                field.AddAt(WasteClass.Normal, at, 3000);
                gm.hotbar[0] = 14; gm.SelectSlot(0); // lift 300
                gm.rupiah = 2000000;
                Assert(!gm.BuyUpgrade(UpgradeTier.Gerobak) && gm.rupiah == 2000000, "No gerobak before the sack");
                Assert(gm.BuyUpgrade(UpgradeTier.Sack) && gm.GrabFromRiver(at, 20f, at) == 300 && gm.cargoCount == 300, "Sack takes the first 300");
                Assert(gm.BuyUpgrade(UpgradeTier.Gerobak) && gm.rupiah == 1597000 && gm.gerobakOwned, "Gerobak bought for Rp 400,000");
                Assert(gm.CargoHolder == KaliStorage.Holder.Gerobak && gm.cargoCapacity == 1000 && gm.cargoCount == 300, "Gerobak replaces the sack and takes its load");
                Assert(!gm.BuyUpgrade(UpgradeTier.Sack) && gm.GrabFromRiver(at, 20f, at) == 300 && gm.cargoCount == 600, "No second sack; the gerobak holds up to 1000");
                gm.RestartRun();
                Assert(!gm.gerobakOwned && !gm.sackOwned && gm.CargoHolder == KaliStorage.Holder.Hands && gm.cargoCapacity == 100 && gm.cargoCount == 0, "RestartRun puts the gerobak away");
            }

            // Excavator: on foot, [E] empties its load into your holder first; once nothing more fits, it boards.
            using (QaContext ctx = new QaContext(isolateSceneGunungNodes: true))
            {
                RiverGameManager gm = ctx.Manager;
                KaliBundleField field = QaField;
                field.Clear();
                Vector3 at = QaCenter(20f);
                field.AddAt(WasteClass.Normal, at, 400);
                gm.hotbar[0] = 14; gm.SelectSlot(0); // lift 300
                gm.rupiah = 2000000;
                Assert(gm.BuyUpgrade(UpgradeTier.AmphibiousExcavator) && !gm.isPlayerAboardExcavator, "The excavator is owned but nobody is aboard");
                gm.isPlayerAboardExcavator = true;
                Assert(gm.GrabFromRiver(at, 20f, at) == 300 && gm.GrabFromRiver(at, 20f, at) == 100 && gm.cargoCount == 400, "The excavator holds the catch");
                gm.isPlayerAboardExcavator = false;
                Assert(gm.cargoCount == 0 && gm.CargoHolder == KaliStorage.Holder.Hands, "Ashore the load stays in the excavator");
                Assert(gm.UnloadExcavator() == 100 && gm.cargoCount == 100, "Hands take 100, the rest stays in the excavator");
                Assert(gm.UnloadExcavator() == 0 && gm.cargoCount == 100, "Full hands take nothing more, so [E] boards instead");
                gm.BuyUpgrade(UpgradeTier.Sack);
                Assert(gm.UnloadExcavator() == 300 && gm.cargoCount == 400, "The sack takes the rest");
                gm.isPlayerAboardExcavator = true;
                gm.RestartRun();
                Assert(!gm.isPlayerAboardExcavator && gm.cargoCount == 0 && gm.cargoCapacity == 100, "RestartRun gets out of the excavator and empties every holder");
            }

            // Cab scoop: Normal, then Medical, then Biohazard, up to max(300, lift) per swing, reach 12 m, no needle prick.
            using (QaContext ctx = new QaContext(isolateSceneGunungNodes: true))
            {
                RiverGameManager gm = ctx.Manager;
                KaliBundleField field = QaField;
                field.Clear();
                Vector3 at = QaCenter(20f);
                field.AddAt(WasteClass.Normal, at, 200);
                field.AddAt(WasteClass.Medical, at, 100);
                field.AddAt(WasteClass.Biohazard, at, 100);
                field.AddAt(WasteClass.Normal, at + Vector3.right * 13f, 50); // beyond the 12 m boom
                gm.hotbar[0] = 14; gm.SelectSlot(0); // lift 300
                gm.rupiah = 2000000;
                Assert(gm.BuyUpgrade(UpgradeTier.AmphibiousExcavator), "Excavator bought for the cab scoop");
                gm.isPlayerAboardExcavator = true;
                Assert(gm.GrabFromRiver(at, gm.ScoopRadius, at, false) == 300 && gm.normalCargo == 200 && gm.medicalCargo == 100 && gm.biohazardCargo == 0,
                    "A cab swing takes Normal first, then Medical, up to max(300, lift)");
                Assert(gm.GrabFromRiver(at, gm.ScoopRadius, at, false) == 100 && gm.biohazardCargo == 100 && gm.cargoCount == 400,
                    "The next swing takes the Biohazard left in reach, and nothing beyond the boom");
                gm.isPlayerAboardExcavator = false;
            }

            // Driving: 3.5 m/s on land, 2.5 m/s in water, 45 deg/s turning, clamped to the map; a move is blocked only by new overlaps.
            Assert(KaliPlayerController.ExcavatorDriveStep(Vector3.forward, 1f, false, 1f) == new Vector3(0f, 0f, 3.5f), "Land: W drives 3.5 m/s along the nose");
            Assert(KaliPlayerController.ExcavatorDriveStep(Vector3.forward, -1f, true, 1f) == new Vector3(0f, 0f, -2.5f), "Water: S reverses at 2.5 m/s");
            Assert(!KaliPlayerController.ExcavatorTooSteep(0.6f, 0f), "Flat ground ahead is drivable");
            Assert(!KaliPlayerController.ExcavatorTooSteep(0.6f, 0.5f), "A 0.5 m slab seam ahead is drivable");
            Assert(!KaliPlayerController.ExcavatorTooSteep(0.6f, -3f), "Downhill is drivable");
            Assert(KaliPlayerController.ExcavatorTooSteep(0.6f, 3f), "A bank 3 m up within 3.5 m is too steep to climb");
            Assert(Mathf.Approximately(KaliPlayerController.ExcavatorTurnStep(1f, 1f), 45f) && Mathf.Approximately(KaliPlayerController.ExcavatorTurnStep(-1f, 0.5f), -22.5f),
                "A/D turn 45 deg/s, D right, A left");
            Assert(Mathf.Approximately(KaliPlayerController.ExcavatorLookTurn(0f, 90f, 1f), 45f) && Mathf.Approximately(KaliPlayerController.ExcavatorLookTurn(350f, 10f, 1f), 20f)
                && Mathf.Approximately(KaliPlayerController.ExcavatorLookTurn(0f, -30f, 0.5f), -22.5f), "W steers the hull toward the view at 45 deg/s, the short way, never past it");
            Assert(Mathf.Approximately(KaliPlayerController.ExcavatorLookThrottle(0f, 0f), 1f) && KaliPlayerController.ExcavatorLookThrottle(0f, 120f) == 0f
                && Mathf.Abs(KaliPlayerController.ExcavatorLookThrottle(0f, 60f) - 0.5f) < 0.001f, "W throttle: full when lined up, half at 60 deg, pivot in place past 90 deg");
            MethodInfo clampStep = typeof(KaliPlayerController).GetMethod("ClampStepToWorldBounds", BindingFlags.NonPublic | BindingFlags.Static);
            Vector3 clamped = (Vector3)clampStep.Invoke(null, new object[] { new Vector3(RiverMath.MaxWorldX, 0f, 0f), new Vector3(5f, 0f, 0f) });
            Assert(RiverMath.MaxWorldX + clamped.x <= RiverMath.MaxWorldX - 1f + 0.001f, "The machine cannot step past the east map edge");
            GameObject wallGo = new GameObject("QaExcavatorWall");
            GameObject otherGo = new GameObject("QaExcavatorHouse");
            Collider wall = wallGo.AddComponent<BoxCollider>();
            Collider house = otherGo.AddComponent<BoxCollider>();
            Assert(!KaliPlayerController.HasNewBlocker(new[] { wall }, 1, new[] { wall }, 1), "A pose that only touches what it already touched is allowed");
            Assert(KaliPlayerController.HasNewBlocker(new[] { wall }, 1, new[] { wall, house }, 2), "A pose that newly touches a house is blocked");
            Assert(!KaliPlayerController.HasNewBlocker(new Collider[0], 0, new Collider[0], 0), "No blockers, no block");
            UnityEngine.Object.DestroyImmediate(wallGo);
            UnityEngine.Object.DestroyImmediate(otherGo);
        }

        // R2-I2: pay, trust, fines, Pengepul in high water and one prick roll per click.
        private static void VerifyPayTrustFinesAndPrick()
        {
            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                Action<int, int, int> load = (n, m, b) =>
                {
                    gm.normalCargo = n; gm.medicalCargo = m; gm.biohazardCargo = b;
                    InvokeNonPublic(gm, "SyncCargoTotal");
                };

                load(25, 0, 0);
                Assert(gm.DiscardWasteAtStation(DiscardStationType.BankSampah, WasteClass.Normal) == 5000 && gm.communityTrust == 45, "25 Normal pay Rp 5,000 and +5 trust");
                load(0, 100, 0);
                Assert(gm.DiscardWasteAtStation(DiscardStationType.PosMedisB3, WasteClass.Medical) == 45000 && gm.communityTrust == 55, "100 Medical pay Rp 45,000, trust gain capped at 10");
                gm.communityTrust = 70;
                load(0, 0, 10);
                Assert(gm.DiscardWasteAtStation(DiscardStationType.KarantinaBiohazard, WasteClass.Biohazard) == 8050 && gm.communityTrust == 72, "Trust 70+ pays x1.15");
                gm.communityTrust = 20;
                load(10, 0, 0);
                Assert(gm.DiscardWasteAtStation(DiscardStationType.BankSampah, WasteClass.Normal) == 1500 && gm.IsTrustAuditPenaltyActive, "Under audit pays x0.75");

                gm.communityTrust = 50; gm.rupiah = 10000;
                load(12, 0, 0);
                Assert(gm.DiscardWasteAtStation(DiscardStationType.PosMedisB3, WasteClass.Normal) == -240 && gm.rupiah == 9760 && gm.communityTrust == 48, "Wrong station: Rp 20 per Normal, -2 trust");
                load(0, 3, 0);
                Assert(gm.DiscardWasteAtStation(DiscardStationType.BankSampah, WasteClass.Medical) == -120 && gm.communityTrust == 47, "Wrong station: Rp 40 per Medical, -1 trust minimum");
                gm.rupiah = 1000;
                load(0, 0, 60);
                Assert(gm.DiscardWasteAtStation(DiscardStationType.BankSampah, WasteClass.Biohazard) == -3600 && gm.communityTrust == 37, "Wrong station: Rp 60 per Biohazard, trust loss capped at 10");
                Assert(gm.rupiah == 0 && gm.unpaidFineDebt == 2600, "Unpaid fine becomes debt");

                gm.ResetRiver();
                gm.RestartRun();
                QaFillRiverTo(gm, 6800);
                Assert(gm.IsSellLocked, "High water locks the stations");
                load(10, 0, 0);
                Assert(gm.DiscardLegalAtStation(DiscardStationType.BankSampah) == 0 && gm.normalCargo == 10, "Bank Sampah is closed during Sell-Lock");
                Assert(gm.DiscardLegalAtStation(DiscardStationType.GudangPengepul) == 1000 && gm.cargoCount == 0 && gm.communityTrust == 40, "Pengepul stays open during Sell-Lock at Rp 100 per Normal");
                load(0, 4, 0);
                Assert(gm.DiscardWasteAtStation(DiscardStationType.GudangPengepul, WasteClass.Medical) == 400, "Pengepul single class: flat Rp 100 per Medical");
                load(0, 0, 20);
                Assert(gm.DiscardAllAtStation(DiscardStationType.GudangPengepul) == 2000 && gm.communityTrust == 35, "Pengepul: flat Rp 100 per Biohazard, -4 trust for 20");
            }

            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                ToolDefinition fork = ToolCatalog.GetTool(4);
                float chance = fork.MedicalPrickChance;
                try
                {
                    fork.MedicalPrickChance = 1f; // certain prick: one roll per click means exactly one
                    gm.hotbar[1] = 4; gm.SelectSlot(1);
                    QaField.Clear();
                    Vector3 at = QaCenter(20f);
                    QaField.AddAt(WasteClass.Medical, at, 10);
                    Assert(gm.GrabFromRiver(at, 20f, at) == fork.BatchCount, "Capit #4 takes its whole batch in one click");
                    Assert(gm.infectionIncidents == 1 && gm.playerHealth == gm.maxPlayerHealth - gm.medicalPrickDamage, "Prick is rolled once per click, not per bundle");
                }
                finally
                {
                    fork.MedicalPrickChance = chance;
                }
            }
        }

        // R2-I3: the baked scene has five drop points that act as their station.
        private static void VerifyBakedDropBoxes()
        {
            // Village band and lane items describe rows of houses; they must not spawn placeholder blocks of their own.
            foreach (string row in new[] { "Baris Tepi Sungai Timur", "Baris Dalam Barat", "Jalan Tepi Sungai Barat" })
                Assert(GameObject.Find(row) == null, "No placeholder block for the village row " + row);

            (string name, DiscardStationType station, bool west)[] boxes =
            {
                ("Kotak Bank Sampah Tengah", DiscardStationType.BankSampah, true),
                ("Kotak Pos Medis Tengah", DiscardStationType.PosMedisB3, true),
                ("Kotak Karantina Biohazard Tengah", DiscardStationType.KarantinaBiohazard, true),
                ("Kotak Pos Medis Timur", DiscardStationType.PosMedisB3, false),
                ("Kotak Karantina Biohazard Timur", DiscardStationType.KarantinaBiohazard, false)
            };
            List<KaliKampungBuilder.PathSegment> paths =
                KaliKampungBuilder.ParseFootpathsFromJson(System.IO.File.ReadAllText("Assets/_Project/Data/kali-river-map.json"));
            Transform[] all = UnityEngine.Object.FindObjectsOfType<Transform>(true);

            using (QaContext ctx = new QaContext())
            {
                GameObject playerGo = ctx.Track(new GameObject("QA_DropPlayer"));
                playerGo.AddComponent<CharacterController>().enabled = false;
                KaliPlayerController player = playerGo.AddComponent<KaliPlayerController>();
                MethodInfo findHub = typeof(KaliPlayerController).GetMethod("TryFindNearestHub", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(DiscardStationType).MakeByRefType(), typeof(bool).MakeByRefType() }, null);
                Physics.SyncTransforms();

                foreach (var box in boxes)
                {
                    int count = 0;
                    Transform point = null;
                    foreach (Transform t in all)
                    {
                        if (t.name != box.name + KaliPlayerController.ServicePointSuffix) continue;
                        point = t;
                        count++;
                    }
                    Assert(count == 1, $"Baked scene has exactly one service point for {box.name} (got {count})");
                    SphereCollider sphere = point.GetComponent<SphereCollider>();
                    float want = Array.Find(MapJsonImporter.ServiceZones, z => z.station == box.name).reach;
                    Assert(sphere != null && sphere.isTrigger && want > 0f && Mathf.Abs(sphere.radius * point.lossyScale.x - want) < 0.01f, $"{box.name}: {want} m trigger sphere");
                    Vector3 p = point.position;
                    Assert(!RiverMath.IsInRiver(p), $"{box.name} is on land");
                    bool ground = false;
                    foreach (RaycastHit hit in Physics.RaycastAll(p + Vector3.up * 0.5f, Vector3.down, 1f, ~0, QueryTriggerInteraction.Ignore))
                        if (hit.collider.name.Contains("Terrain") || hit.collider.name.Contains("Ground")) ground |= Mathf.Abs(hit.point.y - p.y) < 0.1f;
                    Assert(ground, $"{box.name} stands on bank-top ground");
                    foreach (Collider c in Physics.OverlapCapsule(p + Vector3.up * 0.6f, p + Vector3.up * 1.6f, 0.45f, ~0, QueryTriggerInteraction.Ignore))
                        Assert(c.name.Contains("Terrain") || c.name.Contains("Ground") || c.GetComponentInParent<KaliPlayerController>() != null, $"{box.name}: {c.name} blocks the service point");

                    // Ivan's zones (30 Nov) may sit against the bin, so look for any clear spot inside the circle to use it from.
                    Vector3 centre = point.TransformPoint(sphere.center);
                    bool usable = false;
                    for (float r = 0f; r <= want && !usable; r += 0.3f)
                        for (int turn = 0; turn < 24 && !usable; turn++)
                        {
                            Vector3 q = centre + Quaternion.Euler(0f, turn * 15f, 0f) * Vector3.forward * r;
                            Vector3 face = Vector3.ProjectOnPlane(point.parent.position - q, Vector3.up);
                            if (face.sqrMagnitude < 0.01f || Array.Exists(
                                    Physics.OverlapCapsule(q + Vector3.up * 0.6f, q + Vector3.up * 1.6f, 0.45f, ~0, QueryTriggerInteraction.Ignore),
                                    c => !c.name.Contains("Terrain") && !c.name.Contains("Ground") && c.GetComponentInParent<KaliPlayerController>() == null))
                                continue;
                            playerGo.transform.SetPositionAndRotation(q + Vector3.up, Quaternion.LookRotation(face));
                            Physics.SyncTransforms();
                            object[] args = { DiscardStationType.GudangPengepul, true };
                            usable = (bool)findHub.Invoke(player, args) && (DiscardStationType)args[0] == box.station && !(bool)args[1];
                        }
                    Assert(usable, $"{box.name}: there is a clear spot to stand and use it as {box.station}");

                    if (!box.west) continue;
                    float mapY = p.z / RiverMath.MapScale + RiverMath.WorldH * 0.5f;
                    float edgeX = (RiverMath.RiverCenterMapX(mapY) - RiverMath.RiverHalfWidthMap(mapY) - RiverMath.WorldW * 0.5f) * RiverMath.MapScale;
                    Assert(edgeX - p.x >= 8f && edgeX - p.x <= 10f, $"{box.name} is 8-10 m from the water (got {edgeX - p.x:F1})");
                    Assert(Mathf.Abs(p.z) <= 10f, $"{box.name} is near the middle of the map (z={p.z:F1})");
                    foreach (KaliKampungBuilder.PathSegment seg in paths)
                    {
                        Vector2 xz = new Vector2(p.x, p.z), ab = seg.b - seg.a;
                        float k = Mathf.Clamp01(Vector2.Dot(xz - seg.a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
                        Assert(Vector2.Distance(xz, seg.a + ab * k) > seg.halfWidthM + 1f, $"{box.name} is off the footpaths");
                    }
                }

                // The west boxes themselves must not sit inside a building or prop.
                int solid = 0;
                foreach (Transform t in all)
                {
                    if (t.name != "Kios B3 Tengah" && t.name != "Kotak Bank Sampah Tengah") continue;
                    foreach (Collider own in t.GetComponentsInChildren<Collider>())
                    {
                        if (own.isTrigger) continue;
                        solid++;
                        foreach (Collider c in Physics.OverlapBox(own.bounds.center, own.bounds.extents, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                            Assert(c.transform.IsChildOf(t) || c.name.Contains("Terrain") || c.name.Contains("Ground"), $"{own.name} ({t.name}) overlaps {c.name}");
                    }
                }
                Assert(solid >= 3, $"West drop boxes are solid (got {solid} colliders)");
            }

            // Ivan's hand-set zones survive a re-bake.
            foreach (var zone in MapJsonImporter.ServiceZones)
            {
                GameObject placed = GameObject.Find(zone.station + KaliPlayerController.ServicePointSuffix);
                SphereCollider ring = placed != null ? placed.GetComponent<SphereCollider>() : null;
                Assert(ring != null && Vector3.Distance(KaliPlayerController.ZoneCentre(placed.transform), placed.transform.parent.TransformPoint(zone.local)) < 0.01f
                    && Mathf.Abs(ring.radius * placed.transform.lossyScale.x - zone.reach) < 0.01f,
                    $"{zone.station}: zone sits where Ivan set it, reach {zone.reach} m");
            }

            // Wesley's floor marks must stay at the stations, not jump to a drop box.
            var markSets = UnityEngine.Object.FindObjectsOfType<KaliRiverSweeper.Env.EnvServicePointMarks>(true);
            Assert(markSets.Length > 0, "Baked scene has station floor marks to check");
            foreach (KaliRiverSweeper.Env.EnvServicePointMarks marks in markSets)
            {
                var saved = new List<(Transform t, Vector3 pos, Quaternion rot, bool active)>();
                foreach (var m in marks.marks) saved.Add((m.root, m.root.position, m.root.rotation, m.root.gameObject.activeSelf));
                marks.Snap();
                foreach (var m in marks.marks)
                    foreach (Transform t in all)
                        if (t.name.StartsWith("Kotak ") && t.name.EndsWith(KaliPlayerController.ServicePointSuffix))
                            Assert(Vector3.Distance(m.root.position, t.position) > 1f, $"Floor mark {m.keyword} snapped onto {t.name}");
                foreach (var s in saved)
                {
                    s.t.SetPositionAndRotation(s.pos, s.rot);
                    s.t.gameObject.SetActive(s.active);
                }
            }
        }

        private static void VerifyBakedSceneContentAndProps()
        {
            // 1. Canvas_StartMenu present once (not duplicated) + KaliVictoryCutscene serialized TPP wiring.
            KaliRiverSweeper.UI.KaliStartMenuController[] startMenus =
                UnityEngine.Object.FindObjectsOfType<KaliRiverSweeper.UI.KaliStartMenuController>(true);
            Assert(startMenus.Length == 1, $"Baked scene has exactly one Canvas_StartMenu (got {startMenus.Length})");

            KaliVictoryCutscene cutscene = UnityEngine.Object.FindObjectOfType<KaliVictoryCutscene>(true);
            Assert(cutscene != null, "Baked scene has KaliVictoryCutscene");
            FieldInfo tppPrefabField = typeof(KaliVictoryCutscene).GetField("playerTppPrefab", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo tppPaletteField = typeof(KaliVictoryCutscene).GetField("playerPalette", BindingFlags.Instance | BindingFlags.NonPublic);
            GameObject tppPrefab = tppPrefabField?.GetValue(cutscene) as GameObject;
            Texture2D tppPalette = tppPaletteField?.GetValue(cutscene) as Texture2D;
            Assert(tppPrefab != null && tppPrefab.name == "SK_PlayerTPP", "KaliVictoryCutscene has SK_PlayerTPP.fbx wired");
            Assert(tppPalette != null && tppPalette.name == "T_Villager_Palette_Ivan", "KaliVictoryCutscene has T_Villager_Palette_Ivan.png wired");

            // 2. NormalTrashNames in MapJsonImporter includes the 5 normal trash variants.
            FieldInfo normalNamesField = typeof(MapJsonImporter).GetField("NormalTrashNames", BindingFlags.Static | BindingFlags.NonPublic);
            string[] normalNames = normalNamesField?.GetValue(null) as string[];
            Assert(normalNames != null, "MapJsonImporter.NormalTrashNames exists");
            var nameSet = new HashSet<string>(normalNames);
            foreach (string expected in new[] { "BanBekas", "BatangPisang", "EcengGondok", "KasurKapuk", "SandalSwallow" })
            {
                Assert(nameSet.Contains(expected), $"MapJsonImporter.NormalTrashNames includes {expected}");
            }

            // 3. Baked Main.unity contains SpillBarrierFloat_1, SpillBarrierFloat_2, and PumpGenerator_PosMedis.
            foreach (string propName in new[] { "SpillBarrierFloat_1", "SpillBarrierFloat_2", "PumpGenerator_PosMedis" })
            {
                Assert(GameObject.Find(propName) != null, $"Baked scene contains {propName}");
            }

            // 4. item_31 in kali-river-map.json and baked Pohon Kota Timur 2 match moved Z coordinate (y: 564).
            string mapJsonPath = System.IO.Path.Combine(Application.dataPath, "_Project/Data/kali-river-map.json");
            Assert(System.IO.File.Exists(mapJsonPath), "kali-river-map.json exists");
            string mapJson = System.IO.File.ReadAllText(mapJsonPath);
            int itemIdx = mapJson.IndexOf("\"id\": \"item_31\"", StringComparison.Ordinal);
            Assert(itemIdx >= 0, "kali-river-map.json contains item_31");
            int itemEnd = mapJson.IndexOf('}', itemIdx);
            string itemBlock = itemEnd > itemIdx ? mapJson.Substring(itemIdx, itemEnd - itemIdx) : string.Empty;
            Assert(itemBlock.Contains("\"y\": 564"), "item_31 in kali-river-map.json has y: 564");

            GameObject tree = GameObject.Find("Pohon Kota Timur 2");
            Assert(tree != null, "Baked scene contains Pohon Kota Timur 2");
            float expectedTreeZ = RiverMath.ToWorld3D(940f, 564f, 0f).z;
            AssertApprox(expectedTreeZ, tree.transform.position.z, 0.1f, "Pohon Kota Timur 2 Z matches map y: 564");
        }

        private static void RunSeconds(RiverGameManager gm, int seconds)
        {
            for (int i = 0; i < seconds; i++) InvokeNonPublic(gm, "Tick", 1f);
        }

        private static void InvokeNonPublic(object target, string methodName, params object[] args)
        {
            MethodInfo mi = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
            if (mi == null) throw new InvalidOperationException($"Missing method {target.GetType().Name}.{methodName}");
            mi.Invoke(target, args);
        }

        private static int assertCount;

        private static void Assert(bool condition, string message)
        {
            assertCount++;
            if (!condition) throw new InvalidOperationException($"[KALI QA FAIL] {message}");
        }

        private static void AssertApprox(float expected, float actual, float tol, string label)
        {
            assertCount++;
            if (Mathf.Abs(expected - actual) > tol)
            {
                throw new InvalidOperationException($"[KALI QA FAIL] {label}: expected {expected} +/- {tol}, got {actual}");
            }
        }
    }
}
#endif
