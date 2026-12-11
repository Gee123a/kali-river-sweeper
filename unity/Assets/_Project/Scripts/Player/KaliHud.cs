using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using KaliRiverSweeper.Core;
using Anim = KaliRiverSweeper.UI.KaliUiAnim;

namespace KaliRiverSweeper.Player
{
    /// <summary>
    /// The in-game HUD (design: Codex "Rak alat" mockup in the Lembar Kalkir style). Everything is read from the
    /// game state; the HUD never changes the game except through the menu buttons.
    /// Build and Refresh are public so edit-mode QA can pose it.
    /// </summary>
    public sealed partial class KaliHud : MonoBehaviour
    {
        public Font headingFont;      // Barlow Condensed Bold
        public Font subheadFont;      // Barlow Condensed SemiBold
        public Font monoFont;         // IBM Plex Mono SemiBold
        public Texture2D[] toolIcons = new Texture2D[0];   // by tool index - 1
        public Texture2D[] wasteIcons = new Texture2D[0];  // Normal, Medical, Biohazard, Jammed
        [Header("Wood HUD Kit (JC)")]
        public Sprite woodBoard;
        public Sprite woodPaper;
        public Sprite woodSign;
        public Sprite woodRack;
        public Sprite woodNail;

        private const float LowStamina = 0.25f;
        private const float RefreshSeconds = 1f / 30f;
        private const float MarginX = 52f;
        private const float MarginY = 52f;
        private const float NoticeTop = MarginY + 95f + 12f;
        private const float CardLowY = MarginY; // JC 10 Dec: aim card bottom edge while the cat is held
        private float pending, aimAge;
        private AimAdvice lastAdvice;

        private sealed class Card
        {
            public RectTransform root, border, dashed, suggested;
            public Image fill, keyBox, bar, strike;
            public RawImage icon;
            public Text key, role, item, job, tag;
        }

        private sealed class Alert
        {
            public RectTransform root;
            public Text title, line, note;
        }

        private sealed class Toast
        {
            public RectTransform root;
            public CanvasGroup group;
            public Image edge;
            public Text text;
            public string message;
            public float left;
        }

        public static KaliHud Instance { get; private set; }

        private Canvas canvas;
        private CanvasGroup play, notices;
        private RiverGameManager subscribed;
        private KaliPlayerController player;
        private Camera cam;
        private float nextPlayerLookup;

        // survival + objective
        private RectTransform vital, objective, swim;
        private Text hp, swimLabel, swimValue, objectiveText, questTitle, questLine, questLabel;
        private Image[] hpCells;
        private Image swimFill;
        private RectTransform questRule;
        // ecology
        private Text mountain, monsoonLabel, monsoon, monsoonNote, clock;
        private RawImage mountainFill;
        // ledger
        private Text money, moneyDelta, cargoLabel, cargo, trust, materialLine, crewLine;
        private Image cargoFill;
        private readonly Text[] classCount = new Text[3];
        private readonly Text[] classLabel = new Text[3];
        private int shownRupiah = int.MinValue;
        private float deltaLeft;
        // rack
        private RectTransform rack;
        private readonly Card[] cards = new Card[RiverGameManager.HotbarSize];
        private Text ready, reach;
        // centre
        private RectTransform crosshair, aim, aimEdge, aimKey, holdTrack;
        private RawImage aimIcon;
        private Text aimTitle, aimKeyText, aimAction, aimDetail;
        private RectTransform aimKey2;            // second key row, same style as the first (warung: [E] es teh / [R] Extra Joss)
        private Text aimKeyText2, aimAction2;
        private RectTransform aimKey3;            // third key row (JC 10 Dec: warung [G] ikan teri kucing)
        private Text aimKeyText3, aimAction3;
        private Image holdFill;
        private RectTransform modal, modalRule, modalButton;
        private Text modalLabel, modalSeal, modalTitle, modalLine, modalNote, modalPickup, modalKey, modalAction;
        private Image modalHold, modalButtonFill;
        // alerts, toasts, speech
        private Alert alert;
        private Toast toast;
        private readonly List<(Vector3 at, string words)> speech = new List<(Vector3, string)>();
        private readonly List<(RectTransform root, Text text)> bubbles = new List<(RectTransform, Text)>();
        private RectTransform bubbleLayer;
        private readonly List<KaliQuestManager.QuestStatus> quests = new List<KaliQuestManager.QuestStatus>();
        private KaliEasterEggKeeper eggs;
        private Text keyHint, floodText, geigerText, tutorialTitle, tutorialLine;
        private Image floodBar;
        private RectTransform flood, geigerChip, tutorialCard;
        private KaliTutorial tutorial;
        private Vector3 tutorialPrev;
        private bool tutorialPrevSet;
        private const float FloodShowY = 0.5f; // metres: the flood line appears above this, or in a storm

        // HUD motion (fx*): Refresh (30 Hz) sets state and targets; FxTick applies them every frame. fx names avoid KaliHud.Menus.cs.
        private const float FxRollSeconds = 0.4f, FxDrainSeconds = 0.4f, FxPulseSeconds = 0.2f, FxToastSlide = 16f, FxDeltaRise = 12f;
        private static readonly Color FxGhostColor = new Color(1f, 0.8f, 0.8f, 0.6f);
        private Image[] fxHpGhostCells;
        private float fxHpReal, fxHpGhost, fxHpStart, fxHpT = FxDrainSeconds, fxVitalShake = Anim.ShakeSeconds;
        private Vector2 fxVitalBase, fxFloodBase, fxMoneyBase, fxDeltaBase, fxToastBase = new Vector2(-36f, -NoticeTop);
        private float fxMoneyShown, fxMoneyFrom, fxMoneyTo, fxMoneyT = FxRollSeconds, fxMoneyShake = Anim.ShakeSeconds;
        private bool fxDeltaGain;
        private bool fxFloodWas, fxGeigerWas, fxAlertWas, fxFloodAlarm;
        private float fxFloodIn = Anim.EntranceSeconds, fxGeigerIn = Anim.EntranceSeconds, fxAlertIn = Anim.EntranceSeconds, fxToastIn = Anim.EntranceSeconds;
        private float fxFloodShake = Anim.ShakeSeconds, fxAlertShake = Anim.ShakeSeconds;
        private int fxGeigerSec = int.MinValue;
        private float fxGeigerPulseT = FxPulseSeconds, fxGeigerAmp;
        private string fxAlertTitle;

        private void Awake() => Instance = this;

        private void Start() => Build();

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void OnDisable() => Subscribe(null);

        private void Subscribe(RiverGameManager gm)
        {
            if (gm == subscribed) return;
            if (subscribed != null)
            {
                subscribed.OnHazardOrAlert -= PushToast;
                subscribed.OnRunReset -= ClearToasts;
                subscribed.OnRunReset -= RestartTutorial;
                subscribed.OnBundlesGrabbed -= TutorialGrabbed;
                subscribed.OnWasteDeposited -= TutorialDeposited;
            }
            subscribed = gm;
            shownRupiah = int.MinValue;
            if (gm != null)
            {
                gm.OnHazardOrAlert += PushToast;
                gm.OnRunReset += ClearToasts;
                gm.OnRunReset += RestartTutorial;
                gm.OnBundlesGrabbed += TutorialGrabbed;
                gm.OnWasteDeposited += TutorialDeposited;
            }
        }

        private void LateUpdate()
        {
            if (canvas == null) return;
            if (player == null && Time.unscaledTime >= nextPlayerLookup)
            {
                player = FindObjectOfType<KaliPlayerController>();
                eggs = FindObjectOfType<KaliEasterEggKeeper>();
                nextPlayerLookup = Time.unscaledTime + 1f;
            }
            Subscribe(RiverGameManager.Instance);
            TickTutorial(subscribed, player);
            pending += Time.unscaledDeltaTime;
            if (pending >= RefreshSeconds) // 30 Hz is smooth for bars and spares per-frame text work
            {
                Refresh(subscribed, player, pending);
                pending = 0f;
            }
            FxTick(Time.unscaledDeltaTime); // every frame, after Refresh (Refresh runs in LateUpdate, so Update would be too early)
        }

        // ---------------------------------------------------------------- build

        public void Build()
        {
            Instance = this;
            if (canvas != null) return;
            Kalkir.InitWoodKit(woodBoard, woodPaper, woodSign, woodRack, woodNail);
            tutorial = new KaliTutorial();
            Font fallback = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (headingFont == null) headingFont = fallback;
            if (subheadFont == null) subheadFont = headingFont;
            if (monoFont == null) monoFont = fallback;

            canvas = Kalkir.NewCanvas("Canvas_KaliHud", transform, 10);
            play = canvas.gameObject.AddComponent<CanvasGroup>();
            play.blocksRaycasts = false;
            play.interactable = false;
            Transform root = canvas.transform;
            bubbleLayer = Kalkir.Node("Speech", root);
            Kalkir.Stretch(bubbleLayer);
            BuildSurvival(root);
            BuildEcology(root);
            BuildRack(root);
            BuildCentre(root);
            BuildHints(root);
            Canvas top = Kalkir.NewCanvas("Canvas_KaliNotices", transform, 25); // above the shop (20), below the report (30)
            notices = top.gameObject.AddComponent<CanvasGroup>();
            notices.blocksRaycasts = false;
            notices.interactable = false;
            BuildMessages(root, top.transform);
            fxVitalBase = vital.anchoredPosition; // base positions for the FxTick shake/rise offsets
            fxFloodBase = flood.anchoredPosition;
            fxMoneyBase = money.rectTransform.anchoredPosition;
            fxDeltaBase = moneyDelta.rectTransform.anchoredPosition;
            BuildMenus();
        }

        private Text Mono(Transform parent, int size, Color color, float x, float y, float w, TextAnchor anchor = TextAnchor.UpperLeft, bool wrap = false) =>
            Kalkir.TL(Kalkir.Text("T", parent, monoFont, size, color, anchor, wrap), x, y, w, size + 8);

