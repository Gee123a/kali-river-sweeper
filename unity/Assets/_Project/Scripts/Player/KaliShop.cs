using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using KaliRiverSweeper.Audio;
using KaliRiverSweeper.Core;
using KaliRiverSweeper.UI;

namespace KaliRiverSweeper.Player
{
    /// <summary>
    /// The Kopdes shop: one big upgrade ladder per tool slot, and a second page for boats and machines. Every card
    /// says at a glance whether it is in hand, buyable, still too expensive (with progress) or not sold.
    /// Buying calls RiverGameManager; the shop adds no rules. Build and Show are public for edit-mode QA.
    /// </summary>
    [RequireComponent(typeof(KaliHud))]
    public sealed class KaliShop : MonoBehaviour
    {
        public Texture2D[] upgradeIcons = new Texture2D[0]; // same order as Items

        public struct Item
        {
            public UpgradeTier tier;
            public bool bins; // village bins are not an UpgradeTier
            public bool crew; // Regu Warga: hired level by level from RiverGameManager.CrewLevels
            public string name, effect;
        }

        // Galah 4 m is left out: it only sets a flag nothing reads.
        public static readonly Item[] Items =
        {
            new Item { tier = UpgradeTier.Sack, name = "Karung Angkut", effect = "Muatan 500. Tangan kosong hanya 100. Gerobak menggantikannya." },
            new Item { tier = UpgradeTier.WoodenSampan, name = "Sampan Kayu", effect = "Muatan 1.200 di perahu. Ambil muatannya di dermaga dengan [E]." },
            new Item { tier = UpgradeTier.AmphibiousExcavator, name = "Ekskavator Amfibi", effect = "Kemudi WASD, keruk dari kabin. Muatan 3.000, hanya saat naik. [E] naik dekat ekskavator." },
            new Item { tier = UpgradeTier.TrashBoom, name = "Trash Boom", effect = "Mesin otomatis: +Rp 1.500 dan angkat sumbatan tiap 5 dtk." },
            new Item { bins = true, name = "Tempat Sampah Kampung", effect = "Sampah masuk sungai 20% lebih pelan, selamanya. Kepercayaan warga +25." },
            new Item { tier = UpgradeTier.Gerobak, name = "Gerobak", effect = "Muatan 1.000. Menggantikan karung dan tangan kosong. Butuh karung dulu." },
            new Item { crew = true, name = "Regu Warga", effect = "Warga ikut mengangkat sampah sungai. Butuh upkeep tiap 5 menit." },
            // Last, so the baked icons of the cards before it keep their indexes (Icon_Item_7).
            new Item { tier = UpgradeTier.TrukSampah, name = "Truk Sampah", effect = "Muatan 2.000 di darat. [E] di truk: muat bawaanmu ke bak, lalu naik dan setor ke stasiun." }
        };

        private static readonly Color Greyed = new Color32(0xEC, 0xEA, 0xE2, 0xFF);

        private static readonly string[] WasteLabel = { "sampah normal", "limbah medis", "drum biohazard" };
        private static readonly string[] RoleLine = { "Sampah biasa", "Limbah medis", "Limbah B3" }; // by ToolRole, same order as WasteClass
        private static readonly int[] WasteIcon = { 0, 1, 2 };
        private const float CardW = 180f, CardH = 262f, LaneH = 300f, Gap = 18f;
        private const float ItemW = 430f, ItemH = 420f; // four columns: eight item cards (two rows) fit the 925 px page

        private sealed class ToolCard
        {
            public int index;
            public RectTransform root, border, dashed, strong, bar, badge, outline;
            public Image face, button, barFill;
            public RawImage icon;
            public Text name, lift, role, status, note, mystery, mat;
            public string shownName, shownLift; // what the card says once the tool may be seen
        }

        private sealed class ItemCard
        {
            public RectTransform bar;
            public Image face, button, barFill;
            public RawImage icon;
            public Text title, effect, status, note;
        }

