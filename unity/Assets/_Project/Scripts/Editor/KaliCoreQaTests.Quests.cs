#if UNITY_EDITOR
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using KaliRiverSweeper.Core;

namespace KaliRiverSweeper.Editor
{
    public static partial class KaliCoreQaTests
    {
        private sealed class QaQuestRig
        {
            public Transform Root;
            public Transform Player;
            public KaliQuestManager Quests;
        }

        private static readonly Vector3 QaFarAway = new Vector3(-200f, 0f, -200f); // far from every target

        // Quests: catalog, talk and storm behavior, cash + trust rewards, fail/retry paths, run reset, baked givers.
        private static void VerifyQuests()
        {
            KaliQuestDef[] defs = KaliQuestCatalog.All;
            var ids = new HashSet<string>();
            int totalPrize = 0;
            foreach (KaliQuestDef d in defs)
            {
                ids.Add(d.Id);
                totalPrize += d.RupiahReward;
            }
            Assert(defs.Length == 5 && ids.Count == 5 && !ids.Contains("evakuasi"), "quest catalog has 5 quests with unique ids and no evakuasi");
            Assert(totalPrize == 180000, $"quest prize total is Rp 180,000 (got {totalPrize})");

            VerifyQuestBelajarAndGotong();
            VerifyQuestGotongStormAndStormNoSideEffects();
            VerifyQuestJarumDeliveryAndPrick();
            VerifyQuestKailRewardAndTimeout();
            VerifyQuestBolaCatchAndMissed();
            VerifyQuestDropBoxCredit();
            VerifyQuestRunReset();
            VerifyQuestKeepVisible();
            VerifyQuestJarumResetOnDumpAndReceipt();
            VerifyBakedQuestGivers();
        }

        // Fake giver NPCs at the baked group ids, placed on the river centre line, then the real Setup.
        private static QaQuestRig QaBuildQuestRig(QaContext ctx)
        {
            var npcs = new (string group, string suffix, float mapY)[]
            {
                ("npc_chatter_east_warung", "", 600f),
                ("npc_washer_west_mid", "", 800f),
                ("npc_fisher_jetty2", "", 900f),
                ("npc_kids_west_jetty3", "", 720f)
            };

            GameObject root = ctx.Track(new GameObject("QA_QuestRoot"));
            foreach (var n in npcs)
            {
                GameObject go = new GameObject("QA_" + n.group + n.suffix);
                go.transform.SetParent(root.transform, false);
                go.transform.position = RiverMath.ToWorld3D(RiverMath.RiverCenterMapX(n.mapY), n.mapY);
                go.AddComponent<KaliAmbientNpc>().groupId = n.group;
                go.AddComponent<KaliNpcInteractable>();
            }

            KaliQuestSetup.Setup(root.transform);

            GameObject playerGo = new GameObject("QA_QuestPlayer");
            playerGo.transform.SetParent(root.transform, false);
            playerGo.transform.position = QaFarAway;

            return new QaQuestRig
            {
                Root = root.transform,
                Player = playerGo.transform,
                Quests = root.transform.Find(KaliQuestSetup.ManagerName).GetComponent<KaliQuestManager>()
            };
        }

        private static void QaTalk(QaQuestRig rig, string group)
        {
            KaliNpcInteractable npc = rig.Root.Find("QA_" + group).GetComponent<KaliNpcInteractable>();
            rig.Quests.OnNpcSpoke(npc, "QA");
        }

        private static Transform QaNpc(QaQuestRig rig, string group) => rig.Root.Find("QA_" + group);

        // Same bookkeeping as RiverGameManager.DiscardWasteAtStation: recycledKg += 5 per bundle, then the receipt.
        private static void QaDeliver(RiverGameManager gm, KaliQuestManager qm, DiscardStationType station, int bundles)
        {
            gm.recycledKg += 5 * bundles;
            qm.OnReceipt(new StationAuditReceipt(station, true, "LOLOS SORTIR", 0, 0));
        }

        private static void QaAssertInvariant(RiverGameManager gm, string label)
        {
            Assert(gm.mountainHp / RiverGameManager.HpPerBundle == gm.MountainStock + gm.TotalTrashInRiver,
                $"mountainHp/25 == stock + river after {label}");
        }