        private Text Head(Transform parent, int size, Color color, float x, float y, float w, TextAnchor anchor = TextAnchor.UpperLeft) =>
            Kalkir.TL(Kalkir.Text("H", parent, headingFont, size, color, anchor), x, y, w, size + 8);

        private static Image Bar(Transform parent, float x, float y, float w, float h, Color color) =>
            Kalkir.TL(Kalkir.Box("Bar", parent, color), x, y, w, h);

        private static void Width(Graphic bar, float w) => ((RectTransform)bar.transform).sizeDelta = new Vector2(Mathf.Max(0f, w), ((RectTransform)bar.transform).sizeDelta.y);

        private static Texture2D MakeRopeCurve(int w, int h, float halfWidth)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[w * h];
            const float nailY = 12.5f, sagY = 6.5f;
            float leftNailX = 232f, rightNailX = 488f;
            var pts = new List<Vector2>(200);
            void AddQuad(Vector2 a, Vector2 b, Vector2 c, int n)
            {
                for (int i = 0; i < n; i++)
                {
                    float t = (float)i / n, u = 1f - t;
                    pts.Add(u * u * a + 2f * u * t * b + t * t * c);
                }
            }
            AddQuad(new Vector2(0f, h - 1f), new Vector2(85f, nailY - 3f), new Vector2(leftNailX, nailY), 64);
            AddQuad(new Vector2(leftNailX, nailY), new Vector2((leftNailX + rightNailX) * 0.5f, sagY - 6f), new Vector2(rightNailX, nailY), 64);
            AddQuad(new Vector2(rightNailX, nailY), new Vector2(w - 1f - 85f, nailY - 3f), new Vector2(w - 1f, h - 1f), 64);
            pts.Add(new Vector2(w - 1f, h - 1f));

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    var p = new Vector2(x, y);
                    float minD2 = float.MaxValue;
                    for (int i = 0; i < pts.Count - 1; i++)
                    {
                        Vector2 a = pts[i], ab = pts[i + 1] - a;
                        float len2 = ab.sqrMagnitude;
                        float k = len2 > 0f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2) : 0f;
                        float d2 = (p - (a + ab * k)).sqrMagnitude;
                        if (d2 < minD2) minD2 = d2;
                    }
                    float aPx = Mathf.Clamp01(halfWidth - Mathf.Sqrt(minD2) + 0.5f);
                    px[y * w + x] = new Color(1f, 1f, 1f, aPx);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private void BuildSurvival(Transform root)
        {
            vital = Kalkir.At(Kalkir.Sheet("Survival", root), 1f, 0f, -MarginX, MarginY, 400f, 60f);
            Kalkir.AddPlanks(vital, 2, 16f, 10f);
            Kalkir.Nail(vital, 0.5f, 1f, 0f, -4f, 16f);

            RectTransform hpRow = Kalkir.At(Kalkir.Node("HpRow", vital), 0f, 0f, 0f, 0f, 400f, 60f);
            Mono(hpRow, 14, Kalkir.Dim, 20f, 22f, 30f).text = "HP";
            hp = Mono(hpRow, 26, Kalkir.Ink, 50f, 14f, 52f);
            hpCells = new Image[10];
            fxHpGhostCells = new Image[10];
            for (int i = 0; i < 10; i++)
            {
                Bar(hpRow, 106f + i * 27.4f, 25f, 24.4f, 11f, Kalkir.Track);
                fxHpGhostCells[i] = Bar(hpRow, 106f + i * 27.4f, 25f, 24.4f, 11f, FxGhostColor); // under the real fill: shows lost HP draining
                hpCells[i] = Bar(hpRow, 106f + i * 27.4f, 25f, 24.4f, 11f, Kalkir.HpRed);
            }

            swim = Kalkir.TL(Kalkir.Node("Swim", vital), 0f, 0f, 400f, 56f);
            swimLabel = Mono(swim, 13, Kalkir.Dim, 20f, 12f, 240f);
            swimLabel.text = "STAMINA RENANG";
            swimValue = Mono(swim, 16, Kalkir.Ink, 265f, 10f, 115f, TextAnchor.UpperRight);
            Bar(swim, 20f, 37f, 360f, 7f, Kalkir.Track);
            swimFill = Bar(swim, 20f, 37f, 360f, 7f, Kalkir.Teal);
            Bar(swim, 20f, 54f, 360f, 1f, Kalkir.Line);

            objective = Kalkir.TL(Kalkir.Sheet("Objective", root), MarginX, MarginY, 390f, 152f);
            Kalkir.AddPlanks(objective, 3, 16f, 10f);
            Kalkir.Nail(objective, 0.5f, 1f, 0f, -4f, 16f);
            Mono(objective, 14, Kalkir.Dim, 20f, 14f, 200f).text = "TUJUAN SAAT INI";
            objectiveText = Kalkir.TL(Kalkir.Text("Objective", objective, headingFont, 23, Kalkir.Ink, TextAnchor.UpperLeft, true), 20f, 34f, 350f, 96f);
            objectiveText.lineSpacing = 0.9f;
            questRule = Kalkir.TL(Kalkir.Node("Quest", objective), 0f, 74f, 390f, 72f);
            Bar(questRule, 20f, 0f, 350f, 1f, Kalkir.Line);
            questLabel = Mono(questRule, 14, Kalkir.Dim, 20f, 10f, 150f);
            questTitle = Mono(questRule, 16, Kalkir.Ink, 160f, 9f, 210f, TextAnchor.UpperRight);
            questLine = Kalkir.TL(Kalkir.Text("Progress", questRule, monoFont, 14, Kalkir.Ink, TextAnchor.UpperLeft, true), 20f, 34f, 350f, 40f);
        }

        private void BuildEcology(Transform root)
        {
            // Hanging wooden signs on one continuous sagging rope anchored to the top edge of the screen.
            RectTransform eco = Kalkir.At(Kalkir.Node("Ecology", root), 0.5f, 1f, 0f, -MarginY + 10f, 512f, 156f);
            Color32 ropeColor = new Color32(0xC4, 0xB4, 0x94, 230);
            Kalkir.TL(Kalkir.Raw("Rope", eco, MakeRopeCurve(720, 66, 1.35f), ropeColor), -104f, -44f, 720f, 66f);

            RectTransform left = Kalkir.TL(Kalkir.WoodSignPanel("SignMountain", eco), 10f, 6f, 236f, 146f);
            Mono(left, 13, Kalkir.WoodText, 26f, 49f, 184f).text = "GUNUNG SAMPAH";
            mountain = Head(left, 30, Kalkir.WoodText, 26f, 69f, 184f);
            Bar(left, 26f, 108f, 184f, 7f, Kalkir.Track);
            mountainFill = Kalkir.TL(Kalkir.Raw("Load", left, Kalkir.Hatch, Kalkir.Teal), 26f, 108f, 184f, 7f);

            RectTransform right = Kalkir.TL(Kalkir.WoodSignPanel("SignMonsoon", eco), 266f, 6f, 236f, 146f);
            monsoonLabel = Mono(right, 13, Kalkir.WoodText, 26f, 49f, 184f);
            clock = Mono(right, 13, Kalkir.WoodText, 26f, 75f, 184f, TextAnchor.UpperRight);
            clock.name = "Clock";
            monsoon = Head(right, 30, Kalkir.WoodText, 26f, 69f, 114f);
            monsoonNote = Mono(right, 13, Kalkir.WoodText, 26f, 104f, 184f);
        }

