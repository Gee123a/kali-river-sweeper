#if UNITY_EDITOR
using System.IO;
using UnityEngine;
using KaliRiverSweeper.Core;

namespace KaliRiverSweeper.Editor
{
    public static partial class KaliCoreQaTests
    {
        private static void VerifySave()
        {
            string path = Path.Combine(Application.temporaryCachePath, "kali_qa_save.json");
            KaliSave.PathOverride = path;
            try
            {
                KaliSave.Delete();
                Assert(KaliSave.Read() == null, "Save: nothing to continue at first");

                using (QaContext ctx = new QaContext())
                {
                    RiverGameManager gm = ctx.Manager;
                    gm.ResetRiver();
                    gm.rupiah = 12345;
                    gm.plastik = 7;
                    gm.hotbar[1] = 3;
                    gm.activeSlot = 1;
                    gm.sackOwned = true;
                    gm.stormsSurvived = 2;
                    gm.monsoonCountdownRemaining = 99f;
                    KaliSaveData data = gm.CaptureSave();
                    int river = gm.TotalTrashInRiver;
                    Assert(KaliSave.Write(data), "Save: written");

                    gm.RestartRun();
                    Assert(gm.rupiah == 0, "Save: restart clears the run");
                    gm.ApplySave(KaliSave.Read());
                    Assert(gm.rupiah == 12345 && gm.plastik == 7, "Save: money and materials come back");
                    Assert(gm.hotbar[1] == 3 && gm.activeSlot == 1 && gm.sackOwned, "Save: tools and unlocks come back");
                    Assert(gm.stormsSurvived == 2 && Mathf.Approximately(gm.monsoonCountdownRemaining, 99f), "Save: storm clock comes back");
                    Assert(gm.TotalTrashInRiver == river, "Save: river bundle count comes back");

                    gm.rupiah = 500;
                    Assert(KaliSave.Write(gm.CaptureSave()), "Save: overwritten");
                    File.WriteAllText(path, "{ broken");
                    KaliSaveData backup = KaliSave.Read();
                    Assert(backup != null && backup.rupiah == 12345, "Save: a damaged file falls back to the backup");

                    // Version 2 (Wesley 6 Dec): clock, player pose, ride and excavator pose survive the file.
                    KaliSaveData posed = gm.CaptureSave();
                    posed.clockHour = 6.5f;
                    posed.hasPose = true;
                    posed.playerPos = new Vector3(-9f, 1.5f, 12f);
                    posed.playerYaw = 135f;
                    posed.playerPitch = -20f;
                    posed.inBoat = true;
                    posed.hasExcavatorPose = true;
                    posed.excavatorPos = new Vector3(20f, 1.4f, -30f);
                    posed.excavatorRot = Quaternion.Euler(0f, 90f, 0f);
                    Assert(KaliSave.Write(posed), "Save: pose written");
                    KaliSaveData back = KaliSave.Read();
                    Assert(back != null && back.version == KaliSave.Version && KaliSave.Version >= 2, "Save: version 2 file loads");
                    Assert(back != null && Mathf.Approximately(back.clockHour, 6.5f), "Save: clock hour comes back");
                    Assert(back != null && back.hasPose && back.playerPos == posed.playerPos
                        && Mathf.Approximately(back.playerYaw, 135f) && Mathf.Approximately(back.playerPitch, -20f) && back.inBoat,
                        "Save: player position, view and boat come back");
                    Assert(back != null && back.hasExcavatorPose && back.excavatorPos == posed.excavatorPos
                        && Quaternion.Angle(back.excavatorRot, posed.excavatorRot) < 0.1f, "Save: excavator pose comes back");

                    File.WriteAllText(path, "{\"version\":1,\"mountainHp\":5}");
                    File.Delete(path + ".bak");
                    Assert(KaliSave.Read() == null, "Save: a version 1 save (older format) is not loaded");

                    File.WriteAllText(path, "{\"version\":999}");
                    File.Delete(path + ".bak");
                    Assert(KaliSave.Read() == null, "Save: an unknown version is not loaded");

                    // Older save compatibility: 6-element questsDone and "evakuasi"/unknown quest IDs load cleanly without throwing.
                    GameObject qmGo = ctx.Track(new GameObject("QA_SaveQuestManager"));
                    KaliQuestManager qm = qmGo.AddComponent<KaliQuestManager>();
                    InvokeNonPublic(qm, "Awake");

                    KaliSaveData legacyBoolSave = gm.CaptureSave();
                    legacyBoolSave.questsDone = new[] { true, false, false, false, false, true };
                    legacyBoolSave.doneQuestIds = null;
                    KaliSave.Write(legacyBoolSave);
                    gm.ApplySave(KaliSave.Read());
                    Assert(qm.IsDone(KaliQuestCatalog.Belajar) && qm.CaptureDone().Length == KaliQuestCatalog.All.Length,
                        "Save: legacy 6-bool questsDone restores Belajar and trims removed index cleanly");

                    KaliSaveData legacyIdSave = gm.CaptureSave();
                    legacyIdSave.doneQuestIds = new[] { "evakuasi", "unknown_removed_quest", "jarum_tangga_cuci" };
                    KaliSave.Write(legacyIdSave);
                    gm.ApplySave(KaliSave.Read());
                    Assert(qm.IsDone(KaliQuestCatalog.Jarum) && !qm.IsDone(KaliQuestCatalog.Belajar)
                        && qm.CaptureDoneIds().Length == 1 && qm.CaptureDoneIds()[0] == "jarum_tangga_cuci",
                        "Save: unknown and removed quest ids (evakuasi) are ignored while valid quests restore");
                }
            }
            finally
            {
                KaliSave.Delete();
                KaliSave.PathOverride = null;
            }
        }
    }
}
#endif