        private KaliHud hud;
        private Canvas canvas;
        private RectTransform sheet, tools, items;
        private Text money, stock;
        private Image toolsTab, itemsTab;
        private Text toolsTabText, itemsTabText;
        private readonly List<ToolCard> toolCards = new List<ToolCard>();
        private readonly ItemCard[] itemCards = new ItemCard[Items.Length]; // was a fixed 7, which hid the Truk Sampah card (8th item)
        private readonly Text[] holding = new Text[RiverGameManager.HotbarSize];
        private KaliPlayerController player;
        private bool open, showItems;
        private float refreshIn, nextLookup;
        private float shopIntro = 1f; // 0 to 1 entrance of the sheet on open
        private float sheetFit = 1f;  // screen-fit scale from Refresh; the entrance multiplies it

        public bool IsOpen => open;

        private void Start() => Build();

        private void OnDisable() => Listen(null);

        private void Listen(KaliPlayerController next)
        {
            if (next == player) return;
            if (player != null)
            {
                player.OnShopRequested -= HandleOpen;
                player.OnShopClosed -= HandleClose;
            }
            player = next;
            if (player != null)
            {
                player.OnShopRequested += HandleOpen;
                player.OnShopClosed += HandleClose;
            }
        }

        private void HandleOpen()
        {
            KaliCues.Play(KaliCue.PaperOpen);
            Show(true);
        }

        private void HandleClose()
        {
            KaliCues.Play(KaliCue.PaperClose);
            Show(false);
        }

        private void Update()
        {
            if (player == null && Time.unscaledTime >= nextLookup)
            {
                nextLookup = Time.unscaledTime + 0.5f;
                Listen(FindObjectOfType<KaliPlayerController>());
            }
            if (shopIntro < 1f)
            {
                shopIntro = Mathf.Clamp01(shopIntro + Time.unscaledDeltaTime / KaliUiAnim.EntranceSeconds);
                applySheetIntro(shopIntro);
            }
            if (!open) return;
            refreshIn -= Time.unscaledDeltaTime;
            if (refreshIn <= 0f) Refresh(RiverGameManager.Instance);
        }

        public void Show(bool value)
        {
            Build();
            open = value;
            canvas.gameObject.SetActive(value);
            if (value)
            {
                shopIntro = 0f; // sheet eases in from 0.97 / alpha 0, unscaled
                applySheetIntro(0f);
                Refresh(RiverGameManager.Instance);
            }
        }

        // ponytail: CanvasGroup added on first use, same as the menus.
        private void applySheetIntro(float t)
        {
            CanvasGroup g = KaliUiAnim.Group(sheet);
            sheet.localScale = Vector3.one * sheetFit * KaliUiAnim.EntranceScaleAt(t);
            g.alpha = KaliUiAnim.EaseOutCubic(t);
        }

        public void ShowPage(bool boatsAndMachines)
        {
            Build();
            showItems = boatsAndMachines;
            Refresh(RiverGameManager.Instance);
        }

        // ---------------------------------------------------------------- build

        public void Build()
        {
            if (canvas != null) return;
            hud = GetComponent<KaliHud>();
            hud.Build(); // fonts are defaulted there
            canvas = Kalkir.NewCanvas("Canvas_KaliShop", transform, 20);
            canvas.gameObject.AddComponent<GraphicRaycaster>();
            Image dim = Kalkir.Box("Dim", canvas.transform, new Color(0.08f, 0.11f, 0.09f, 0.72f));
            dim.raycastTarget = true;
            Kalkir.Stretch(dim);

            sheet = Kalkir.At(Kalkir.Sheet("Shop", canvas.transform, 1f), 0.5f, 0.5f, 0f, 0f, 1840f, 1024f);
            Kalkir.Tape(sheet, 0f, 1f, 60f, 0f, 6f);
            Head(sheet, 52, 30f, 16f, 360f).text = "Koperasi Desa";
            toolsTab = Button(sheet, 346f, 20f, 106f, 56f, () => Page(false), out toolsTabText, 30);
            toolsTabText.text = "Alat";
            itemsTab = Button(sheet, 451f, 20f, 220f, 56f, () => Page(true), out itemsTabText, 30);
            itemsTabText.text = "Kapal & mesin";
            Mono(sheet, 14, Kalkir.Dim, 1300f, 12f, 350f, TextAnchor.UpperRight).text = "UANGMU";
            money = Head(sheet, 54, 1300f, 26f, 350f, TextAnchor.UpperRight);
            stock = Mono(sheet, 18, Kalkir.Ink, 700f, 30f, 580f, TextAnchor.UpperRight);
            Image close = Button(sheet, 1698f, 28f, 112f, 38f, () => player?.CloseShop(), out Text closeText, 15);
            closeText.font = hud.monoFont;
            closeText.text = "[E] tutup";
            Kalkir.TL(Kalkir.Box("Rule", sheet, Kalkir.Ink), 0f, 94f, 1840f, 1.5f);

            tools = Kalkir.TL(Kalkir.Node("Tools", sheet), 0f, 95f, 1840f, 925f);
            items = Kalkir.TL(Kalkir.Node("Items", sheet), 0f, 95f, 1840f, 925f);
            for (int slot = 0; slot < RiverGameManager.HotbarSize; slot++) BuildLane(slot);
            Mono(tools, 17, Kalkir.Dim, 20f, 892f, 1800f).text = "Capit dan Ganco lebih mahal: limbahnya lebih berbahaya dan dibayar lebih tinggi.";
            Mono(tools, 14, Kalkir.Dim, 20f, 914f, 1800f).text = "Plastik: setor di Bank Sampah · Logam: drum B3 bersih di Karantina · APD: jatah dari Pos Medis, dipakai untuk Regu Warga Lv 2 dan 3";
            for (int i = 0; i < itemCards.Length; i++) BuildItem(i);
            canvas.gameObject.SetActive(open);
        }

