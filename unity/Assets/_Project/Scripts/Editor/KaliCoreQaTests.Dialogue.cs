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
                // River lines follow the Gunung Sampah, so pin the stage and start every cursor at row 1.
                KaliNpcDialogue.Restart();
                gm.isMonsoonStorm = false; gm.communityTrust = 50; gm.waterClarity = 0.9f;
                gm.gunungSampahHealth = 0.9f;
                Assert(KaliNpcDialogue.RiverStage(gm) == 0, "Health 0.9 is river stage 0 (under 25% cleared)");
                Assert(KaliNpcInteractable.PickLine(gm, "Pak RT Agus") == "Nak, pos ronda masih bau kali. Bantu angkat sampahnya dulu ya, warga udah pada nunggu.", "Pak RT stage-0 river line from CSV");
                Assert(KaliNpcInteractable.PickLine(gm, "Warga") == "Airnya mulai jernih, Nak!", "Unnamed villager with no CSV rows keeps built-in calm line");
                Assert(KaliNpcInteractable.PickLine(gm, "Warga Warung Timur") == "Rek, warung timur ini akeh tamune sing isih buang sampah nang kali. Aku nesu.", "Warga Warung Timur stage-0 river line from CSV");

                // Trust >= 70 puts a 1-in-3 warm line in front of the stage line, so accept either.
                gm.communityTrust = 80;
                string darto = KaliNpcInteractable.PickLine(gm, "Pak Darto");
                Assert(darto == "Kail saya nggak sering nyangkut lagi sejak kamu rajin nyapu kali." ||
                       darto == "Nak, joranku wes suwe nggak tak ceblokake. Kali ini ora ono iwake.",
                    "Pak Darto says his high-trust line, or his stage-0 river line when the 1-in-3 roll misses");

                gm.communityTrust = 10;
                Assert(KaliNpcInteractable.PickLine(gm, "Raka") == "Kata Ibu nggak boleh main deket sungai dulu soalnya masih banyak racun...", "Raka low trust line beats clarity and stage");

                gm.communityTrust = 50; gm.waterClarity = 0.2f;
                Assert(KaliNpcInteractable.PickLine(gm, "Bu Siti") == "Nak, nyuci di kali sekarang nggak betah. Baunya nggak ilang-ilang, pengen cepet balik.", "Bu Siti stage-0 river line beats the old dirty line");

                gm.isMonsoonStorm = true;
                Assert(KaliNpcInteractable.PickLine(gm, "Mbok Nah") == "Warung Mbok tutup bentar ya, Nak, hujan angin. Kamu berteduh juga!", "Mbok Nah storm line beats every state");
                Assert(KaliNpcInteractable.PickLine(gm) == "Cepat naik! Banjir!", "Unnamed storm line keeps built-in text");
            }
        }
    }
}
#endif
