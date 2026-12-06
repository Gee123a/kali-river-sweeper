#if UNITY_EDITOR
using KaliRiverSweeper.Core;
using UnityEngine;

namespace KaliRiverSweeper.Editor
{
    public static partial class KaliCoreQaTests
    {
        private static void VerifyVillagerDialogue()
        {
            Assert(System.IO.File.ReadAllText(Application.dataPath + "/../../docs/NPC_DIALOGUE_KALI.csv") ==
                   System.IO.File.ReadAllText(Application.dataPath + "/_Project/Data/Resources/NPC_DIALOGUE_KALI.csv"),
                "Game copy of NPC_DIALOGUE_KALI.csv matches docs/ (copy it over after editing)");

            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;

                // Named villagers read NPC_DIALOGUE_KALI (quoted commas survive the CSV parse).
                gm.isMonsoonStorm = false; gm.communityTrust = 50; gm.waterClarity = 0.9f;
                Assert(KaliNpcInteractable.PickLine(gm, "Pak RT Agus") == "Pagi, Nak! Pelan-pelan aja, yang penting sampahnya kepilah bener.", "Pak RT calm line from CSV");
                Assert(KaliNpcInteractable.PickLine(gm, "Warga") == "Airnya mulai jernih, Nak!", "Unnamed villager keeps built-in calm line");
                Assert(KaliNpcInteractable.PickLine(gm, "Warga Warung Timur") == "Airnya mulai jernih, Nak!", "Villager with no state rows keeps built-in line");

                gm.communityTrust = 80;
                Assert(KaliNpcInteractable.PickLine(gm, "Pak Darto") == "Kail saya nggak sering nyangkut lagi sejak kamu rajin nyapu kali.", "Pak Darto high trust line from CSV");

                gm.communityTrust = 10;
                Assert(KaliNpcInteractable.PickLine(gm, "Raka") == "Kata Ibu nggak boleh main deket sungai dulu soalnya masih banyak racun...", "Raka low trust line beats clarity");

                gm.communityTrust = 50; gm.waterClarity = 0.2f;
                Assert(KaliNpcInteractable.PickLine(gm, "Bu Siti") == "Nyuci baju malah bau got, Nak. Banyak plastik nyangkut di tangga.", "Bu Siti dirty line from CSV");

                gm.isMonsoonStorm = true;
                Assert(KaliNpcInteractable.PickLine(gm, "Mbok Nah") == "Warung Mbok tutup bentar ya, Nak, hujan angin. Kamu berteduh juga!", "Mbok Nah storm line beats every state");
                Assert(KaliNpcInteractable.PickLine(gm) == "Cepat naik! Banjir!", "Unnamed storm line keeps built-in text");
            }
        }
    }
}
#endif
