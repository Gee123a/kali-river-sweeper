using KaliRiverSweeper.Audio;
using KaliRiverSweeper.Core;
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
            private int index;
            public void Init(KaliStartMenuController owner, int index) { this.owner = owner; this.index = index; }
            public void OnPointerEnter(PointerEventData eventData) => owner?.SelectIndex(index, playCue: false);
        }

        private const float SecondsPerLeg = 9f;
        private static readonly Color Paper = new Color32(0xF4, 0xF2, 0xEC, 250);
        private static readonly Color Cream = new Color32(0xEF, 0xEC, 0xE3, 255);
        private static readonly Color Ink = new Color32(0x1E, 0x1F, 0x1D, 255);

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
        private Button[] menuButtons;
        private int selectedIndex;
        private bool isTitleVisible;
        private float flyElapsed;
        private float introAnim;
        private int activeSubTab; // 0 = closed, 1 = Panduan, 2 = Kredit

        private void Awake()
        {
            rootCanvas = GetComponent<Canvas>();
            if (rootCanvas != null) rootCanvas.sortingOrder = 14; // keep below KaliHud [H] guide (15)
            if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();

            menuButtons = new[] { startButton, guideButton, creditsButton, quitButton };
            for (int i = 0; i < menuButtons.Length; i++)
            {
                Button b = menuButtons[i];
                if (b == null) continue;
                var nav = b.navigation;
                nav.mode = Navigation.Mode.None;
                b.navigation = nav;
                b.gameObject.AddComponent<HoverHook>().Init(this, i);
            }

            if (startButton != null) startButton.onClick.AddListener(() => { SelectIndex(0, false); OnStartClicked(); });
            if (guideButton != null) guideButton.onClick.AddListener(() => { SelectIndex(1, false); ToggleSubCard(1); });
            if (creditsButton != null) creditsButton.onClick.AddListener(() => { SelectIndex(2, false); ToggleSubCard(2); });
            if (quitButton != null) quitButton.onClick.AddListener(() => { SelectIndex(3, false); OnQuitClicked(); });
            if (subCloseButton != null) subCloseButton.onClick.AddListener(() => ToggleSubCard(0));

            Transform footerT = menuCard != null ? menuCard.Find("Footer") : null;
            if (footerT != null && footerT.TryGetComponent(out Text footerText))
            {
                footerText.text = "[↑/↓] pilih · [Enter] konfirmasi · [H] panduan";
            }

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
            if (upPressed)
            {
                SelectIndex((selectedIndex + menuButtons.Length - 1) % menuButtons.Length, playCue: true);
            }
            else if (downPressed)
            {
                SelectIndex((selectedIndex + 1) % menuButtons.Length, playCue: true);
            }
            else if (escPressed && activeSubTab != 0)
            {
                ToggleSubCard(0);
            }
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

            if (mainCam == null) mainCam = Camera.main;
            if (mainCam != null && mainCam != flyoverCamera)
            {
                mainCam.enabled = !show;
            }

            if (flyoverCamera != null)
            {
                flyoverCamera.gameObject.SetActive(show);
            }

            if (show)
            {
                introAnim = 0f;
                flyElapsed = 0f;
                selectedIndex = 0;
                UpdateButtonVisuals();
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

        private void UpdateIntroAnimation(float dt)
        {
            if (menuCard == null) return;
            introAnim = Mathf.Clamp01(introAnim + dt * 2.8f);
            float ease = 1f - Mathf.Pow(1f - introAnim, 3f);
            menuCard.localScale = Vector3.one * Mathf.Lerp(0.96f, 1f, ease);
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

        private void SelectIndex(int index, bool playCue)
        {
            if (menuButtons == null || index < 0 || index >= menuButtons.Length) return;
            if (selectedIndex == index) return;
            selectedIndex = index;
            if (playCue) KaliCues.Play(KaliCue.Tick);
            UpdateButtonVisuals();
        }

        private void ActivateSelected()
        {
            switch (selectedIndex)
            {
                case 0: OnStartClicked(); break;
                case 1: ToggleSubCard(1); break;
                case 2: ToggleSubCard(2); break;
                case 3: OnQuitClicked(); break;
            }
        }

        private void UpdateButtonVisuals()
        {
            if (menuButtons == null) return;
            for (int i = 0; i < menuButtons.Length; i++)
            {
                Button b = menuButtons[i];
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

        private void OnStartClicked()
        {
            KaliCues.Play(KaliCue.Tick);
            RiverGameManager.Instance?.StartRun();
        }

        private void OnQuitClicked()
        {
            KaliCues.Play(KaliCue.Tick);
            Application.Quit();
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
            if (next == 1)
            {
                if (subTitle != null) subTitle.text = "PANDUAN SINGKAT";
                if (subBody != null)
                {
                    subBody.text =
                        "GERAK & ALAT\n" +
                        "WASD  jalan  ·  Shift  lari  ·  Space  lompat\n" +
                        "Klik kiri  serok sampah  ·  1–3  ganti alat\n" +
                        "E  setor / bicara / perahu  ·  M  peta besar\n\n" +
                        "PEMILAHAN SAMPAH\n" +
                        "Normal  →  Bank Sampah (B)\n" +
                        "Medis   →  Pos Medis B3 (M)\n" +
                        "Bio     →  Karantina Biohazard (K)\n\n" +
                        "Tekan [H] kapan saja untuk panduan lengkap.";
                }
            }
            else if (next == 2)
            {
                if (subTitle != null) subTitle.text = "KREDIT TIM";
                if (subBody != null)
                {
                    subBody.text =
                        "KALI: INDONESIAN RIVER SWEEPER\n" +
                        "Universitas Ciputra · ALP Computer Graphics\n\n" +
                        "Stevanus Ivan Santoso  —  Core & Gameplay\n" +
                        "Wesley Goeinawan  —  Environment & Water Shaders\n" +
                        "Nicholas Gerwin Mawardji  —  VFX, UI & Flow\n" +
                        "Jason Christopher  —  Props, Rigging & Lighting";
                }
            }
        }
    }
}
