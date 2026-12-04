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

                    File.WriteAllText(path, "{\"version\":999}");
                    File.Delete(path + ".bak");
                    Assert(KaliSave.Read() == null, "Save: an unknown version is not loaded");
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