        private void Page(bool boats)
        {
            if (showItems != boats) KaliCues.Play(KaliCue.PageFlip);
            ShowPage(boats);
        }

        private void BuildLane(int slot)
        {
            float top = slot * LaneH + (LaneH - CardH) / 2f - 12f; // the card row sits in the middle of its lane
            if (slot > 0) Kalkir.TL(Kalkir.Box("Rule", tools, Kalkir.Line), 20f, slot * LaneH, 1800f, 1f);
            Image key = Kalkir.TL(Kalkir.Box("Key", tools, Kalkir.Ink), 20f, top + 32f, 34f, 34f);
            Text number = Kalkir.Text("N", key.transform, hud.monoFont, 19, Kalkir.Paper, TextAnchor.MiddleCenter);
            Kalkir.Stretch(number);
            number.text = (slot + 1).ToString();
            Head(tools, 46, 66f, top + 18f, 170f).text = KaliAimAdvisor.RoleName((ToolRole)slot);
            RawImage waste = Kalkir.TL(Kalkir.Raw("Waste", tools, Waste(WasteIcon[slot]), Kalkir.Ink), 18f, top + 84f, 44f, 44f);
            waste.enabled = waste.texture != null;
            Text what = Kalkir.TL(Kalkir.Text("What", tools, hud.subheadFont, 22, Kalkir.Ink, TextAnchor.MiddleLeft, true), 70f, top + 80f, 168f, 52f);
            what.text = WasteLabel[slot];
            holding[slot] = Mono(tools, 17, Kalkir.Dim, 20f, top + 142f, 220f);

            // The ladder: this slot's tools from the smallest lift to the biggest.
            var ladder = new List<ToolDefinition>();
            foreach (ToolDefinition tool in ToolCatalog.AllTools)
                if ((int)tool.Role == slot) ladder.Add(tool);
            ladder.Sort((a, b) => a.BatchCount != b.BatchCount ? a.BatchCount.CompareTo(b.BatchCount) : a.Index.CompareTo(b.Index));
            for (int i = 0; i < ladder.Count; i++)
            {
                float x = 246f + i * (CardW + Gap);
                toolCards.Add(BuildToolCard(ladder[i], x, top + 12f));
                if (i + 1 < ladder.Count)
                    Mono(tools, 15, Kalkir.Dim, x + CardW + 1f, top + 105f, 16f, TextAnchor.UpperCenter).text = "▶";
            }
        }

