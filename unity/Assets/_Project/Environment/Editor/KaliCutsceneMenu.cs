using KaliRiverSweeper.Player;
using UnityEditor;
using UnityEngine;

namespace KaliRiverSweeper.EnvEditor
{
    /// <summary>Wesley 6 Dec: replay the victory or opening cutscene in Play Mode without winning, ending the run or touching the save.</summary>
    public static class KaliCutsceneMenu
    {
        [MenuItem("KALI/Debug/Putar Cutscene Kemenangan")]
        private static void Play()
        {
            if (!KaliVictoryCutscene.PlayPreview())
                Debug.LogWarning("[KALI] Cutscene hanya bisa diputar saat Play Mode (dan belum sedang diputar).");
        }

        [MenuItem("KALI/Debug/Putar Cutscene Kemenangan", true)]
        private static bool CanPlay() => Application.isPlaying && !KaliVictoryCutscene.IsPlaying;

        [MenuItem("KALI/Debug/Putar Cutscene Pembuka")]
        private static void PlayOpening()
        {
            if (!KaliVictoryCutscene.PlayOpening())
                Debug.LogWarning("[KALI] Cutscene hanya bisa diputar saat Play Mode (dan belum sedang diputar).");
        }

        [MenuItem("KALI/Debug/Putar Cutscene Pembuka", true)]
        private static bool CanPlayOpening() => CanPlay();
    }
}