        private void BuildRack(Transform root)
        {
            rack = Kalkir.At(Kalkir.Node("Rack", root), 0f, 0f, MarginX, MarginY, 668f, 268f);
            RectTransform topPlank = Kalkir.TL(Kalkir.Node("KasPlank", rack), -12f, 0f, 692f, 44f);
            Image topImg = Kalkir.WoodBoard != null
                ? Kalkir.Image("Board", topPlank, Kalkir.WoodBoard, Color.white)
                : Kalkir.Box("Board", topPlank, new Color32(0x8C, 0x60, 0x39, 255));
            if (Kalkir.WoodBoard != null) topImg.type = Image.Type.Sliced;
            Kalkir.Stretch(topImg);

            RectTransform ledger = Kalkir.TL(Kalkir.Sheet("LedgerPaper", rack), 0f, 44f, 668f, 76f);
            Kalkir.AddPlanks(ledger, 2, 12f, 6f);
            Kalkir.Nail(ledger, 0.5f, 1f, 0f, -4f, 14f);

            Mono(rack, 14, Kalkir.WoodText, 30f, 12f, 44f).text = "KAS";
            money = Head(rack, 28, Kalkir.WoodText, 76f, 6f, 150f, TextAnchor.UpperRight);
            moneyDelta = Mono(rack, 14, Kalkir.WoodText, 240f, 12f, 140f);
            Mono(ledger, 13, Kalkir.Dim, 16f, 44f, 80f).text = "WARGA";
            trust = Mono(ledger, 14, Kalkir.Ink, 100f, 43f, 120f, TextAnchor.UpperRight);

            Bar(ledger, 228f, 10f, 1f, 56f, Kalkir.Line);

            cargoLabel = Mono(ledger, 14, Kalkir.Dim, 242f, 10f, 250f);
            cargo = Mono(ledger, 15, Kalkir.Ink, 492f, 9f, 158f, TextAnchor.UpperRight);
            Bar(ledger, 242f, 32f, 408f, 6f, Kalkir.Track);
            cargoFill = Bar(ledger, 242f, 32f, 0f, 6f, Kalkir.Teal);
            string[] names = { "Normal", "Medis", "Bio" };
            for (int i = 0; i < 3; i++)
            {
                float x = 242f + i * 138f;
                if (i > 0) Bar(ledger, x - 8f, 45f, 1f, 18f, Kalkir.Line);
                RawImage icon = Kalkir.TL(Kalkir.Raw("Icon", ledger, i < wasteIcons.Length ? wasteIcons[i] : null, Kalkir.Ink), x, 44f, 19f, 19f);
                icon.enabled = icon.texture != null;
                classLabel[i] = Mono(ledger, 13, Kalkir.Ink, x + 22f, 46f, 54f);
                classLabel[i].text = names[i];
                classCount[i] = Mono(ledger, 15, Kalkir.Ink, x + 76f, 44f, 48f, TextAnchor.UpperRight);
            }

            RectTransform rackHeader = Kalkir.TL(Kalkir.Node("RackPlank", rack), -12f, 124f, 692f, 40f);
            Image rackHdrImg = Kalkir.WoodBoard != null
                ? Kalkir.Image("Board", rackHeader, Kalkir.WoodBoard, Color.white)
                : Kalkir.Box("Board", rackHeader, new Color32(0x8C, 0x60, 0x39, 255));
            if (Kalkir.WoodBoard != null) rackHdrImg.type = Image.Type.Sliced;
            Kalkir.Stretch(rackHdrImg);

            materialLine = Mono(rack, 14, Kalkir.WoodText, 16f, 274f, 390f);
            crewLine = Mono(rack, 14, Kalkir.WoodText, 420f, 274f, 232f, TextAnchor.UpperRight);

            Head(rack, 20, Kalkir.WoodText, 30f, 131f, 120f).text = "Rak alat";
            ready = Mono(rack, 13, Kalkir.WoodText, 155f, 134f, 130f, TextAnchor.UpperRight);
            reach = Mono(rack, 13, Kalkir.WoodText, 295f, 134f, 345f, TextAnchor.UpperRight);
            const float w = 212f, h = 104f;
            for (int i = 0; i < cards.Length; i++)
            {
                var card = cards[i] = new Card();
                card.root = Kalkir.TL(Kalkir.Node("Slot" + (i + 1), rack), 8f + i * (w + 8f), 164f, w, h);
                card.fill = Kalkir.WoodPaper != null
                    ? Kalkir.Image("Fill", card.root, Kalkir.WoodPaper, Color.white)
                    : Kalkir.Box("Fill", card.root, Kalkir.Paper);
                if (Kalkir.WoodPaper != null) card.fill.type = UnityEngine.UI.Image.Type.Sliced;
                Kalkir.Stretch(card.fill, -6f, -6f, -6f, -6f);
                card.border = Kalkir.Border(card.root, Kalkir.Line);
                card.dashed = Kalkir.DashedBorder(card.root, w, h, Kalkir.Line, 1f);
                RectTransform inset = Kalkir.TL(Kalkir.Node("Suggested", card.root), 3f, 3f, w - 6f, h - 6f);
                Kalkir.DashedBorder(inset, w - 6f, h - 6f, Kalkir.Ink, 2f);
                card.suggested = inset;
                card.icon = Kalkir.TL(Kalkir.Raw("Icon", card.root, null, Kalkir.Ink), 6f, 24f, 54f, 54f);
                card.keyBox = Kalkir.TL(Kalkir.Box("Key", card.root, Kalkir.Ink), 64f, 10f, 25f, 25f);
                Kalkir.Border(card.keyBox.transform, Kalkir.Ink);
                card.key = Kalkir.Text("N", card.keyBox.transform, monoFont, 16, Kalkir.Paper, TextAnchor.MiddleCenter);
                Kalkir.Stretch(card.key);
                card.key.text = (i + 1).ToString();
                card.role = Head(card.root, 23, Kalkir.Ink, 95f, 9f, 80f);
                card.role.text = KaliAimAdvisor.RoleName((ToolRole)i);
                card.item = Kalkir.TL(Kalkir.Text("Item", card.root, subheadFont, 19, Kalkir.Ink, TextAnchor.UpperLeft, true), 64f, 37f, w - 70f, 24f);
                card.item.resizeTextForBestFit = true;
                card.item.resizeTextMinSize = 13;
                card.item.resizeTextMaxSize = 19;
                card.item.verticalOverflow = VerticalWrapMode.Truncate;
                card.job = Kalkir.TL(Kalkir.Text("Job", card.root, monoFont, 13, Kalkir.Dim, TextAnchor.UpperLeft, true), 64f, 62f, w - 70f, 36f);
                card.job.lineSpacing = 0.95f;
                card.tag = Mono(card.root, 11, Kalkir.Ink, w - 64f, 14f, 54f, TextAnchor.UpperRight);
                card.tag.text = "SARAN";
                card.bar = Kalkir.At(Kalkir.Box("Cooldown", card.root, Kalkir.Teal), 0f, 0f, 0f, 0f, w, 4f);
                // JC 10 Dec: crossed out while both hands hold the orange cat
                card.strike = Kalkir.At(Kalkir.Box("Strike", card.root, Kalkir.Alarm), 0.5f, 0.5f, 0f, 0f, w - 12f, 4f);   // centred: turns about the card middle
                card.strike.rectTransform.localEulerAngles = new Vector3(0f, 0f, -24f);
                card.strike.enabled = false;
            }
        }

        private void BuildCentre(Transform root)
        {
            crosshair = Kalkir.At(Kalkir.Node("Crosshair", root), 0.5f, 0.5f, 0f, 0f, 24f, 24f);
            for (int i = 0; i < 4; i++)
            {
                bool across = i < 2;
                float off = i % 2 == 0 ? -8f : 8f;
                Image tick = Kalkir.Box("Tick", crosshair, Kalkir.Cream);
                Kalkir.At(tick, 0.5f, 0.5f, across ? off : 0f, across ? 0f : off, across ? 8f : 2f, across ? 2f : 8f);
                var shadow = tick.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(0.05f, 0.06f, 0.05f, 0.9f);
                shadow.effectDistance = new Vector2(1f, -1f);
            }

            aim = Kalkir.Sheet("Aim", root, 0.95f);
            Kalkir.AddPlanks(aim, 1, 14f, 8f);
            aim.anchorMin = aim.anchorMax = new Vector2(0.5f, 0.5f);
            aim.pivot = new Vector2(0.5f, 1f);
            aim.anchoredPosition = new Vector2(0f, -44f);
            aimEdge = Kalkir.Node("Blocked", aim);
            Kalkir.Stretch(aimEdge);
            Image edge = Kalkir.Box("Edge", aimEdge, Kalkir.Alarm);
            edge.rectTransform.anchorMin = Vector2.zero;
            edge.rectTransform.anchorMax = new Vector2(0f, 1f);
            edge.rectTransform.pivot = new Vector2(0f, 0.5f);
            edge.rectTransform.sizeDelta = new Vector2(4f, 0f);
            edge.rectTransform.anchoredPosition = Vector2.zero;
            aimIcon = Kalkir.TL(Kalkir.Raw("Icon", aim, null, Kalkir.Ink), 18f, 12f, 27f, 27f);
            aimTitle = Head(aim, 25, Kalkir.Ink, 52f, 11f, 100f);
            aimKey = Kalkir.TL(Kalkir.Node("Key", aim), 18f, 47f, 25f, 25f);
            Kalkir.Stretch(Kalkir.Box("Fill", aimKey, Kalkir.Ink));
            aimKeyText = Kalkir.Text("K", aimKey, monoFont, 16, Kalkir.Paper, TextAnchor.MiddleCenter);
            Kalkir.Stretch(aimKeyText);
            aimAction = Mono(aim, 16, Kalkir.Ink, 18f, 49f, 420f);
            aimDetail = Mono(aim, 14, Kalkir.Dim, 18f, 77f, 480f);
            aimKey2 = Kalkir.TL(Kalkir.Node("Key2", aim), 18f, 79f, 25f, 25f);
            Kalkir.Stretch(Kalkir.Box("Fill", aimKey2, Kalkir.Ink));
            aimKeyText2 = Kalkir.Text("K", aimKey2, monoFont, 16, Kalkir.Paper, TextAnchor.MiddleCenter);
            Kalkir.Stretch(aimKeyText2);
            aimAction2 = Mono(aim, 16, Kalkir.Ink, 50f, 81f, 420f);
            aimKey2.gameObject.SetActive(false);
            aimKey3 = Kalkir.TL(Kalkir.Node("Key3", aim), 18f, 113f, 25f, 25f);
            Kalkir.Stretch(Kalkir.Box("Fill", aimKey3, Kalkir.Ink));
            aimKeyText3 = Kalkir.Text("K", aimKey3, monoFont, 16, Kalkir.Paper, TextAnchor.MiddleCenter);
            Kalkir.Stretch(aimKeyText3);
            aimAction3 = Mono(aim, 16, Kalkir.Ink, 50f, 115f, 420f);
            aimKey3.gameObject.SetActive(false);
            holdTrack = Kalkir.TL(Kalkir.Node("Hold", aim), 18f, 79f, 224f, 7f);
            Kalkir.Stretch(Kalkir.Box("Track", holdTrack, Kalkir.Track));
            holdFill = Kalkir.TL(Kalkir.Box("Fill", holdTrack, Kalkir.Teal), 0f, 0f, 0f, 7f);

            modal = Kalkir.At(Kalkir.Sheet("Station", root, 0.96f), 0.5f, 0f, 0f, 200f, 498f, 196f);
            Kalkir.AddPlanks(modal, 3, 14f, 10f);
            Kalkir.Nail(modal, 0.5f, 1f, 0f, -5f, 16f);
            modalLabel = Mono(modal, 14, Kalkir.Dim, 15f, 13f, 460f);
            Image seal = Kalkir.TL(Kalkir.Image("Seal", modal, Kalkir.Ring, Kalkir.Ink), 15f, 37f, 31f, 31f);
            modalSeal = Kalkir.Text("Letter", seal.transform, monoFont, 15, Kalkir.Ink, TextAnchor.MiddleCenter);
            Kalkir.Stretch(modalSeal);
            modalTitle = Head(modal, 28, Kalkir.Ink, 55f, 35f, 430f);
            modalRule = Kalkir.TL(Kalkir.Node("Rule", modal), 15f, 76f, 468f, 1f);
            Kalkir.Stretch(Kalkir.Box("Line", modalRule, Kalkir.Line));
            modalLine = Kalkir.TL(Kalkir.Text("Line", modal, monoFont, 16, Kalkir.Ink, TextAnchor.UpperLeft, true), 15f, 86f, 468f, 24f);
            modalNote = Kalkir.TL(Kalkir.Text("Note", modal, monoFont, 14, Kalkir.Dim, TextAnchor.UpperLeft, true), 15f, 110f, 468f, 40f);
            modalPickup = Kalkir.TL(Kalkir.Text("Pickup", modal, monoFont, 16, Kalkir.Teal, TextAnchor.UpperLeft, true), 15f, 132f, 468f, 24f);
            modalButton = Kalkir.TL(Kalkir.Node("Action", modal), 15f, 144f, 468f, 40f);
            modalButtonFill = Kalkir.Box("Fill", modalButton, Kalkir.Ink);
            Kalkir.Stretch(modalButtonFill);
            modalHold = Kalkir.TL(Kalkir.Box("Hold", modalButton, Kalkir.Teal), 0f, 0f, 0f, 40f);
            RectTransform key = Kalkir.TL(Kalkir.Node("Key", modalButton), 10f, 7f, 25f, 25f);
            Kalkir.Border(key, Kalkir.Paper);
            modalKey = Kalkir.Text("K", key, monoFont, 16, Kalkir.Paper, TextAnchor.MiddleCenter);
            Kalkir.Stretch(modalKey);
            modalKey.text = "E";
            modalAction = Mono(modalButton, 16, Kalkir.Paper, 44f, 10f, 410f);
        }