        private ToolCard BuildToolCard(ToolDefinition tool, float x, float y)
        {
            var card = new ToolCard { index = tool.Index };
            card.root = Kalkir.TL(Kalkir.Node("Tool_" + tool.Index.ToString("00"), tools), x, y, CardW, CardH);
            card.outline = Kalkir.Node("Next", card.root);
            Kalkir.Stretch(card.outline, -6f, -6f, -6f, -6f);
            Kalkir.Border(card.outline, Kalkir.Teal, 3f);
            card.face = Kalkir.Box("Face", card.root, Kalkir.Cream);
            Kalkir.Stretch(card.face);
            card.face.raycastTarget = true;
            var button = Kalkir.Clickable(card.face);
            ColorBlock colors = button.colors;
            colors.highlightedColor = new Color(0.9f, 0.89f, 0.83f);
            colors.pressedColor = new Color(0.78f, 0.77f, 0.7f);
            colors.selectedColor = Color.white;
            button.colors = colors;
            int index = tool.Index;
            button.onClick.AddListener(() => Choose(index));
            card.border = Kalkir.Border(card.root, Kalkir.Ink, 1.5f);
            card.strong = Kalkir.Border(card.root, Kalkir.Teal, 3f);
            card.dashed = Kalkir.DashedBorder(card.root, CardW, CardH, Kalkir.Ink, 1.5f);
            card.icon = Kalkir.TL(Kalkir.Raw("Icon", card.root, hud.IconFor(tool.Index), Kalkir.Ink), 55f, 5f, 70f, 68f);
            card.name = Kalkir.TL(Kalkir.Text("Name", card.root, hud.subheadFont, 22, Kalkir.Ink, TextAnchor.MiddleCenter, true), 4f, 70f, CardW - 8f, 30f);
            card.name.resizeTextForBestFit = true;
            card.name.resizeTextMinSize = 14;
            card.name.resizeTextMaxSize = 22;
            card.name.verticalOverflow = VerticalWrapMode.Truncate;
            card.mat = Mono(card.root, 12, Kalkir.Dim, 0f, 172f, CardW, TextAnchor.UpperCenter);
            card.mat.name = "Materials";
            card.shownName = tool.DisplayName;
            card.mystery = Kalkir.TL(Kalkir.Text("Mystery", card.root, hud.headingFont, 54, Kalkir.Dim, TextAnchor.MiddleCenter), 55f, 5f, 70f, 68f);
            card.mystery.text = "?";
            card.lift = Kalkir.TL(Kalkir.Text("Lift", card.root, hud.monoFont, 13, Kalkir.Ink, TextAnchor.MiddleCenter), 0f, 98f, CardW, 40f);
            card.lift.supportRichText = true;
            card.role = Kalkir.TL(Kalkir.Text("Role", card.root, hud.monoFont, 12, Kalkir.Dim, TextAnchor.UpperCenter, true), 6f, 140f, CardW - 12f, 30f);
            card.role.text = $"{RoleLine[(int)tool.Role]} · {Kalkir.Rp(KaliStorage.PayPerBundle((WasteClass)(int)tool.Role))}/ikat";
            string suffix = tool.Role != ToolRole.Capit ? "per klik"
                : tool.MedicalPrickChance > 0f ? $"tertusuk {Mathf.RoundToInt(tool.MedicalPrickChance * 100f)}%" : "aman"; // short: "x120 tidak tertusuk" spilled over the card
            card.shownLift = $"<size=34>×{tool.BatchCount}</size> {suffix}";
            card.button = Kalkir.TL(Kalkir.Box("Button", card.root, Kalkir.Teal), 10f, CardH - 44f, CardW - 20f, 34f);
            card.status = Kalkir.TL(Kalkir.Text("Status", card.root, hud.headingFont, 22, Kalkir.Ink, TextAnchor.MiddleCenter, true), 0f, CardH - 62f, CardW, 34f);
            card.status.resizeTextForBestFit = true; // "SEDANG DIPAKAI" shrinks to fit the button
            card.status.resizeTextMinSize = 12;
            card.status.resizeTextMaxSize = 22;
            card.bar = Kalkir.TL(Kalkir.Node("Progress", card.root), 12f, CardH - 28f, CardW - 24f, 5f);
            Kalkir.Stretch(Kalkir.Box("Track", card.bar, Kalkir.Track));
            card.barFill = Kalkir.TL(Kalkir.Box("Fill", card.bar, Kalkir.Dim), 0f, 0f, 0f, 5f);
            card.note = Mono(card.root, 12, Kalkir.Dim, 0f, CardH - 20f, CardW, TextAnchor.UpperCenter);
            card.note.name = "Note";
            card.badge = Kalkir.TL(Kalkir.Node("Badge", card.root), 38f, -13f, 104f, 22f);
            Kalkir.Stretch(Kalkir.Box("Fill", card.badge, Kalkir.Teal));
            Text badge = Kalkir.Text("Text", card.badge, hud.headingFont, 15, Color.white, TextAnchor.MiddleCenter);
            Kalkir.Stretch(badge);
            badge.text = "BERIKUTNYA";
            return card;
        }

