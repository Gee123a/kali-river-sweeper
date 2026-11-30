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
            Assert(baked != null && baked.upgradeIcons.Length == KaliShop.Items.Length && System.Array.TrueForAll(baked.upgradeIcons, t => t != null),
                "Baked scene has the shop with an icon per boat and machine");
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
    }
}
