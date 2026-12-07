using System.Globalization;
using KaliRiverSweeper.Core;
using KaliRiverSweeper.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace KaliRiverSweeper.UI
{
    /// <summary>
    /// Canvas_ShopBankSampah controller. Opens when the player presses [E] at the Kopdes service point
    /// (KaliPlayerController.OnShopRequested) and closes on KaliPlayerController.OnShopClosed (Esc / [E]).
    /// Buying and selecting call RiverGameManager directly, so the shop does not add gameplay logic.
    /// Refreshes on RiverGameManager.OnStateChanged, OnToolUnlocked and OnEquippedToolChanged.
    /// Child elements are found by name, so Canvas_ShopBankSampah.prefab must keep the names from KaliShopPrefabBuilder.
    /// </summary>
    public sealed class KaliShopController : MonoBehaviour
    {
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        private static readonly Color Ink = new Color32(0x1E, 0x1F, 0x1D, 255);
        private static readonly Color InkSecondary = new Color32(0x54, 0x53, 0x4E, 255);
        private static readonly Color Vellum = new Color32(0xF4, 0xF2, 0xEC, 255);
        private static readonly Color Zone0 = new Color32(0x11, 0x12, 0x11, 255);
        private static readonly Color Teal = new Color32(0x1B, 0x8A, 0x7A, 255);
        private static readonly Color Alert = new Color32(0xB5, 0x0E, 0x6F, 255);
        private static readonly Color Track = new Color32(0xDC, 0xDA, 0xD2, 255);

        public const int BinsPrice = 30000;
        public const int ToolCount = 20;

        private RiverGameManager manager;
        private KaliPlayerController player;
        private CanvasGroup group;
        private RectTransform shopCard; // "Card" sheet, scales in on open
        private float shopIntro = 1f;   // 0 to 1 entrance progress
        private float subscribeRetryTimer;

        private TMP_Text rupiahValue;
        private TMP_Text trustValue;
        private Button binsButton;
        private TMP_Text binsStatus;
        private Button[] tierButtons;
        private TMP_Text[] tierStatus;
        private Button[] toolButtons;
        private TMP_Text[] toolStatus;
        private Image[] toolBg;
        private TMP_Text[] toolLift;
        private TMP_Text[] toolName;
        private TMP_Text footer;

        // Tiers in the order the armada row is built: Galah 4m, Sampan, Trash Boom, Excavator, Karung (TODO(Niki): restyle).
        private static readonly UpgradeTier[] Tiers =
        {
            UpgradeTier.Galah4m,
            UpgradeTier.WoodenSampan,
            UpgradeTier.TrashBoom,
            UpgradeTier.AmphibiousExcavator,
            UpgradeTier.Sack,
        };

        private void Awake()
        {
            group = GetComponent<CanvasGroup>();
            if (group != null) { group.alpha = 0f; group.blocksRaycasts = false; group.interactable = false; } // closed until SetOpen(true)
            Transform card = transform.Find("Card");
            shopCard = (card != null ? card : transform) as RectTransform;

            rupiahValue = Find<TMP_Text>("Header/TMP_RupiahValue");
            trustValue = Find<TMP_Text>("Header/TMP_TrustValue");
            binsButton = Find<Button>("Bins/Btn_BuyBins");
            binsStatus = Find<TMP_Text>("Bins/TMP_BinsStatus");

            tierButtons = new Button[Tiers.Length];
            tierStatus = new TMP_Text[Tiers.Length];
            for (int i = 0; i < Tiers.Length; i++)
            {
                tierButtons[i] = Find<Button>("Armada/Tier_" + i + "/Btn_Buy");
                tierStatus[i] = Find<TMP_Text>("Armada/Tier_" + i + "/TMP_Status");
            }

            toolButtons = new Button[ToolCount];
            toolStatus = new TMP_Text[ToolCount];
            toolBg = new Image[ToolCount];
            toolLift = new TMP_Text[ToolCount];
            toolName = new TMP_Text[ToolCount];
            for (int i = 0; i < ToolCount; i++)
            {
                toolButtons[i] = Find<Button>("Tools/Grid/Tool_" + (i + 1).ToString("00", Invariant) + "/Btn_Select");
                toolStatus[i] = Find<TMP_Text>("Tools/Grid/Tool_" + (i + 1).ToString("00", Invariant) + "/TMP_Status");
                toolBg[i] = Find<Image>("Tools/Grid/Tool_" + (i + 1).ToString("00", Invariant));
                toolLift[i] = Find<TMP_Text>("Tools/Grid/Tool_" + (i + 1).ToString("00", Invariant) + "/TMP_Lift");
                toolName[i] = Find<TMP_Text>("Tools/Grid/Tool_" + (i + 1).ToString("00", Invariant) + "/TMP_Name");
            }

            footer = Find<TMP_Text>("Footer/TMP_Hint");

            // The prefab's descriptions promised effects the game does not have; say what actually happens.
            SetText(Find<TMP_Text>("Bins/TMP_BinsDesc"), "Sampah dari hulu turun 20%. Warga +25.");
            for (int i = 0; i < Tiers.Length; i++)
            {
                TMP_Text desc = Find<TMP_Text>("Armada/Tier_" + i + "/TMP_TierDesc");
                if (Tiers[i] == UpgradeTier.Galah4m) SetText(desc, "Belum ada fungsinya.");
                if (Tiers[i] == UpgradeTier.TrashBoom)
                    SetText(desc, "Otomatis: +Rp " + FormatRupiah(RiverGameManager.BoomPayoutRupiah) + " tiap " + RiverGameManager.BoomIntervalSeconds.ToString("0", Invariant) + " dtk.");
            }

            WireButtons();
            SetOpen(false);
        }

        private void OnEnable()
        {
            TrySubscribeManager();
            TrySubscribePlayer();
        }

        private void Start()
        {
            TrySubscribeManager();
            TrySubscribePlayer();
        }

        private void OnDisable()
        {
            if (manager != null)
            {
                manager.OnStateChanged -= Refresh;
                manager.OnToolUnlocked -= HandleToolEvent;
                manager.OnEquippedToolChanged -= HandleEquippedEvent;
                manager = null;
            }

            if (player != null)
            {
                player.OnShopRequested -= HandleShopRequested;
                player.OnShopClosed -= HandleShopClosed;
                player = null;
            }
        }

        private void Update()
        {
            // Open entrance, unscaled (the shop runs at timeScale 0). ponytail: the group alpha is the fade.
            if (shopIntro < 1f && group != null && group.blocksRaycasts)
            {
                shopIntro = Mathf.Clamp01(shopIntro + Time.unscaledDeltaTime / KaliUiAnim.EntranceSeconds);
                ApplyShopIntro(shopIntro);
            }

            // Subscription retry at 2 Hz. Not a gameplay poll.
            subscribeRetryTimer -= Time.unscaledDeltaTime;
            if (subscribeRetryTimer <= 0f)
            {
                subscribeRetryTimer = 0.5f;
                TrySubscribeManager();
                TrySubscribePlayer();
            }
        }

        private void TrySubscribeManager()
        {
            if (manager != null || RiverGameManager.Instance == null) return;

            manager = RiverGameManager.Instance;
            manager.OnStateChanged += Refresh;
            manager.OnToolUnlocked += HandleToolEvent;
            manager.OnEquippedToolChanged += HandleEquippedEvent;
            Refresh();
        }

        private void TrySubscribePlayer()
        {
            if (player != null) return;

            player = FindObjectOfType<KaliPlayerController>();
            if (player == null) return;

            player.OnShopRequested += HandleShopRequested;
            player.OnShopClosed += HandleShopClosed;
            SetOpen(player.IsShopOpen);
        }

        private void HandleShopRequested()
        {
            SetOpen(true);
        }

        private void HandleShopClosed()
        {
            SetOpen(false);
        }

        private void HandleToolEvent(ToolDefinition tool)
        {
            Refresh();
        }

        private void HandleEquippedEvent(ToolDefinition tool)
        {
            Refresh();
        }

        private void WireButtons()
        {
            if (binsButton != null) binsButton.onClick.AddListener(OnBuyBins);
            for (int i = 0; i < Tiers.Length; i++)
            {
                if (tierButtons[i] == null) continue;
                int slot = i;
                tierButtons[i].onClick.AddListener(() => OnBuyTier(slot));
            }

            for (int i = 0; i < ToolCount; i++)
            {
                if (toolButtons[i] == null) continue;
                int toolIndex = i + 1;
                toolButtons[i].onClick.AddListener(() => OnSelectTool(toolIndex));
            }
        }

        public void OnBuyBins()
        {
            if (manager == null) return;
            manager.BuyKampungBins();
            Refresh();
        }

        public void OnBuyTier(int slot)
        {
            if (manager == null || slot < 0 || slot >= Tiers.Length) return;
            manager.BuyUpgrade(Tiers[slot]);
            Refresh();
        }

        public void OnSelectTool(int toolIndex)
        {
            if (manager == null) return;
            // Slot = role: buying goes into the tool's role slot and auto trades in the old one (50% credit).
            if (manager.IsToolOwned(toolIndex)) manager.SelectTool(toolIndex);
            else manager.BuyTool(toolIndex);
            Refresh();
        }

        private void SetOpen(bool open)
        {
            if (group == null) return;
            group.blocksRaycasts = open; // input is live at once; only the picture eases in
            group.interactable = open;
            if (open)
            {
                shopIntro = 0f;
                ApplyShopIntro(0f);
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                Refresh();
            }
            else
            {
                group.alpha = 0f;
            }
        }

        // Card 0.97 to 1 scale, whole shop fades in, over EntranceSeconds.
        private void ApplyShopIntro(float t)
        {
            group.alpha = KaliUiAnim.EaseOutCubic(t);
            if (shopCard != null) shopCard.localScale = Vector3.one * KaliUiAnim.EntranceScaleAt(t);
        }

        private void Refresh()
        {
            if (manager == null || group == null) return;
            if (!group.blocksRaycasts) return; // closed: skip the refresh (was alpha 0 before)

            SetText(rupiahValue, "Rp " + FormatRupiah(manager.rupiah));
            SetText(trustValue, "Kepercayaan warga " + manager.communityTrust.ToString(Invariant));

            // Bins: one-time install.
            bool binsOwned = manager.kampungBinsInstalled;
            bool binsAffordable = manager.rupiah >= BinsPrice;
            SetButton(binsButton, !binsOwned && binsAffordable);
            SetText(binsStatus, binsOwned ? "TERPASANG" : (binsAffordable ? "BELI  Rp " + FormatRupiah(BinsPrice) : "KURANG Rp " + FormatRupiah(BinsPrice - manager.rupiah)));

            // Armada tiers: owned, affordable, or locked by price.
            for (int i = 0; i < Tiers.Length; i++)
            {
                bool owned = manager.IsUpgradeOwned(Tiers[i]);
                int cost = RiverGameManager.GetUpgradeCost(Tiers[i]);
                bool affordable = manager.rupiah >= cost;
                bool forSale = Tiers[i] != UpgradeTier.Galah4m; // it only sets a flag nothing reads
                SetButton(tierButtons[i], forSale && !owned && affordable);
                SetText(tierStatus[i], !forSale ? "TIDAK DIJUAL" : owned ? "DIMILIKI" : (affordable ? "BELI  Rp " + FormatRupiah(cost) : "KURANG Rp " + FormatRupiah(cost - manager.rupiah)));
            }

            // Tools (grouped by role rows in the prefab). Money alone decides what can be bought; every card says why it
            // cannot be: not sold (treasure) or how much money is still missing. Clicking one repeats the reason.
            // TODO(Niki): restyle the role rows / cards (DESIGN.md vellum panels, role icons).
            for (int i = 0; i < ToolCount; i++)
            {
                int index = i + 1;
                bool owned = manager.IsToolOwned(index);
                bool equipped = index == manager.equippedToolIndex;
                bool sold = ToolCatalog.SourceOf(index) == ToolSource.Shop;
                int price = manager.GetToolPrice(index);
                bool canBuy = sold && !owned && manager.rupiah >= price;
                SetButton(toolButtons[i], !equipped);
                if (toolBg[i] != null) toolBg[i].color = equipped ? Zone0 : (owned || canBuy ? Vellum : Track);
                SetText(toolStatus[i], ToolStatus(index, equipped, owned, sold, canBuy, price));
                if (toolStatus[i] != null) toolStatus[i].color = equipped ? Vellum : (canBuy ? Teal : (owned ? Ink : (sold ? InkSecondary : Alert)));
                // TODO(Niki): restyle the lift line.
                int lift = ToolCatalog.GetTool(index).BatchCount;
                bool tooMuch = lift > manager.cargoCapacity;
                SetText(toolLift[i], !sold && !owned ? "Cari di kaki gunung"
                    : tooMuch ? lift.ToString(Invariant) + ": melebihi daya angkut" : "Angkat " + lift.ToString(Invariant));
                if (toolLift[i] != null) toolLift[i].color = equipped ? Vellum : (tooMuch ? Ink : InkSecondary);
                if (toolName[i] != null) toolName[i].color = equipped ? Vellum : Ink; // ink on the black card was unreadable
            }

            SetText(footer, "Satu slot = satu peran; alat lama ditukar (kredit 50%). TIDAK DIJUAL = harta karun di kaki Gunung Sampah. [E] / Esc menutup.");
        }

        private string ToolStatus(int index, bool equipped, bool owned, bool sold, bool canBuy, int price)
        {
            if (equipped) return "SEDANG DIPAKAI";
            if (owned) return "GANTI KE INI";
            if (!sold) return "TIDAK DIJUAL";
            if (!canBuy) return "KURANG Rp " + FormatRupiah(price - manager.rupiah);
            return (manager.GetTradeInCredit(index) > 0 ? "TUKAR " : "BELI ") + (price >= 0 ? "Rp " + FormatRupiah(price) : "+Rp " + FormatRupiah(-price));
        }

        private static void SetButton(Button button, bool interactable)
        {
            if (button != null) button.interactable = interactable;
        }

        private static string FormatRupiah(int amount)
        {
            return amount.ToString("#,0", Invariant).Replace(',', '.');
        }

        private T Find<T>(string path) where T : Component
        {
            // The builder parents everything under Card, so try that too.
            Transform t = transform.Find(path);
            if (t == null) t = transform.Find("Card/" + path);
            return t != null ? t.GetComponent<T>() : null;
        }

        private static void SetText(TMP_Text target, string value)
        {
            if (target != null) target.text = value;
        }
    }
}