        private void BuildItem(int i)
        {
            const float w = ItemW, h = ItemH;
            float x = 30f + (i % 4) * (w + 20f), y = 26f + (i / 4) * (h + 20f);
            var card = itemCards[i] = new ItemCard();
            RectTransform root = Kalkir.TL(Kalkir.Node("Item" + i, items), x, y, w, h);
            card.face = Kalkir.Box("Face", root, Kalkir.Cream);
            Kalkir.Stretch(card.face);
            card.face.raycastTarget = true;
            var button = Kalkir.Clickable(card.face);
            int item = i;
            button.onClick.AddListener(() => BuyItem(item));
            Kalkir.Border(root, Kalkir.Ink, 1.5f);
            card.icon = Kalkir.TL(Kalkir.Raw("Icon", root, i < upgradeIcons.Length ? upgradeIcons[i] : null, Kalkir.Ink), (w - 200f) * 0.5f, 12f, 200f, 200f);
            card.icon.enabled = card.icon.texture != null;
            card.title = Head(root, 38, 0f, 214f, w, TextAnchor.UpperCenter);
            card.title.text = Items[i].name;
            card.effect = Kalkir.TL(Kalkir.Text("Effect", root, hud.subheadFont, 23, Kalkir.Dim, TextAnchor.UpperCenter, true), 30f, 262f, w - 60f, 78f); // ends above the button at h-78
            card.effect.supportRichText = true; // the crew card colours its APD cost when short
            card.effect.verticalOverflow = VerticalWrapMode.Truncate;
            card.effect.text = Items[i].effect;
            card.effect.resizeTextForBestFit = true; // the crew card lists three lines
            card.effect.resizeTextMinSize = 14;
            card.effect.resizeTextMaxSize = 23;
            card.button = Kalkir.TL(Kalkir.Box("Button", root, Kalkir.Teal), 40f, h - 78f, w - 80f, 54f);
            card.status = Kalkir.TL(Kalkir.Text("Status", root, hud.headingFont, 34, Kalkir.Ink, TextAnchor.MiddleCenter), 0f, h - 96f, w, 54f);
            card.bar = Kalkir.TL(Kalkir.Node("Progress", root), 60f, h - 40f, w - 120f, 7f);
            Kalkir.Stretch(Kalkir.Box("Track", card.bar, Kalkir.Track));
            card.barFill = Kalkir.TL(Kalkir.Box("Fill", card.bar, Kalkir.Dim), 0f, 0f, 0f, 7f);
            card.note = Mono(root, 15, Kalkir.Dim, 0f, h - 28f, w, TextAnchor.UpperCenter);
        }

        private Texture2D Waste(int i) => i < hud.wasteIcons.Length ? hud.wasteIcons[i] : null;

        private Text Head(Transform parent, int size, float x, float y, float w, TextAnchor anchor = TextAnchor.UpperLeft) =>
            Kalkir.TL(Kalkir.Text("H", parent, hud.headingFont, size, Kalkir.Ink, anchor), x, y, w, size + 10);

        private Text Mono(Transform parent, int size, Color color, float x, float y, float w, TextAnchor anchor = TextAnchor.UpperLeft) =>
            Kalkir.TL(Kalkir.Text("T", parent, hud.monoFont, size, color, anchor), x, y, w, size + 8);

        private Image Button(Transform parent, float x, float y, float w, float h, System.Action click, out Text label, int size)
        {
            Image face = Kalkir.TL(Kalkir.Box("Button", parent, Kalkir.Paper), x, y, w, h);
            face.raycastTarget = true;
            Kalkir.Clickable(face).onClick.AddListener(() => click());
            Kalkir.Border(face.transform, Kalkir.Ink, 1.5f);
            label = Kalkir.Text("Label", face.transform, hud.headingFont, size, Kalkir.Ink, TextAnchor.MiddleCenter);
            Kalkir.Stretch(label);
            return face;
        }

        // ---------------------------------------------------------------- actions

