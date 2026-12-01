using UnityEngine;
using UnityEngine.UI;
using KaliRiverSweeper.Core;
using KaliRiverSweeper.Player;

namespace KaliRiverSweeper.Editor
{
    public static partial class KaliCoreQaTests
    {
        // Playtest 2026-11-29: the shop reads at a glance and every card state matches the purchase rules.
        private static void VerifyShop()
        {
            KaliShop baked = UnityEngine.Object.FindObjectOfType<KaliShop>();
            bool icons = baked != null && baked.upgradeIcons.Length == KaliShop.Items.Length;
            for (int i = 0; icons && i < KaliShop.Items.Length; i++) icons = KaliShop.Items[i].crew || baked.upgradeIcons[i] != null; // Regu Warga icon bakes later; its card works without it
            Assert(icons, "Baked scene has the shop with an icon per boat and machine");
            Assert(GameObject.Find("Canvas_ShopBankSampah") == null, "The old shop canvas is switched off");

            GameObject zone = GameObject.Find("Koperasi Desa (Kopdes)" + KaliPlayerController.ServicePointSuffix);
            GameObject counter = GameObject.Find("Kopdes_Konter");
            Assert(zone != null && counter != null, "The Kopdes has its service zone and counter");
            SphereCollider ring = zone.GetComponent<SphereCollider>();
            Vector3 point = zone.transform.TransformPoint(ring.center);
            Bounds desk = counter.GetComponent<Collider>().bounds;
            Vector3 level = new Vector3(point.x, desk.center.y, point.z);
            float gap = Vector3.Distance(level, desk.ClosestPoint(level));
            float reach = ring.radius * zone.transform.lossyScale.x + KaliPlayerController.ServicePointSlack;
            Assert(gap <= reach, $"The shop zone reaches the counter ({gap:0.00} m, reach {reach:0.00})");

            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                var host = ctx.Track(new GameObject("QA_Shop"));
                host.AddComponent<KaliHud>();
                KaliShop shop = host.AddComponent<KaliShop>();
                shop.Show(true);

                Transform Card(int index)
                {
                    foreach (RectTransform t in host.GetComponentsInChildren<RectTransform>(true))
                        if (t.name == "Tool_" + index.ToString("00")) return t;
                    return null;
                }
                string Said(int index, string name) => Card(index).Find(name).GetComponent<Text>().text;
                for (int i = 1; i <= ToolCatalog.AllTools.Count; i++) Assert(Card(i) != null, "Every tool has a card: #" + i);

                gm.rupiah = 5000;
                shop.Refresh(gm);
                Assert(Said(1, "Status") == "SEDANG DIPAKAI", "The starter spoon is in hand");
                Assert(Said(2, "Status").StartsWith("BELI ") && Card(2).Find("Badge").gameObject.activeSelf, "An affordable next step says BELI and BERIKUTNYA");
                Assert(Said(14, "Note").StartsWith("kurang ") && Card(14).Find("Progress").gameObject.activeSelf, "A dear tool shows what is missing");
                Assert(Said(5, "Status") == "HARTA KARUN", "An egg tool says it is treasure");
                Assert(Said(5, "Name") == "???" && Said(5, "Lift").Contains("?") && !Said(5, "Lift").Contains("16")
                    && Card(5).Find("Mystery").GetComponent<Text>().enabled && !Card(5).Find("Icon").GetComponent<RawImage>().enabled,
                    "An unfound egg tool shows ? for its name, picture and numbers");

                shop.Choose(14);
                Assert(!gm.IsToolOwned(14) && gm.rupiah == 5000, "Clicking a dear card buys nothing");
                shop.Choose(5);
                Assert(!gm.IsToolOwned(5), "An egg tool cannot be bought");
                Assert(!gm.lastStatusMessage.Contains("Ember"), "Clicking it does not name it: " + gm.lastStatusMessage);
                Assert(gm.GrantTool(5), "Found egg tool #05");
                shop.Refresh(gm);
                Assert(Said(5, "Name") == "Serok Ember Kecil" && Said(5, "Lift").Contains("16") && !Card(5).Find("Mystery").GetComponent<Text>().enabled,
                    "A found egg tool shows its details");
                shop.Choose(2);
                Assert(gm.IsToolOwned(2) && gm.equippedToolIndex == 2 && gm.rupiah == 2000, "Clicking an affordable card buys and equips it");
                Assert(Said(2, "Status") == "SEDANG DIPAKAI", "The card turns to in hand");

                // Best tool from the start, if the money is there.
                gm.rupiah = 2000000;
                gm.plastik = 4000; gm.logam = 160; // tool #14 materials (plastik and logam only)
                shop.Choose(14);
                Assert(gm.IsToolOwned(14), "No earnings lock: the best net can be bought at once");

                // Owned but not in hand: a second slot.
                shop.Choose(3);
                shop.Choose(14);
                Assert(gm.equippedToolIndex == 14 && Said(3, "Status") == "GANTI KE INI", "An owned tool in another slot says GANTI KE INI");
                shop.Choose(3);
                Assert(gm.equippedToolIndex == 3, "Clicking it takes it in hand");

                gm.rupiah = 2000000;
                shop.Refresh(gm);
                Assert(Said(2, "Status").StartsWith("tukar ") && Said(2, "Note") == "lebih kecil", "A smaller net is offered quietly, not as the next buy");

                // Materials: money is enough but plastik is short, so the card says KURANG BAHAN and nothing is charged.
                gm.rupiah = 2000000;
                gm.plastik = gm.apd = gm.logam = 0;
                shop.Refresh(gm);
                Assert(Said(18, "Status") == "KURANG BAHAN" && Said(18, "Materials") == "P 800 · L 240" && !Card(18).Find("Button").GetComponent<Image>().enabled, "A tool short of materials says KURANG BAHAN, not BELI");
                Assert(Said(3, "Materials") == "", "A tool without a material cost shows no material line");
                int matsMoney = gm.rupiah;
                shop.Choose(18);
                Assert(!gm.IsToolOwned(18) && gm.rupiah == matsMoney, "A tool short of materials is refused and charges nothing");
                gm.plastik = 800; gm.logam = 240;
                shop.Refresh(gm);
                Assert(gm.GetTradeInCredit(18) > 0 && Said(18, "Status").StartsWith("TUKAR ") && Said(18, "Materials") == "P 800 · L 240",
                    "With the materials in stock the card offers the trade-in (TUKAR), since owned Capit #3 gives credit");

                int before = gm.rupiah;
                shop.ShowPage(true);
                for (int i = 0; i < KaliShop.Items.Length; i++)
                {
                    if (KaliShop.Items[i].bins || KaliShop.Items[i].tier != UpgradeTier.Sack) continue;
                    shop.BuyItem(i);
                    Assert(gm.IsUpgradeOwned(UpgradeTier.Sack) && gm.rupiah == before - RiverGameManager.GetUpgradeCost(UpgradeTier.Sack), "Buying the sack charges once");
                    int after = gm.rupiah;
                    shop.BuyItem(i);
                    Assert(gm.rupiah == after, "An owned item is not charged again");
                }
                for (int i = 0; i < KaliShop.Items.Length; i++)
                {
                    if (KaliShop.Items[i].bins) shop.BuyItem(i);
                }
                Assert(gm.kampungBinsInstalled, "Village bins can be bought from the second page");
            }
        }

