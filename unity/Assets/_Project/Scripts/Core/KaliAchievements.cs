using System.Text;
using UnityEngine;

namespace KaliRiverSweeper.Core
{
    /// <summary>Nine run achievements. Unlocks persist in PlayerPrefs and are checked from RiverGameManager events.</summary>
    public static class KaliAchievements
    {
        public static readonly (string Id, string Title, string Desc)[] All =
        {
            ("first_scoop", "Sendok Pertama", "Ambil bundel sampah pertama dari sungai."),
            ("deliver_10", "Setoran Rajin", "Setor 10 bundel ke stasiun yang benar dalam satu run."),
            ("capit_ular", "Capit Ular", "Punya Capit Ular (alat #10)."),
            ("three_tools", "Tiga Alat", "Beli 3 alat."),
            ("sampan", "Sampan Kayu", "Punya sampan kayu."),
            ("kampung_bins", "Tong Kampung", "Pasang tempat sampah kampung."),
            ("trust_80", "Warga Percaya", "Kepercayaan warga mencapai 80."),
            ("storm_survived", "Badai Pertama", "Lewati badai monsun pertama."),
            ("clean_victory", "Sungai Bersih", "Menangkan akhir sungai bersih."),
        };

        // ponytail: one cumulative counter for tool purchases; the other conditions are read straight from the manager.
        private const string ToolsBoughtKey = "kali_tools_bought";
        private static RiverGameManager bound;

        public static int UnlockedCount
        {
            get
            {
                int n = 0;
                foreach (var a in All) if (IsUnlocked(a.Id)) n++;
                return n;
            }
        }

        public static bool IsUnlocked(string id) => PlayerPrefs.GetInt("kali_ach_" + id, 0) == 1;

        public static string ListText()
        {
            var sb = new StringBuilder();
            foreach (var a in All)
            {
                sb.Append(IsUnlocked(a.Id) ? "[x] " : "[ ] ").Append(a.Title).Append('\n');
                sb.Append("      ").Append(a.Desc).Append('\n');
            }
            return sb.ToString();
        }

        public static void Attach(RiverGameManager gm)
        {
            if (gm == bound) return;
            Detach();
            if (gm == null) return;
            bound = gm;
            gm.OnStateChanged += CheckState;
            gm.OnWeatherChanged += OnWeather;
            gm.OnBundlesGrabbed += OnBundles;
            gm.OnPurchase += OnPurchase;
            gm.OnEndingTriggered += OnEnding;
            CheckState();
        }

        // A destroyed manager (scene reload) compares equal to null, so its events are simply dropped.
        public static void Detach()
        {
            if (bound != null)
            {
                bound.OnStateChanged -= CheckState;
                bound.OnWeatherChanged -= OnWeather;
                bound.OnBundlesGrabbed -= OnBundles;
                bound.OnPurchase -= OnPurchase;
                bound.OnEndingTriggered -= OnEnding;
            }
            bound = null;
        }

        private static void CheckState()
        {
            RiverGameManager gm = bound;
            if (gm == null) return;
            if (gm.recycledKg >= 50) Unlock("deliver_10"); // 5 kg per clean bundle (PayCleanDelivery)
            if (gm.IsToolOwned(10)) Unlock("capit_ular");
            if (gm.IsUpgradeOwned(UpgradeTier.WoodenSampan)) Unlock("sampan");
            if (gm.kampungBinsInstalled) Unlock("kampung_bins");
            if (gm.communityTrust >= 80) Unlock("trust_80");
            if (gm.stormsSurvived >= 1) Unlock("storm_survived");
            if (PlayerPrefs.GetInt(ToolsBoughtKey, 0) >= 3) Unlock("three_tools");
        }

        private static void OnWeather(bool isMonsoonStorm) => CheckState();

        private static void OnBundles(WasteClass wasteClass, int count, Vector3 aimPoint) => Unlock("first_scoop");

        private static void OnPurchase(string purchase)
        {
            foreach (ToolDefinition tool in ToolCatalog.AllTools)
            {
                if (tool.DisplayName != purchase) continue;
                PlayerPrefs.SetInt(ToolsBoughtKey, PlayerPrefs.GetInt(ToolsBoughtKey, 0) + 1);
                break;
            }
            CheckState();
        }

        private static void OnEnding(GameEnding ending)
        {
            if (ending == GameEnding.TrueSdgVictory) Unlock("clean_victory");
        }

        // Returns true only for the first unlock; repeats are no-ops.
        public static bool Unlock(string id)
        {
            if (IsUnlocked(id)) return false;
            PlayerPrefs.SetInt("kali_ach_" + id, 1);
            PlayerPrefs.Save();
            foreach (var a in All)
            {
                if (a.Id == id && bound != null) bound.NotifyInfo("Pencapaian terbuka: " + a.Title);
            }
            return true;
        }
    }
}
