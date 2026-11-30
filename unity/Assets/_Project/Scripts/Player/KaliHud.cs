using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using KaliRiverSweeper.Core;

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

        private const float LowStamina = 0.25f;
        private const float RefreshSeconds = 1f / 30f;
        private float pending, aimAge;
        private AimAdvice lastAdvice;

        private sealed class Card
        {
            public RectTransform root, border, dashed, suggested;
            public Image fill, keyBox, bar;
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

        private Canvas canvas;
        private CanvasGroup play, notices;
        private RiverGameManager subscribed;
        private KaliPlayerController player;
        private Camera cam;
        private float nextPlayerLookup;

        // survival + objective
        private RectTransform vital, objective, helpChip, swim;
        private Text hp, level, siaga, swimValue, objectiveText, questTitle, questLine, questLabel;
        private Image[] hpCells;
        private Image waterFill, waterTip, swimFill;
        private readonly Text[] markValue = new Text[3];
        private RectTransform questRule;
        // ecology
        private Text mountain, clarity, monsoonLabel, monsoon, monsoonNote, clock;
        private RawImage mountainFill;
        private Image clarityFill;
        // ledger
        private Text money, moneyDelta, cargoLabel, cargo, trust;
        private Image cargoFill;
        private readonly Text[] classCount = new Text[3];
        private readonly Text[] classLabel = new Text[3];
        private int shownRupiah = int.MinValue;
        private float deltaLeft;
        // rack
        private readonly Card[] cards = new Card[RiverGameManager.HotbarSize];
        private Text ready, reach;
        // centre
        private RectTransform crosshair, aim, aimEdge, aimKey, holdTrack;
        private RawImage aimIcon;
        private Text aimTitle, aimKeyText, aimAction, aimDetail;
        private Image holdFill;
        private RectTransform modal, modalRule, modalButton;
        private Text modalLabel, modalSeal, modalTitle, modalLine, modalNote, modalPickup, modalKey, modalAction;
        private Image modalHold, modalButtonFill;
        // alerts, toasts, speech
        private readonly Alert[] alerts = new Alert[2];
        private readonly Toast[] toasts = new Toast[3];
        private readonly List<(Vector3 at, string words)> speech = new List<(Vector3, string)>();
        private readonly List<(RectTransform root, Text text)> bubbles = new List<(RectTransform, Text)>();
        private RectTransform bubbleLayer;
        private readonly List<KaliQuestManager.QuestStatus> quests = new List<KaliQuestManager.QuestStatus>();
        private KaliEasterEggKeeper eggs;

        private void Start() => Build();

        private void OnDisable() => Subscribe(null);

        private void Subscribe(RiverGameManager gm)
        {
            if (gm == subscribed) return;
            if (subscribed != null)
            {
                subscribed.OnHazardOrAlert -= PushToast;
                subscribed.OnRunReset -= ClearToasts;
            }
            subscribed = gm;
            shownRupiah = int.MinValue;
            if (gm != null)
            {
                gm.OnHazardOrAlert += PushToast;
                gm.OnRunReset += ClearToasts;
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
            pending += Time.unscaledDeltaTime;
            if (pending < RefreshSeconds) return; // 30 Hz is smooth for bars and spares per-frame text work
            Refresh(subscribed, player, pending);
            pending = 0f;
        }

        // ---------------------------------------------------------------- build

        public void Build()
        {
            if (canvas != null) return;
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
            BuildLedger(root);
            BuildRack(root);
            BuildCentre(root);
            Canvas top = Kalkir.NewCanvas("Canvas_KaliNotices", transform, 25); // above the shop (20), below the report (30)
            notices = top.gameObject.AddComponent<CanvasGroup>();
            notices.blocksRaycasts = false;
            notices.interactable = false;
            BuildMessages(root, top.transform);
            BuildMenus();
        }

        private Text Mono(Transform parent, int size, Color color, float x, float y, float w, TextAnchor anchor = TextAnchor.UpperLeft, bool wrap = false) =>
            Kalkir.TL(Kalkir.Text("T", parent, monoFont, size, color, anchor, wrap), x, y, w, size + 8);

        private Text Head(Transform parent, int size, Color color, float x, float y, float w, TextAnchor anchor = TextAnchor.UpperLeft) =>
            Kalkir.TL(Kalkir.Text("H", parent, headingFont, size, color, anchor), x, y, w, size + 8);

        private static Image Bar(Transform parent, float x, float y, float w, float h, Color color) =>
            Kalkir.TL(Kalkir.Box("Bar", parent, color), x, y, w, h);

        private static void Width(Graphic bar, float w) => ((RectTransform)bar.transform).sizeDelta = new Vector2(Mathf.Max(0f, w), ((RectTransform)bar.transform).sizeDelta.y);

        private void BuildSurvival(Transform root)
        {
            vital = Kalkir.TL(Kalkir.Sheet("Survival", root), 36f, 32f, 377f, 165f);
            Kalkir.Tape(vital, 0f, 1f, 42f, 0f, 6f);
            Mono(vital, 14, Kalkir.Dim, 16f, 20f, 30f).text = "HP";
            hp = Mono(vital, 26, Kalkir.Ink, 46f, 12f, 50f);
            hpCells = new Image[10];
            for (int i = 0; i < 10; i++)
            {
                Bar(vital, 98f + i * 26.4f, 23f, 23.4f, 10f, Kalkir.Track);
                hpCells[i] = Bar(vital, 98f + i * 26.4f, 23f, 23.4f, 10f, Kalkir.Ink);
            }
            Bar(vital, 16f, 49f, 345f, 1f, Kalkir.Line);
            Mono(vital, 14, Kalkir.Dim, 16f, 65f, 34f).text = "AIR";
            level = Mono(vital, 21, Kalkir.Ink, 52f, 59f, 150f);
            siaga = Mono(vital, 16, Kalkir.Ink, 241f, 63f, 120f, TextAnchor.UpperRight);

            const float x0 = 22f, span = 333f, y = 108f;
            Bar(vital, x0, y, span, 1f, Kalkir.Ink);
            for (int i = 0; i <= 12; i++) Bar(vital, x0 + span * i / 12.25f, y - 4f, 1f, 4f, Kalkir.Line);
            foreach (float mark in new[] { 1.40f, 1.85f, 2.45f }) Bar(vital, x0 + span * mark / 2.45f - 1f, y - 6f, 1f, 12f, Kalkir.Ink);
            waterFill = Bar(vital, x0, y - 4f, 0f, 4f, Kalkir.Teal);
            waterTip = Bar(vital, x0, y - 9f, 7f, 7f, Kalkir.Teal);
            waterTip.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            waterTip.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            string[] names = { "Meluap", "Jual ditutup", "Batas fatal" };
            string[] values = { "1,40 m", "1,85 m", "2,45 m" };
            for (int i = 0; i < 3; i++)
            {
                float mx = 16f + i * 116f;
                Bar(vital, mx, 118f, 1f, 35f, Kalkir.Line);
                markValue[i] = Mono(vital, 14, Kalkir.Ink, mx + 7f, 117f, 106f);
                markValue[i].text = values[i];
                Mono(vital, 13, Kalkir.Dim, mx + 7f, 136f, 106f).text = names[i];
            }

            swim = Kalkir.TL(Kalkir.Node("Swim", vital), 0f, 160f, 377f, 50f);
            Bar(swim, 16f, 0f, 345f, 1f, Kalkir.Line);
            Mono(swim, 14, Kalkir.Dim, 16f, 9f, 200f).text = "STAMINA RENANG";
            swimValue = Mono(swim, 16, Kalkir.Ink, 241f, 8f, 120f, TextAnchor.UpperRight);
            Bar(swim, 16f, 34f, 345f, 7f, Kalkir.Track);
            swimFill = Bar(swim, 16f, 34f, 345f, 7f, Kalkir.Ink);

            objective = Kalkir.TL(Kalkir.Sheet("Objective", root), 36f, 214f, 377f, 144f);
            Mono(objective, 14, Kalkir.Dim, 16f, 13f, 200f).text = "TUJUAN SAAT INI";
            objectiveText = Kalkir.TL(Kalkir.Text("Objective", objective, headingFont, 24, Kalkir.Ink, TextAnchor.UpperLeft, true), 16f, 32f, 345f, 96f);
            objectiveText.lineSpacing = 0.9f;
            questRule = Kalkir.TL(Kalkir.Node("Quest", objective), 0f, 74f, 377f, 66f);
            Bar(questRule, 16f, 0f, 345f, 1f, Kalkir.Line);
            questLabel = Mono(questRule, 14, Kalkir.Dim, 16f, 11f, 150f);
            questTitle = Mono(questRule, 16, Kalkir.Ink, 151f, 10f, 210f, TextAnchor.UpperRight);
            questLine = Kalkir.TL(Kalkir.Text("Progress", questRule, monoFont, 14, Kalkir.Ink, TextAnchor.UpperLeft, true), 16f, 36f, 345f, 40f);

            helpChip = Kalkir.TL(Kalkir.Sheet("HelpChip", root, 0.85f), 36f, 372f, 132f, 30f);
            Mono(helpChip, 14, Kalkir.Ink, 0f, 6f, 132f, TextAnchor.UpperCenter).text = "[H] Panduan";
        }

        private void BuildEcology(Transform root)
        {
            RectTransform sheet = Kalkir.TL(Kalkir.Sheet("Ecology", root), 656f, 32f, 608f, 95f);
            Bar(sheet, 207f, 0f, 1f, 95f, Kalkir.Line);
            Bar(sheet, 414f, 0f, 1f, 95f, Kalkir.Line);
            Mono(sheet, 14, Kalkir.Dim, 16f, 9f, 180f).text = "GUNUNG SAMPAH";
            mountain = Mono(sheet, 25, Kalkir.Ink, 16f, 28f, 180f);
            Bar(sheet, 16f, 66f, 175f, 6f, Kalkir.Track);
            mountainFill = Kalkir.TL(Kalkir.Raw("Load", sheet, Kalkir.Hatch, Kalkir.Ink), 16f, 66f, 175f, 6f);
            Mono(sheet, 14, Kalkir.Dim, 223f, 9f, 180f).text = "KEJERNIHAN";
            clarity = Mono(sheet, 25, Kalkir.Ink, 223f, 28f, 180f);
            Bar(sheet, 223f, 66f, 175f, 6f, Kalkir.Track);
            clarityFill = Bar(sheet, 223f, 66f, 175f, 6f, Kalkir.Teal);
            monsoonLabel = Mono(sheet, 14, Kalkir.Dim, 430f, 9f, 170f);
            clock = Mono(sheet, 14, Kalkir.Dim, 430f, 37f, 164f, TextAnchor.UpperRight); // level with the countdown
            clock.name = "Clock";
            monsoon = Mono(sheet, 25, Kalkir.Ink, 430f, 28f, 170f);
            monsoonNote = Mono(sheet, 14, Kalkir.Dim, 430f, 63f, 170f);
        }

        private void BuildLedger(Transform root)
        {
            RectTransform sheet = Kalkir.At(Kalkir.Sheet("Ledger", root), 1f, 1f, -36f, -288f, 300f, 166f);
            Mono(sheet, 14, Kalkir.Dim, 13f, 16f, 60f).text = "KAS";
            money = Head(sheet, 32, Kalkir.Ink, 87f, 5f, 200f, TextAnchor.UpperRight);
            moneyDelta = Mono(sheet, 16, Kalkir.Teal, 52f, 16f, 100f);
            Bar(sheet, 13f, 48f, 274f, 1f, Kalkir.Line);
            cargoLabel = Mono(sheet, 14, Kalkir.Dim, 13f, 58f, 190f);
            cargo = Mono(sheet, 16, Kalkir.Ink, 167f, 57f, 120f, TextAnchor.UpperRight);
            Bar(sheet, 13f, 81f, 274f, 7f, Kalkir.Track);
            cargoFill = Bar(sheet, 13f, 81f, 0f, 7f, Kalkir.Ink);
            string[] names = { "Normal", "Medis", "Bio" };
            for (int i = 0; i < 3; i++)
            {
                float x = 13f + i * 94f;
                if (i > 0) Bar(sheet, x - 6f, 97f, 1f, 18f, Kalkir.Line);
                RawImage icon = Kalkir.TL(Kalkir.Raw("Icon", sheet, i < wasteIcons.Length ? wasteIcons[i] : null, Kalkir.Ink), x, 96f, 19f, 19f);
                icon.enabled = icon.texture != null;
                classLabel[i] = Mono(sheet, 13, Kalkir.Ink, x + 22f, 98f, 50f);
                classLabel[i].text = names[i];
                classCount[i] = Mono(sheet, 15, Kalkir.Ink, x + 38f, 96f, 48f, TextAnchor.UpperRight);
            }
            Bar(sheet, 13f, 126f, 274f, 1f, Kalkir.Line);
            Mono(sheet, 14, Kalkir.Dim, 13f, 139f, 200f).text = "KEPERCAYAAN WARGA";
            trust = Mono(sheet, 16, Kalkir.Ink, 187f, 138f, 100f, TextAnchor.UpperRight);
        }

        private void BuildRack(Transform root)
        {
            RectTransform rack = Kalkir.At(Kalkir.Sheet("Rack", root), 0f, 0f, 36f, 32f, 872f, 152f);
            Kalkir.Tape(rack, 0f, 1f, 42f, 0f, 6f);
            Head(rack, 22, Kalkir.Ink, 13f, 9f, 120f).text = "Rak alat";
            ready = Mono(rack, 14, Kalkir.Teal, 300f, 13f, 200f, TextAnchor.UpperRight);
            reach = Mono(rack, 14, Kalkir.Ink, 509f, 13f, 350f, TextAnchor.UpperRight);
            const float w = 207.75f, h = 102f;
            for (int i = 0; i < cards.Length; i++)
            {
                var card = cards[i] = new Card();
                card.root = Kalkir.TL(Kalkir.Node("Slot" + (i + 1), rack), 10f + i * (w + 7f), 41f, w, h);
                card.fill = Kalkir.Box("Fill", card.root, Kalkir.Paper);
                Kalkir.Stretch(card.fill);
                card.border = Kalkir.Border(card.root, Kalkir.Line);
                card.dashed = Kalkir.DashedBorder(card.root, w, h, Kalkir.Line, 1f);
                RectTransform inset = Kalkir.TL(Kalkir.Node("Suggested", card.root), 3f, 3f, w - 6f, h - 6f);
                Kalkir.DashedBorder(inset, w - 6f, h - 6f, Kalkir.Ink, 2f);
                card.suggested = inset;
                card.icon = Kalkir.TL(Kalkir.Raw("Icon", card.root, null, Kalkir.Ink), 4f, 24f, 54f, 54f);
                card.keyBox = Kalkir.TL(Kalkir.Box("Key", card.root, Kalkir.Ink), 61f, 9f, 25f, 25f);
                Kalkir.Border(card.keyBox.transform, Kalkir.Ink);
                card.key = Kalkir.Text("N", card.keyBox.transform, monoFont, 16, Kalkir.Paper, TextAnchor.MiddleCenter);
                Kalkir.Stretch(card.key);
                card.key.text = (i + 1).ToString();
                card.role = Head(card.root, 23, Kalkir.Ink, 92f, 8f, 80f);
                card.role.text = KaliAimAdvisor.RoleName((ToolRole)i);
                card.item = Kalkir.TL(Kalkir.Text("Item", card.root, subheadFont, 19, Kalkir.Ink, TextAnchor.UpperLeft, true), 61f, 36f, w - 65f, 24f);
                card.item.resizeTextForBestFit = true;
                card.item.resizeTextMinSize = 13;
                card.item.resizeTextMaxSize = 19;
                card.item.verticalOverflow = VerticalWrapMode.Truncate;
                card.job = Kalkir.TL(Kalkir.Text("Job", card.root, monoFont, 13, Kalkir.Dim, TextAnchor.UpperLeft, true), 61f, 61f, w - 65f, 36f);
                card.job.lineSpacing = 0.95f;
                card.tag = Mono(card.root, 11, Kalkir.Ink, w - 62f, 13f, 54f, TextAnchor.UpperRight);
                card.tag.text = "SARAN";
                card.bar = Kalkir.At(Kalkir.Box("Cooldown", card.root, Kalkir.Ink), 0f, 0f, 0f, 0f, w, 4f);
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
            aimIcon = Kalkir.TL(Kalkir.Raw("Icon", aim, null, Kalkir.Ink), 13f, 10f, 27f, 27f);
            aimTitle = Head(aim, 25, Kalkir.Ink, 47f, 8f, 100f);
            aimKey = Kalkir.TL(Kalkir.Node("Key", aim), 13f, 43f, 25f, 25f);
            Kalkir.Stretch(Kalkir.Box("Fill", aimKey, Kalkir.Ink));
            aimKeyText = Kalkir.Text("K", aimKey, monoFont, 16, Kalkir.Paper, TextAnchor.MiddleCenter);
            Kalkir.Stretch(aimKeyText);
            aimAction = Mono(aim, 16, Kalkir.Ink, 13f, 45f, 400f);
            aimDetail = Mono(aim, 14, Kalkir.Dim, 13f, 72f, 460f);
            holdTrack = Kalkir.TL(Kalkir.Node("Hold", aim), 13f, 74f, 224f, 7f);
            Kalkir.Stretch(Kalkir.Box("Track", holdTrack, Kalkir.Track));
            holdFill = Kalkir.TL(Kalkir.Box("Fill", holdTrack, Kalkir.Teal), 0f, 0f, 0f, 7f);

            modal = Kalkir.At(Kalkir.Sheet("Station", root, 0.96f), 0.5f, 0f, 0f, 200f, 498f, 196f);
            Kalkir.Tape(modal, 0f, 1f, 42f, 0f, 6f);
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

        private void BuildMessages(Transform root, Transform over)
        {
            for (int i = 0; i < alerts.Length; i++)
            {
                var alert = alerts[i] = new Alert();
                alert.root = Kalkir.TL(Kalkir.Sheet("Alert" + i, root, 0.97f), 656f, 139f + i * 104f, 608f, 96f);
                Kalkir.Tint((RectTransform)alert.root.Find("Border"), Kalkir.Alarm);
                RawImage strip = Kalkir.TL(Kalkir.Raw("Hatch", alert.root, Kalkir.Hatch, Kalkir.Fade(Kalkir.Alarm, 0.45f)), 1f, 1f, 8f, 94f);
                strip.uvRect = new Rect(0f, 0f, 8f / 6f, 94f / 6f);
                alert.title = Head(alert.root, 28, Kalkir.Alarm, 18f, 9f, 570f);
                alert.line = Mono(alert.root, 16, Kalkir.Ink, 18f, 46f, 575f);
                alert.note = Mono(alert.root, 14, Kalkir.Dim, 18f, 69f, 575f);
                alert.root.gameObject.SetActive(false);
            }
            for (int i = 0; i < toasts.Length; i++)
            {
                var toast = toasts[i] = new Toast();
                toast.root = Kalkir.TL(Kalkir.Sheet("Toast" + i, over, 0.95f), 656f, 139f, 608f, 44f);
                toast.group = toast.root.gameObject.AddComponent<CanvasGroup>();
                toast.edge = Bar(toast.root, 0f, 0f, 4f, 44f, Kalkir.Teal);
                toast.text = Kalkir.TL(Kalkir.Text("Message", toast.root, monoFont, 14, Kalkir.Ink, TextAnchor.MiddleLeft, true), 16f, 2f, 580f, 40f);
                toast.root.gameObject.SetActive(false);
            }
        }

        // ---------------------------------------------------------------- messages

        private void PushToast(string message, bool danger)
        {
            if (string.IsNullOrEmpty(message) || canvas == null) return;
            int slot = -1;
            for (int i = 0; i < toasts.Length; i++)
                if (toasts[i].left > 0f && toasts[i].message == message) slot = i;
            if (slot < 0)
            {
                // Newest on top: shift the others down, dropping the oldest.
                for (int i = toasts.Length - 1; i > 0; i--) CopyToast(toasts[i - 1], toasts[i]);
                slot = 0;
                toasts[0].group.alpha = 0f;
            }
            Toast t = toasts[slot];
            t.message = message;
            t.text.text = message;
            t.edge.color = danger ? Kalkir.Alarm : Kalkir.Teal;
            t.left = danger ? 5.5f : 4f;
            t.root.gameObject.SetActive(true);
        }

        private static void CopyToast(Toast from, Toast to)
        {
            to.message = from.message;
            to.text.text = from.text.text;
            to.edge.color = from.edge.color;
            to.left = from.left;
            to.group.alpha = from.group.alpha;
            to.root.gameObject.SetActive(from.left > 0f);
        }

        private void ClearToasts()
        {
            foreach (Toast t in toasts)
                if (t != null) t.left = 0f;
        }

        private void RefreshToasts(float top, float dt)
        {
            foreach (Toast t in toasts)
            {
                if (t.left <= 0f) { t.root.gameObject.SetActive(false); continue; }
                t.left -= dt;
                float target = Mathf.Clamp01(t.left / 0.4f);
                t.group.alpha = Mathf.MoveTowards(t.group.alpha, target, dt * 6f);
                t.root.localScale = Vector3.one * Mathf.Lerp(0.97f, 1f, t.group.alpha);
                t.root.anchoredPosition = new Vector2(656f, -top);
                top += 52f;
            }
        }

        // ---------------------------------------------------------------- refresh

        public void Refresh(RiverGameManager gm, KaliPlayerController who, float dt)
        {
            Build();
            RefreshMenus(gm);
            bool visible = gm != null && who != null && !who.IsShopOpen && !KaliMinimap.IsExpanded
                           && (gm.State == KaliGameState.Playing || gm.State == KaliGameState.Paused);
            play.alpha = visible ? 1f : 0f;
            bool running = gm != null && (gm.State == KaliGameState.Playing || gm.State == KaliGameState.Paused);
            notices.alpha = running && !KaliMinimap.IsExpanded ? 1f : 0f;
            if (!visible)
            {
                // The shop covers the HUD, but its messages (why a purchase failed) still have to be read.
                RefreshToasts(who != null && who.IsShopOpen ? 16f : 139f, dt);
                return;
            }

            RefreshSurvival(gm);
            RefreshEcology(gm);
            RefreshLedger(gm, dt);
            aimAge += dt;
            AimAdvice advice = RefreshCentre(gm, who);
            RefreshRack(gm, who, advice);
            RefreshToasts(RefreshAlerts(gm, who), dt);
            RefreshSpeech(who);
        }

        private void RefreshSurvival(RiverGameManager gm)
        {
            float health = Mathf.Clamp01(gm.playerHealth / Mathf.Max(1f, gm.maxPlayerHealth));
            hp.text = Mathf.CeilToInt(gm.playerHealth).ToString();
            Color cell = health <= 0.4f || gm.IsDrowning ? Kalkir.Alarm : Kalkir.Ink;
            for (int i = 0; i < hpCells.Length; i++)
            {
                hpCells[i].color = cell;
                Width(hpCells[i], 23.4f * Mathf.Clamp01(health * 10f - i));
            }
            float y = gm.currentWaterLevelY;
            bool crisis = gm.IsSellLocked || gm.SiagaLevel == 1;
            Color water = crisis ? Kalkir.Alarm : Kalkir.Teal;
            level.text = (y >= 0f ? "+" : "") + Kalkir.Metres(y) + " m";
            level.color = crisis ? Kalkir.Alarm : Kalkir.Ink;
            siaga.text = "SIAGA " + gm.SiagaLevel;
            siaga.color = crisis ? Kalkir.Alarm : Kalkir.Ink;
            float fill = 333f * Mathf.Clamp01(y / 2.45f);
            Width(waterFill, fill);
            waterFill.color = waterTip.color = water;
            waterTip.rectTransform.anchoredPosition = new Vector2(22f + fill, -99f);
            markValue[1].color = gm.IsSellLocked ? Kalkir.Alarm : Kalkir.Ink;

            bool swimming = gm.IsSwimming || gm.swimStamina < gm.maxSwimStamina - 0.5f;
            swim.gameObject.SetActive(swimming);
            if (swimming)
            {
                bool low = gm.SwimStaminaNormalized <= LowStamina;
                swimValue.text = $"{Mathf.RoundToInt(gm.swimStamina)} / {Mathf.RoundToInt(gm.maxSwimStamina)}";
                Width(swimFill, 345f * gm.SwimStaminaNormalized);
                swimFill.color = low ? Kalkir.Alarm : Kalkir.Ink;
            }
            float height = swimming ? 213f : 165f;
            vital.sizeDelta = new Vector2(377f, height);

            objectiveText.text = gm.CurrentObjective;
            float textHeight = Mathf.Clamp(objectiveText.preferredHeight, 28f, 96f); // the longest objectives wrap to three lines
            questRule.anchoredPosition = new Vector2(0f, -(32f + textHeight + 10f));
            quests.Clear();
            if (KaliQuestManager.Instance != null) KaliQuestManager.Instance.GetStatus(quests);
            float bottom = 32f + textHeight + 12f;
            questRule.gameObject.SetActive(quests.Count > 0);
            if (quests.Count > 0)
            {
                KaliQuestManager.QuestStatus q = quests[quests.Count - 1]; // the storm quest, when running, is the urgent one
                questLabel.text = q.Offer ? "TUGAS TERDEKAT" : "TUGAS WARGA";
                questTitle.text = q.Title;
                questLine.text = q.Seconds >= 0f ? $"{q.Detail}  ·  {Mathf.CeilToInt(q.Seconds)} dtk" : q.Detail;
                bottom = 32f + textHeight + 10f + 36f + Mathf.Clamp(questLine.preferredHeight, 18f, 40f) + 12f;
            }
            objective.anchoredPosition = new Vector2(36f, -(32f + height + 17f));
            objective.sizeDelta = new Vector2(377f, bottom);
            helpChip.anchoredPosition = new Vector2(36f, -(32f + height + 17f + bottom + 14f));
        }

        private void RefreshEcology(RiverGameManager gm)
        {
            mountain.text = Mathf.CeilToInt(gm.gunungSampahHealth * 100f) + "%";
            Kalkir.TL(mountainFill, 16f, 66f, 175f * gm.gunungSampahHealth, 6f);
            mountainFill.uvRect = new Rect(0f, 0f, 175f * gm.gunungSampahHealth / 6f, 1f);
            clarity.text = Mathf.RoundToInt(gm.waterClarity * 100f) + "%";
            Width(clarityFill, 175f * gm.waterClarity);
            bool storm = gm.isMonsoonStorm;
            bool soon = !storm && gm.monsoonCountdownRemaining <= RiverGameManager.StormWarningLeadSeconds;
            monsoonLabel.text = storm ? "BADAI REDA" : "MONSUN TIBA";
            monsoon.text = Kalkir.Clock(gm.monsoonCountdownRemaining);
            monsoon.color = storm || soon ? Kalkir.Alarm : Kalkir.Ink;
            monsoonNote.text = storm ? "hujan deras" : soon ? "segera datang" : "hujan belum turun";
            KaliDayNightCycle day = KaliDayNightCycle.Instance;
            clock.text = day != null ? "JAM " + day.ClockText : string.Empty;
        }

        private void RefreshLedger(RiverGameManager gm, float dt)
        {
            if (shownRupiah != int.MinValue && gm.rupiah != shownRupiah)
            {
                int delta = gm.rupiah - shownRupiah;
                moneyDelta.text = (delta > 0 ? "+" : "-") + Kalkir.Rp(Mathf.Abs(delta));
                moneyDelta.color = delta > 0 ? Kalkir.Teal : Kalkir.Alarm;
                deltaLeft = 2f;
            }
            shownRupiah = gm.rupiah;
            deltaLeft -= dt;
            moneyDelta.canvasRenderer.SetAlpha(Mathf.Clamp01(deltaLeft / 0.5f));
            money.text = Kalkir.Rp(gm.rupiah);
            KaliStorage.Holder holder = gm.CargoHolder;
            cargoLabel.text = "MUATAN · " + (holder == KaliStorage.Holder.Sack ? "KARUNG" : holder == KaliStorage.Holder.Sampan ? "SAMPAN"
                : holder == KaliStorage.Holder.Hands ? "TANGAN" : "EKSKAVATOR");
            cargo.text = $"{gm.cargoCount} / {gm.cargoCapacity}";
            bool full = gm.cargoCount >= gm.cargoCapacity;
            cargo.color = full ? Kalkir.Alarm : Kalkir.Ink;
            cargoFill.color = full ? Kalkir.Alarm : Kalkir.Ink;
            Width(cargoFill, 274f * gm.cargoCount / Mathf.Max(1f, gm.cargoCapacity));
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
            : role == ToolRole.Garuk ? "Normal · utamakan macet" : "Normal · angkat banyak";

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
                card.fill.color = active ? Kalkir.Cream : owned ? Kalkir.Fade(Kalkir.Paper, 0.9f) : Kalkir.Fade(Kalkir.Track, 0.35f);
                card.border.gameObject.SetActive(owned);
                Kalkir.Tint(card.border, active ? Kalkir.Ink : Kalkir.Line);
                card.dashed.gameObject.SetActive(!owned);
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
                Width(card.bar, 207.75f * (active ? who.ScoopCooldownProgress : 0f));
            }
            ToolDefinition tool = gm.EquippedTool;
            bool cooled = who.ScoopCooldownProgress >= 1f;
            ready.text = cooled ? "Siap" : "Jeda";
            ready.color = cooled ? Kalkir.Teal : Kalkir.Dim;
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
            if (who.HasNearbyHub)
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
            if (!advice.Show || who.IsFreeCam)
            {
                string boom = MachinePrompt(gm, who);
                if (boom != null) ShowPrompt(boom);
                else aim.gameObject.SetActive(false);
                return none;
            }
            int icon = advice.Jammed ? 3 : advice.Class == WasteClass.Medical ? 1 : advice.Class == WasteClass.Biohazard ? 2 : 0;
            string key = advice.SwitchSlot >= 0 && advice.Blocked ? (advice.SwitchSlot + 1).ToString() : null;
            ShowCard(icon < wasteIcons.Length ? wasteIcons[icon] : null, advice.Title, key, advice.Action, advice.Detail, advice.Blocked, -1f);
            return advice;
        }

        private void ShowPrompt(string prompt)
        {
            bool keyed = prompt.StartsWith("[E] ");
            ShowCard(null, keyed ? prompt.Substring(4) : prompt, keyed ? "E" : null, keyed ? "Tekan E" : null, null, false, -1f);
        }

        private string PromptFor(RiverGameManager gm, KaliPlayerController who)
        {
            if (gm.State != KaliGameState.Playing || who.IsInBoat) return null;
            string egg = eggs != null ? eggs.PromptFor(who.transform.position) : null;
            if (egg != null && egg.StartsWith("[E]")) return egg;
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

        private void ShowCard(Texture icon, string title, string key, string action, string detail, bool blocked, float hold)
        {
            aim.gameObject.SetActive(true);
            aimEdge.gameObject.SetActive(blocked);
            aimIcon.texture = icon;
            aimIcon.enabled = icon != null;
            aimIcon.color = blocked ? Kalkir.Alarm : Kalkir.Ink;
            aimTitle.text = title;
            aimTitle.color = blocked ? Kalkir.Alarm : Kalkir.Ink;
            float titleX = icon != null ? 47f : 13f;
            aimTitle.rectTransform.anchoredPosition = new Vector2(titleX, -8f);
            aimKey.gameObject.SetActive(key != null);
            aimKeyText.text = key ?? string.Empty;
            float actionX = key != null ? 45f : 13f;
            aimAction.rectTransform.anchoredPosition = new Vector2(actionX, -45f);
            aimAction.text = action ?? string.Empty;
            aimDetail.text = detail ?? string.Empty;
            holdTrack.gameObject.SetActive(hold >= 0f);
            if (hold >= 0f) Width(holdFill, 224f * hold);

            float width = Mathf.Max(titleX + aimTitle.preferredWidth, actionX + aimAction.preferredWidth, 13f + aimDetail.preferredWidth) + 13f;
            float height = 45f;
            if (!string.IsNullOrEmpty(action)) height = 74f;
            if (!string.IsNullOrEmpty(detail)) height = 96f;
            if (hold >= 0f) height = 91f;
            aim.sizeDelta = new Vector2(Mathf.Clamp(width, 250f, 620f), height);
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
                line = aboard ? "Merapat untuk naik ke darat." : stored > 0 ? $"Sampan masih memuat {stored} sampah." : "Turun ke sungai dan naik perahu.";
                if (stored > 0 && !unload) note = "Muatanmu penuh. Setor dulu, lalu ambil sisanya.";
                action = aboard ? "Naik ke darat" : unload ? "Ambil muatan sampan" : "Naik perahu";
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

        private float RefreshAlerts(RiverGameManager gm, KaliPlayerController who)
        {
            int used = 0;
            void Show(string title, string line, string note)
            {
                if (used >= alerts.Length) return;
                Alert a = alerts[used];
                a.title.text = title;
                a.line.text = line;
                a.note.text = note ?? string.Empty;
                a.root.sizeDelta = new Vector2(608f, string.IsNullOrEmpty(note) ? 76f : 96f);
                a.root.anchoredPosition = new Vector2(656f, -(139f + used * 104f));
                a.root.gameObject.SetActive(true);
                used++;
            }

            bool lockedShown = false;
            if (gm.IsDrowning || (gm.IsSwimming && gm.SwimStaminaNormalized <= LowStamina))
            {
                Show(gm.IsDrowning ? "Tenggelam! — naik ke darat" : "Stamina menipis — naik ke darat", "Berenang ke tepi terdekat.",
                    gm.IsSellLocked ? "Jual ditutup: Gudang Pengepul tetap buka." : null);
                lockedShown = gm.IsSellLocked;
            }
            if (gm.biohazardCargo > 0 && !who.IsInBoat)
            {
                if (gm.IsBiohazardDotActive)
                    Show("Paparan biohazard!", $"-{Kalkir.Metres(RiverGameManager.BiohazardDotPerSecond(gm.biohazardCargo), "0.0")} HP per detik", "Setor drum ke Karantina (K).");
                else
                    Show("Membawa drum biohazard", $"Aman selama {Kalkir.Clock(gm.BiohazardGraceRemaining)}", "Setor ke Karantina (K) sebelum waktu habis.");
            }
            if (gm.IsSellLocked && !lockedShown)
                Show("Jual ditutup — air di atas 1,85 m", "Gudang Pengepul tetap buka.", "Tahan Q di daratan tinggi untuk membuang muatan.");
            for (int i = used; i < alerts.Length; i++) alerts[i].root.gameObject.SetActive(false);

            float top = 139f;
            for (int i = 0; i < used; i++) top += alerts[i].root.sizeDelta.y + 8f;
            return top;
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