        /// <summary>A tool card click: take it in hand when owned, otherwise try to buy (a refusal says why).</summary>
        public void Choose(int index)
        {
            RiverGameManager gm = RiverGameManager.Instance;
            if (gm == null) return;
            if (gm.IsToolOwned(index))
            {
                gm.SelectTool(index);
                KaliCues.Play(KaliCue.CardFlip);
            }
            else KaliCues.Play(gm.BuyTool(index) ? KaliCue.Stamp : KaliCue.Refuse);
            Refresh(gm);
        }

        public void BuyItem(int i)
        {
            RiverGameManager gm = RiverGameManager.Instance;
            if (gm == null) return;
            if (!Items[i].crew && (Items[i].bins ? gm.kampungBinsInstalled : gm.IsUpgradeOwned(Items[i].tier))) return;
            bool bought = Items[i].crew ? gm.BuyCrew() : Items[i].bins ? gm.BuyKampungBins() : gm.BuyUpgrade(Items[i].tier);
            KaliCues.Play(bought ? KaliCue.Stamp : KaliCue.Refuse);
            Refresh(gm);
        }

        // ---------------------------------------------------------------- refresh

        public void Refresh(RiverGameManager gm)
        {
            if (canvas == null || gm == null) return;
            Rect canvasRect = ((RectTransform)canvas.transform).rect;
            float fit = canvasRect.width > 0f && canvasRect.height > 0f
                ? Mathf.Min(1f, (canvasRect.width - 24f) / 1840f, (canvasRect.height - 24f) / 1024f)
                : 1f;
            sheetFit = fit;
            sheet.localScale = Vector3.one * fit * (shopIntro < 1f ? KaliUiAnim.EntranceScaleAt(shopIntro) : 1f);
            refreshIn = 0.25f;
            money.text = Kalkir.Rp(gm.rupiah);
            stock.enabled = gm.MaterialsMatter;
            stock.text = $"Plastik {gm.plastik} · APD {gm.apd} · Logam {gm.logam}";
            tools.gameObject.SetActive(!showItems);
            items.gameObject.SetActive(showItems);
            toolsTab.color = showItems ? Kalkir.Paper : Kalkir.Ink;
            toolsTabText.color = showItems ? Kalkir.Ink : Kalkir.Paper;
            itemsTab.color = showItems ? Kalkir.Ink : Kalkir.Paper;
            itemsTabText.color = showItems ? Kalkir.Paper : Kalkir.Ink;
            if (showItems) RefreshItems(gm);
            else RefreshTools(gm);
        }

        // Compact material cost for a tool card, only the non-zero parts: "P 840 · K 0 · L 0" becomes "P 840".
        // Cards without a material cost show no material line at all.
        private static string MatText((int Plastik, int Apd, int Logam) mc)
        {
            if (mc.Plastik + mc.Apd + mc.Logam == 0) return string.Empty;
            var parts = new List<string>(3);
            if (mc.Plastik > 0) parts.Add("P " + mc.Plastik);
            if (mc.Apd > 0) parts.Add("APD " + mc.Apd);
            if (mc.Logam > 0) parts.Add("L " + mc.Logam);
            return string.Join(" · ", parts);
        }

