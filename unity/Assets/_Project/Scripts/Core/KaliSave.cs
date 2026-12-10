using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace KaliRiverSweeper.Core
{
    /// <summary>One run, as written to disk. Settings and achievements stay in PlayerPrefs.</summary>
    [Serializable]
    public sealed class KaliSaveData
    {
        public int version;
        public string savedAt;
        // money, materials, stats
        public int rupiah, cumulativeEarnings, plastik, apd, logam;
        public int totalScooped, recycledKg, flushedKg, medicalWasteSecured, biohazardWasteSecured;
        public int infectionIncidents, wrongDiscardCount, totalFinesPaid, unpaidFineDebt, pengepulHazardDumped;
        public int communityTrust;
        public bool trustAudit;
        public float playerHealth, swimStamina, biohazardExposureTimer, extraJossSeconds;
        // tools, unlocks, crew, cargo (5 holders x 3 waste classes)
        public int[] hotbar;
        public int activeSlot;
        public bool galah, sack, gerobak, sampan, boom, excavator, bins, truk;
        public int crewLevel;
        public float crewUpkeepTimer;
        public bool crewUpkeepUnpaid;
        public int[] storage;
        // river and weather
        public int mountainHp, stockNormal, stockMedical, stockBiohazard, riverNormal, riverMedical, riverBiohazard;
        public float rainRiseY, monsoonCountdown, boomTimer;
        public bool storm, stormWarned;
        public int stormsSurvived;
        // objectives, quests, drop boxes
        public bool objPickup, objDeposit, objHazard, objTool;
        public float objHazardTimer;
        public bool[] questsDone;
        public string[] doneQuestIds;
        public int[] boxPending;
        public float[] boxTimeLeft;
        // clock and positions (version 2, Wesley 6 Dec)
        public float clockHour;
        public bool hasPose;
        public Vector3 playerPos;
        public float playerYaw, playerPitch;
        public bool inBoat, aboardExcavator;
        public bool hasExcavatorPose;
        public Vector3 excavatorPos;
        public Quaternion excavatorRot;
        // Truk Sampah (9 Dec)
        public bool aboardTruk, hasTrukPose;
        public Vector3 trukPos;
        public Quaternion trukRot;
    }

    /// <summary>
    /// One autosave slot as JSON in persistentDataPath. Written to a temp file and swapped in, so a crash mid-write
    /// keeps the old save; the one before it stays as .bak and is used if the main file does not load.
    /// </summary>
    public static class KaliSave
    {
        public const int Version = 2; // raise it, and migrate in Read, when a field changes meaning

        public static string PathOverride; // tests only

        public static string FilePath => PathOverride ?? Path.Combine(Application.persistentDataPath, "kali_save.json");

        public static bool Write(KaliSaveData data)
        {
            data.version = Version;
            data.savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            try
            {
                string path = FilePath, temp = path + ".tmp";
                byte[] bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(data));
                using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }
                if (File.Exists(path)) File.Replace(temp, path, path + ".bak");
                else File.Move(temp, path);
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("[KALI] Save failed: " + e.Message);
                return false;
            }
        }

        /// <summary>The newest readable save, or null.</summary>
        public static KaliSaveData Read() => ReadFile(FilePath) ?? ReadFile(FilePath + ".bak");

        public static void Delete()
        {
            foreach (string suffix in new[] { "", ".bak", ".tmp" })
            {
                try { File.Delete(FilePath + suffix); } // no error when it does not exist
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    Debug.LogWarning("[KALI] Could not delete the save: " + e.Message);
                }
            }
        }

        private static KaliSaveData ReadFile(string path)
        {
            if (!File.Exists(path)) return null;
            try
            {
                KaliSaveData data = JsonUtility.FromJson<KaliSaveData>(File.ReadAllText(path));
                bool usable = data != null && data.version == Version && data.mountainHp > 0
                    && data.hotbar != null && data.hotbar.Length == RiverGameManager.HotbarSize
                    && data.storage != null && (data.storage.Length == 15 || data.storage.Length == 18); // 18 since the Truk Sampah hold (9 Dec)
                return usable ? data : null;
            }
            catch (Exception e) when (e is ArgumentException || e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("[KALI] Unreadable save " + path + ": " + e.Message);
                return null;
            }
        }
    }
}