        private void BuildHints(Transform root)
        {
            // One key line along the bottom edge: wooden plank with cream text.
            Image stripImg = Kalkir.WoodBoard != null
                ? Kalkir.Image("KeyHintStrip", root, Kalkir.WoodBoard, Color.white)
                : Kalkir.Box("KeyHintStrip", root, new Color32(0x8C, 0x60, 0x39, 255));
            if (Kalkir.WoodBoard != null) stripImg.type = Image.Type.Sliced;
            RectTransform strip = stripImg.rectTransform;
            strip.anchorMin = strip.anchorMax = strip.pivot = new Vector2(0.5f, 0f);
            strip.anchoredPosition = new Vector2(0f, 8f);
            strip.sizeDelta = new Vector2(1020f, 40f);
            keyHint = Kalkir.Text("KeyHint", strip, monoFont, 15, Kalkir.WoodText, TextAnchor.MiddleCenter);
            keyHint.text = KeyHintText;
            Kalkir.Stretch(keyHint.rectTransform);

            // Flood status sits left of the top-right minimap (minimap is 300 wide at -36) so it clears Ecology at 16:10.
            flood = Kalkir.At(Kalkir.Sheet("Flood", root), 1f, 1f, -356f, -MarginY, 300f, 78f);
            Kalkir.AddPlanks(flood, 1, 10f, 6f);
            floodBar = Bar(flood, 0f, 0f, 4f, 78f, Kalkir.Teal);
            floodText = Kalkir.TL(Kalkir.Text("Line", flood, monoFont, 14, Kalkir.Ink, TextAnchor.UpperLeft, true), 14f, 9f, 278f, 62f);
            flood.gameObject.SetActive(false);

            // On-screen Geiger indicator sits above Survival (bottom-right) whenever biohazard cargo is carried.
            geigerChip = Kalkir.At(Kalkir.Sheet("GeigerChip", root, 0.95f), 1f, 0f, -MarginX, MarginY + 72f, 400f, 36f);
            Kalkir.AddPlanks(geigerChip, 1, 14f, 6f);
            Bar(geigerChip, 0f, 0f, 4f, 36f, Kalkir.Alarm);
            geigerText = Kalkir.TL(Kalkir.Text("Line", geigerChip, monoFont, 13, Kalkir.Alarm, TextAnchor.MiddleLeft), 16f, 3f, 368f, 30f);
            geigerChip.gameObject.SetActive(false);

            // Opening tutorial card: centered above the crosshair so it stays prominent without blocking aiming or Ecology.
            tutorialCard = Kalkir.At(Kalkir.Sheet("Tutorial", root, 0.95f), 0.5f, 0.5f, 0f, 145f, 440f, 120f);
            Kalkir.AddPlanks(tutorialCard, 2, 16f, 10f);
            Kalkir.Nail(tutorialCard, 0.5f, 1f, 0f, -4f, 16f);
            Bar(tutorialCard, 0f, 0f, 4f, 120f, Kalkir.Teal);
            tutorialTitle = Mono(tutorialCard, 14, Kalkir.Teal, 20f, 12f, 400f);
            tutorialLine = Kalkir.TL(Kalkir.Text("Line", tutorialCard, headingFont, 22, Kalkir.Ink, TextAnchor.UpperLeft, true), 20f, 34f, 400f, 52f);
            tutorialLine.lineSpacing = 0.9f;
            Mono(tutorialCard, 13, Kalkir.Dim, 20f, 92f, 400f).text = "[Backspace] Lewati";
            tutorialCard.gameObject.SetActive(false);
        }

        // Per frame, before the 30 Hz refresh: walking, Shift and Backspace are read as they happen.
        private void TickTutorial(RiverGameManager gm, KaliPlayerController who)
        {
            Vector3 here = who != null ? who.transform.position : Vector3.zero;
            float moved = who != null && tutorialPrevSet
                ? Vector2.Distance(new Vector2(here.x, here.z), new Vector2(tutorialPrev.x, tutorialPrev.z)) : 0f;
            tutorialPrev = here;
            tutorialPrevSet = who != null;
            if (who != null && who.IsShopOpen) tutorial.Notify(KaliTutorial.Milestone.Shop);
            if (gm == null || who == null || gm.State != KaliGameState.Playing || who.IsShopOpen) return;
            if (moved > 1f) moved = 0f; // a respawn or teleport is not walking
            tutorial.Tick(moved, KaliTutorial.ShiftHeld(), Time.unscaledDeltaTime);
            if (KaliTutorial.SkipPressed()) tutorial.Skip();
        }

        private void TutorialGrabbed(WasteClass waste, int count, Vector3 aimPoint) => tutorial.Notify(KaliTutorial.Milestone.Grabbed);

        private void TutorialDeposited(WasteClass waste, int count) => tutorial.Notify(KaliTutorial.Milestone.Deposited);

        public void RestartTutorial() => tutorial?.Reset();

        private void RefreshTutorial(RiverGameManager gm)
        {
            bool show = tutorial.Visible && gm.State == KaliGameState.Playing;
            tutorialCard.gameObject.SetActive(show);
            if (!show) return;
            tutorialTitle.text = tutorial.Counter;
            tutorialLine.text = tutorial.Line;
        }

        private void BuildMessages(Transform root, Transform over)
        {
            alert = new Alert();
            alert.root = Kalkir.At(Kalkir.Sheet("Alert0", root, 0.97f), 0.5f, 1f, 0f, -NoticeTop, 608f, 96f);
            Kalkir.AddPlanks(alert.root, 2, 14f, 8f);
            Transform alertBorder = alert.root.Find("Border");
            if (alertBorder != null) Kalkir.Tint((RectTransform)alertBorder, Kalkir.Alarm);
            RawImage strip = Kalkir.TL(Kalkir.Raw("Hatch", alert.root, Kalkir.Hatch, Kalkir.Fade(Kalkir.Alarm, 0.45f)), 1f, 1f, 8f, 94f);
            strip.uvRect = new Rect(0f, 0f, 8f / 6f, 94f / 6f);
            alert.title = Head(alert.root, 28, Kalkir.Alarm, 18f, 9f, 570f);
            alert.line = Mono(alert.root, 16, Kalkir.Ink, 18f, 46f, 575f);
            alert.note = Mono(alert.root, 14, Kalkir.Dim, 18f, 69f, 575f);
            alert.root.gameObject.SetActive(false);

            // Single off-center toast tucked under the top-right minimap (minimap ends at y = 272).
            toast = new Toast();
            toast.root = Kalkir.At(Kalkir.Sheet("Toast0", over, 0.95f), 1f, 1f, -36f, -292f, 360f, 56f);
            Kalkir.AddPlanks(toast.root, 1, 10f, 6f);
            toast.group = toast.root.gameObject.AddComponent<CanvasGroup>();
            toast.edge = Bar(toast.root, 0f, 0f, 4f, 56f, Kalkir.Teal);
            toast.text = Kalkir.TL(Kalkir.Text("Message", toast.root, monoFont, 14, Kalkir.Ink, TextAnchor.MiddleLeft, true), 16f, 10f, 330f, 36f);
            toast.root.gameObject.SetActive(false);
        }

        // ---------------------------------------------------------------- messages

        private static bool IsRedundantToast(string message)
        {
            return message.StartsWith("Setor ")
                || message.StartsWith("Kotak titip diangkut")
                || message.StartsWith("Pengepul borong")
                || message.StartsWith("Jual ")
                || message.StartsWith("Ganti ke ")
                || message.StartsWith("Butuh ")
                || message.StartsWith("Slot ")
                || message.StartsWith("Kargo penuh!")
                || message.StartsWith("Stamina renang menipis")
                || message.StartsWith("Stamina renang habis")
                || message.StartsWith("TENGGELAM!")
                || message.StartsWith("Biohazard Radioaktif di kargo");
        }