        private void RefreshTools(RiverGameManager gm)
        {
            var nextShown = new bool[RiverGameManager.HotbarSize];
            for (int slot = 0; slot < holding.Length; slot++)
            {
                int held = gm.hotbar[slot];
                holding[slot].text = held > 0 ? $"punya: ×{ToolCatalog.GetTool(held).BatchCount}" : "belum punya";
            }
            foreach (ToolCard card in toolCards) // ladder order within each slot
            {
                ToolDefinition tool = ToolCatalog.GetTool(card.index);
                int slot = (int)tool.Role;
                int held = gm.hotbar[slot];
                bool owned = gm.IsToolOwned(card.index);
                bool equipped = owned && gm.equippedToolIndex == card.index;
                bool sold = ToolCatalog.SourceOf(card.index) == ToolSource.Shop;
                int price = gm.GetToolPrice(card.index);
                var mc = ToolCatalog.MaterialCost(card.index);
                string matShort = !owned && sold ? gm.MaterialShortText(mc.Plastik, mc.Apd, mc.Logam) : string.Empty;
                bool matLack = matShort.Length > 0;
                bool canBuy = !owned && sold && gm.rupiah >= price && !matLack;
                bool next = !nextShown[slot] && !owned && sold && (held <= 0 || tool.BatchCount > ToolCatalog.GetTool(held).BatchCount);
                nextShown[slot] |= next;
                bool treasure = !owned && !sold;
                // A treasure tool stays a mystery until it is in hand: no name, picture or numbers.
                card.name.text = treasure ? "???" : card.shownName;
                card.lift.text = treasure ? "<size=34>×?</size> ?" : card.shownLift;
                card.icon.enabled = !treasure && card.icon.texture != null;
                card.mystery.enabled = treasure;
                bool poor = !owned && sold && !canBuy;
                // Swapping down is allowed (it can even pay back) but must not look like the thing to buy.
                bool smaller = !owned && sold && held > 0 && tool.BatchCount < ToolCatalog.GetTool(held).BatchCount;
                bool offer = canBuy && !smaller;

                card.face.color = owned ? Kalkir.Ink : offer ? Kalkir.Cream : treasure || canBuy ? Kalkir.Paper : Greyed;
                Color main = owned ? Kalkir.Paper : poor || smaller ? Kalkir.Dim : Kalkir.Ink;
                card.icon.color = owned ? Kalkir.Paper : Kalkir.Fade(Kalkir.Ink, treasure ? 0.35f : poor || smaller ? 0.55f : 1f);
                card.name.color = card.lift.color = main;
                card.border.gameObject.SetActive(!treasure && !offer);
                card.strong.gameObject.SetActive(offer);
                card.dashed.gameObject.SetActive(treasure);
                card.outline.gameObject.SetActive(next);
                card.badge.gameObject.SetActive(next);

                card.button.enabled = owned || offer;
                card.button.color = owned ? Kalkir.Paper : Kalkir.Teal;
                bool low = owned || offer; // button label sits on the button; other states sit a line higher
                Kalkir.TL(card.status, 0f, low ? CardH - 44f : CardH - 62f, CardW, 34f);
                card.status.color = owned ? Kalkir.Ink : offer ? Color.white : treasure ? Kalkir.Alarm : Kalkir.Dim;
                string cost = price >= 0 ? Kalkir.Rp(price) : "+" + Kalkir.Rp(-price);
                card.mat.text = treasure ? string.Empty : MatText(mc);
                card.mat.color = owned ? Kalkir.Paper : matLack ? Kalkir.Alarm : Kalkir.Dim;
                card.status.text = equipped ? "SEDANG DIPAKAI" : owned ? "GANTI KE INI" : treasure ? "HARTA KARUN"
                    : matLack && gm.rupiah >= price ? "KURANG BAHAN"
                    : canBuy ? (smaller ? "tukar " : gm.GetTradeInCredit(card.index) > 0 ? "TUKAR " : "BELI ") + cost
                    : cost;
                bool moneyShort = poor && gm.rupiah < price;
                card.bar.gameObject.SetActive(moneyShort);
                if (moneyShort) Kalkir.TL(card.barFill, 0f, 0f, (CardW - 24f) * Mathf.Clamp01(gm.rupiah / Mathf.Max(1f, price)), 5f);
                card.note.text = treasure ? "cari di kaki gunung" : moneyShort ? "kurang " + Kalkir.Rp(price - gm.rupiah) : matLack ? "kurang bahan"
                    : smaller ? "lebih kecil" : string.Empty;
            }
        }

        private void RefreshItems(RiverGameManager gm)
        {
            for (int i = 0; i < itemCards.Length; i++)
            {
                ItemCard card = itemCards[i];
                Item item = Items[i];
                if (item.crew)
                {
                    RefreshCrew(gm, card);
                    continue;
                }
                bool owned = item.bins ? gm.kampungBinsInstalled : gm.IsUpgradeOwned(item.tier);
                bool locked = !owned && !item.bins && item.tier == UpgradeTier.Gerobak && !gm.sackOwned;
                int price = item.bins ? RiverGameManager.KampungBinsCost : RiverGameManager.GetUpgradeCost(item.tier);
                bool canBuy = !owned && !locked && gm.rupiah >= price;
                bool poor = !owned && !locked && !canBuy;
                card.face.color = owned ? Kalkir.Ink : canBuy ? Kalkir.Cream : Greyed;
                card.icon.color = owned ? Kalkir.Paper : Kalkir.Fade(Kalkir.Ink, canBuy ? 1f : 0.55f);
                card.title.color = owned ? Kalkir.Paper : Kalkir.Ink;
                card.effect.color = owned ? Kalkir.Track : Kalkir.Dim;
                card.button.enabled = owned || canBuy;
                card.button.color = owned ? Kalkir.Paper : Kalkir.Teal;
                bool low = owned || canBuy || locked;
                Kalkir.TL(card.status, 0f, low ? ItemH - 78f : ItemH - 96f, ItemW, 54f);
                card.status.color = owned ? Kalkir.Ink : canBuy ? Color.white : Kalkir.Dim;
                card.status.text = owned ? "DIMILIKI" : locked ? "BELI KARUNG DULU" : canBuy ? "BELI " + Kalkir.Rp(price) : Kalkir.Rp(price);
                card.bar.gameObject.SetActive(poor);
                if (poor) Kalkir.TL(card.barFill, 0f, 0f, (ItemW - 120f) * Mathf.Clamp01(gm.rupiah / (float)price), 7f);
                card.note.text = poor ? "kurang " + Kalkir.Rp(price - gm.rupiah) : string.Empty;
            }
        }

