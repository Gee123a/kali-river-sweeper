using UnityEngine;

namespace KaliRiverSweeper.Core
{
    /// <summary>Player options from the pause menu, saved in PlayerPrefs.</summary>
    public static class KaliSettings
    {
        public const float MinSensitivity = 0.4f;
        public const float MaxSensitivity = 6f;
        public const float DefaultSensitivity = 2.2f;

        public static float MouseSensitivity
        {
            get => PlayerPrefs.GetFloat("kali_sensitivity", DefaultSensitivity);
            set
            {
                PlayerPrefs.SetFloat("kali_sensitivity", Mathf.Clamp(value, MinSensitivity, MaxSensitivity));
                PlayerPrefs.Save();
            }
        }

        public static float MasterVolume
        {
            get => PlayerPrefs.GetFloat("kali_volume", 1f);
            set
            {
                PlayerPrefs.SetFloat("kali_volume", Mathf.Clamp01(value));
                PlayerPrefs.Save();
                AudioListener.volume = MasterVolume;
            }
        }

        public static float MusicVolume
        {
            get => PlayerPrefs.GetFloat("kali_music", 1f);
            set
            {
                PlayerPrefs.SetFloat("kali_music", Mathf.Clamp01(value));
                PlayerPrefs.Save();
            }
        }

        public static bool ShowTrashLabels
        {
            get => PlayerPrefs.GetInt("kali_trash_labels", 1) != 0;
            set
            {
                PlayerPrefs.SetInt("kali_trash_labels", value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        public const int TargetFrameRate = 60;

        [RuntimeInitializeOnLoadMethod]
        private static void ApplyOnStart()
        {
            AudioListener.volume = MasterVolume;
            ApplyFrameRateCap();
        }

        public static void ApplyFrameRateCap()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = TargetFrameRate;
        }
    }
}