        private static void QaCompleteBelajar(RiverGameManager gm, KaliQuestManager qm)
        {
            QaDeliver(gm, qm, DiscardStationType.BankSampah, KaliQuestCatalog.BelajarPerStation);
            QaDeliver(gm, qm, DiscardStationType.PosMedisB3, KaliQuestCatalog.BelajarPerStation);
            QaDeliver(gm, qm, DiscardStationType.KarantinaBiohazard, KaliQuestCatalog.BelajarPerStation);
        }

        private static (int rupiah, int earnings, string hotbar, int plastik, int apd, int logam) QaWallet(RiverGameManager gm) =>
            (gm.rupiah, gm.cumulativeEarnings, string.Join(",", gm.hotbar), gm.plastik, gm.apd, gm.logam);

        // Quest prizes are cash (counted as earnings) plus the catalog's materials (J4); no tool, boat or machine is handed out.
        // A title that is not in the catalog (a failed quest) expects no materials.
        private static void QaAssertCashOnly(RiverGameManager gm, (int rupiah, int earnings, string hotbar, int plastik, int apd, int logam) before,
            int cash, string title)
        {
            Assert(gm.rupiah == before.rupiah + cash && gm.cumulativeEarnings == before.earnings + cash,
                $"{title} pays Rp {cash} that counts toward cumulative earnings");
            KaliQuestDef q = System.Array.Find(KaliQuestCatalog.All, d => d.Title == title);
            int plastik = q?.PlastikReward ?? 0, apd = q?.ApdReward ?? 0, logam = q?.LogamReward ?? 0;
            Assert(gm.plastik == before.plastik + plastik && gm.apd == before.apd + apd && gm.logam == before.logam + logam,
                $"{title} gives {logam} Logam, {plastik} Plastik, {apd} APD");
            Assert(string.Join(",", gm.hotbar) == before.hotbar, $"{title} grants no tool");
            Assert(!gm.sampanUnlocked && !gm.trashBoomActive, $"{title} grants no sampan or Trash Boom");
        }

        // Stand 2 m from the ball for one short tick, then walk far away again.
        private static void QaCatchBall(QaQuestRig rig)
        {
            rig.Player.position = rig.Quests.Ball.transform.position + new Vector3(2f, 0f, 0f);
            rig.Quests.Tick(0.01f);
            rig.Player.position = QaFarAway;
        }