        // Regu Warga card: the next level (or the last one once full). Works without its icon (icon stays empty).
        private void RefreshCrew(RiverGameManager gm, ItemCard card)
        {
            bool full = gm.crewLevel >= RiverGameManager.CrewLevels.Length;
            RiverGameManager.CrewLevelDef shown = full ? RiverGameManager.CrewLevels[gm.crewLevel - 1] : RiverGameManager.CrewLevels[gm.crewLevel];
            int level = full ? gm.crewLevel : gm.crewLevel + 1;
            bool trustOk = gm.communityTrust >= shown.MinTrust;
            bool moneyShort = !full && gm.rupiah < shown.Price;
            bool apdShort = !full && gm.apd < shown.Apd;
            bool canBuy = !full && !moneyShort && trustOk && !apdShort;

            // APD is the hire's second price: its warning colour marks a shortfall, same as the tool cards' materials.
            string apdText = shown.Apd > 0 ? "APD " + shown.Apd : "tanpa APD";
            if (apdShort) apdText = $"<color=#{ColorUtility.ToHtmlStringRGB(Kalkir.Alarm)}>{apdText}</color>";
            card.face.color = full ? Kalkir.Ink : canBuy ? Kalkir.Cream : Greyed;
            card.icon.color = full ? Kalkir.Paper : Kalkir.Fade(Kalkir.Ink, canBuy ? 1f : 0.55f);
            card.title.color = full ? Kalkir.Paper : Kalkir.Ink;
            card.effect.color = full ? Kalkir.Track : Kalkir.Dim;
            card.effect.text = $"Lv {level} {shown.Name}{(full ? " (penuh)" : string.Empty)}\n"
                + $"{Kalkir.Rp(shown.Price)} · {apdText} · trust {shown.MinTrust}\n"
                + $"upkeep {Kalkir.Rp(shown.Upkeep)} / 5 mnt\n"
                + $"{shown.BundlesPerSecond:0} ikat/dtk · bagi {Mathf.RoundToInt(shown.PlayerShare * 100f)}%";
            card.button.enabled = full || canBuy; // PENUH keeps the paper button so its ink label stays readable
            card.button.color = full ? Kalkir.Paper : Kalkir.Teal;
            bool low = full || canBuy;
            Kalkir.TL(card.status, 0f, low ? ItemH - 78f : ItemH - 96f, ItemW, 54f);
            card.status.color = full ? Kalkir.Ink : canBuy ? Color.white : Kalkir.Dim;
            card.status.text = full ? "PENUH" : canBuy ? "BELI " + Kalkir.Rp(shown.Price)
                : apdShort && !moneyShort && trustOk ? "KURANG BAHAN" : Kalkir.Rp(shown.Price);
            card.bar.gameObject.SetActive(moneyShort);
            if (moneyShort) Kalkir.TL(card.barFill, 0f, 0f, (ItemW - 120f) * Mathf.Clamp01(gm.rupiah / (float)shown.Price), 7f);
            card.note.color = apdShort && !moneyShort ? Kalkir.Alarm : Kalkir.Dim;
            card.note.text = moneyShort ? "kurang " + Kalkir.Rp(shown.Price - gm.rupiah)
                : apdShort ? "kurang bahan"
                : !full && !trustOk ? "trust warga kurang " + (shown.MinTrust - gm.communityTrust) : string.Empty;
        }
    }
}