        private void PushToast(string message, bool danger)
        {
            if (string.IsNullOrEmpty(message) || canvas == null || toast == null) return;
            if (IsRedundantToast(message)) return;
            if (toast.left <= 0f || toast.message != message) { toast.group.alpha = 0f; fxToastIn = 0f; }
            toast.message = message;
            toast.text.text = message;
            float textH = Mathf.Max(24f, toast.text.preferredHeight);
            float boxH = Mathf.Max(52f, textH + 20f);
            toast.text.rectTransform.sizeDelta = new Vector2(330f, textH);
            toast.root.sizeDelta = new Vector2(360f, boxH);
            toast.edge.rectTransform.sizeDelta = new Vector2(4f, boxH);
            toast.edge.color = danger ? Kalkir.Alarm : Kalkir.Teal;
            toast.left = danger ? 5.5f : 4f;
            toast.root.gameObject.SetActive(true);
        }

        private void ClearToasts()
        {
            if (toast != null) toast.left = 0f;
        }

        private void RefreshToasts(float top, float dt)
        {
            if (toast == null) return;
            if (toast.left <= 0f) { toast.root.gameObject.SetActive(false); return; }
            toast.left -= dt;
            float target = Mathf.Clamp01(toast.left / 0.4f);
            toast.group.alpha = Mathf.MoveTowards(toast.group.alpha, target, dt * 6f);
            toast.root.localScale = Vector3.one * Mathf.Lerp(0.97f, 1f, toast.group.alpha);
            fxToastBase = new Vector2(-36f, -top);
            toast.root.anchoredPosition = fxToastBase;
        }

        // ---------------------------------------------------------------- per-frame motion

        // Entrance when a panel turns visible: alpha 0 -> 1 and 0.97 -> 1 scale over EntranceSeconds. Returns the scale to use.
        private static float FxEnter(RectTransform rt, ref bool was, ref float t, float dt)
        {
            bool on = rt.gameObject.activeSelf;
            if (on && !was) t = 0f;
            was = on;
            if (!on) return 1f;
            t = Mathf.Min(t + dt, Anim.EntranceSeconds);
            var group = rt.GetComponent<CanvasGroup>();
            if (group == null) // ponytail: panels get a non-blocking group only when they first animate
            {
                group = rt.gameObject.AddComponent<CanvasGroup>();
                group.blocksRaycasts = false;
                group.interactable = false;
            }
            group.alpha = Anim.EaseOutCubic(t / Anim.EntranceSeconds);
            return Anim.EntranceScaleAt(t / Anim.EntranceSeconds);
        }

        // Runs every frame after Refresh. Refresh sets targets; this writes absolute positions/scales from stored bases, so offsets never accumulate.
        private void FxTick(float dt)
        {
            if (canvas == null) return;

            // HP: the ghost drains from the value on screen when damage landed; lost cells show it; the card shakes.
            if (fxHpT < FxDrainSeconds)
            {
                fxHpT += dt;
                fxHpGhost = Mathf.Lerp(fxHpStart, fxHpReal, Anim.EaseOutCubic(fxHpT / FxDrainSeconds));
            }
            for (int i = 0; i < fxHpGhostCells.Length; i++) Width(fxHpGhostCells[i], 24.4f * Mathf.Clamp01(fxHpGhost * 10f - i));
            if (fxVitalShake < Anim.ShakeSeconds)
            {
                fxVitalShake += dt;
                vital.anchoredPosition = fxVitalBase + new Vector2(Anim.ShakeX(fxVitalShake), 0f);
            }

            // Money: the shown rupiah rolls to the real value; saldo shakes on a loss; a gain floats the delta chip up as it fades.
            if (fxMoneyT < FxRollSeconds)
            {
                fxMoneyT += dt;
                fxMoneyShown = Mathf.Lerp(fxMoneyFrom, fxMoneyTo, Anim.EaseOutCubic(fxMoneyT / FxRollSeconds));
                money.text = Kalkir.Rp(Mathf.RoundToInt(fxMoneyShown));
            }
            if (fxMoneyShake < Anim.ShakeSeconds)
            {
                fxMoneyShake += dt;
                money.rectTransform.anchoredPosition = fxMoneyBase + new Vector2(Anim.ShakeX(fxMoneyShake), 0f);
            }
            float fade = Mathf.Clamp01(deltaLeft / 0.5f); // same fade curve RefreshLedger uses for the chip alpha
            moneyDelta.rectTransform.anchoredPosition = fxDeltaBase + new Vector2(0f, fxDeltaGain ? FxDeltaRise * Anim.EaseOutCubic(1f - fade) : 0f);

            // Danger panels: entrance, escalation shake, geiger pulse.
            flood.localScale = Vector3.one * FxEnter(flood, ref fxFloodWas, ref fxFloodIn, dt);
            if (fxFloodShake < Anim.ShakeSeconds)
            {
                fxFloodShake += dt;
                flood.anchoredPosition = fxFloodBase + new Vector2(Anim.ShakeX(fxFloodShake), 0f);
            }
            float geigerScale = FxEnter(geigerChip, ref fxGeigerWas, ref fxGeigerIn, dt);
            fxGeigerPulseT = Mathf.Min(fxGeigerPulseT + dt, FxPulseSeconds);
            geigerChip.localScale = Vector3.one * geigerScale * (1f + fxGeigerAmp * (1f - Anim.EaseOutCubic(fxGeigerPulseT / FxPulseSeconds)));
            alert.root.localScale = Vector3.one * FxEnter(alert.root, ref fxAlertWas, ref fxAlertIn, dt);
            if (fxAlertShake < Anim.ShakeSeconds)
            {
                fxAlertShake += dt;
                alert.root.anchoredPosition = new Vector2(Anim.ShakeX(fxAlertShake), -NoticeTop);
            }

            // Toast: explicit eased entrance (alpha 0 -> 1, 0.97 -> 1, 16 px in from the right). Hold and fade stay in RefreshToasts.
            if (toast != null && toast.root.gameObject.activeSelf && fxToastIn < Anim.EntranceSeconds)
            {
                fxToastIn += dt;
                float p = Anim.EaseOutCubic(fxToastIn / Anim.EntranceSeconds);
                toast.group.alpha = p;
                toast.root.localScale = Vector3.one * Anim.EntranceScaleAt(fxToastIn / Anim.EntranceSeconds);
                toast.root.anchoredPosition = fxToastBase + new Vector2(FxToastSlide * (1f - p), 0f);
            }
        }

        // ---------------------------------------------------------------- refresh

        private const string KeyHintText = "[Shift] Lari · Tahan klik kiri: serok terus · [E] Interaksi · [M] Peta · [H] Panduan";

        public void Refresh(RiverGameManager gm, KaliPlayerController who, float dt)
        {
            Build();
            RefreshMenus(gm);
            bool visible = gm != null && who != null && !who.IsShopOpen && !KaliMinimap.IsExpanded && !gm.InIdleScenery
                           && (gm.State == KaliGameState.Playing || gm.State == KaliGameState.Paused);
            play.alpha = visible ? 1f : 0f;
            bool running = gm != null && (gm.State == KaliGameState.Playing || gm.State == KaliGameState.Paused);
            notices.alpha = running && !KaliMinimap.IsExpanded && !gm.InIdleScenery ? 1f : 0f;
            if (!visible)
            {
                // The shop covers the HUD, but its messages (why a purchase failed) still have to be read.
                RefreshToasts(who != null && who.IsShopOpen ? 28f : 292f, dt);
                return;
            }

            // The boat line lives here, not on the aim card: on the river there is nearly always trash to aim at.
            keyHint.text = who.IsStuckUnlocked && who.CanUnstuck ? "Terjebak? Tekan [Esc] -> Saya terjebak"
                : who.IsInBoat && !who.HasNearbyDermaga ? "WASD kemudikan · dekati dermaga mana saja untuk turun"
                : who.IsAboardExcavator ? "[W] maju ke arah pandang · [S] mundur · [A/D] belok · Klik: keruk · [E] turun"
                : who.IsAboardTruk ? "[W] gas · [S] rem/mundur · [A/D] belok · dekati stasiun untuk setor · [E] turun" : KeyHintText;
            RefreshSurvival(gm);
            RefreshEcology(gm);
            RefreshFlood(gm);
            RefreshTutorial(gm);
            RefreshLedger(gm, dt);
            aimAge += dt;
            AimAdvice advice = RefreshCentre(gm, who);
            RefreshRack(gm, who, advice);
            RefreshAlerts(gm, who);
            RefreshToasts(292f, dt);
            RefreshSpeech(who);
        }

