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
        public int RupiahReward;            // cash prize; quests no longer hand out tools, boats or machines
        public int PlastikReward, ApdReward, LogamReward; // J4: recycled materials, mostly Logam (scarce: 1 per B3 bundle)
    }

    public static class KaliQuestCatalog
    {
        public const int Belajar = 0, Jarum = 1, Kail = 2, Bola = 3, Gotong = 4, Evakuasi = 5;

        public const int BelajarPerStation = 5;   // Belajar: clean bundles needed at each of the three stations
        public const int JarumAllowedPricks = 1;  // Jarum: one needle prick is forgiven, the second fails it

        // Playtest 2026-11-29: goals raised and prizes cut to cash + trust (they were too easy and too generous).
        // J4 (6 Dec): plus materials, mostly Logam: 220 Logam over all six, less than one Ganco Tombak (360).
        public static readonly KaliQuestDef[] All =
        {
            new KaliQuestDef
            {
                Id = "belajar_memilah", Title = "Belajar Memilah", GiverGroup = "npc_chatter_east_warung",
                Trigger = KaliQuestTrigger.Talk, Goal = 3 * BelajarPerStation, TrustReward = 5, RupiahReward = 10000, LogamReward = 20, PlastikReward = 50,
                Ask = "Setor minimal 5 sampah bersih ke Bank Sampah, 5 ke Pos Medis, dan 5 ke Karantina."
            },
            new KaliQuestDef
            {
                Id = "jarum_tangga_cuci", Title = "Jarum di Tangga Cuci", GiverGroup = "npc_washer_west_mid",
                Trigger = KaliQuestTrigger.Talk, Goal = 12, TimeLimit = 150f, TrustReward = 8, RupiahReward = 35000, LogamReward = 30, ApdReward = 30,
                Ask = "Ambil 12 limbah medis di tangga cuci dan antar ke Pos Medis dalam 150 detik. Maksimal tertusuk sekali."
            },
            new KaliQuestDef
            {
                Id = "kail_nyangkut", Title = "Kail Nyangkut", GiverGroup = "npc_fisher_jetty2",
                Trigger = KaliQuestTrigger.Talk, Goal = 40, TimeLimit = 30f, TrustReward = 6, RupiahReward = 30000, LogamReward = 40, PlastikReward = 100,
                Ask = "Angkat 40 sampah nyangkut di dermaga 2 dalam 30 detik."
            },
            new KaliQuestDef
            {
                Id = "bola_hanyut", Title = "Bola Hanyut", GiverGroup = "npc_kids_west_jetty3",
                Trigger = KaliQuestTrigger.Talk, Goal = 3, TrustReward = 5, RupiahReward = 25000, LogamReward = 20, PlastikReward = 80,
                Ask = "Tangkap 3 bola yang hanyut, makin lama makin cepat. Satu lolos ke Pintu Air, gagal."
            },
            new KaliQuestDef
            {
                Id = "gotong_royong", Title = "Gotong Royong", GiverGroup = "npc_chatter_east_warung",
                Trigger = KaliQuestTrigger.Talk, Prerequisite = Belajar, Goal = 120, TrustReward = 12, RupiahReward = 80000, LogamReward = 80, PlastikReward = 200,
                Ask = "Sortir 120 sampah dengan benar sebelum badai berikutnya."
            },
            new KaliQuestDef
            {
                Id = "evakuasi", Title = "Evakuasi", GiverGroup = "npc_kids_east_shallow",
                Trigger = KaliQuestTrigger.Storm, TimeLimit = 45f, Goal = 3, TrustReward = 8, TrustFail = -10, RupiahReward = 20000, LogamReward = 30, ApdReward = 20,
                Ask = "Badai! Tolong ketiga anak di air: berdiri dekat tiap anak selama 3 detik. Total 45 detik."
            }
        };
    }
}