        private static void VerifyQuestBelajarAndGotong()
        {
            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                QaQuestRig rig = QaBuildQuestRig(ctx);
                KaliQuestManager qm = rig.Quests;
                qm.player = rig.Player;
                gm.communityTrust = 98;

                QaTalk(rig, "npc_chatter_east_warung");
                Assert(qm.IsActive(KaliQuestCatalog.Belajar), "talking to the chatter giver starts Belajar Memilah");
                var wallet = QaWallet(gm);
                QaDeliver(gm, qm, DiscardStationType.BankSampah, 15);
                Assert(!qm.IsDone(KaliQuestCatalog.Belajar), "15 bundles at one station do not complete Belajar Memilah");
                Assert(!qm.TryGetObjective(out _, out _), "Belajar with empty hands sets no quest waypoint");
                gm.normalCargo = 1;
                Assert(!qm.TryGetObjective(out _, out _), "Belajar: no waypoint to Bank Sampah once it has its 5");
                gm.biohazardCargo = 1;
                qm.TryGetObjective(out _, out string belajarStation);
                Assert(belajarStation == "Karantina Biohazard", $"Belajar points carried B3 at Karantina (got {belajarStation})");
                gm.normalCargo = gm.biohazardCargo = 0;
                QaDeliver(gm, qm, DiscardStationType.PosMedisB3, 5);
                QaDeliver(gm, qm, DiscardStationType.KarantinaBiohazard, 4);
                QaDeliver(gm, qm, DiscardStationType.GudangPengepul, 5);
                Assert(qm.IsActive(KaliQuestCatalog.Belajar) && !qm.IsDone(KaliQuestCatalog.Belajar),
                    "4 bundles at one station are not enough, and Gudang Pengepul does not count");
                QaDeliver(gm, qm, DiscardStationType.KarantinaBiohazard, 1);
                Assert(qm.IsDone(KaliQuestCatalog.Belajar) && !qm.IsActive(KaliQuestCatalog.Belajar),
                    "5 clean bundles at each of the 3 stations complete Belajar Memilah");
                Assert(gm.communityTrust == 100, "Belajar Memilah pays +5 trust, clamped at 100");
                QaAssertCashOnly(gm, wallet, 10000, "Belajar Memilah");

                QaTalk(rig, "npc_chatter_east_warung");
                Assert(qm.IsActive(KaliQuestCatalog.Gotong), "after Belajar the same giver offers Gotong Royong");
                gm.normalCargo = 1;
                qm.TryGetObjective(out _, out string gotongStation);
                Assert(gotongStation == "Bank Sampah", $"Gotong points carried normal waste at Bank Sampah (got {gotongStation})");
                gm.normalCargo = 0;

                gm.communityTrust = 40;
                wallet = QaWallet(gm);
                QaDeliver(gm, qm, DiscardStationType.BankSampah, 60);
                QaDeliver(gm, qm, DiscardStationType.PosMedisB3, 59);
                QaDeliver(gm, qm, DiscardStationType.GudangPengepul, 10);
                Assert(qm.IsActive(KaliQuestCatalog.Gotong) && qm.ProgressText(KaliQuestCatalog.Gotong) == "119/120 tersortir",
                    "119 sorted bundles do not complete Gotong Royong");
                QaDeliver(gm, qm, DiscardStationType.BankSampah, 1);
                Assert(qm.IsDone(KaliQuestCatalog.Gotong) && !qm.IsActive(KaliQuestCatalog.Gotong),
                    "120 correct bundles complete Gotong Royong");
                Assert(gm.communityTrust == 52, "Gotong Royong pays +12 trust");
                QaAssertCashOnly(gm, wallet, 80000, "Gotong Royong");
            }
        }

