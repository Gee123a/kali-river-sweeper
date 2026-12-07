using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using KaliRiverSweeper.Audio;
using KaliRiverSweeper.Core;
using KaliRiverSweeper.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KaliRiverSweeper.Player
{
    // Title, pause and end-of-run menus plus the [H] controls sheet, on their own canvas above the map.
    public sealed partial class KaliHud
    {
        // Press tween: 1 to 0.97 on down and back on up/exit over PressSeconds, unscaled so it still runs at timeScale 0.
        private sealed class PressScale : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
        {
            private float menuFxTarget = 1f;

            private void Update()
            {
                float step = (1f - KaliUiAnim.PressScale) / KaliUiAnim.PressSeconds * Time.unscaledDeltaTime;
                float s = Mathf.MoveTowards(transform.localScale.x, menuFxTarget, step);
                transform.localScale = Vector3.one * s;
            }

            public void OnPointerDown(PointerEventData e) => menuFxTarget = KaliUiAnim.PressScale;
            public void OnPointerUp(PointerEventData e) => menuFxTarget = 1f;
            public void OnPointerExit(PointerEventData e) => menuFxTarget = 1f;
        }

        // Entrance for a sheet that just became active (SetActive true): 0.97 to 1 scale and 0 to 1 alpha over EntranceSeconds, unscaled.
        // ponytail: self-driven by its own OnEnable/Update, so RefreshMenus needs no hook.
        private sealed class MenuFxEntrance : MonoBehaviour
        {
            private CanvasGroup menuFxGroup;
            private float menuFxStartedAt;

            private void OnEnable()
            {
                menuFxStartedAt = Time.unscaledTime;
                menuFxApply(0f);
            }

            private void Update()
            {
                float e = Time.unscaledTime - menuFxStartedAt;
                if (e > KaliUiAnim.EntranceSeconds + 0.05f) return; // settled: stop writing (not enabled=false, so OnEnable still replays)
                menuFxApply(e);
            }

            private void menuFxApply(float elapsed)
            {
                if (menuFxGroup == null)
                {
                    menuFxGroup = KaliUiAnim.Group(this);
                }
                float t = Mathf.Clamp01(elapsed / KaliUiAnim.EntranceSeconds);
                transform.localScale = Vector3.one * KaliUiAnim.EntranceScaleAt(t);
                menuFxGroup.alpha = KaliUiAnim.EaseOutCubic(t);
            }
        }

        // Staggered reveal of the End card, replayed on every OnEnable. Unscaled seconds from OnEnable:
        // title 0.10 (fail: scale 1.35 to 1, shake from 0.32; victory: soft overshoot), divider 0.35, cause title 0.50 (rises 8 px),
        // cause body 0.65, buttons 0.90 and 0.98. Stops writing once the last button is in.
        // ponytail: one flat timeline applied per frame instead of a tween per element.
        private sealed class MenuFxEndReveal : MonoBehaviour
        {
            private const float MenuFxTotalSeconds = 1.18f;
            private Text menuFxTitle, menuFxCauseTitle, menuFxCauseBody;
            private Image menuFxBar;
            private Button menuFxRestart, menuFxMenu;
            private CanvasGroup menuFxTitleGroup, menuFxCauseTitleGroup, menuFxCauseBodyGroup, menuFxRestartGroup, menuFxMenuGroup;
            private Vector2 menuFxTitleBase, menuFxCauseTitleBase;
            private float menuFxStartedAt;
            private bool menuFxDecided, menuFxVictory, menuFxDone;

            // Binds the pieces once after layout. Pivot goes to the centre so scale grows from the middle; the anchored position is moved by half the size so nothing shifts on screen.
            // Assumes the piece is top-left anchored (Kalkir.TL), which is true for all four.
            public void menuFxBind(Text title, Image bar, Text causeTitle, Text causeBody, Button restart, Button menu)
            {
                menuFxTitle = title;
                menuFxBar = bar;
                menuFxCauseTitle = causeTitle;
                menuFxCauseBody = causeBody;
                menuFxRestart = restart;
                menuFxMenu = menu;
                menuFxTitleGroup = KaliUiAnim.Group(title);
                menuFxCauseTitleGroup = KaliUiAnim.Group(causeTitle);
                menuFxCauseBodyGroup = KaliUiAnim.Group(causeBody);
                menuFxRestartGroup = KaliUiAnim.Group(restart);
                menuFxMenuGroup = KaliUiAnim.Group(menu);
                menuFxCentre((RectTransform)title.transform);
                menuFxCentre((RectTransform)bar.transform);
                menuFxTitleBase = ((RectTransform)title.transform).anchoredPosition;
                menuFxCauseTitleBase = ((RectTransform)causeTitle.transform).anchoredPosition;
            }

            private static void menuFxCentre(RectTransform rt)
            {
                Vector2 size = rt.sizeDelta;
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition += new Vector2(size.x * 0.5f, -size.y * 0.5f);
            }

            private void OnEnable()
            {
                menuFxStartedAt = Time.unscaledTime;
                menuFxDecided = false;
                menuFxDone = false;
            }

            private void Update()
            {
                if (menuFxDone) return; // settled: stop writing (not enabled=false, so OnEnable still replays)
                if (!menuFxDecided)
                {
                    // Decided on the first frame, after RefreshEndedCard has set the ending.
                    RiverGameManager gm = RiverGameManager.Instance;
                    menuFxVictory = gm != null && gm.activeEnding == GameEnding.TrueSdgVictory;
                    menuFxDecided = true;
                }
                float e = Time.unscaledTime - menuFxStartedAt;
                menuFxApply(e);
                if (e >= MenuFxTotalSeconds) menuFxDone = true;
            }

            private static float menuFxProgress(float e, float start, float seconds) => Mathf.Clamp01((e - start) / seconds);

            private static void menuFxShow(CanvasGroup g, float alpha)
            {
                g.alpha = alpha;
                g.interactable = g.blocksRaycasts = alpha >= 0.5f; // nothing clickable while still mostly invisible
            }

            private void menuFxApply(float e)
            {
                RectTransform titleRt = (RectTransform)menuFxTitle.transform;
                float fade = menuFxProgress(e, 0.10f, 0.22f);
                menuFxTitleGroup.alpha = KaliUiAnim.EaseOutCubic(fade);
                if (menuFxVictory)
                {
                    // Soft rise with overshoot: 0.9 to 1.06 over the first 60%, then settle to 1.
                    float p = menuFxProgress(e, 0.10f, 0.35f);
                    float s = p < 0.6f
                        ? Mathf.LerpUnclamped(0.9f, 1.06f, KaliUiAnim.EaseOutCubic(p / 0.6f))
                        : Mathf.LerpUnclamped(1.06f, 1f, KaliUiAnim.EaseOutCubic((p - 0.6f) / 0.4f));
                    titleRt.localScale = Vector3.one * s;
                    titleRt.anchoredPosition = menuFxTitleBase;
                }
                else
                {
                    titleRt.localScale = Vector3.one * Mathf.LerpUnclamped(1.35f, 1f, KaliUiAnim.EaseOutCubic(fade));
                    titleRt.anchoredPosition = menuFxTitleBase + new Vector2(KaliUiAnim.ShakeX(e - 0.32f), 0f); // impact at 0.10 + 0.22
                }

                ((RectTransform)menuFxBar.transform).localScale = new Vector3(KaliUiAnim.EaseOutCubic(menuFxProgress(e, 0.35f, 0.3f)), 1f, 1f);

                float cause = menuFxProgress(e, 0.50f, 0.25f);
                menuFxCauseTitleGroup.alpha = KaliUiAnim.EaseOutCubic(cause);
                ((RectTransform)menuFxCauseTitle.transform).anchoredPosition = menuFxCauseTitleBase + new Vector2(0f, -8f * (1f - KaliUiAnim.EaseOutCubic(cause)));

                menuFxCauseBodyGroup.alpha = KaliUiAnim.EaseOutCubic(menuFxProgress(e, 0.65f, 0.3f));

                menuFxShow(menuFxRestartGroup, KaliUiAnim.EaseOutCubic(menuFxProgress(e, 0.90f, 0.2f)));
                menuFxShow(menuFxMenuGroup, KaliUiAnim.EaseOutCubic(menuFxProgress(e, 0.98f, 0.2f)));
            }
        }

        private Canvas menuCanvas;
        private Image menuDim;
        private RectTransform title, pause, ended, help;
        private Button endRestart, menuFxEndMenu;
        private Image menuFxEndBar;
        private Text endTitle, endCauseTitle, endCauseBody;
        private static readonly Color GameOverRed = new Color32(0xB9, 0x1C, 0x1C, 255);
        private bool helpOpen, wasPaused;
        private CanvasGroup report;
        private bool otherStartMenu, otherPauseMenu;
        private float nextMenuScan;
        private Text sensValue, sfxValue, musicValue, achievementsLabel, achievementBody;
        private RectTransform achievements, settings;
        private bool achievementsOpen, settingsOpen;
        private const float ConfirmSeconds = 3f, TitleWidth = 560f, TitleHeight = 480f, TitleHeightWithSave = 552f;
        private const string ConfirmLabel = "Yakin? Simpanan terhapus";
        private Text restartLabel, savedLabel, startLabel, newGameLabel, titleSaveLabel, stuckLabel;
        private Button newGameButton, stuckButton;
        private float restartArmedUntil, newGameArmedUntil;
        private bool hasSave, wasTitle;
        // Wesley 7 Dec: the pause sheet works like the title menu: [↑/↓] (or W/S) picks a button, Enter presses it.
        private readonly System.Collections.Generic.List<Button> pauseButtons = new System.Collections.Generic.List<Button>();
        private int pauseIndex;

        // Restarting and starting over both delete the save, so they take a second press.
        private static bool ConfirmedPress(ref float armedUntil)
        {
            if (Time.unscaledTime >= armedUntil)
            {
                armedUntil = Time.unscaledTime + ConfirmSeconds;
                return false;
            }
            armedUntil = 0f;
            return true;
        }

        // Wesley 7 Dec: both ask with the centred Tidak / Ya paper (KaliConfirmDialog) instead of a second press.
        private static void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false; // Application.Quit is ignored in the Editor
#else
            Application.Quit();
#endif
        }

        private void ConfirmRestart()
        {
            KaliConfirmDialog.Show("Ulang dari awal?", "Kemajuan permainan ini akan hilang.", () => RiverGameManager.Instance?.RestartRun());
        }

        private void ConfirmNewGame()
        {
            KaliConfirmDialog.Show("Mulai permainan baru?", "Simpanan yang sekarang akan terhapus.", StartNewGame);
        }

        private void StartNewGame()
        {
            RiverGameManager gm = RiverGameManager.Instance;
            if (gm == null) return;
            KaliSave.Delete();
            hasSave = false;
            KaliNpcDialogue.Restart(); // a new game starts every conversation over, like RestartRun
            gm.StartRun(); // nothing to load, and the run behind the title is already reset
        }

        private void OnStuckClicked()
        {
            if (player != null && player.TryUnstuck()) RiverGameManager.Instance?.TogglePause();
        }

        // Read each time the title comes up: playing and returning here writes a new save.
        private void RefreshTitleSave()
        {
            KaliSaveData save = KaliSave.Read();
            hasSave = save != null;
            newGameArmedUntil = 0f;
            startLabel.text = hasSave ? "Lanjutkan" : "Mulai";
            titleSaveLabel.text = hasSave ? "Tersimpan " + save.savedAt : string.Empty;
            newGameButton.gameObject.SetActive(hasSave);
            title.sizeDelta = new Vector2(TitleWidth, hasSave ? TitleHeightWithSave : TitleHeight);
        }

        private void Update()
        {
            RiverGameManager gm = RiverGameManager.Instance;
            if (KaliConfirmDialog.IsBusy) return; // the dialog has the keys
            bool toggleHelp = false, start = false, newGame = false, restartEnd = false, up = false, down = false;
#if ENABLE_INPUT_SYSTEM
            Keyboard k = Keyboard.current;
            if (k != null)
            {
                toggleHelp = k.hKey.wasPressedThisFrame || k.f1Key.wasPressedThisFrame;
                start = k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame;
                newGame = k.nKey.wasPressedThisFrame;
                restartEnd = k.rKey.wasPressedThisFrame;
                up = k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame;
                down = k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame;
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            toggleHelp = Input.GetKeyDown(KeyCode.H) || Input.GetKeyDown(KeyCode.F1);
            start = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
            newGame = Input.GetKeyDown(KeyCode.N);
            restartEnd = Input.GetKeyDown(KeyCode.R);
            up = Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W);
            down = Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S);
#endif
            bool pauseNav = gm != null && gm.State == KaliGameState.Paused && !otherPauseMenu && !helpOpen && !settingsOpen && !achievementsOpen;
            if (pauseNav && pauseButtons.Count > 0)
            {
                if (up || down) MovePauseSelection(up ? -1 : 1);
                else if (start && pauseButtons[pauseIndex].interactable) pauseButtons[pauseIndex].onClick.Invoke();
                if (up || down || start) return;
            }
            if (toggleHelp) ToggleHelp();
            bool onTitle = gm != null && gm.State == KaliGameState.Title && !otherStartMenu;
            if (start && onTitle) gm.StartRun();
            else if (newGame && onTitle && hasSave && !helpOpen) ConfirmNewGame();
            else if (restartEnd && gm != null && gm.State == KaliGameState.Ended) gm.RestartRun();
        }

        private void BuildMenus()
        {
            Canvas menus = menuCanvas = Kalkir.NewCanvas("Canvas_KaliMenus", transform, 15); // above the map
            menus.gameObject.AddComponent<GraphicRaycaster>();
            Transform root = menus.transform;
            menuDim = Kalkir.Box("Dim", root, new Color(0.07f, 0.08f, 0.07f, 0.66f));
            menuDim.raycastTarget = true;
            Kalkir.Stretch(menuDim);

            title = Menu(root, "Title", TitleWidth, TitleHeight);
            Head(title, 120, Kalkir.Ink, 0f, 26f, 560f, TextAnchor.UpperCenter).text = "KALI";
            Mono(title, 20, Kalkir.Dim, 0f, 170f, 560f, TextAnchor.UpperCenter).text = "PENYAPU SUNGAI";
            titleSaveLabel = Mono(title, 16, Kalkir.Dim, 0f, 202f, TitleWidth, TextAnchor.UpperCenter);
            startLabel = MenuButton(title, "Mulai", 232f, () => RiverGameManager.Instance?.StartRun()).GetComponentInChildren<Text>();
            MenuButton(title, "Panduan  [H]", 304f, ToggleHelp);
            MenuButton(title, "Keluar", 376f, QuitGame);
            newGameButton = MenuButton(title, "Permainan baru", 448f, ConfirmNewGame);
            newGameLabel = newGameButton.GetComponentInChildren<Text>();
            newGameButton.gameObject.SetActive(false);

            pause = Menu(root, "Pause", 460f, 592f);
            Head(pause, 56, Kalkir.Ink, 0f, 26f, 460f, TextAnchor.UpperCenter).text = "Jeda";
            pauseButtons.Clear();
            pauseButtons.Add(MenuButton(pause, "Lanjut", 108f, () => RiverGameManager.Instance?.TogglePause()));
            stuckButton = MenuButton(pause, "Saya terjebak", 174f, OnStuckClicked);
            pauseButtons.Add(stuckButton);
            stuckLabel = stuckButton.GetComponentInChildren<Text>();
            Button restartButton = MenuButton(pause, "Ulang dari awal", 240f, ConfirmRestart);
            pauseButtons.Add(restartButton);
            restartLabel = restartButton.GetComponentInChildren<Text>();
            pauseButtons.Add(MenuButton(pause, "Panduan", 306f, ToggleHelp));
            pauseButtons.Add(MenuButton(pause, "Pengaturan", 372f, OpenSettings));
            Button achievementsButton = MenuButton(pause, "Pencapaian", 438f, OpenAchievements);
            pauseButtons.Add(achievementsButton);
            achievementsLabel = achievementsButton.GetComponentInChildren<Text>();
            pauseButtons.Add(MenuButton(pause, "Menu utama", 504f, () => RiverGameManager.Instance?.ReturnToTitle()));

            settings = Menu(root, "Settings", 520f, 470f);
            Head(settings, 44, Kalkir.Ink, 0f, 24f, 520f, TextAnchor.UpperCenter).text = "Pengaturan";
            Bar(settings, 32f, 84f, 456f, 1f, Kalkir.Ink);
            sensValue = SettingRow(settings, 108f, "Sensitivitas mouse", () => StepSensitivity(-0.2f), () => StepSensitivity(0.2f));
            sfxValue = SettingRow(settings, 170f, "Volume suara", () => StepSfx(-0.1f), () => StepSfx(0.1f));
            musicValue = SettingRow(settings, 232f, "Volume musik", () => StepMusic(-0.1f), () => StepMusic(0.1f));
            MenuButton(settings, "Tampilkan Tutorial Lagi", 298f, () =>
            {
                KaliTutorial.ShowAgain();
                settingsOpen = false;
                RiverGameManager.Instance?.NotifyInfo("Tutorial akan ditampilkan ulang.");
            }, 32f, 456f);
            MenuButton(settings, "Kembali", 376f, () => settingsOpen = false);

            achievements = Kalkir.At(Kalkir.Sheet("Achievements", root, 0.98f), 0.5f, 0.5f, 0f, 0f, 620f, 660f);
            Kalkir.AddPlanks(achievements, 4, 18f, 12f);
            Kalkir.Nail(achievements, 0f, 1f, 14f, -14f, 18f);
            Kalkir.Nail(achievements, 1f, 1f, -14f, -14f, 18f);
            Head(achievements, 40, Kalkir.Ink, 32f, 22f, 556f).text = "Pencapaian";
            Bar(achievements, 32f, 82f, 556f, 1f, Kalkir.Ink);
            achievementBody = Kalkir.TL(Kalkir.Text("Body", achievements, monoFont, 15, Kalkir.Ink, TextAnchor.UpperLeft, true), 32f, 100f, 556f, 440f);
            achievementBody.lineSpacing = 1.15f;
            MenuButton(achievements, "Kembali", 556f, () => achievementsOpen = false);

            ended = Menu(root, "Ended", 560f, 396f);
            endTitle = Head(ended, 76, GameOverRed, 0f, 26f, 560f, TextAnchor.UpperCenter);
            endTitle.text = "GAME OVER";
            menuFxEndBar = Bar(ended, 40f, 118f, 480f, 1.5f, Kalkir.Ink);
            endCauseTitle = Head(ended, 32, Kalkir.Ink, 40f, 134f, 480f, TextAnchor.UpperCenter);
            endCauseBody = Kalkir.TL(Kalkir.Text("CauseBody", ended, monoFont, 18, Kalkir.Dim, TextAnchor.UpperCenter, true), 44f, 180f, 472f, 64f);
            endCauseBody.lineSpacing = 1.2f;
            endRestart = MenuButton(ended, "Main lagi", 254f, () => RiverGameManager.Instance?.RestartRun(), -1f, 340f);
            menuFxEndMenu = MenuButton(ended, "Menu utama", 318f, () => RiverGameManager.Instance?.ReturnToTitle(), -1f, 340f);
            ended.gameObject.AddComponent<MenuFxEndReveal>().menuFxBind(endTitle, menuFxEndBar, endCauseTitle, endCauseBody, endRestart, menuFxEndMenu);

            savedLabel = Mono(root, 16, Kalkir.Cream, 0f, 0f, 220f, TextAnchor.LowerRight);
            savedLabel.text = "Tersimpan otomatis";
            Kalkir.At(savedLabel.rectTransform, 1f, 0f, -16f, 12f, 220f, 22f);

            help = Kalkir.At(Kalkir.Sheet("Help", root, 0.98f), 0.5f, 0.5f, 0f, 0f, 980f, 700f);
            Kalkir.AddPlanks(help, 4, 18f, 12f);
            Kalkir.Nail(help, 0f, 1f, 14f, -14f, 18f);
            Kalkir.Nail(help, 1f, 1f, -14f, -14f, 18f);
            Head(help, 40, Kalkir.Ink, 32f, 22f, 600f).text = "Panduan";
            Mono(help, 14, Kalkir.Dim, 648f, 40f, 300f, TextAnchor.UpperRight).text = "[H] tutup";
            Bar(help, 32f, 82f, 916f, 1f, Kalkir.Ink);
            HelpColumn(help, 32f, "GERAK DAN ALAT",
                "WASD  jalan / kemudi ekskavator\nShift  lari\nSpace  lompat (berturut = bunny hop)\nKlik kanan  kunci kamera\nKlik / tahan kiri  pakai alat\n1-3 / roda / [ ]  ganti alat\n" +
                "E  setor, bicara, naik perahu/ekskavator\nTahan E  jual semua di Pengepul\nTahan Q  buang muatan\nTahan Shift+X  buka pintu air\n\nM  peta besar    N  zoom peta\nEsc  jeda");
            HelpColumn(help, 506f, "MEMILAH SAMPAH",
                "Normal  →  Bank Sampah (B)\nMedis   →  Pos Medis (M)\nBio     →  Karantina (K)\n\nSerok  Normal, juga yang tersangkut\nCapit  satu-satunya untuk medis\n" +
                "Ganco  satu-satunya untuk drum\n\nKotak titip: bayar 70% saat diangkut,\ntanpa kepercayaan warga dan obat.\nGudang Pengepul beli semua, murah.\n\n" +
                "Setor sampah benar: dapat bahan 1 per ikat\n(Plastik, APD, Logam). Pengepul tidak\nmemberi bahan.\nHanya alat terkuat di Kopdes butuh bahan\nselain Rupiah.\nPlastik: setor di Bank Sampah.\nLogam: drum B3 bersih di Karantina.\nAPD: jatah dari Pos Medis, dipakai\nuntuk Regu Warga Lv 2 dan 3.");

            foreach (RectTransform sheet in new[] { title, pause, settings, achievements, ended, help }) sheet.gameObject.AddComponent<MenuFxEntrance>();
        }

        private RectTransform Menu(Transform root, string name, float w, float h)
        {
            RectTransform sheet = Kalkir.At(Kalkir.Sheet(name, root, 0.98f), 0.5f, 0.5f, 0f, 0f, w, h);
            Kalkir.AddPlanks(sheet, 4, 18f, 12f);
            Kalkir.Nail(sheet, 0f, 1f, 14f, -14f, 18f);
            Kalkir.Nail(sheet, 1f, 1f, -14f, -14f, 18f);
            return sheet;
        }

        private void HelpColumn(Transform parent, float x, string heading, string body)
        {
            Head(parent, 24, Kalkir.Ink, x, 100f, 440f).text = heading;
            Text text = Kalkir.TL(Kalkir.Text("Body", parent, monoFont, 17, Kalkir.Ink), x, 144f, 442f, 520f);
            text.lineSpacing = 1.15f;
            text.text = body;
        }

        private void ToggleHelp()
        {
            helpOpen = !helpOpen;
            KaliCues.Play(helpOpen ? KaliCue.PaperOpen : KaliCue.PaperClose);
        }

        // "[-] label value [+]" row on the settings sheet; returns the value text for RefreshSettingLabels.
        private Text SettingRow(RectTransform parent, float y, string label, Action minus, Action plus)
        {
            Mono(parent, 18, Kalkir.Ink, 32f, y + 14f, 240f).text = label;
            MenuButton(parent, "-", y, minus, 290f, 56f);
            Text value = Mono(parent, 22, Kalkir.Ink, 352f, y + 12f, 72f, TextAnchor.UpperCenter);
            MenuButton(parent, "+", y, plus, 432f, 56f);
            return value;
        }

        private static float Step(float value, float step) => Mathf.Round((value + step) * 10f) / 10f;

        private void StepSensitivity(float step)
        {
            KaliSettings.MouseSensitivity = Step(KaliSettings.MouseSensitivity, step);
            RefreshSettingLabels();
        }

        private void StepSfx(float step)
        {
            KaliSettings.MasterVolume = Step(KaliSettings.MasterVolume, step);
            RefreshSettingLabels();
        }

        private void StepMusic(float step)
        {
            KaliSettings.MusicVolume = Step(KaliSettings.MusicVolume, step);
            if (KaliAudioDirector.Instance != null) KaliAudioDirector.Instance.ApplyMusicVolume();
            RefreshSettingLabels();
        }

        private void RefreshSettingLabels()
        {
            sensValue.text = KaliSettings.MouseSensitivity.ToString("0.0").Replace('.', ',');
            sfxValue.text = Mathf.RoundToInt(KaliSettings.MasterVolume * 100f) + "%";
            musicValue.text = Mathf.RoundToInt(KaliSettings.MusicVolume * 100f) + "%";
            achievementsLabel.text = "Pencapaian (" + KaliAchievements.UnlockedCount + "/" + KaliAchievements.All.Length + ")";
        }

        private void OpenSettings()
        {
            RefreshSettingLabels();
            settingsOpen = true;
        }

        private void OpenAchievements()
        {
            achievementBody.text = KaliAchievements.ListText();
            achievementsOpen = true;
        }

        // Skips buttons that cannot be pressed right now (Saya terjebak while it is still locked).
        private void MovePauseSelection(int step)
        {
            int n = pauseButtons.Count;
            for (int i = 0; i < n; i++)
            {
                pauseIndex = (pauseIndex + step + n) % n;
                if (pauseButtons[pauseIndex].interactable) break;
            }
            KaliCues.Play(KaliCue.Tick);
        }

        // The chosen button turns dark with cream text, like the title menu's selection.
        private void PaintPauseSelection()
        {
            for (int i = 0; i < pauseButtons.Count; i++)
            {
                Button b = pauseButtons[i];
                bool chosen = i == pauseIndex;
                if (b.image != null) b.image.color = chosen ? Kalkir.Ink : Kalkir.Cream;
                Text label = b.GetComponentInChildren<Text>();
                if (label != null) label.color = chosen ? Kalkir.Cream : b.interactable ? Kalkir.Ink : Kalkir.Dim;
            }
        }

        private Button MenuButton(RectTransform parent, string label, float y, Action onClick, float x = -1f, float w = 340f)
        {
            Image face = Kalkir.Box(label, parent, Kalkir.Cream);
            face.raycastTarget = true;
            Kalkir.TL(face, x >= 0f ? x : (parent.sizeDelta.x - w) * 0.5f, y, w, 54f);
            Kalkir.Border(face.transform, Kalkir.Ink);
            Text text = Kalkir.Text("Label", face.transform, headingFont, 28, Kalkir.Ink, TextAnchor.MiddleCenter);
            Kalkir.Stretch(text);
            text.text = label;
            Button button = Kalkir.Clickable(face);
            ColorBlock colors = button.colors;
            colors.highlightedColor = new Color(0.86f, 0.85f, 0.78f);
            colors.pressedColor = new Color(0.74f, 0.73f, 0.66f);
            colors.selectedColor = Color.white;
            button.colors = colors;
            button.onClick.AddListener(() =>
            {
                if (onClick != (Action)ToggleHelp) KaliCues.Play(KaliCue.Tick); // the guide rustles on its own
                onClick();
            });
            face.gameObject.AddComponent<PressScale>();
            return button;
        }

        private void RefreshMenus(RiverGameManager gm)
        {
            // Teammates' own menus take over when present; scanned once a second (unscaled: paused time is frozen).
            if (Time.unscaledTime >= nextMenuScan)
            {
                nextMenuScan = Time.unscaledTime + 1f;
                otherStartMenu = GameObject.Find("Canvas_StartMenu") != null;
                otherPauseMenu = GameObject.Find("Canvas_PauseMenu") != null;
                if (report == null)
                {
                    GameObject found = GameObject.Find("Canvas_SDGImpactReport");
                    if (found != null) report = found.GetComponent<CanvasGroup>();
                }
            }
            KaliAchievements.Attach(gm); // no-op after the first call for the same manager
            KaliGameState state = gm != null ? gm.State : KaliGameState.Playing;
            // ponytail: the report only ever shows itself, so hide it again after Main Lagi / Menu utama.
            if (report != null && state != KaliGameState.Ended && report.alpha > 0f)
            {
                report.alpha = 0f;
                report.blocksRaycasts = false;
                report.interactable = false;
            }
            bool showTitle = state == KaliGameState.Title && !otherStartMenu;
            bool showPause = state == KaliGameState.Paused && !otherPauseMenu;
            bool showEnd = state == KaliGameState.Ended;
            // The pause sheet being laid on the desk / taken away.
            if (showPause != wasPaused && !helpOpen) KaliCues.Play(showPause ? KaliCue.PaperOpen : KaliCue.PaperClose);
            if (showPause && !wasPaused) { RefreshSettingLabels(); pauseIndex = 0; }
            wasPaused = showPause;
            if (!showPause) restartArmedUntil = 0f;
            restartLabel.text = Time.unscaledTime < restartArmedUntil ? ConfirmLabel : "Ulang dari awal";
            bool canUnstuck = player != null && player.IsStuckUnlocked;
            stuckButton.interactable = canUnstuck;
            stuckLabel.text = canUnstuck ? "Saya terjebak" : "Saya terjebak (6d)";
            stuckLabel.color = canUnstuck ? Kalkir.Ink : Kalkir.Dim;
            PaintPauseSelection();
            if (showTitle && !wasTitle) RefreshTitleSave();
            wasTitle = showTitle;
            newGameLabel.text = Time.unscaledTime < newGameArmedUntil ? ConfirmLabel : "Permainan baru";
            savedLabel.enabled = gm != null && state != KaliGameState.Title && Time.unscaledTime - gm.LastSavedAt < 2f;
            title.gameObject.SetActive(showTitle && !helpOpen);
            if (!showPause) { achievementsOpen = false; settingsOpen = false; }
            pause.gameObject.SetActive(showPause && !helpOpen && !achievementsOpen && !settingsOpen);
            settings.gameObject.SetActive(showPause && settingsOpen && !helpOpen && !achievementsOpen);
            achievements.gameObject.SetActive(showPause && achievementsOpen && !helpOpen);
            if (showEnd) RefreshEndedCard(gm);
            ended.gameObject.SetActive(showEnd);
            menuCanvas.sortingOrder = showEnd ? 35 : 15;
            help.gameObject.SetActive(helpOpen && !showEnd);
            menuDim.gameObject.SetActive(showTitle || showPause || showEnd);
            endRestart.gameObject.SetActive(true);
        }

        private void RefreshEndedCard(RiverGameManager gm)
        {
            GameEnding ending = gm != null ? gm.activeEnding : GameEnding.None;
            if (ending == GameEnding.TrueSdgVictory)
            {
                endTitle.color = Kalkir.Teal;
                endTitle.text = "MISI SELESAI";
                endCauseTitle.text = "SUNGAI KEMBALI BERSIH";
                endCauseBody.text = "Gunung Sampah berhasil dibersihkan dan kampung selamat dari banjir.";
                return;
            }

            endTitle.color = GameOverRed;
            endTitle.text = "GAME OVER";
            if (ending == GameEnding.FloodFail)
            {
                endCauseTitle.text = "BANJIR MELUAP";
                endCauseBody.text = "Air sungai melewati batas maksimal dan merendam seluruh desa.";
            }
            else if (ending == GameEnding.CompromisedOceanFlush)
            {
                endCauseTitle.text = "PINTU AIR DIBUKA";
                endCauseBody.text = "Desa selamat dari banjir, tetapi limbah mengalir ke laut.";
            }
            else
            {
                bool drowned = gm != null && (gm.IsDrowning || (!string.IsNullOrEmpty(gm.LastEndingDiagnosis) && gm.LastEndingDiagnosis.IndexOf("tenggelam", StringComparison.OrdinalIgnoreCase) >= 0));
                endCauseTitle.text = drowned ? "TENGGELAM" : "KEHABISAN NYAWA";
                endCauseBody.text = drowned
                    ? "Kamu kehabisan stamina renang dan tenggelam di sungai."
                    : "Darahmu habis akibat paparan limbah berbahaya.";
            }
        }
    }
}