        private void RefreshSurvival(RiverGameManager gm)
        {
            float health = Mathf.Clamp01(gm.playerHealth / Mathf.Max(1f, gm.maxPlayerHealth));
            if (health < fxHpReal) { fxHpStart = fxHpGhost; fxHpT = 0f; fxVitalShake = 0f; } // damage: ghost drains from what is shown, card shakes
            else if (health > fxHpReal) { fxHpGhost = fxHpStart = health; fxHpT = FxDrainSeconds; } // healing: no ghost
            fxHpReal = health;
            hp.text = Mathf.CeilToInt(gm.playerHealth).ToString();
            Color cell = health <= 0.4f || gm.IsDrowning ? Kalkir.Alarm : Kalkir.HpRed;
            for (int i = 0; i < hpCells.Length; i++)
            {
                hpCells[i].color = cell;
                Width(hpCells[i], 24.4f * Mathf.Clamp01(health * 10f - i));
            }

            bool swimming = gm.IsSwimming || gm.swimStamina < gm.SwimStaminaMax - 0.5f || gm.ExtraJossActive;
            swim.gameObject.SetActive(swimming);
            if (swimming)
            {
                bool low = gm.SwimStaminaNormalized <= LowStamina;
                swimLabel.text = gm.ExtraJossActive
                    ? $"STAMINA · EXTRA JOSS {Mathf.FloorToInt(gm.ExtraJossSecondsLeft / 60f)}:{Mathf.FloorToInt(gm.ExtraJossSecondsLeft % 60f):00}"
                    : "STAMINA RENANG";
                swimLabel.color = gm.ExtraJossActive ? Kalkir.Teal : Kalkir.Dim;
                swimValue.text = $"{Mathf.RoundToInt(gm.swimStamina)} / {Mathf.RoundToInt(gm.SwimStaminaMax)}";
                Width(swimFill, 360f * gm.SwimStaminaNormalized);
                swimFill.color = low ? Kalkir.Alarm : Kalkir.Teal;
            }
            vital.sizeDelta = new Vector2(400f, swimming ? 116f : 60f);
            geigerChip.anchoredPosition = new Vector2(-MarginX, MarginY + (swimming ? 128f : 72f));

            objectiveText.text = gm.CurrentObjective;
            float textHeight = Mathf.Clamp(objectiveText.preferredHeight, 28f, 96f); // the longest objectives wrap to three lines
            questRule.anchoredPosition = new Vector2(0f, -(34f + textHeight + 10f));
            quests.Clear();
            if (KaliQuestManager.Instance != null) KaliQuestManager.Instance.GetStatus(quests);
            float bottom = 34f + textHeight + 16f;
            questRule.gameObject.SetActive(quests.Count > 0);
            if (quests.Count > 0)
            {
                KaliQuestManager.QuestStatus q = quests[quests.Count - 1];
                questLabel.text = q.Offer ? "TUGAS TERDEKAT" : "TUGAS WARGA";
                questTitle.text = q.Title;
                questLine.text = q.Seconds >= 0f ? $"{q.Detail}  ·  {Mathf.CeilToInt(q.Seconds)} dtk" : q.Detail;
                bottom = 34f + textHeight + 10f + 34f + Mathf.Clamp(questLine.preferredHeight, 18f, 40f) + 16f;
            }
            objective.anchoredPosition = new Vector2(MarginX, -MarginY);
            objective.sizeDelta = new Vector2(390f, bottom);
        }

        private void RefreshEcology(RiverGameManager gm)
        {
            mountain.text = Mathf.CeilToInt(gm.gunungSampahHealth * 100f) + "%";
            Kalkir.TL(mountainFill, 26f, 108f, 184f * gm.gunungSampahHealth, 7f);
            mountainFill.uvRect = new Rect(0f, 0f, 184f * gm.gunungSampahHealth / 6f, 1f);
            bool storm = gm.isMonsoonStorm;
            bool soon = !storm && gm.monsoonCountdownRemaining <= RiverGameManager.StormWarningLeadSeconds;
            monsoonLabel.text = storm ? "BADAI REDA" : "MONSUN TIBA";
            monsoon.text = Kalkir.Clock(gm.monsoonCountdownRemaining);
            monsoon.color = storm || soon ? Kalkir.Alarm : Kalkir.WoodText;
            monsoonNote.text = storm ? "hujan deras" : soon ? "segera datang" : gm.currentWaterLevelY >= FloodShowY ? "air sungai naik" : "hujan belum turun";
            KaliDayNightCycle day = KaliDayNightCycle.Instance;
            clock.text = day != null ? "JAM " + day.ClockText : string.Empty;
        }

        private void RefreshFlood(RiverGameManager gm)
        {
            bool siren = gm.SiagaLevel <= 2;
            bool show = gm.currentWaterLevelY >= FloodShowY || gm.isMonsoonStorm || siren;
            flood.gameObject.SetActive(show);
            if (show)
            {
                bool alarm = siren || gm.IsSellLocked;
                if (alarm && !fxFloodAlarm) fxFloodShake = 0f; // shake once when the flood turns red
                fxFloodAlarm = alarm;
                string sirenPrefix = siren ? $"SIAGA {gm.SiagaLevel} · SIRINE BANJIR · " : string.Empty;
                floodText.text = sirenPrefix + $"Air +{Kalkir.Metres(gm.currentWaterLevelY, "0.0")} m · jual tutup di {Kalkir.Metres(gm.sellLockWaterY)} m · jebol di {Kalkir.Metres(gm.fatalFloodWaterY)} m. Serok sampah!";
                floodText.color = alarm ? Kalkir.Alarm : Kalkir.Ink;
                floodBar.color = alarm ? Kalkir.Alarm : Kalkir.Teal;
            }
            else fxFloodAlarm = false;

            bool geiger = gm.biohazardCargo > 0;
            geigerChip.gameObject.SetActive(geiger);
            if (geiger)
            {
                geigerText.text = gm.IsBiohazardDotActive
                    ? $"GEIGER B3 AKTIF · -{Kalkir.Metres(RiverGameManager.BiohazardDotPerSecond(gm.biohazardCargo), "0.0")} HP/dtk"
                    : $"GEIGER B3 AKTIF · aman {Kalkir.Clock(gm.BiohazardGraceRemaining)} → Karantina (K)";
                if (!gm.IsBiohazardDotActive) // countdown mode: pulse each time the shown second changes, harder in the last 10 s
                {
                    int sec = Mathf.CeilToInt((float)gm.BiohazardGraceRemaining);
                    if (sec != fxGeigerSec)
                    {
                        fxGeigerSec = sec;
                        fxGeigerPulseT = 0f;
                        fxGeigerAmp = sec <= 10 ? 0.07f : 0.04f;
                    }
                }
            }
        }

        private void RefreshLedger(RiverGameManager gm, float dt)
        {
            if (shownRupiah == int.MinValue) // first sight (or new run): no roll
            {
                fxMoneyFrom = fxMoneyShown = fxMoneyTo = gm.rupiah;
                fxMoneyT = FxRollSeconds;
            }
            else if (gm.rupiah != shownRupiah)
            {
                int delta = gm.rupiah - shownRupiah;
                moneyDelta.text = (delta > 0 ? "+" : "-") + Kalkir.Rp(Mathf.Abs(delta));
                moneyDelta.color = delta > 0 ? Kalkir.Teal : Kalkir.Alarm;
                deltaLeft = 2f;
                fxDeltaGain = delta > 0;
                if (delta < 0) fxMoneyShake = 0f; // loss: saldo shakes
                fxMoneyFrom = fxMoneyShown; // roll from the value on screen, not from the old real value
                fxMoneyTo = gm.rupiah;
                fxMoneyT = 0f;
            }
            shownRupiah = gm.rupiah;
            deltaLeft -= dt;
            moneyDelta.canvasRenderer.SetAlpha(Mathf.Clamp01(deltaLeft / 0.5f));
            money.text = Kalkir.Rp(gm.rupiah);
            bool showMat = gm.MaterialsMatter;
            bool showCrew = gm.crewLevel > 0;
            materialLine.enabled = showMat;
            materialLine.text = $"Plastik {gm.plastik} · APD {gm.apd} · Logam {gm.logam}";
            crewLine.enabled = showCrew;
            crewLine.text = KaliCrewWorkers.FormatHudLine(gm.crewLevel, gm.CrewStatusLabel);
            crewLine.color = gm.CrewStatusLabel == "aktif" ? Kalkir.WoodText : Kalkir.Alarm; // CrewActive is false while paused, so it read red
            crewLine.alignment = showMat ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
            crewLine.rectTransform.anchoredPosition = new Vector2(showMat ? 420f : 16f, -274f);
            crewLine.rectTransform.sizeDelta = new Vector2(showMat ? 232f : 636f, 22f);
            rack.sizeDelta = new Vector2(668f, (showMat || showCrew) ? 300f : 272f);
            KaliStorage.Holder holder = gm.CargoHolder;
            cargoLabel.text = "MUATAN · " + (holder == KaliStorage.Holder.Sack ? "KARUNG" : holder == KaliStorage.Holder.Sampan ? "SAMPAN"
                : holder == KaliStorage.Holder.Hands ? "TANGAN" : holder == KaliStorage.Holder.Gerobak ? "GEROBAK"
                : holder == KaliStorage.Holder.Truk ? "BAK TRUK" : "EKSKAVATOR");
            cargo.text = $"{gm.cargoCount} / {gm.cargoCapacity}";
            bool full = gm.cargoCount >= gm.cargoCapacity;
            cargo.color = full ? Kalkir.Alarm : Kalkir.Ink;
            cargoFill.color = full ? Kalkir.Alarm : Kalkir.Ink;
            Width(cargoFill, 408f * gm.cargoCount / Mathf.Max(1f, gm.cargoCapacity));
            int[] held = { gm.normalCargo, gm.medicalCargo, gm.biohazardCargo };
            for (int i = 0; i < 3; i++)
            {
                classCount[i].text = held[i].ToString();
                classLabel[i].enabled = held[i] < 10 || (i == 2 && held[i] < 100); // big loads: the icon names the class
            }
            trust.text = gm.IsTrustAuditPenaltyActive ? gm.communityTrust + " · sidak" : gm.IsTrustTrustedBonusActive ? gm.communityTrust + " · +15%" : gm.communityTrust.ToString();
            trust.color = gm.IsTrustAuditPenaltyActive ? Kalkir.Alarm : Kalkir.Ink;
        }

        private static string JobOf(ToolRole role) => role == ToolRole.Capit ? "Limbah medis" : role == ToolRole.Ganco ? "Drum berbahaya"
            : "Normal · angkat banyak";

        public Texture2D IconFor(int index) => index >= 1 && index <= toolIcons.Length ? toolIcons[index - 1] : null;

