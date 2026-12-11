#if UNITY_EDITOR
using KaliRiverSweeper.Core;
using UnityEngine;

namespace KaliRiverSweeper.Editor
{
    public static partial class KaliCoreQaTests
    {
        private static void VerifySettingsAndAchievements()
        {
            // The player's own saved values go back exactly as they were, even when an assert fails.
            string[] keys = { "kali_sensitivity", "kali_volume", "kali_music", "kali_fov" };
            bool[] hadKey = new bool[keys.Length];
            float[] saved = new float[keys.Length];
            for (int i = 0; i < keys.Length; i++)
            {
                hadKey[i] = PlayerPrefs.HasKey(keys[i]);
                saved[i] = PlayerPrefs.GetFloat(keys[i], 0f);
            }

            try
            {
                KaliSettings.MouseSensitivity = 99f;
                AssertApprox(KaliSettings.MaxSensitivity, KaliSettings.MouseSensitivity, 0.001f, "sensitivity clamps to max");
                KaliSettings.MouseSensitivity = -5f;
                AssertApprox(KaliSettings.MinSensitivity, KaliSettings.MouseSensitivity, 0.001f, "sensitivity clamps to min");
                KaliSettings.FieldOfView = 500f;
                AssertApprox(KaliSettings.MaxFov, KaliSettings.FieldOfView, 0.001f, "fov clamps to max");
                KaliSettings.FieldOfView = 1f;
                AssertApprox(KaliSettings.MinFov, KaliSettings.FieldOfView, 0.001f, "fov clamps to min");
                KaliSettings.MasterVolume = 2f;
                AssertApprox(1f, KaliSettings.MasterVolume, 0.001f, "master volume clamps to 1");
                KaliSettings.MasterVolume = -1f;
                AssertApprox(0f, KaliSettings.MasterVolume, 0.001f, "master volume clamps to 0");
                KaliSettings.MusicVolume = 2f;
                AssertApprox(1f, KaliSettings.MusicVolume, 0.001f, "music volume clamps to 1");
                KaliSettings.MusicVolume = -1f;
                AssertApprox(0f, KaliSettings.MusicVolume, 0.001f, "music volume clamps to 0");
            }
            finally
            {
                for (int i = 0; i < keys.Length; i++)
                {
                    if (hadKey[i]) PlayerPrefs.SetFloat(keys[i], saved[i]);
                    else PlayerPrefs.DeleteKey(keys[i]);
                }
                AudioListener.volume = KaliSettings.MasterVolume;
            }

            Assert(KaliAchievements.All.Length == 9, "nine achievements are defined");
            const string probe = "first_scoop";
            string achKey = "kali_ach_" + probe;
            bool achHad = PlayerPrefs.HasKey(achKey);
            int achSaved = PlayerPrefs.GetInt(achKey, 0);
            try
            {
                PlayerPrefs.DeleteKey(achKey);
                Assert(!KaliAchievements.IsUnlocked(probe), "achievement starts locked");
                int before = KaliAchievements.UnlockedCount;
                Assert(KaliAchievements.Unlock(probe), "first unlock reports a new unlock");
                Assert(!KaliAchievements.Unlock(probe), "second unlock is a no-op");
                Assert(KaliAchievements.IsUnlocked(probe), "achievement stays unlocked");
                Assert(KaliAchievements.UnlockedCount == before + 1, "unlock count rises by exactly one");
            }
            finally
            {
                if (achHad) PlayerPrefs.SetInt(achKey, achSaved);
                else PlayerPrefs.DeleteKey(achKey);
            }

            int prevVSync = QualitySettings.vSyncCount;
            int prevTargetFps = Application.targetFrameRate;
            try
            {
                Assert(KaliSettings.TargetFrameRate == 60, $"TargetFrameRate must be 60 (got {KaliSettings.TargetFrameRate})");
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
                KaliSettings.ApplyFrameRateCap();
                Assert(QualitySettings.vSyncCount == 1, $"ApplyFrameRateCap sets vSyncCount to 1 (got {QualitySettings.vSyncCount})");
                Assert(Application.targetFrameRate == 60, $"ApplyFrameRateCap sets targetFrameRate to 60 (got {Application.targetFrameRate})");
            }
            finally
            {
                QualitySettings.vSyncCount = prevVSync;
                Application.targetFrameRate = prevTargetFps;
            }
        }
    }
}
#endif