        private static void VerifyQuestGotongStormAndStormNoSideEffects()
        {
            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                QaQuestRig rig = QaBuildQuestRig(ctx);
                KaliQuestManager qm = rig.Quests;
                qm.player = rig.Player;
                gm.communityTrust = 40;

                int questEvents = 0;
                System.Action<string> countEvent = _ => questEvents++;
                KaliQuestManager.OnQuestStarted += countEvent;
                KaliQuestManager.OnQuestCompleted += countEvent;
                KaliQuestManager.OnQuestFailed += countEvent;
                try
                {
                    // Storm starts and ends with no Gotong active: zero quest side effects.
                    var walletBefore = QaWallet(gm);
                    int trustBefore = gm.communityTrust;
                    gm.SetWeather(true);
                    qm.OnWeather(true);
                    qm.Tick(10f);
                    gm.SetWeather(false);
                    qm.OnWeather(false);
                    var statuses = new List<KaliQuestManager.QuestStatus>();
                    qm.GetStatus(statuses);
                    Assert(questEvents == 0 && gm.rupiah == walletBefore.rupiah && gm.communityTrust == trustBefore,
                        "Storm start and end cause no quest events, cash or trust side effects");
                    Assert(statuses.TrueForAll(s => s.Offer), "No storm quest becomes active during a storm");

                    // Gotong Royong still fails on storm and can be retried after storm clears.
                    QaTalk(rig, "npc_chatter_east_warung");
                    QaCompleteBelajar(gm, qm);
                    QaTalk(rig, "npc_chatter_east_warung");
                    QaDeliver(gm, qm, DiscardStationType.BankSampah, 4);

                    gm.SetWeather(true);
                    qm.OnWeather(true);
                    Assert(!qm.IsActive(KaliQuestCatalog.Gotong) && !qm.IsDone(KaliQuestCatalog.Gotong),
                        "a storm fails Gotong Royong and leaves it retryable");

                    gm.SetWeather(false);
                    QaTalk(rig, "npc_chatter_east_warung");
                    Assert(qm.IsActive(KaliQuestCatalog.Gotong) && qm.ProgressText(KaliQuestCatalog.Gotong) == "0/120 tersortir",
                        "a storm-failed Gotong Royong is retried from zero");
                }
                finally
                {
                    KaliQuestManager.OnQuestStarted -= countEvent;
                    KaliQuestManager.OnQuestCompleted -= countEvent;
                    KaliQuestManager.OnQuestFailed -= countEvent;
                }
            }
        }

        private static void VerifyQuestJarumDeliveryAndPrick()
        {
            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                QaQuestRig rig = QaBuildQuestRig(ctx);
                KaliQuestManager qm = rig.Quests;
                qm.player = rig.Player;
                gm.communityTrust = 40;

                int stock = gm.stockMedical, river = gm.TotalTrashInRiver;
                var wallet = QaWallet(gm);
                QaTalk(rig, "npc_washer_west_mid");
                Assert(qm.IsActive(KaliQuestCatalog.Jarum), "talking to the washer starts Jarum di Tangga Cuci");
                Assert(gm.stockMedical == stock - 20 && gm.TotalTrashInRiver == river + 20, "Jarum spawns 20 medical bundles");
                QaAssertInvariant(gm, "Jarum spawns");

                QaTalk(rig, "npc_fisher_jetty2");
                Assert(!qm.IsActive(KaliQuestCatalog.Kail), "a second normal quest waits while Jarum is active");

                Vector3 washer = QaNpc(rig, "npc_washer_west_mid").position;
                qm.OnGrabbed(WasteClass.Medical, 11, washer);
                qm.OnGrabbed(WasteClass.Medical, 1, washer + new Vector3(20f, 0f, 0f)); // outside 8 m, not counted
                QaDeliver(gm, qm, DiscardStationType.PosMedisB3, 1);
                Assert(qm.IsActive(KaliQuestCatalog.Jarum) && qm.ProgressText(KaliQuestCatalog.Jarum) == "11/12 medis diambil  tertusuk 0/1",
                    "delivery before the 12th medis grab does not finish Jarum");

                qm.OnMedicalPrick();
                Assert(qm.IsActive(KaliQuestCatalog.Jarum) && qm.ProgressText(KaliQuestCatalog.Jarum) == "11/12 medis diambil  tertusuk 1/1",
                    "the first prick is forgiven");

                qm.OnGrabbed(WasteClass.Medical, 1, washer);
                QaDeliver(gm, qm, DiscardStationType.PosMedisB3, 1);
                Assert(qm.IsDone(KaliQuestCatalog.Jarum), "12 medis delivered to Pos Medis finish Jarum, even with one prick");
                Assert(gm.communityTrust == 48, "Jarum pays +8 trust");
                QaAssertCashOnly(gm, wallet, 35000, "Jarum di Tangga Cuci");
            }

            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                QaQuestRig rig = QaBuildQuestRig(ctx);
                KaliQuestManager qm = rig.Quests;
                qm.player = rig.Player;
                gm.communityTrust = 40;

                QaTalk(rig, "npc_washer_west_mid");
                qm.OnMedicalPrick();
                qm.OnMedicalPrick();
                Assert(!qm.IsActive(KaliQuestCatalog.Jarum) && !qm.IsDone(KaliQuestCatalog.Jarum),
                    "the second medical prick fails Jarum");
                QaTalk(rig, "npc_washer_west_mid");
                Assert(qm.IsActive(KaliQuestCatalog.Jarum) && qm.ProgressText(KaliQuestCatalog.Jarum) == "0/12 medis diambil  tertusuk 0/1",
                    "a failed Jarum is retried from the washer with the prick count cleared");

                qm.Tick(149f);
                Assert(qm.IsActive(KaliQuestCatalog.Jarum), "Jarum is still running before 150 s");
                qm.Tick(2f);
                Assert(!qm.IsActive(KaliQuestCatalog.Jarum) && !qm.IsDone(KaliQuestCatalog.Jarum), "Jarum fails after 150 s");
                QaTalk(rig, "npc_washer_west_mid");
                Assert(qm.IsActive(KaliQuestCatalog.Jarum), "a timed-out Jarum is retried from the washer");
            }
        }

        private static void VerifyQuestKailRewardAndTimeout()
        {
            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                QaQuestRig rig = QaBuildQuestRig(ctx);
                KaliQuestManager qm = rig.Quests;
                qm.player = rig.Player;
                gm.communityTrust = 40;

                int stock = gm.stockNormal, river = gm.TotalTrashInRiver;
                var wallet = QaWallet(gm);
                QaTalk(rig, "npc_fisher_jetty2");
                Assert(qm.IsActive(KaliQuestCatalog.Kail), "talking to the fisher starts Kail Nyangkut");
                Assert(gm.stockNormal == stock - 60 && gm.TotalTrashInRiver == river + 60, "Kail spawns 60 normal bundles");
                QaAssertInvariant(gm, "Kail spawns");
                Vector3 jetty = QaNpc(rig, "npc_fisher_jetty2").position;
                qm.OnGrabbed(WasteClass.Normal, 40, jetty + new Vector3(0f, 0f, 30f)); // too far, not counted
                Assert(qm.IsActive(KaliQuestCatalog.Kail) && qm.ProgressText(KaliQuestCatalog.Kail) == "0/40 diangkat",
                    "grabs far from jetty 2 do not count");
                qm.OnGrabbed(WasteClass.Normal, 39, jetty);
                Assert(qm.IsActive(KaliQuestCatalog.Kail) && !qm.IsDone(KaliQuestCatalog.Kail), "39 snags do not complete Kail Nyangkut");
                qm.OnGrabbed(WasteClass.Normal, 1, jetty);
                Assert(qm.IsDone(KaliQuestCatalog.Kail), "40 snags within 8 m complete Kail Nyangkut");
                Assert(gm.communityTrust == 46, "Kail Nyangkut pays +6 trust");
                QaAssertCashOnly(gm, wallet, 30000, "Kail Nyangkut");
            }

            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                QaQuestRig rig = QaBuildQuestRig(ctx);
                KaliQuestManager qm = rig.Quests;
                qm.player = rig.Player;

                QaTalk(rig, "npc_fisher_jetty2");
                qm.OnGrabbed(WasteClass.Normal, 10, QaNpc(rig, "npc_fisher_jetty2").position);
                qm.Tick(29f);
                Assert(qm.IsActive(KaliQuestCatalog.Kail), "Kail is still running before 30 s");
                qm.Tick(2f);
                Assert(!qm.IsActive(KaliQuestCatalog.Kail) && !qm.IsDone(KaliQuestCatalog.Kail), "Kail fails after 30 s");
                QaTalk(rig, "npc_fisher_jetty2");
                Assert(qm.IsActive(KaliQuestCatalog.Kail) && qm.ProgressText(KaliQuestCatalog.Kail) == "0/40 diangkat",
                    "a timed-out Kail is retried from the fisher from zero");
            }
        }

        // Drop boxes credit quests when the waste goes in; the later paid pickup must not count it twice.
        private static void VerifyQuestDropBoxCredit()
        {
            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                QaQuestRig rig = QaBuildQuestRig(ctx);
                KaliQuestManager qm = rig.Quests;
                qm.player = rig.Player;
                gm.OnStationAuditReceipt += qm.OnReceipt;
                QaTalk(rig, "npc_chatter_east_warung");
                qm.OnDropDeposit(DiscardStationType.BankSampah, 5);
                string after = qm.ProgressText(KaliQuestCatalog.Belajar);
                Assert(qm.IsActive(KaliQuestCatalog.Belajar) && after.Contains("Bank 5"), "a drop box deposit counts at once: " + after);
                gm.PayDropPickup(DiscardStationType.BankSampah, 5);
                Assert(qm.ProgressText(KaliQuestCatalog.Belajar) == after, "the paid pickup does not count the same waste again");
                gm.OnStationAuditReceipt -= qm.OnReceipt;
            }
        }

        private static void VerifyQuestBolaCatchAndMissed()
        {
            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                QaQuestRig rig = QaBuildQuestRig(ctx);
                KaliQuestManager qm = rig.Quests;
                qm.player = rig.Player;
                gm.communityTrust = 40;
                var wallet = QaWallet(gm);

                QaTalk(rig, "npc_kids_west_jetty3");
                Assert(qm.IsActive(KaliQuestCatalog.Bola) && qm.Ball != null, "talking to the kids starts Bola Hanyut with a ball");

                for (int caught = 0; caught < 3; caught++)
                {
                    Assert(qm.IsActive(KaliQuestCatalog.Bola) && qm.Ball != null
                        && qm.ProgressText(KaliQuestCatalog.Bola) == $"{caught}/3 bola", $"ball {caught + 1} of 3 is in play");
                    if (qm.Ball == null) break;
                    Assert(qm.Ball.GetComponent<Collider>() == null, "drifting ball has no collider");
                    Assert(RiverMath.IsInRiver(qm.Ball.transform.position), "ball starts inside the river channel");

                    float z0 = qm.Ball.transform.position.z;
                    qm.Tick(1f);
                    AssertApprox(z0 + KaliQuestManager.BallSpeed + KaliQuestManager.BallSpeedStep * caught, qm.Ball.transform.position.z,
                        0.01f, $"ball {caught + 1} drifts +Z, faster than the one before");
                    Assert(RiverMath.IsInRiver(qm.Ball.transform.position), "ball stays inside the river channel");

                    QaCatchBall(rig);
                }
                Assert(qm.IsDone(KaliQuestCatalog.Bola) && qm.Ball == null, "catching 3 balls within 3 m completes Bola Hanyut");
                Assert(gm.communityTrust == 45, "Bola Hanyut pays +5 trust");
                QaAssertCashOnly(gm, wallet, 25000, "Bola Hanyut");
            }

            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                QaQuestRig rig = QaBuildQuestRig(ctx);
                KaliQuestManager qm = rig.Quests;
                qm.player = rig.Player;

                QaTalk(rig, "npc_kids_west_jetty3");
                QaCatchBall(rig);
                Assert(qm.IsActive(KaliQuestCatalog.Bola) && qm.Ball != null, "one catch does not complete Bola Hanyut");
                qm.Tick(70f); // 175 m at 2.5 m/s: past the Pintu Air barrier
                Assert(!qm.IsActive(KaliQuestCatalog.Bola) && qm.Ball == null && !qm.IsDone(KaliQuestCatalog.Bola),
                    "a later ball reaching the barrier fails Bola Hanyut and removes the ball");
                QaTalk(rig, "npc_kids_west_jetty3");
                Assert(qm.IsActive(KaliQuestCatalog.Bola) && qm.ProgressText(KaliQuestCatalog.Bola) == "0/3 bola",
                    "a missed Bola Hanyut is retried from the kids from zero");
            }
        }

        private static void VerifyQuestRunReset()
        {
            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                QaQuestRig rig = QaBuildQuestRig(ctx);
                KaliQuestManager qm = rig.Quests;
                qm.player = rig.Player;

                QaTalk(rig, "npc_chatter_east_warung");
                QaCompleteBelajar(gm, qm);
                Assert(qm.IsDone(KaliQuestCatalog.Belajar), "Belajar done before reset");

                qm.ResetRun();
                Assert(!qm.IsDone(KaliQuestCatalog.Belajar) && !qm.IsActive(KaliQuestCatalog.Gotong), "OnRunReset clears completed quests");
                QaTalk(rig, "npc_chatter_east_warung");
                Assert(qm.IsActive(KaliQuestCatalog.Belajar), "after reset Belajar Memilah is offered again");
                Assert(qm.ProgressText(KaliQuestCatalog.Belajar) == "Bank 0  Medis 0  Karantina 0  (min 5)",
                    "after reset the station counts start at zero");
            }
        }

        private static void VerifyQuestKeepVisible()
        {
            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                QaQuestRig rig = QaBuildQuestRig(ctx);
                KaliQuestManager qm = rig.Quests;
                qm.player = rig.Player;

                Assert(qm.KeepVisible("npc_chatter_east_warung"), "Belajar giver stays visible while its quest can start");
                Assert(!qm.KeepVisible("npc_kids_east_shallow"), "former storm kids group is not kept visible in calm weather");

                gm.SetWeather(true);
                qm.OnWeather(true);
                Assert(!qm.KeepVisible("npc_kids_east_shallow"), "former storm kids group stays hidden even in a storm");
                gm.SetWeather(false);

                qm.Tick(0f);
                if (qm.Marker == null)
                {
                    Debug.LogWarning("[KALI QA] QuestMarker prefab missing; marker-over-giver check skipped.");
                }
                else
                {
                    Assert(qm.Marker.activeSelf && QaMarkerOver(qm, QaNpc(rig, "npc_chatter_east_warung")),
                        "the ! marker sits over an offered quest giver");
                }

                QaTalk(rig, "npc_washer_west_mid");
                Assert(qm.KeepVisible("npc_washer_west_mid"), "washer stays visible while Jarum is active");
                Assert(!qm.KeepVisible("npc_fisher_jetty2"), "fisher is not kept visible while another quest is active");
            }
        }

        private static bool QaMarkerOver(KaliQuestManager qm, Transform target) =>
            Vector3.Distance(qm.Marker.transform.position, target.position + Vector3.up * KaliQuestManager.MarkerHeight) < 0.01f;

        // Edit-mode tests never run Unity's Start, so invoke the private Start to make the real game-event subscriptions.
        private static void QaRunQuestManagerStart(KaliQuestManager qm)
        {
            MethodInfo start = typeof(KaliQuestManager).GetMethod("Start", BindingFlags.NonPublic | BindingFlags.Instance);
            start.Invoke(qm, null);
        }

        private static void VerifyQuestJarumResetOnDumpAndReceipt()
        {
            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                QaQuestRig rig = QaBuildQuestRig(ctx);
                KaliQuestManager qm = rig.Quests;
                qm.player = rig.Player;
                gm.communityTrust = 40;

                QaRunQuestManagerStart(qm);
                try
                {
                    QaTalk(rig, "npc_washer_west_mid");
                    qm.OnGrabbed(WasteClass.Medical, 12, QaNpc(rig, "npc_washer_west_mid").position);
                    gm.medicalCargo = 12;
                    gm.cargoCount = 12;
                    gm.DumpCargoOnHighGround();
                    Assert(qm.IsActive(KaliQuestCatalog.Jarum) && qm.ProgressText(KaliQuestCatalog.Jarum) == "0/12 medis diambil  tertusuk 0/1",
                        "a Q dump resets Jarum progress and stage");
                    QaDeliver(gm, qm, DiscardStationType.PosMedisB3, 1);
                    Assert(qm.IsActive(KaliQuestCatalog.Jarum) && !qm.IsDone(KaliQuestCatalog.Jarum),
                        "Jarum cannot be finished with the medis gone after a dump");
                }
                finally
                {
                    gm.OnCargoDumped -= qm.OnDumped;
                    KaliNpcInteractable.OnSpoke -= qm.OnNpcSpoke;
                }
            }

            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                QaQuestRig rig = QaBuildQuestRig(ctx);
                KaliQuestManager qm = rig.Quests;
                qm.player = rig.Player;
                gm.communityTrust = 40;

                QaTalk(rig, "npc_washer_west_mid");
                qm.OnGrabbed(WasteClass.Medical, 12, QaNpc(rig, "npc_washer_west_mid").position);
                QaDeliver(gm, qm, DiscardStationType.BankSampah, 1);
                Assert(qm.IsActive(KaliQuestCatalog.Jarum) && qm.ProgressText(KaliQuestCatalog.Jarum) == "0/12 medis diambil  tertusuk 0/1",
                    "a non-Pos-Medis receipt with no medis left resets Jarum");
            }
        }

        // Only meaningful once Main.unity has been baked with the Quest_Manager under _KALI_World.
        private static void VerifyBakedQuestGivers()
        {
            GameObject holder = GameObject.Find("_KALI_World/" + KaliQuestSetup.ManagerName);
            if (holder == null)
            {
                Debug.LogWarning("[KALI QA] Quest_Manager not in the open scene; baked giver check skipped.");
                return;
            }

            KaliQuestManager qm = holder.GetComponent<KaliQuestManager>();
            Assert(qm != null, "baked Quest_Manager has KaliQuestManager");
            if (qm == null) return;
            Assert(qm.Marker != null, "baked Quest_Manager has the QuestMarker instance");
            foreach (KaliQuestDef d in KaliQuestCatalog.All)
            {
                Assert(qm.GiverTransform(d.GiverGroup) != null, $"baked giver {d.GiverGroup} resolves for {d.Title}");
            }
        }
    }
}
#endif