        private void RefreshRack(RiverGameManager gm, KaliPlayerController who, AimAdvice advice)
        {
            for (int i = 0; i < cards.Length; i++)
            {
                Card card = cards[i];
                int index = gm.hotbar[i];
                bool owned = index > 0;
                bool active = owned && i == gm.activeSlot;
                bool suggested = advice.Show && advice.SwitchSlot == i && owned && !active;
                card.root.anchoredPosition = new Vector2(8f + i * (212f + 8f), -(owned ? 164f : 160f));
                card.fill.color = Kalkir.WoodPaper != null
                    ? new Color(1f, 1f, 1f, owned ? 1f : 0.72f)
                    : (active ? Kalkir.Cream : owned ? Kalkir.Fade(Kalkir.Paper, 0.9f) : Kalkir.Fade(Kalkir.Track, 0.35f));
                card.border.gameObject.SetActive(Kalkir.WoodPaper == null && owned);
                Kalkir.Tint(card.border, active ? Kalkir.Ink : Kalkir.Line);
                card.dashed.gameObject.SetActive(Kalkir.WoodPaper == null && !owned);
                card.suggested.gameObject.SetActive(suggested);
                card.tag.enabled = suggested;
                int shown = owned ? index : FirstOfRole((ToolRole)i);
                card.icon.texture = IconFor(shown);
                card.icon.enabled = card.icon.texture != null;
                card.icon.color = Kalkir.Fade(Kalkir.Ink, owned ? 1f : 0.3f);
                card.keyBox.color = active ? Kalkir.Ink : Color.clear;
                card.key.color = active ? Kalkir.Paper : owned ? Kalkir.Ink : Kalkir.Dim;
                card.role.color = card.item.color = owned ? Kalkir.Ink : Kalkir.Dim;
                card.item.text = owned ? ToolCatalog.GetTool(index).DisplayName : "Belum punya";
                card.job.text = JobOf((ToolRole)i);
                card.bar.enabled = active;
                card.strike.enabled = owned && KaliRiverSweeper.Rigging.KaliCat.HandsBusy;
                Width(card.bar, 207.75f * (active ? who.ScoopCooldownProgress : 0f));
            }
            ToolDefinition tool = gm.EquippedTool;
            bool cooled = who.ScoopCooldownProgress >= 1f;
            ready.text = cooled ? "Siap" : "Jeda";
            ready.color = cooled ? Kalkir.WoodText : Kalkir.Dim;
            reach.text = $"Jangkauan {Kalkir.Metres(gm.ScoopReach(who.IsInBoat), "0.0")} m · Maks. {tool.BatchCount}/klik";
        }

        private static int FirstOfRole(ToolRole role)
        {
            foreach (ToolDefinition tool in ToolCatalog.AllTools)
                if (tool.Role == role) return tool.Index;
            return 0;
        }

        // ---------------------------------------------------------------- centre: station sheet or one card

        private AimAdvice RefreshCentre(RiverGameManager gm, KaliPlayerController who)
        {
            var none = new AimAdvice { SwitchSlot = -1 };
            // A dock's sheet is small and sits low, so it never hides the aim card; a station's sheet takes the centre.
            modal.gameObject.SetActive(who.HasNearbyHub || who.HasNearbyDermaga);
            if (modal.gameObject.activeSelf) RefreshModal(gm, who);

            if (who.HoldLabel != null && !who.IsSellHolding)
            {
                ShowCard(null, who.HoldLabel, null, "Tahan terus…", null, false, who.HoldProgress);
                return none;
            }
            if (who.HasNearbyHub && !who.CanUnloadExcavatorHere(gm))
            {
                aim.gameObject.SetActive(false);
                return none;
            }
            string prompt = PromptFor(gm, who);
            if (prompt != null)
            {
                ShowPrompt(prompt);
                return none;
            }
            // The advisor scans the river; ten times a second is enough.
            if (aimAge >= 0.1f || !Application.isPlaying)
            {
                aimAge = 0f;
                lastAdvice = KaliAimAdvisor.Evaluate(gm, KaliBundleField.Instance, who.AimPoint, who.transform.position, who.IsInBoat);
            }
            AimAdvice advice = lastAdvice;
            if (!advice.Show || who.IsFreeCam || !KaliSettings.ShowTrashLabels)
            {
                string boom = MachinePrompt(gm, who);
                if (boom != null) ShowPrompt(boom);
                else aim.gameObject.SetActive(false);
                return KaliSettings.ShowTrashLabels ? none : advice;
            }
            int icon = advice.Jammed ? 3 : advice.Class == WasteClass.Medical ? 1 : advice.Class == WasteClass.Biohazard ? 2 : 0;
            string key = advice.SwitchSlot >= 0 && advice.Blocked ? (advice.SwitchSlot + 1).ToString() : null;
            ShowCard(icon < wasteIcons.Length ? wasteIcons[icon] : null, advice.Title, key, advice.Action, advice.Detail, advice.Blocked, -1f);
            return advice;
        }

        private void ShowPrompt(string prompt)
        {
            // "Title\n[E] first action\n[R] second action": two key rows of equal weight under one title (warung seller).
            string[] lines = prompt.Split('\n');
            if (lines.Length == 4 && KeyOf(lines[1]) != null && KeyOf(lines[2]) != null && KeyOf(lines[3]) != null)
            {
                ShowCard(null, lines[0], KeyOf(lines[1]), lines[1].Substring(4), null, false, -1f, KeyOf(lines[2]), lines[2].Substring(4),
                    KeyOf(lines[3]), lines[3].Substring(4));
                return;
            }
            // "Title\n[E] action\nnote": one key row and a line of detail under it (the tame cat)
            if (lines.Length == 3 && KeyOf(lines[1]) != null && KeyOf(lines[2]) == null)
            {
                ShowCard(null, lines[0], KeyOf(lines[1]), lines[1].Substring(4), lines[2], false, -1f);
                return;
            }
            if (lines.Length == 3 && KeyOf(lines[1]) != null && KeyOf(lines[2]) != null)
            {
                ShowCard(null, lines[0], KeyOf(lines[1]), lines[1].Substring(4), null, false, -1f, KeyOf(lines[2]), lines[2].Substring(4));
                return;
            }
            bool keyed = prompt.StartsWith("[E] ");
            ShowCard(null, keyed ? prompt.Substring(4) : prompt, keyed ? "E" : null, keyed ? "Tekan E" : null, null, false, -1f);
        }

        // "[E] text" -> "E"
        private static string KeyOf(string line) => line.Length > 4 && line[0] == '[' && line[2] == ']' && line[3] == ' ' ? line.Substring(1, 1) : null;

        private string PromptFor(RiverGameManager gm, KaliPlayerController who)
        {
            if (gm.State != KaliGameState.Playing || who.IsInBoat) return null;
            if (who.CanUnloadExcavatorHere(gm)) return "[E] Ambil muatan ekskavator"; // E unloads before the hub and the egg
            string egg = eggs != null ? eggs.PromptFor(who.transform.position) : null;
            if (egg != null && egg.StartsWith("[E]")) return egg; // E handles the egg before the machine
            string machine = !who.IsAboardExcavator && who.CanBoardExcavator(gm)
                ? (gm.ExcavatorLoad > 0 ? "[E] Naik ekskavator (muatanmu penuh, setor dulu)" : "[E] Naik ekskavator")
                : null;
            if (machine != null) return machine;
            string truk = who.TrukPrompt(gm);
            if (truk != null) return truk;
            if (KaliRiverSweeper.Rigging.KaliCat.TryGetPrompt(who.transform, out string cat)) return cat;   // JC 10 Dec
            if (!who.IsSwimming && KaliNpcInteractable.TryGetPrompt(who.transform, out string talk)) return talk;
            return egg;
        }

        private static string MachinePrompt(RiverGameManager gm, KaliPlayerController who)
        {
            KaliDropBoxManager boxes = KaliDropBoxManager.Instance;
            if (boxes == null || boxes.trashBoomProp == null || who.IsInBoat
                || Vector3.Distance(who.transform.position, boxes.trashBoomProp.position) >= 12f) return null;
            return gm.trashBoomActive
                ? $"Trash Boom aktif: +{Kalkir.Rp(RiverGameManager.BoomPayoutRupiah)} tiap {RiverGameManager.BoomIntervalSeconds:0} dtk"
                : "Trash Boom otomatis: beli di Kopdes";
        }

        private void ShowCard(Texture icon, string title, string key, string action, string detail, bool blocked, float hold,
            string key2 = null, string action2 = null, string key3 = null, string action3 = null)
        {
            // JC 10 Dec: with the cat in the arms the card sits low, above the hotbar, off the middle of the view
            bool low = KaliRiverSweeper.Rigging.KaliCat.HandsBusy;
            aim.anchorMin = aim.anchorMax = new Vector2(0.5f, low ? 0f : 0.5f);
            aim.pivot = new Vector2(0.5f, low ? 0f : 1f);
            aim.anchoredPosition = new Vector2(0f, low ? CardLowY : -44f);
            bool third = key3 != null;
            aimKey3.gameObject.SetActive(third);
            aimKeyText3.text = key3 ?? string.Empty;
            aimAction3.text = action3 ?? string.Empty;
            bool second = key2 != null;
            aimKey2.gameObject.SetActive(second);
            aimKeyText2.text = key2 ?? string.Empty;
            aimAction2.text = action2 ?? string.Empty;
            aim.gameObject.SetActive(true);
            aimEdge.gameObject.SetActive(blocked);
            aimIcon.texture = icon;
            aimIcon.enabled = icon != null;
            aimIcon.color = blocked ? Kalkir.Alarm : Kalkir.Ink;
            aimTitle.text = title;
            aimTitle.color = blocked ? Kalkir.Alarm : Kalkir.Ink;
            float titleX = icon != null ? 52f : 18f;
            aimTitle.rectTransform.anchoredPosition = new Vector2(titleX, -11f);
            aimKey.gameObject.SetActive(key != null);
            aimKeyText.text = key ?? string.Empty;
            float actionX = key != null ? 50f : 18f;
            aimAction.rectTransform.anchoredPosition = new Vector2(actionX, -49f);
            aimAction.text = action ?? string.Empty;
            aimDetail.text = detail ?? string.Empty;
            holdTrack.gameObject.SetActive(hold >= 0f);
            if (hold >= 0f) Width(holdFill, 224f * hold);

            float width = Mathf.Max(titleX + aimTitle.preferredWidth, actionX + aimAction.preferredWidth, 18f + aimDetail.preferredWidth,
                second ? 50f + aimAction2.preferredWidth : 0f, third ? 50f + aimAction3.preferredWidth : 0f) + 22f;
            float height = 52f;
            if (!string.IsNullOrEmpty(action)) height = 84f;
            if (second) height = 118f;
            if (third) height = 152f;
            if (!string.IsNullOrEmpty(detail)) height = 110f;
            if (hold >= 0f) height = 104f;
            aim.sizeDelta = new Vector2(Mathf.Clamp(width, 280f, 640f), height);
        }

