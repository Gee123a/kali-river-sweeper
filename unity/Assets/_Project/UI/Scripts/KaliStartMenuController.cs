using KaliRiverSweeper.Audio;
using KaliRiverSweeper.Core;
using KaliRiverSweeper.Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KaliRiverSweeper.UI
{
    /// <summary>
    /// Welcome screen controller for Canvas_StartMenu (sortingOrder 14, below KaliHud.Menus [H] guide at 15).
    /// Root GameObject stays active so KaliHud's title menu steps aside; visibility is driven via CanvasGroup
    /// on RiverGameManager.OnGameStateChanged (KaliGameState.Title only).
    /// </summary>
    [RequireComponent(typeof(Canvas))]
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class KaliStartMenuController : MonoBehaviour
    {
        private readonly struct FlyShot
        {
            public readonly Vector3 Position;
            public readonly Vector3 LookAt;

            public FlyShot(Vector3 position, Vector3 lookAt)
            {
                Position = position;
                LookAt = lookAt;
            }
        }

        // Wesley's Step 7C scenic fly-over path (world metres, flows +Z from Gunung Sampah to Pintu Air).
        private static readonly FlyShot[] FlyoverShots =
        {
            new FlyShot(new Vector3(6.6f, 4.0f, -22.0f), new Vector3(0.6f, 10.0f, -71.3f)),     // 1. Gunung Sampah silhouette
            new FlyShot(new Vector3(12.5f, 6.0f, -25.0f), new Vector3(-11.6f, 2.5f, -22.5f)),  // 2. Kampung hulu + Solar Interceptor
            new FlyShot(new Vector3(1.0f, 3.5f, 20.0f), new Vector3(3.9f, 3.0f, 2.5f)),        // 3. Jembatan Utama market
            new FlyShot(new Vector3(5.0f, 10.0f, 50.0f), new Vector3(-18.3f, 2.0f, 27.5f)),    // 4. Kampung tengah rows
            new FlyShot(new Vector3(-6.3f, 8.0f, 56.0f), new Vector3(-6.9f, 2.5f, 83.8f)),     // 5. Pintu Air Siaga 1
            new FlyShot(new Vector3(-6.9f, 28.0f, 77.5f), new Vector3(3.8f, 0.0f, -2.5f))      // 6. Title hold establishing shot
        };

        private sealed class HoverHook : MonoBehaviour, IPointerEnterHandler
        {
            private KaliStartMenuController owner;
            private Button button;
            public void Init(KaliStartMenuController owner, Button button) { this.owner = owner; this.button = button; }
            public void OnPointerEnter(PointerEventData eventData) => owner?.SelectButton(button, playCue: false);
        }

        private const float SecondsPerLeg = 9f;
        private const float ConfirmSeconds = 3f;
        private const string ConfirmLabel = "Yakin? Simpanan terhapus";
        private static readonly Color Paper = new Color32(0xE6, 0xDD, 0xC8, 250);
        private static readonly Color Cream = new Color32(0xF0, 0xE8, 0xD6, 255);
        private static readonly Color Ink = new Color32(0x2A, 0x1A, 0x0E, 255);
        private static readonly Color Dim = new Color32(0x5A, 0x4A, 0x38, 255);

        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private RectTransform menuCard;
        [SerializeField] private RectTransform subCard;
        [SerializeField] private Text subTitle;
        [SerializeField] private Text subBody;
        [SerializeField] private Camera flyoverCamera;
        [SerializeField] private Button startButton;
        [SerializeField] private Button guideButton;
        [SerializeField] private Button creditsButton;
        [SerializeField] private Button quitButton;
        [SerializeField] private Button subCloseButton;

        private RiverGameManager subscribed;
        private Canvas rootCanvas;
        private Camera mainCam;
        private Button[] buttonsNoSave, buttonsWithSave, navButtons;
        private Button newGameButton;
        private RectTransform footerRect;
        private Text startLabel, newGameLabel, saveLabel, tutorialBtnLabel, trashLabelBtnText;
        private int selectedIndex;
        private bool isTitleVisible, hasSave;
        private float flyElapsed, introAnim, newGameArmedUntil;
        private float subCardIntro = 1f; // 0 to 1 entrance of the PENGATURAN / KREDIT TIM card
        private int activeSubTab; // 0 = closed, 1 = Pengaturan, 2 = Kredit
        private GameObject settingsPanel, creditsPanel;
        private Text sensValue, sfxValue, musicValue;

        private void Awake()
        {
            rootCanvas = GetComponent<Canvas>();
            if (rootCanvas != null) rootCanvas.sortingOrder = 14; // keep below KaliHud [H] guide (15)
            if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();

            if (startButton != null)
            {
                Transform startLblT = startButton.transform.Find("Label");
                if (startLblT != null) startLblT.TryGetComponent(out startLabel);

                if (menuCard != null)
                {
                    GameObject ngGo = Instantiate(startButton.gameObject, menuCard);
                    ngGo.name = "Btn_NewGame";
                    newGameButton = ngGo.GetComponent<Button>();
                    newGameButton.onClick.RemoveAllListeners();
                    Transform ngLblT = ngGo.transform.Find("Label");
                    if (ngLblT != null && ngLblT.TryGetComponent(out newGameLabel)) newGameLabel.text = "Permainan baru";
                    ngGo.SetActive(false);

                    Font monoFont = subBody != null ? subBody.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                    saveLabel = CreateText("SaveSubtitle", menuCard, monoFont, 14, Dim, TextAnchor.MiddleLeft);
                    SetTopLeft(saveLabel.rectTransform, 36f, 235f, 428f, 20f);
                    saveLabel.gameObject.SetActive(false);
                }
            }

            buttonsNoSave = new[] { startButton, guideButton, creditsButton, quitButton };
            buttonsWithSave = new[] { startButton, newGameButton, guideButton, creditsButton, quitButton };
            navButtons = buttonsNoSave;
            for (int i = 0; i < buttonsWithSave.Length; i++)
            {
                Button b = buttonsWithSave[i];
                if (b == null) continue;
                var nav = b.navigation;
                nav.mode = Navigation.Mode.None;
                b.navigation = nav;
                b.gameObject.AddComponent<HoverHook>().Init(this, b);
            }

            if (startButton != null) startButton.onClick.AddListener(() => { SelectButton(startButton, false); OnStartClicked(); });
            if (newGameButton != null) newGameButton.onClick.AddListener(() => { SelectButton(newGameButton, false); KaliCues.Play(KaliCue.Tick); ConfirmNewGame(); });
            if (guideButton != null) guideButton.onClick.AddListener(() => { SelectButton(guideButton, false); ToggleSubCard(1); });
            if (creditsButton != null) creditsButton.onClick.AddListener(() => { SelectButton(creditsButton, false); ToggleSubCard(2); });
            if (quitButton != null) quitButton.onClick.AddListener(() => { SelectButton(quitButton, false); OnQuitClicked(); });
            if (subCloseButton != null) subCloseButton.onClick.AddListener(() => ToggleSubCard(0));

            if (guideButton != null)
            {
                Transform guideLabel = guideButton.transform.Find("Label");
                if (guideLabel != null && guideLabel.TryGetComponent(out Text gt)) gt.text = "Pengaturan";
            }

            Transform footerT = menuCard != null ? menuCard.Find("Footer") : null;
            if (footerT != null)
            {
                footerRect = footerT as RectTransform;
                if (footerT.TryGetComponent(out Text footerText))
                {
                    footerText.text = "[↑/↓] pilih · [Enter] konfirmasi";
                }
            }

            BuildSettingsPanel();
            BuildCreditsPanel();
            ApplyWoodTheme();

            UpdateButtonVisuals();
            ApplyState(RiverGameManager.Instance != null ? RiverGameManager.Instance.State : KaliGameState.Title);
        }

        private void OnEnable()
        {
            TrySubscribe();
        }

        private void Start()
        {
            TrySubscribe();
        }

        private void OnDisable()
        {
            if (subscribed != null)
            {
                subscribed.OnGameStateChanged -= ApplyState;
                subscribed = null;
            }
            if (flyoverCamera != null) flyoverCamera.gameObject.SetActive(false);
            if (mainCam != null) mainCam.enabled = true;
        }

        private void Update()
        {
            if (subscribed == null) TrySubscribe();
            UpdateIdleScenery();
            if (!isTitleVisible) return;

            bool upPressed = false;
            bool downPressed = false;
            bool enterPressed = false;
            bool escPressed = false;
#if ENABLE_INPUT_SYSTEM
            Keyboard k = Keyboard.current;
            if (k != null)
            {
                upPressed = k.upArrowKey.wasPressedThisFrame;
                downPressed = k.downArrowKey.wasPressedThisFrame;
                enterPressed = k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame;
                escPressed = k.escapeKey.wasPressedThisFrame;
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            upPressed = Input.GetKeyDown(KeyCode.UpArrow);
            downPressed = Input.GetKeyDown(KeyCode.DownArrow);
            enterPressed = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
            escPressed = Input.GetKeyDown(KeyCode.Escape);
#endif
            if (KaliConfirmDialog.IsBusy) upPressed = downPressed = enterPressed = escPressed = false; // the dialog has the keys
            if (newGameArmedUntil > 0f && Time.unscaledTime >= newGameArmedUntil)
            {
                newGameArmedUntil = 0f;
                if (newGameLabel != null) newGameLabel.text = "Permainan baru";
            }

            if (upPressed)
            {
                SelectIndex((selectedIndex + navButtons.Length - 1) % navButtons.Length, playCue: true);
            }
            else if (downPressed)
            {
                SelectIndex((selectedIndex + 1) % navButtons.Length, playCue: true);
            }
            else if (escPressed && activeSubTab != 0)
            {
                ToggleSubCard(0);
            }
            // Wesley 7 Dec: every choice goes through [↑/↓] + Enter, so there is no separate [N] shortcut.
            else if (enterPressed)
            {
                ActivateSelected();
            }

            float dt = Time.unscaledDeltaTime;
            UpdateIntroAnimation(dt);
            UpdateFlyoverCamera(dt);
        }

        private void TrySubscribe()
        {
            if (subscribed != null || RiverGameManager.Instance == null) return;
            subscribed = RiverGameManager.Instance;
            subscribed.OnGameStateChanged += ApplyState;
            ApplyState(subscribed.State);
        }

        private void ApplyState(KaliGameState state)
        {
            bool show = state == KaliGameState.Title;
            isTitleVisible = show;

            if (canvasGroup != null)
            {
                canvasGroup.alpha = show ? 1f : 0f;
                canvasGroup.blocksRaycasts = show;
                canvasGroup.interactable = show;
            }

            // Wesley 7 Dec: edit-mode QA switches game states too; toggling cameras there left the scene's Main Camera
            // switched off ("No cameras rendering" on the next Play). Cameras are only swapped in Play mode.
            if (Application.isPlaying && mainCam == null) mainCam = Camera.main;
            if (Application.isPlaying && mainCam != null && mainCam != flyoverCamera)
            {
                mainCam.enabled = !show;
            }

            if (Application.isPlaying && flyoverCamera != null)
            {
                flyoverCamera.gameObject.SetActive(show);
            }

            if (show)
            {
                introAnim = 0f;
                ApplyEntrance(menuCard, 0f); // start hidden on the same frame, no flash at full alpha
                flyElapsed = 0f;
                selectedIndex = 0;
                RefreshTitleSave();
                UpdateButtonVisuals();
                RefreshSettingLabels();
                ToggleSubCard(0, playCue: false);
                UpdateFlyoverCamera(0f);
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else
            {
                ToggleSubCard(0, playCue: false);
            }
        }

        // Exhibition: an idle-paused run borrows the title fly-over over the live river (KaliAttractScreen draws the strip).
        private bool idleScenery;
        private void UpdateIdleScenery()
        {
            RiverGameManager gm = RiverGameManager.Instance;
            bool want = Application.isPlaying && !isTitleVisible && gm != null && gm.InIdleScenery;
            if (want != idleScenery)
            {
                idleScenery = want;
                if (isTitleVisible) return; // the title owns the cameras (ApplyState)
                if (mainCam == null) mainCam = Camera.main;
                if (mainCam != null && mainCam != flyoverCamera) mainCam.enabled = !want;
                if (flyoverCamera != null) flyoverCamera.gameObject.SetActive(want);
                if (want) flyElapsed = 0f;
            }
            if (idleScenery) UpdateFlyoverCamera(Time.unscaledDeltaTime);
        }

        private void UpdateIntroAnimation(float dt)
        {
            if (menuCard != null && introAnim < 1f)
            {
                introAnim = Mathf.Clamp01(introAnim + dt / KaliUiAnim.EntranceSeconds);
                ApplyEntrance(menuCard, introAnim);
            }
            if (subCard != null && subCardIntro < 1f)
            {
                subCardIntro = Mathf.Clamp01(subCardIntro + dt / KaliUiAnim.EntranceSeconds);
                ApplyEntrance(subCard, subCardIntro);
            }
        }

        // Entrance: 0.97 to 1 scale plus fade over EntranceSeconds. ponytail: CanvasGroup added on first use.
        private static void ApplyEntrance(RectTransform card, float t)
        {
            if (card == null) return;
            CanvasGroup group = KaliUiAnim.Group(card);
            card.localScale = Vector3.one * KaliUiAnim.EntranceScaleAt(t);
            group.alpha = KaliUiAnim.EaseOutCubic(t);
        }

        private void UpdateFlyoverCamera(float dt)
        {
            if (flyoverCamera == null || FlyoverShots.Length == 0) return;

            flyElapsed += dt;
            int count = FlyoverShots.Length;
            float total = count * SecondsPerLeg;
            float loopTime = Mathf.Repeat(flyElapsed, total);
            int leg = Mathf.FloorToInt(loopTime / SecondsPerLeg) % count;
            int nextLeg = (leg + 1) % count;
            float rawT = (loopTime - leg * SecondsPerLeg) / SecondsPerLeg;
            float t = rawT * rawT * (3f - 2f * rawT); // smooth ease-in/out per leg

            FlyShot a = FlyoverShots[leg];
            FlyShot b = FlyoverShots[nextLeg];
            Vector3 pos = Vector3.Lerp(a.Position, b.Position, t);
            Vector3 look = Vector3.Lerp(a.LookAt, b.LookAt, t);

            Transform camTransform = flyoverCamera.transform;
            camTransform.position = pos;
            Vector3 dir = look - pos;
            if (dir.sqrMagnitude > 0.001f)
            {
                camTransform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            }
        }

        private void SelectButton(Button btn, bool playCue)
        {
            if (navButtons == null || btn == null) return;
            for (int i = 0; i < navButtons.Length; i++)
            {
                if (navButtons[i] == btn)
                {
                    SelectIndex(i, playCue);
                    return;
                }
            }
        }

        private void SelectIndex(int index, bool playCue)
        {
            if (navButtons == null || index < 0 || index >= navButtons.Length) return;
            if (selectedIndex == index) return;
            selectedIndex = index;
            if (playCue) KaliCues.Play(KaliCue.Tick);
            UpdateButtonVisuals();
        }

        private void ActivateSelected()
        {
            if (navButtons == null || selectedIndex < 0 || selectedIndex >= navButtons.Length) return;
            Button btn = navButtons[selectedIndex];
            if (btn == startButton) OnStartClicked();
            else if (btn == newGameButton) { KaliCues.Play(KaliCue.Tick); ConfirmNewGame(); }
            else if (btn == guideButton) ToggleSubCard(1);
            else if (btn == creditsButton) ToggleSubCard(2);
            else if (btn == quitButton) OnQuitClicked();
        }

        private void UpdateButtonVisuals()
        {
            if (navButtons == null) return;
            for (int i = 0; i < navButtons.Length; i++)
            {
                Button b = navButtons[i];
                if (b == null) continue;
                bool selected = i == selectedIndex;
                Color bg = selected ? Ink : Cream;
                Color fg = selected ? Paper : Ink;

                if (b.TryGetComponent(out Image face)) face.color = bg;
                Transform innerT = b.transform.Find("Border/Inner");
                if (innerT != null && innerT.TryGetComponent(out Image inner)) inner.color = bg;
                Transform labelT = b.transform.Find("Label");
                if (labelT != null && labelT.TryGetComponent(out Text label)) label.color = fg;
            }
        }

        private void RefreshTitleSave()
        {
            KaliSaveData save = KaliSave.Read();
            hasSave = save != null;
            newGameArmedUntil = 0f;
            navButtons = hasSave ? buttonsWithSave : buttonsNoSave;
            if (startLabel != null) startLabel.text = hasSave ? "Lanjutkan" : "Mulai";
            if (saveLabel != null)
            {
                saveLabel.gameObject.SetActive(hasSave);
                if (hasSave) saveLabel.text = "Tersimpan " + save.savedAt;
            }
            if (newGameButton != null) newGameButton.gameObject.SetActive(hasSave);
            if (newGameLabel != null) newGameLabel.text = "Permainan baru";

            SetTopY(startButton, hasSave ? -262f : -246f);
            SetTopY(newGameButton, -332f);
            SetTopY(guideButton, hasSave ? -402f : -316f);
            SetTopY(creditsButton, hasSave ? -472f : -386f);
            SetTopY(quitButton, hasSave ? -542f : -456f);
            if (footerRect != null)
            {
                Vector2 p = footerRect.anchoredPosition;
                footerRect.anchoredPosition = new Vector2(p.x, hasSave ? -620f : -548f);
            }
            if (menuCard != null) menuCard.sizeDelta = new Vector2(menuCard.sizeDelta.x, hasSave ? 676f : 610f);
        }

        private static void SetTopY(Button b, float y)
        {
            if (b == null) return;
            var rt = b.GetComponent<RectTransform>();
            if (rt != null) rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, y);
        }

        // Wesley 7 Dec: asks with the centred Tidak / Ya paper instead of a second press on the same button.
        private void ConfirmNewGame()
        {
            KaliConfirmDialog.Show("Mulai permainan baru?", "Simpanan yang sekarang akan terhapus.", StartNewGame);
        }

        private void StartNewGame()
        {
            newGameArmedUntil = 0f;
            KaliSave.Delete();
            hasSave = false;
            KaliNpcDialogue.Restart();
            RiverGameManager.Instance?.StartRun();
        }

        private void OnStartClicked()
        {
            KaliCues.Play(KaliCue.Tick);
            RiverGameManager.Instance?.StartRun();
        }

        private void OnQuitClicked()
        {
            KaliCues.Play(KaliCue.Tick);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false; // Application.Quit is ignored in the Editor
#else
            Application.Quit();
#endif
        }

        private void ToggleSubCard(int tab, bool playCue = true)
        {
            int next = activeSubTab == tab ? 0 : tab;
            activeSubTab = next;

            if (playCue)
            {
                KaliCues.Play(next == 0 ? KaliCue.PaperClose : KaliCue.PaperOpen);
            }

            if (subCard == null) return;
            subCard.gameObject.SetActive(next != 0);
            if (next != 0)
            {
                subCardIntro = 0f;
                ApplyEntrance(subCard, 0f);
            }
            if (next == 1)
            {
                subCard.sizeDelta = new Vector2(subCard.sizeDelta.x, 468f);
                if (subTitle != null) subTitle.text = "PENGATURAN";
                if (subBody != null) subBody.gameObject.SetActive(false);
                if (creditsPanel != null) creditsPanel.SetActive(false);
                if (settingsPanel != null) settingsPanel.SetActive(true);
                if (tutorialBtnLabel != null) tutorialBtnLabel.text = "Tampilkan Tutorial Lagi";
                RefreshSettingLabels();
            }
            else if (next == 2)
            {
                subCard.sizeDelta = new Vector2(subCard.sizeDelta.x, 604f);
                if (settingsPanel != null) settingsPanel.SetActive(false);
                if (subBody != null) subBody.gameObject.SetActive(false);
                if (creditsPanel != null) creditsPanel.SetActive(true);
                if (subTitle != null) subTitle.text = "KREDIT TIM";
            }
        }

        private void ApplyWoodTheme()
        {
            Kalkir.InitWoodKit(null, null, null, null, null);
            StyleWoodCard(menuCard, 4);
            StyleWoodCard(subCard, 3);
        }

        private static void StyleWoodCard(RectTransform card, int planks)
        {
            if (card == null) return;
            Kalkir.AddPlanks(card, planks, 18f, 12f);
            if (Kalkir.WoodPaper != null)
            {
                Transform paperT = card.Find("Paper");
                Image bg = paperT != null ? paperT.GetComponent<Image>() : card.GetComponent<Image>();
                if (bg != null)
                {
                    bg.sprite = Kalkir.WoodPaper;
                    bg.type = Image.Type.Sliced;
                    bg.color = Color.white;
                    bg.rectTransform.anchorMin = Vector2.zero;
                    bg.rectTransform.anchorMax = Vector2.one;
                    bg.rectTransform.offsetMin = new Vector2(-10f, -8f);
                    bg.rectTransform.offsetMax = new Vector2(10f, 8f);
                }
                Transform border = card.Find("Border");
                if (border != null) border.gameObject.SetActive(false);
                Transform shadow = card.Find("Shadow");
                if (shadow != null) shadow.gameObject.SetActive(false);
            }
            for (int i = 0; i < card.childCount; i++)
            {
                Transform child = card.GetChild(i);
                if (child.name.StartsWith("Tape")) child.gameObject.SetActive(false);
            }
            Kalkir.Nail(card, 0f, 1f, 14f, -14f, 18f);
            Kalkir.Nail(card, 1f, 1f, -14f, -14f, 18f);
        }

        private void BuildSettingsPanel()
        {
            if (subCard == null || settingsPanel != null) return;
            Font font = subBody != null ? subBody.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Font headFont = subTitle != null ? subTitle.font : font;

            var panel = new GameObject("SettingsPanel", typeof(RectTransform));
            panel.transform.SetParent(subCard, false);
            var prt = panel.GetComponent<RectTransform>();
            prt.anchorMin = Vector2.zero;
            prt.anchorMax = Vector2.one;
            prt.offsetMin = Vector2.zero;
            prt.offsetMax = Vector2.zero;
            settingsPanel = panel;

            sensValue = CreateSettingRow(prt, font, headFont, 110f, "Sensitivitas mouse", () => StepSensitivity(-0.2f), () => StepSensitivity(0.2f));
            sfxValue = CreateSettingRow(prt, font, headFont, 180f, "Volume suara", () => StepSfx(-0.1f), () => StepSfx(0.1f));
            musicValue = CreateSettingRow(prt, font, headFont, 250f, "Volume musik", () => StepMusic(-0.1f), () => StepMusic(0.1f));
            trashLabelBtnText = CreateActionButton(prt, headFont, 28f, 322f, 502f, 54f, "Label Sampah: Aktif", () =>
            {
                KaliSettings.ShowTrashLabels = !KaliSettings.ShowTrashLabels;
                RefreshSettingLabels();
            });
            tutorialBtnLabel = CreateActionButton(prt, headFont, 28f, 388f, 502f, 54f, "Tampilkan Tutorial Lagi", () =>
            {
                KaliTutorial.ShowAgain();
                if (tutorialBtnLabel != null) tutorialBtnLabel.text = "Tutorial akan muncul saat mulai";
            });
            RefreshSettingLabels();
            settingsPanel.SetActive(false);
        }

        private void BuildCreditsPanel()
        {
            if (subCard == null || creditsPanel != null) return;
            Font font = subBody != null ? subBody.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Font headFont = subTitle != null ? subTitle.font : font;

            var panel = new GameObject("CreditsPanel", typeof(RectTransform));
            panel.transform.SetParent(subCard, false);
            var prt = panel.GetComponent<RectTransform>();
            prt.anchorMin = Vector2.zero;
            prt.anchorMax = Vector2.one;
            prt.offsetMin = Vector2.zero;
            prt.offsetMax = Vector2.zero;
            creditsPanel = panel;

            Text sub = CreateText("Subtitle", prt, font, 13, Dim, TextAnchor.MiddleLeft);
            SetTopLeft(sub.rectTransform, 28f, 82f, 504f, 20f);
            sub.text = "Universitas Ciputra · ALP Computer Graphics";

            Text dosenHdr = CreateText("DosenHeader", prt, font, 12, Dim, TextAnchor.MiddleLeft);
            SetTopLeft(dosenHdr.rectTransform, 28f, 110f, 504f, 18f);
            dosenHdr.text = "DOSEN PEMBIMBING";

            Text teamHdr = CreateText("TeamHeader", prt, font, 12, Dim, TextAnchor.MiddleLeft);
            SetTopLeft(teamHdr.rectTransform, 28f, 276f, 504f, 18f);
            teamHdr.text = "TIM PENGEMBANG";

            (string key, string name, string role, float y)[] entries =
            {
                ("Caecilia", "Caecilia Citra Lestari, S.Kom., M.Kom.", "Dosen Pembimbing", 132f),
                ("Rudi", "Rudi Limantara, S.Kom., M.Kom.", "Dosen Pembimbing", 200f),
                ("Ivan", "Stevanus Ivan Santoso", "Core & Gameplay", 298f),
                ("Wesley", "Wesley Goeinawan", "Environment & Water Shaders", 366f),
                ("Niki", "Nicholas Gerwin Mawardji", "VFX, UI & Flow", 434f),
                ("JC", "Jason Christopher", "Props, Rigging & Lighting", 502f)
            };

            for (int i = 0; i < entries.Length; i++)
            {
                float y = entries[i].y;
                var frameGo = new GameObject("Portrait_" + entries[i].key, typeof(RectTransform), typeof(Image));
                frameGo.transform.SetParent(prt, false);
                var frt = frameGo.GetComponent<RectTransform>();
                SetTopLeft(frt, 28f, y, 58f, 58f);
                var frameBg = frameGo.GetComponent<Image>();
                frameBg.color = Cream;
                frameBg.raycastTarget = false;
                AddEdge(frt, 0f, 1f, 1f, 1f, new Vector2(0f, -0.75f), new Vector2(0f, 1.5f));
                AddEdge(frt, 0f, 1f, 0f, 0f, new Vector2(0f, 0.75f), new Vector2(0f, 1.5f));
                AddEdge(frt, 0f, 0f, 0f, 1f, new Vector2(0.75f, 0f), new Vector2(1.5f, 0f));
                AddEdge(frt, 1f, 1f, 0f, 1f, new Vector2(-0.75f, 0f), new Vector2(1.5f, 0f));

                Texture2D tex = Resources.Load<Texture2D>("Credits/" + entries[i].key);
                if (tex != null)
                {
                    var rawGo = new GameObject("Photo", typeof(RectTransform), typeof(RawImage));
                    rawGo.transform.SetParent(frt, false);
                    var rrt = rawGo.GetComponent<RectTransform>();
                    rrt.anchorMin = Vector2.zero;
                    rrt.anchorMax = Vector2.one;
                    rrt.offsetMin = new Vector2(2f, 2f);
                    rrt.offsetMax = new Vector2(-2f, -2f);
                    var raw = rawGo.GetComponent<RawImage>();
                    raw.texture = tex;
                    raw.raycastTarget = false;
                }

                Text nameTxt = CreateText("Name_" + entries[i].key, prt, headFont, 20, Ink, TextAnchor.MiddleLeft);
                SetTopLeft(nameTxt.rectTransform, 100f, y + 4f, 432f, 26f);
                nameTxt.text = entries[i].name;

                Text roleTxt = CreateText("Role_" + entries[i].key, prt, font, 14, Dim, TextAnchor.MiddleLeft);
                SetTopLeft(roleTxt.rectTransform, 100f, y + 32f, 432f, 20f);
                roleTxt.text = entries[i].role;
            }

            creditsPanel.SetActive(false);
        }

        private static Text CreateActionButton(RectTransform parent, Font font, float x, float y, float w, float h, string text, System.Action onClick)
        {
            var go = new GameObject("Btn_Action", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            SetTopLeft(rt, x, y, w, h);

            var img = go.GetComponent<Image>();
            img.color = Cream;
            img.raycastTarget = true;

            AddEdge(rt, 0f, 1f, 1f, 1f, new Vector2(0f, -0.75f), new Vector2(0f, 1.5f));
            AddEdge(rt, 0f, 1f, 0f, 0f, new Vector2(0f, 0.75f), new Vector2(0f, 1.5f));
            AddEdge(rt, 0f, 0f, 0f, 1f, new Vector2(0.75f, 0f), new Vector2(1.5f, 0f));
            AddEdge(rt, 1f, 1f, 0f, 1f, new Vector2(-0.75f, 0f), new Vector2(1.5f, 0f));

            Text t = CreateText("Label", rt, font, 22, Ink, TextAnchor.MiddleCenter);
            t.rectTransform.anchorMin = Vector2.zero;
            t.rectTransform.anchorMax = Vector2.one;
            t.rectTransform.offsetMin = Vector2.zero;
            t.rectTransform.offsetMax = Vector2.zero;
            t.text = text;

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.highlightedColor = new Color(0.86f, 0.85f, 0.78f);
            colors.pressedColor = new Color(0.74f, 0.73f, 0.66f);
            colors.selectedColor = Color.white;
            btn.colors = colors;
            btn.onClick.AddListener(() =>
            {
                KaliCues.Play(KaliCue.Tick);
                onClick?.Invoke();
            });
            return t;
        }

        private static Text CreateSettingRow(RectTransform parent, Font monoFont, Font headFont, float y, string label, System.Action minus, System.Action plus)
        {
            Text lbl = CreateText("Label", parent, monoFont, 18, Ink, TextAnchor.MiddleLeft);
            SetTopLeft(lbl.rectTransform, 28f, y, 260f, 52f);
            lbl.text = label;

            CreateStepButton(parent, headFont, "-", 322f, y, minus);
            Text val = CreateText("Value", parent, monoFont, 21, Ink, TextAnchor.MiddleCenter);
            SetTopLeft(val.rectTransform, 386f, y, 80f, 52f);
            CreateStepButton(parent, headFont, "+", 474f, y, plus);
            return val;
        }

        private static void CreateStepButton(RectTransform parent, Font font, string text, float x, float y, System.Action onClick)
        {
            var go = new GameObject("Btn_" + text, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            SetTopLeft(rt, x, y, 56f, 54f);

            var img = go.GetComponent<Image>();
            img.color = Cream;
            img.raycastTarget = true;

            // Crisp 1.5px Ink outline using 4 non-overlapping edge strips
            AddEdge(rt, 0f, 1f, 1f, 1f, new Vector2(0f, -0.75f), new Vector2(0f, 1.5f)); // top
            AddEdge(rt, 0f, 1f, 0f, 0f, new Vector2(0f, 0.75f), new Vector2(0f, 1.5f));  // bottom
            AddEdge(rt, 0f, 0f, 0f, 1f, new Vector2(0.75f, 0f), new Vector2(1.5f, 0f));  // left
            AddEdge(rt, 1f, 1f, 0f, 1f, new Vector2(-0.75f, 0f), new Vector2(1.5f, 0f)); // right

            Text t = CreateText("Label", rt, font, 28, Ink, TextAnchor.MiddleCenter);
            t.rectTransform.anchorMin = Vector2.zero;
            t.rectTransform.anchorMax = Vector2.one;
            t.rectTransform.offsetMin = Vector2.zero;
            t.rectTransform.offsetMax = Vector2.zero;
            t.text = text;

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.highlightedColor = new Color(0.86f, 0.85f, 0.78f);
            colors.pressedColor = new Color(0.74f, 0.73f, 0.66f);
            colors.selectedColor = Color.white;
            btn.colors = colors;
            btn.onClick.AddListener(() =>
            {
                KaliCues.Play(KaliCue.Tick);
                onClick?.Invoke();
            });
        }

        private static void AddEdge(RectTransform parent, float minX, float maxX, float minY, float maxY, Vector2 pos, Vector2 size)
        {
            var edge = new GameObject("Edge", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            edge.transform.SetParent(parent, false);
            edge.color = Ink;
            edge.raycastTarget = false;
            var rt = edge.rectTransform;
            rt.anchorMin = new Vector2(minX, minY);
            rt.anchorMax = new Vector2(maxX, maxY);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        private static Text CreateText(string name, Transform parent, Font font, int size, Color color, TextAnchor anchor)
        {
            var txt = new GameObject(name, typeof(RectTransform)).AddComponent<Text>();
            txt.transform.SetParent(parent, false);
            txt.font = font;
            txt.fontSize = size;
            txt.color = color;
            txt.alignment = anchor;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;
            return txt;
        }

        private static void SetTopLeft(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        private static float StepValue(float value, float step) => Mathf.Round((value + step) * 10f) / 10f;

        private void StepSensitivity(float step)
        {
            KaliSettings.MouseSensitivity = StepValue(KaliSettings.MouseSensitivity, step);
            RefreshSettingLabels();
        }

        private void StepSfx(float step)
        {
            KaliSettings.MasterVolume = StepValue(KaliSettings.MasterVolume, step);
            RefreshSettingLabels();
        }

        private void StepMusic(float step)
        {
            KaliSettings.MusicVolume = StepValue(KaliSettings.MusicVolume, step);
            if (KaliAudioDirector.Instance != null) KaliAudioDirector.Instance.ApplyMusicVolume();
            RefreshSettingLabels();
        }

        private void RefreshSettingLabels()
        {
            if (sensValue != null) sensValue.text = KaliSettings.MouseSensitivity.ToString("0.0").Replace('.', ',');
            if (sfxValue != null) sfxValue.text = Mathf.RoundToInt(KaliSettings.MasterVolume * 100f) + "%";
            if (musicValue != null) musicValue.text = Mathf.RoundToInt(KaliSettings.MusicVolume * 100f) + "%";
            if (trashLabelBtnText != null) trashLabelBtnText.text = "Label Sampah: " + (KaliSettings.ShowTrashLabels ? "Aktif" : "Mati");
        }
    }
}
