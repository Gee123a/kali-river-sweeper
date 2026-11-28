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

        // Round 3 quests: catalog, talk and storm starts, rewards, fail/retry paths, run reset, baked givers.
        private static void VerifyQuests()
        {
            KaliQuestDef[] defs = KaliQuestCatalog.All;
            var ids = new HashSet<string>();
            foreach (KaliQuestDef d in defs) ids.Add(d.Id);
            Assert(defs.Length == 6 && ids.Count == 6, "quest catalog has 6 quests with unique ids");

            VerifyQuestBelajarAndGotong();
            VerifyQuestGotongStormAndEvakuasi();
            VerifyQuestEvakuasiFailAndRetry();
            VerifyQuestJarumDeliveryAndPrick();
            VerifyQuestKailRewardAndTimeout();
            VerifyQuestBolaCatchAndMissed();
            VerifyQuestRunReset();
            VerifyQuestKeepVisible();
            VerifyQuestJarumResetOnDumpAndReceipt();
            VerifyBakedQuestGivers();
        }

        // Fake giver and kids NPCs at the baked group ids, placed on the river centre line, then the real Setup.
        private static QaQuestRig QaBuildQuestRig(QaContext ctx)
        {
            var npcs = new (string group, float mapY)[]
            {
                ("npc_chatter_east_warung", 600f),
                ("npc_washer_west_mid", 800f),
                ("npc_fisher_jetty2", 900f),
                ("npc_kids_west_jetty3", 720f),
                ("npc_kids_east_shallow", 1000f)
            };

            GameObject root = ctx.Track(new GameObject("QA_QuestRoot"));
            foreach (var n in npcs)
            {
                GameObject go = new GameObject("QA_" + n.group);
                go.transform.SetParent(root.transform, false);
                go.transform.position = RiverMath.ToWorld3D(RiverMath.RiverCenterMapX(n.mapY), n.mapY);
                go.AddComponent<KaliAmbientNpc>().groupId = n.group;
                go.AddComponent<KaliNpcInteractable>();
            }

            KaliQuestSetup.Setup(root.transform);

            GameObject playerGo = new GameObject("QA_QuestPlayer");
            playerGo.transform.SetParent(root.transform, false);
            playerGo.transform.position = new Vector3(-200f, 0f, -200f); // far from every target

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
                $"mountainHp/50 == stock + river after {label}");
        }

        private static void QaCompleteBelajar(RiverGameManager gm, KaliQuestManager qm)
        {
            QaDeliver(gm, qm, DiscardStationType.BankSampah, 1);
            QaDeliver(gm, qm, DiscardStationType.PosMedisB3, 1);
            QaDeliver(gm, qm, DiscardStationType.KarantinaBiohazard, 1);
        }

        private static void VerifyQuestBelajarAndGotong()
        {
            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                QaQuestRig rig = QaBuildQuestRig(ctx);
                KaliQuestManager qm = rig.Quests;
                qm.player = rig.Player;
                gm.communityTrust = 95;

                QaTalk(rig, "npc_chatter_east_warung");
                Assert(qm.IsActive(KaliQuestCatalog.Belajar), "talking to the chatter giver starts Belajar Memilah");
                QaDeliver(gm, qm, DiscardStationType.BankSampah, 1);
                QaDeliver(gm, qm, DiscardStationType.PosMedisB3, 1);
                Assert(!qm.IsDone(KaliQuestCatalog.Belajar), "two stations are not enough for Belajar Memilah");
                QaDeliver(gm, qm, DiscardStationType.KarantinaBiohazard, 1);
                Assert(qm.IsDone(KaliQuestCatalog.Belajar) && !qm.IsActive(KaliQuestCatalog.Belajar),
                    "one clean delivery per station completes Belajar Memilah");
                Assert(gm.communityTrust == 100, "Belajar Memilah pays +10 trust, clamped at 100");

                QaTalk(rig, "npc_chatter_east_warung");
                Assert(qm.IsActive(KaliQuestCatalog.Gotong), "after Belajar the same giver offers Gotong Royong");

                gm.communityTrust = 40;
                for (int k = 0; k < 5; k++) QaDeliver(gm, qm, DiscardStationType.BankSampah, 3);
                Assert(qm.IsDone(KaliQuestCatalog.Gotong) && !qm.IsActive(KaliQuestCatalog.Gotong),
                    "15 correct bundles complete Gotong Royong");
                Assert(gm.trashBoomActive && gm.communityTrust == 60, "Gotong Royong installs the Trash Boom and pays +20 trust");
            }
        }

        private static void VerifyQuestGotongStormAndEvakuasi()
        {
            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                QaQuestRig rig = QaBuildQuestRig(ctx);
                KaliQuestManager qm = rig.Quests;
                qm.player = rig.Player;
                gm.communityTrust = 40;

                QaTalk(rig, "npc_chatter_east_warung");
                QaCompleteBelajar(gm, qm);
                QaTalk(rig, "npc_chatter_east_warung");
                QaDeliver(gm, qm, DiscardStationType.BankSampah, 4);

                gm.SetWeather(true);
                qm.OnWeather(true);
                Assert(!qm.IsActive(KaliQuestCatalog.Gotong) && !qm.IsDone(KaliQuestCatalog.Gotong),
                    "a storm fails Gotong Royong and leaves it retryable");
                Assert(qm.IsActive(KaliQuestCatalog.Evakuasi), "a storm starts Evakuasi automatically");

                Transform kid = QaNpc(rig, "npc_kids_east_shallow");
                rig.Player.position = kid.position + new Vector3(1f, 0f, 0f);
                qm.Tick(0.1f);
                Assert(qm.IsDone(KaliQuestCatalog.Evakuasi), "reaching the kids within 3 m completes Evakuasi");
                Assert(gm.communityTrust == 60 && gm.IsToolOwned(18), "Evakuasi pays +10 trust and grants tool #18");

                gm.SetWeather(false);
                gm.SetWeather(true);
                qm.OnWeather(true);
                Assert(!qm.IsActive(KaliQuestCatalog.Evakuasi), "a finished Evakuasi does not start again");
            }
        }

        private static void VerifyQuestEvakuasiFailAndRetry()
        {
            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                QaQuestRig rig = QaBuildQuestRig(ctx);
                KaliQuestManager qm = rig.Quests;
                qm.player = rig.Player;
                gm.communityTrust = 5;

                gm.SetWeather(true);
                qm.OnWeather(true);
                qm.Tick(21f);
                Assert(!qm.IsActive(KaliQuestCatalog.Evakuasi) && !qm.IsDone(KaliQuestCatalog.Evakuasi),
                    "Evakuasi fails after 20 s");
                Assert(gm.communityTrust == 0, "Evakuasi failure costs 10 trust, clamped at 0");

                gm.SetWeather(false);
                gm.SetWeather(true);
                qm.OnWeather(true);
                Assert(qm.IsActive(KaliQuestCatalog.Evakuasi), "a failed Evakuasi is retried on the next storm");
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

                QaTalk(rig, "npc_washer_west_mid");
                Assert(qm.IsActive(KaliQuestCatalog.Jarum), "talking to the washer starts Jarum di Tangga Cuci");
                QaAssertInvariant(gm, "Jarum spawns");

                QaTalk(rig, "npc_fisher_jetty2");
                Assert(!qm.IsActive(KaliQuestCatalog.Kail), "a second normal quest waits while Jarum is active");

                Vector3 washer = QaNpc(rig, "npc_washer_west_mid").position;
                qm.OnGrabbed(WasteClass.Medical, 2, washer);
                qm.OnGrabbed(WasteClass.Medical, 1, washer + new Vector3(20f, 0f, 0f)); // outside 8 m, not counted
                QaDeliver(gm, qm, DiscardStationType.PosMedisB3, 1);
                Assert(qm.IsActive(KaliQuestCatalog.Jarum), "delivery before the 3rd medis grab does not finish Jarum");

                qm.OnGrabbed(WasteClass.Medical, 1, washer);
                QaDeliver(gm, qm, DiscardStationType.PosMedisB3, 1);
                Assert(qm.IsDone(KaliQuestCatalog.Jarum) && gm.IsToolOwned(10), "Jarum done with tool #10 granted");
                Assert(gm.communityTrust == 55, "Jarum pays +15 trust");
            }

            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                QaQuestRig rig = QaBuildQuestRig(ctx);
                KaliQuestManager qm = rig.Quests;
                gm.communityTrust = 40;

                QaTalk(rig, "npc_washer_west_mid");
                qm.OnMedicalPrick();
                Assert(!qm.IsActive(KaliQuestCatalog.Jarum) && !qm.IsDone(KaliQuestCatalog.Jarum),
                    "a medical prick fails Jarum");
                QaTalk(rig, "npc_washer_west_mid");
                Assert(qm.IsActive(KaliQuestCatalog.Jarum), "a failed Jarum is retried from the washer");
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

                QaTalk(rig, "npc_fisher_jetty2");
                Assert(qm.IsActive(KaliQuestCatalog.Kail), "talking to the fisher starts Kail Nyangkut");
                QaAssertInvariant(gm, "Kail spawns");
                Vector3 jetty = QaNpc(rig, "npc_fisher_jetty2").position;
                qm.OnGrabbed(WasteClass.Normal, 6, jetty + new Vector3(0f, 0f, 30f)); // too far, not counted
                Assert(qm.IsActive(KaliQuestCatalog.Kail), "grabs far from jetty 2 do not count");
                qm.OnGrabbed(WasteClass.Normal, 6, jetty);
                Assert(qm.IsDone(KaliQuestCatalog.Kail) && gm.sampanUnlocked && gm.IsToolOwned(13),
                    "6 snags within 8 m complete Kail Nyangkut and grant sampan + tool #13");
                Assert(gm.communityTrust == 55, "Kail Nyangkut pays +15 trust");
            }

            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                QaQuestRig rig = QaBuildQuestRig(ctx);
                KaliQuestManager qm = rig.Quests;
                qm.player = rig.Player;

                QaTalk(rig, "npc_fisher_jetty2");
                qm.Tick(61f);
                Assert(!qm.IsActive(KaliQuestCatalog.Kail) && !qm.IsDone(KaliQuestCatalog.Kail), "Kail fails after 60 s");
                QaTalk(rig, "npc_fisher_jetty2");
                Assert(qm.IsActive(KaliQuestCatalog.Kail), "a timed-out Kail is retried from the fisher");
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

                QaTalk(rig, "npc_kids_west_jetty3");
                Assert(qm.IsActive(KaliQuestCatalog.Bola) && qm.Ball != null, "talking to the kids starts Bola Hanyut with a ball");
                Assert(qm.Ball.GetComponent<Collider>() == null, "drifting ball has no collider");
                Assert(RiverMath.IsInRiver(qm.Ball.transform.position), "ball starts inside the river channel");

                float z0 = qm.Ball.transform.position.z;
                qm.Tick(1f);
                AssertApprox(z0 + KaliQuestManager.BallSpeed, qm.Ball.transform.position.z, 0.01f, "ball drifts +Z at 1.2 m/s");
                Assert(RiverMath.IsInRiver(qm.Ball.transform.position), "ball stays inside the river channel");

                rig.Player.position = qm.Ball.transform.position + new Vector3(2f, 0f, 0f);
                qm.Tick(0.01f);
                Assert(qm.IsDone(KaliQuestCatalog.Bola) && qm.Ball == null, "player within 3 m catches the ball");
                Assert(gm.IsToolOwned(12) && gm.communityTrust == 50, "Bola Hanyut grants tool #12 and +10 trust");
            }

            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                QaQuestRig rig = QaBuildQuestRig(ctx);
                KaliQuestManager qm = rig.Quests;
                qm.player = rig.Player;

                QaTalk(rig, "npc_kids_west_jetty3");
                qm.Tick(70f); // 84 m at 1.2 m/s: past the Pintu Air barrier
                Assert(!qm.IsActive(KaliQuestCatalog.Bola) && qm.Ball == null && !qm.IsDone(KaliQuestCatalog.Bola),
                    "ball reaching the barrier fails Bola Hanyut and removes the ball");
                QaTalk(rig, "npc_kids_west_jetty3");
                Assert(qm.IsActive(KaliQuestCatalog.Bola), "a missed Bola Hanyut is retried from the kids");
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
                Assert(!qm.KeepVisible("npc_kids_east_shallow"), "storm kids stay hidden when no Evakuasi is active");

                QaTalk(rig, "npc_washer_west_mid");
                Assert(qm.KeepVisible("npc_washer_west_mid"), "washer stays visible while Jarum is active");
                Assert(!qm.KeepVisible("npc_fisher_jetty2"), "fisher is not kept visible while another normal quest is active");

                gm.SetWeather(true);
                qm.OnWeather(true);
                Assert(qm.KeepVisible("npc_kids_east_shallow"), "storm kids stay visible while Evakuasi is active");
                qm.Tick(0f);
                Transform kid = QaNpc(rig, "npc_kids_east_shallow");
                if (qm.Marker == null) Debug.LogWarning("[KALI QA] QuestMarker prefab missing; marker-over-kid check skipped.");
                else Assert(qm.Marker.activeSelf && Vector3.Distance(qm.Marker.transform.position, kid.position + Vector3.up * KaliQuestManager.MarkerHeight) < 0.01f,
                    "the ! marker sits over the first Evakuasi kid");
            }
        }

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
                    qm.OnGrabbed(WasteClass.Medical, 3, QaNpc(rig, "npc_washer_west_mid").position);
                    gm.medicalCargo = 3;
                    gm.cargoCount = 3;
                    gm.DumpCargoOnHighGround();
                    Assert(qm.IsActive(KaliQuestCatalog.Jarum) && qm.ProgressText(KaliQuestCatalog.Jarum) == "0/3 medis diambil",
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
                qm.OnGrabbed(WasteClass.Medical, 3, QaNpc(rig, "npc_washer_west_mid").position);
                QaDeliver(gm, qm, DiscardStationType.BankSampah, 1);
                Assert(qm.IsActive(KaliQuestCatalog.Jarum) && qm.ProgressText(KaliQuestCatalog.Jarum) == "0/3 medis diambil",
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
