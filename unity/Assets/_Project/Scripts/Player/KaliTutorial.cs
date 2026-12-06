using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KaliRiverSweeper.Player
{
    /// <summary>
    /// Five-step opening tutorial. KaliHud feeds it what the player did and ticks it while playing; it never changes
    /// the game. Dismissed for good once it finishes or is skipped (PlayerPrefs "kali_tutorial_done" = 1).
    /// </summary>
    public sealed class KaliTutorial
    {
        public const string PrefKey = "kali_tutorial_done";
        public const int StepCount = 5;
        public const float WalkMetres = 3f;
        public const float FinishedSeconds = 3f;

        public enum Milestone { Walked, Sprinted, Grabbed, Deposited, Shop }

        private static readonly string[] Lines =
        {
            "Jalan pakai W A S D",
            "Lari: tahan Shift sambil jalan",
            "Arahkan ke sampah di sungai, tahan klik kiri",
            "Antar ke stasiun yang cocok, tekan E",
            "Beli alat lebih kuat di Kopdes (tekan E)",
        };
        private static readonly Milestone[] Needs = { Milestone.Walked, Milestone.Sprinted, Milestone.Grabbed, Milestone.Deposited, Milestone.Shop };

        private int step;
        private float walked, finishedLeft;
        private bool dismissed;

        public KaliTutorial() => Reset();

        public int Step => step;
        public bool Finished => step >= StepCount;
        public bool Visible => !dismissed;
        public string Counter => $"Tutorial {Mathf.Min(step + 1, StepCount)}/{StepCount}";
        public string Line => Finished ? "Selesai!" : Lines[step];

        // A new run starts the tutorial over, unless it was already finished or skipped.
        public void Reset()
        {
            step = 0;
            walked = 0f;
            finishedLeft = 0f;
            dismissed = PlayerPrefs.GetInt(PrefKey, 0) == 1;
        }

        public static void ShowAgain()
        {
            PlayerPrefs.DeleteKey(PrefKey);
            PlayerPrefs.Save();
            KaliHud.Instance?.RestartTutorial();
        }

        public void Notify(Milestone milestone)
        {
            if (!Visible || Finished || milestone != Needs[step]) return;
            walked = 0f;
            step++;
            if (!Finished) return;
            finishedLeft = FinishedSeconds;
            Save();
        }

        // Walking counts in step 1; step 2 counts only while Shift is held. Teleports and respawns are filtered by the caller.
        public void Tick(float metres, bool shiftHeld, float dt)
        {
            if (!Visible) return;
            if (Finished)
            {
                finishedLeft -= dt;
                if (finishedLeft <= 0f) dismissed = true;
                return;
            }
            if (metres > 0f && (step == 0 || (step == 1 && shiftHeld))) walked += metres;
            if (step < 2 && walked >= WalkMetres) Notify(Needs[step]);
        }

        public void Skip()
        {
            if (dismissed) return;
            dismissed = true;
            Save();
        }

        // Shift and Backspace on either input system, the same way KaliPlayerController reads them.
        public static bool ShiftHeld()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed)) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) return true;
#endif
            return false;
        }

        public static bool SkipPressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.backspaceKey.wasPressedThisFrame) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.Backspace)) return true;
#endif
            return false;
        }

        private static void Save()
        {
            PlayerPrefs.SetInt(PrefKey, 1);
            PlayerPrefs.Save();
        }
    }
}