        private void RefreshModal(RiverGameManager gm, KaliPlayerController who)
        {
            string label, letter, title, line, note = string.Empty, pickup = string.Empty, action;
            bool enabled = true;
            if (!who.HasNearbyHub)
            {
                label = "DERMAGA";
                letter = "D";
                title = who.NearbyDermagaName;
                bool aboard = who.NearbyDermagaIsInBoat;
                int stored = aboard ? 0 : gm.BoatLoad;
                bool unload = stored > 0 && gm.cargoCount < gm.cargoCapacity;
                line = aboard ? "Merapat untuk turun ke darat." : stored > 0 ? $"Sampan masih memuat {stored} sampah." : "Turun ke sungai dan naik perahu.";
                if (stored > 0 && !unload) note = "Muatanmu penuh. Setor dulu, lalu ambil sisanya.";
                action = aboard ? "Turun ke darat" : unload ? "Ambil muatan sampan" : "Naik perahu";
            }
            else if (who.NearbyIsKopdes)
            {
                label = "KOPERASI DESA";
                letter = "KD";
                title = who.NearbyHubName;
                line = "Alat, karung, sampan dan mesin otomatis.";
                action = "Buka toko";
            }
            else if (who.NearbyStationType == DiscardStationType.GudangPengepul)
            {
                label = "GUDANG PENGEPUL";
                letter = "P";
                title = "Jual semua (harga murah)";
                string[] preview = gm.GetDepositPreview(DiscardStationType.GudangPengepul).Split('\n');
                line = preview[0];
                note = preview.Length > 1 ? preview[1] : string.Empty;
                action = "Tahan · Jual semua";
                enabled = gm.cargoCount > 0;
            }
            else
            {
                DiscardStationType station = who.NearbyStationType;
                KaliDropBoxManager boxes = KaliDropBoxManager.Instance;
                bool box = who.NearbyHubName.StartsWith("Kotak ");
                int mine = station == DiscardStationType.PosMedisB3 ? 1 : station == DiscardStationType.KarantinaBiohazard ? 2 : 0;
                int[] held = { gm.normalCargo, gm.medicalCargo, gm.biohazardCargo };
                string[] classes = { "Normal", "Medis", "Bio" };
                string[] homes = { "Bank Sampah", "Pos Medis", "Karantina" };
                letter = mine == 1 ? "M" : mine == 2 ? "K" : "B";
                label = box ? "KOTAK TITIP" : "STASIUN";
                title = RiverGameManager.StationName(station);
                int qty = held[mine];
                if (gm.IsSellLocked)
                {
                    line = "Jual ditutup: air di atas 1,85 m.";
                    note = "Gudang Pengepul tetap buka.";
                    enabled = station == DiscardStationType.PosMedisB3 && gm.playerHealth < gm.maxPlayerHealth;
                }
                else
                {
                    WasteClass wc = mine == 1 ? WasteClass.Medical : mine == 2 ? WasteClass.Biohazard : WasteClass.Normal;
                    int pay = (int)System.Math.Round(qty * KaliStorage.PayPerBundle(wc, gm.communityTrust, gm.IsTrustAuditPenaltyActive));
                    line = qty <= 0 ? $"Tidak ada muatan {classes[mine]}."
                        : box ? $"{qty} {classes[mine]} · kotak bayar {Kalkir.Rp(Mathf.RoundToInt(pay * RiverGameManager.DropBoxPayShare))} (70%) saat diangkut"
                        : $"{qty} {classes[mine]} · dibayar {Kalkir.Rp(pay)}";
                    for (int i = 0; i < 3; i++)
                        if (i != mine && held[i] > 0) note += (note.Length > 0 ? "\n" : "") + $"{held[i]} {classes[i]} tetap dibawa → {homes[i]}";
                    enabled = qty > 0 || (station == DiscardStationType.PosMedisB3 && gm.playerHealth < gm.maxPlayerHealth);
                }
                // Pickup timing is shown only here, while standing at the box.
                if (box && boxes != null && boxes.TryGetStatus(who.NearbyHubName, out int waiting, out float seconds))
                    pickup = $"Petugas datang {Kalkir.Clock(seconds)} · {waiting} {classes[mine]} menunggu";
                bool triage = station == DiscardStationType.PosMedisB3 && (gm.IsSellLocked || qty <= 0);
                action = triage ? (enabled ? "Berobat darurat · +10 HP" : "Jual ditutup")
                    : gm.IsSellLocked ? "Jual ditutup" : qty <= 0 ? "Setor"
                    : box ? $"Masukkan {qty} {classes[mine]}" : $"Setor {qty} {classes[mine]}";
            }

            modalLabel.text = label;
            modalSeal.text = letter;
            modalTitle.text = title;
            modalLine.text = line;
            float y = 86f + Mathf.Max(22f, modalLine.preferredHeight) + 2f;
            modalNote.text = note;
            modalNote.rectTransform.anchoredPosition = new Vector2(15f, -y);
            if (note.Length > 0) y += modalNote.preferredHeight + 6f;
            modalPickup.text = pickup;
            modalPickup.rectTransform.anchoredPosition = new Vector2(15f, -(y + 2f));
            if (pickup.Length > 0) y += 28f;
            y += 8f;
            modalButton.anchoredPosition = new Vector2(15f, -y);
            modalButtonFill.color = enabled ? Kalkir.Ink : Kalkir.Fade(Kalkir.Dim, 0.55f);
            modalAction.text = action;
            Width(modalHold, who.IsSellHolding ? 468f * who.HoldProgress : 0f);
            modal.sizeDelta = new Vector2(498f, y + 40f + 13f);
        }

        // ---------------------------------------------------------------- alerts and speech

        private void RefreshAlerts(RiverGameManager gm, KaliPlayerController who)
        {
            void Show(string title, string line, string note)
            {
                if (title != fxAlertTitle) { fxAlertTitle = title; fxAlertShake = 0f; } // shake once per new danger message
                alert.title.text = title;
                alert.line.text = line;
                alert.note.text = note ?? string.Empty;
                alert.root.sizeDelta = new Vector2(608f, string.IsNullOrEmpty(note) ? 76f : 96f);
                alert.root.anchoredPosition = new Vector2(0f, -NoticeTop);
                alert.root.gameObject.SetActive(true);
            }

            if (gm.IsDrowning || (gm.IsSwimming && gm.SwimStaminaNormalized <= LowStamina))
            {
                Show(gm.IsDrowning ? "Tenggelam! — naik ke darat" : "Stamina menipis — naik ke darat", "Berenang ke tepi terdekat.",
                    gm.IsSellLocked ? "Jual ditutup: Gudang Pengepul tetap buka." : null);
            }
            else if (gm.biohazardCargo > 0 && !who.IsInBoat)
            {
                if (gm.IsBiohazardDotActive)
                    Show("Paparan biohazard!", $"-{Kalkir.Metres(RiverGameManager.BiohazardDotPerSecond(gm.biohazardCargo), "0.0")} HP per detik", "Setor drum ke Karantina (K).");
                else
                    Show("Membawa drum biohazard", $"Aman selama {Kalkir.Clock(gm.BiohazardGraceRemaining)}", "Setor ke Karantina (K) sebelum waktu habis.");
            }
            else if (gm.IsSellLocked)
            {
                Show("Jual ditutup — air di atas 1,85 m", "Gudang Pengepul tetap buka.", "Tahan Q di daratan tinggi untuk membuang muatan.");
            }
            else
            {
                alert.root.gameObject.SetActive(false);
                fxAlertTitle = null;
            }
        }

        private void RefreshSpeech(KaliPlayerController who)
        {
            speech.Clear();
            KaliNpcInteractable.GetSpeech(speech);
            if (cam == null) cam = Camera.main;
            while (bubbles.Count < speech.Count)
            {
                RectTransform sheet = Kalkir.Sheet("Bubble", bubbleLayer, 0.95f);
                sheet.anchorMin = sheet.anchorMax = Vector2.zero;
                sheet.pivot = new Vector2(0.5f, 0f);
                Text words = Kalkir.Text("Words", sheet, monoFont, 14, Kalkir.Ink, TextAnchor.MiddleCenter, true);
                Kalkir.Stretch(words, 10f, 6f, 10f, 6f);
                bubbles.Add((sheet, words));
            }
            var layer = bubbleLayer.rect.size;
            for (int i = 0; i < bubbles.Count; i++)
            {
                bool used = i < speech.Count && cam != null;
                Vector3 view = used ? cam.WorldToViewportPoint(speech[i].at) : Vector3.zero;
                used = used && view.z > 0f && view.z < 30f;
                bubbles[i].root.gameObject.SetActive(used);
                if (!used) continue;
                bubbles[i].text.text = speech[i].words;
                bubbles[i].root.sizeDelta = new Vector2(300f, 60f);
                bubbles[i].root.sizeDelta = new Vector2(300f, Mathf.Max(36f, bubbles[i].text.preferredHeight + 14f));
                bubbles[i].root.anchoredPosition = new Vector2(view.x * layer.x, view.y * layer.y);
            }
        }
    }
}