        // Recycled materials and the Regu Warga crew: earned on clean delivery, spent on tools, crew pauses and pays upkeep.
        private static void VerifyMaterialsAndCrew()
        {
            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                gm.communityTrust = 50;

                // Own station: one material per bundle of its class. Gudang Pengepul and wrong stations: none.
                Assert(QaPickup(gm, WasteClass.Normal, 3) && gm.DiscardWasteAtStation(DiscardStationType.BankSampah, WasteClass.Normal) > 0 && gm.plastik == 3,
                    "Bank Sampah pays 1 plastik per bundle");
                Assert(gm.lastStatusMessage.Contains("· +3 Plastik"), "The station message names the materials: " + gm.lastStatusMessage);
                Assert(QaPickup(gm, WasteClass.Normal, 2), "Two bundles for the Pengepul");
                gm.DiscardWasteAtStation(DiscardStationType.GudangPengepul, WasteClass.Normal);
                Assert(gm.plastik == 3, "Gudang Pengepul earns no materials");
                Assert(QaPickup(gm, WasteClass.Normal, 1), "One bundle for the wrong station");
                gm.DiscardWasteAtStation(DiscardStationType.PosMedisB3, WasteClass.Normal);
                Assert(gm.plastik == 3, "A wrong station earns no materials");
                Assert(gm.PayDropPickup(DiscardStationType.BankSampah, 10) > 0 && gm.plastik == 3 + 7, "A drop box keeps 70%: 10 bundles give 7 plastik");
                Assert(QaPickup(gm, WasteClass.Medical, 2) && gm.DiscardWasteAtStation(DiscardStationType.PosMedisB3, WasteClass.Medical) > 0 && gm.apd == 2,
                    "Pos Medis pays APD per medical bundle");
                Assert(QaPickup(gm, WasteClass.Biohazard, 1) && gm.DiscardWasteAtStation(DiscardStationType.KarantinaBiohazard, WasteClass.Biohazard) > 0 && gm.logam == 1,
                    "Karantina pays logam per biohazard bundle");

                // Buying: short materials are refused with the missing part named and no Rupiah charged; enough is consumed.
                Assert(!gm.MaterialsMatter, "A new player sees no material line");
                gm.plastik = 599;
                gm.rupiah = 1000000;
                Assert(!gm.BuyTool(9) && gm.rupiah == 1000000 && gm.plastik == 599 && gm.lastStatusMessage.Contains("Plastik kurang 1"),
                    "BuyTool refuses short materials, naming the missing part, and charges nothing");
                gm.plastik = 600;
                Assert(gm.BuyTool(9) && gm.plastik == 0 && gm.rupiah == 1000000 - 286000, "BuyTool consumes 600 plastik and the Rupiah price");
                Assert(gm.MaterialsMatter, "Serok #9 makes the material line matter");

                // Regu Warga: hire needs Rupiah and trust; Ronda Kali removes 1 bundle a second (5 bundles in 5 s, 20 HP each).
                gm.rupiah = 1000000;
                gm.communityTrust = 30;
                Assert(!gm.BuyCrew() && gm.crewLevel == 0 && gm.rupiah == 1000000, "Regu Warga refuses hire below trust 40");
                gm.communityTrust = 50;
                Assert(gm.BuyCrew() && gm.crewLevel == 1 && gm.rupiah == 1000000 - 150000, "Ronda Kali is hired for Rp 150.000");
                gm.monsoonCountdownRemaining = 100000f; // no storm during the QA ticks
                int hp = gm.mountainHp;
                InvokeNonPublic(gm, "Tick", 5f);
                Assert(hp - gm.mountainHp == 5 * RiverGameManager.HpPerBundle, "Ronda Kali lifts 1 bundle per second");

                // Gotong Royong: 30% share of 3 bundles a second gives 0.9 plastik a second; fractions carry until whole.
                gm.communityTrust = 70;
                gm.crewLevel = 2;
                gm.plastik = 0;
                InvokeNonPublic(gm, "Tick", 1f);
                InvokeNonPublic(gm, "Tick", 1f);
                Assert(gm.plastik == 1, "Gotong Royong shares 30% as plastik, fractions carried");

                // A storm pauses the crew: nothing removed.
                int hpStorm = gm.mountainHp;
                gm.SetWeather(true);
                InvokeNonPublic(gm, "Tick", 5f);
                Assert(gm.mountainHp == hpStorm && gm.CrewStatusLabel == "berhenti (badai)", "A storm pauses the crew");
                gm.SetWeather(false);

                // Trust below the level minimum (60) pauses it, with one alert; back above it resumes.
                gm.communityTrust = 50;
                int hpTrust = gm.mountainHp;
                InvokeNonPublic(gm, "Tick", 5f);
                Assert(gm.mountainHp == hpTrust && gm.lastStatusMessage.Contains("kepercayaan warga"), "Trust under 60 pauses the crew with an alert");
                gm.communityTrust = 70;
                InvokeNonPublic(gm, "Tick", 1f);
                Assert(gm.CrewStatusLabel == "aktif" && gm.lastStatusMessage.Contains("kembali bekerja"), "The crew resumes when trust is back");

                // Trust drops, then recovers during a storm: "kembali bekerja" waits until the storm is over.
                gm.communityTrust = 50;
                InvokeNonPublic(gm, "Tick", 1f);
                gm.SetWeather(true);
                gm.communityTrust = 70;
                string stormMsg = gm.lastStatusMessage;
                InvokeNonPublic(gm, "Tick", 1f);
                Assert(gm.lastStatusMessage == stormMsg && !gm.lastStatusMessage.Contains("kembali bekerja"), "Back at work is not said during a storm");
                gm.SetWeather(false);
                InvokeNonPublic(gm, "Tick", 1f);
                Assert(gm.lastStatusMessage.Contains("kembali bekerja"), "Back at work is said once the storm is over");

                // Unpaid upkeep (Ronda Kali, no share so no money comes in): 300 active seconds with no Rupiah stops the crew; paying restarts it and charges then.
                gm.crewLevel = 1;
                gm.rupiah = 0;
                for (int s = 0; s < 600; s++) InvokeNonPublic(gm, "Tick", 0.5f);
                Assert(gm.CrewStatusLabel == "berhenti (upkeep belum dibayar)" && gm.lastStatusMessage.Contains("upkeep"), "Unpaid upkeep stops the crew with an alert");
                int hpUnpaid = gm.mountainHp;
                InvokeNonPublic(gm, "Tick", 2f);
                Assert(gm.mountainHp == hpUnpaid, "An unpaid crew removes nothing");
                gm.rupiah = 50000;
                InvokeNonPublic(gm, "Tick", 0.5f);
                Assert(gm.CrewStatusLabel == "aktif" && gm.rupiah == 50000 - 20000, "Paying the Rp 20.000 upkeep restarts the crew by itself");

                // Hiring level 2 and 3 consumes APD (200 and 600); short APD is refused with nothing charged. Upkeep stays money only.
                gm.crewLevel = 1;
                gm.communityTrust = 70;
                gm.rupiah = 0;
                for (int s = 0; s < 600; s++) InvokeNonPublic(gm, "Tick", 0.5f); // unpaid upkeep stops Ronda Kali
                Assert(gm.CrewStatusLabel == "berhenti (upkeep belum dibayar)", "Ronda Kali is unpaid before the hire");
                gm.rupiah = 1000000;
                gm.apd = 199;
                Assert(!gm.BuyCrew() && gm.crewLevel == 1 && gm.rupiah == 1000000 && gm.apd == 199 && gm.lastStatusMessage.Contains("APD kurang 1"),
                    "Gotong Royong refuses short APD, names how much, and charges nothing");
                gm.apd = 200;
                Assert(gm.BuyCrew() && gm.crewLevel == 2 && gm.rupiah == 1000000 - 750000 && gm.apd == 0, "Gotong Royong costs Rp 750.000 and 200 APD");
                Assert(gm.CrewStatusLabel == "aktif", "A hire clears the unpaid upkeep stop and restarts the crew");

                // The crew's money share pays an unpaid fine first, as the stations do.
                gm.unpaidFineDebt = 1000000;
                int debtBefore = gm.unpaidFineDebt, rpBefore = gm.rupiah;
                gm.communityTrust = 70;
                InvokeNonPublic(gm, "Tick", 5f);
                Assert(gm.unpaidFineDebt < debtBefore && gm.rupiah == rpBefore, "The crew's share pays the fine debt before any Rupiah is kept");
                gm.communityTrust = 80;
                gm.rupiah = 2500000;
                gm.apd = 599;
                Assert(!gm.BuyCrew() && gm.crewLevel == 2 && gm.rupiah == 2500000 && gm.apd == 599, "Armada Warga refuses short APD and charges nothing");
                gm.apd = 600;
                Assert(gm.BuyCrew() && gm.crewLevel == 3 && gm.rupiah == 0 && gm.apd == 0, "Armada Warga costs Rp 2.500.000 and 600 APD");

                // A new run clears the crew and the materials.
                gm.RestartRun();
                Assert(gm.crewLevel == 0 && gm.plastik == 0 && gm.apd == 0 && gm.logam == 0 && gm.CrewStatusLabel == string.Empty,
                    "A new run hires no crew and clears the materials");
            }
        }
    }
}
