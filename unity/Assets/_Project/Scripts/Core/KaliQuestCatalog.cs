namespace KaliRiverSweeper.Core
{
    public enum KaliQuestTrigger
    {
        Talk,  // [E] talk to the giver group starts it
        Storm  // starts automatically when a storm begins
    }

    // One row of the quest table. Read by KaliQuestManager; no ScriptableObjects (ponytail).
    public sealed class KaliQuestDef
    {
        public string Id;
        public string Title;
        public string Ask;                  // Bahasa text shown on start
        public string GiverGroup;           // KaliAmbientNpc.groupId of the giver (Storm: the kids to reach)
        public KaliQuestTrigger Trigger;
        public int Prerequisite = -1;       // index into All that must be done first, -1 = none
        public int Goal = 1;
        public float TimeLimit;             // seconds, 0 = none
        public int TrustReward;
        public int TrustFail;               // trust change on failure (Evakuasi: -10)
        public int ToolReward;              // tool index for RiverGameManager.GrantTool, 0 = none
        public bool Sampan;                 // sampanUnlocked = true
        public bool TrashBoom;              // trashBoomActive = true
    }

    public static class KaliQuestCatalog
    {
        public const int Belajar = 0, Jarum = 1, Kail = 2, Bola = 3, Gotong = 4, Evakuasi = 5;

        public static readonly KaliQuestDef[] All =
        {
            new KaliQuestDef
            {
                Id = "belajar_memilah", Title = "Belajar Memilah", GiverGroup = "npc_chatter_east_warung",
                Trigger = KaliQuestTrigger.Talk, Goal = 3, TrustReward = 10,
                Ask = "Antar sampah bersih ke Bank Sampah, Pos Medis, dan Karantina, masing-masing sekali."
            },
            new KaliQuestDef
            {
                Id = "jarum_tangga_cuci", Title = "Jarum di Tangga Cuci", GiverGroup = "npc_washer_west_mid",
                Trigger = KaliQuestTrigger.Talk, Goal = 3, TrustReward = 15, ToolReward = 10,
                Ask = "Ambil 3 limbah medis di tangga cuci, lalu antar ke Pos Medis tanpa tertusuk."
            },
            new KaliQuestDef
            {
                Id = "kail_nyangkut", Title = "Kail Nyangkut", GiverGroup = "npc_fisher_jetty2",
                Trigger = KaliQuestTrigger.Talk, Goal = 6, TimeLimit = 60f, TrustReward = 15, ToolReward = 13, Sampan = true,
                Ask = "Angkat 6 sampah nyangkut di dermaga 2 dalam 60 detik."
            },
            new KaliQuestDef
            {
                Id = "bola_hanyut", Title = "Bola Hanyut", GiverGroup = "npc_kids_west_jetty3",
                Trigger = KaliQuestTrigger.Talk, Goal = 1, TrustReward = 10, ToolReward = 12,
                Ask = "Kejar bola yang hanyut sebelum sampai Pintu Air."
            },
            new KaliQuestDef
            {
                Id = "gotong_royong", Title = "Gotong Royong", GiverGroup = "npc_chatter_east_warung",
                Trigger = KaliQuestTrigger.Talk, Prerequisite = Belajar, Goal = 15, TrustReward = 20, TrashBoom = true,
                Ask = "Sortir 15 sampah dengan benar sebelum badai berikutnya."
            },
            new KaliQuestDef
            {
                Id = "evakuasi", Title = "Evakuasi", GiverGroup = "npc_kids_east_shallow",
                Trigger = KaliQuestTrigger.Storm, TimeLimit = 20f, Goal = 1, TrustReward = 10, TrustFail = -10, ToolReward = 18,
                Ask = "Badai! Dekati anak-anak di air dalam 20 detik."
            }
        };
    }
}
