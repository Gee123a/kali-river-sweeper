using System;
using System.Collections.Generic;

namespace KaliRiverSweeper.Core
{
    public enum ToolSource { Shop, Quest, EasterEgg }

    public enum WasteClass
    {
        Normal = 0,
        Medical = 1,
        Biohazard = 2
    }

    public enum DiscardStationType
    {
        BankSampah = 0,
        PosMedisB3 = 1,
        KarantinaBiohazard = 2,
        GudangPengepul = 3
    }

    // Spec C2: one hotbar slot per role (slot index = (int)role); each waste class has the role that handles it.
    public enum ToolRole
    {
        Serok = 0, // scoop/net: floating Normal bundles, batch grows with tier
        Capit = 1, // grabber: the only role that can pick up Medical
        Ganco = 2  // hook: the only role that can haul Biohazard
    }

    [Serializable]
    public sealed class ToolDefinition
    {
        public int Index;
        public ToolRole Role;
        public string MeshName;
        public string PrefabName;
        public string DisplayName;
        public int Tier;
        public int UnlockRupiah;
        public float Reach;
        public int BatchCount;
        public float Cooldown;
        public float MedicalPrickChance;
        public float GunungDamagePerSwing;
        public string HeadDir;
        public string RoleSummary;

        public ToolDefinition(
            int index,
            ToolRole role,
            string meshName,
            string displayName,
            int tier,
            int unlockRupiah,
            float reach,
            int batchCount,
            float cooldown,
            float medicalPrickChance,
            float gunungDamagePerSwing,
            string headDir,
            string roleSummary)
        {
            Index = index;
            Role = role;
            MeshName = meshName;
            PrefabName = meshName.StartsWith("SM_Tool_") ? "PF_Tool_" + meshName.Substring("SM_Tool_".Length) : "PF_" + meshName;
            DisplayName = displayName;
            Tier = tier;
            UnlockRupiah = unlockRupiah;
            Reach = reach;
            BatchCount = batchCount;
            Cooldown = cooldown;
            MedicalPrickChance = medicalPrickChance * ToolCatalog.PrickChanceScale;
            GunungDamagePerSwing = gunungDamagePerSwing;
            HeadDir = headDir;
            RoleSummary = roleSummary;
        }
    }

    /// <summary>
    /// Authoritative catalog of all 20 official JC tools matching origin/jc-excavator-tools SM_Tool_* specs.
    /// A tool unlocks at Kopdes once cumulative Rupiah reaches its UnlockRupiah (also its price; bought via RiverGameManager.BuyTool).
    /// </summary>
    public static class ToolCatalog
    {
        public static ToolSource SourceOf(int index) => index switch
        {
            5 or 16 or 19 => ToolSource.EasterEgg,
            _ => ToolSource.Shop
        };

        public const int SnakeGrabberIndex = 10;
        // Spec E: every tool's medical prick chance is halved from the table values below (#10 stays 0).
        public const float PrickChanceScale = 0.5f;

        // Spec C2 role ladders (indices kept 1..20). Prick only on Capit #3 and #4; #10 and up never prick.
        // Serok #1 2 5 6 7 9 12 14 · Capit #3 4 10 15 18 20 · Ganco #8 11 13 16 19 17. Each role has a Tier-0 starter <= Rp 6.000.
        // 30 Nov: slot 4 (Garuk) removed; its five tools joined Capit and Ganco, which now lift more.
        private static readonly ToolDefinition[] Tools = new[]
        {
            new ToolDefinition(1,  ToolRole.Serok, "SM_Tool_SendokMakanBengkok",    "Serok Sendok",     0, 0,      4.2f, 1, 0.45f, 0.00f, 0.00f, "+Z", "Starter improvised spoon: one bundle at a time."),
            new ToolDefinition(2,  ToolRole.Serok, "SM_Tool_GayungMandi",           "Serok Gayung",             0, 3000,   4.5f, 6, 0.42f, 0.00f, 0.00f, "+Z", "Bath dipper for small bottles and cups."),
            new ToolDefinition(3,  ToolRole.Capit, "SM_Tool_CentongNasi",           "Capit Centong",             0, 5000,   4.8f, 4, 0.39f, 0.50f, 0.00f, "+Z", "Rice paddle pinch for medical waste (high prick risk)."),
            new ToolDefinition(4,  ToolRole.Capit, "SM_Tool_GarpuTaman",            "Capit Garpu",              1, 60000,  5.0f, 8, 0.38f, 0.24f, 0.00f, "+Z", "Three-prong hand fork, safer medical pickup."),
            new ToolDefinition(5,  ToolRole.Serok, "SM_Tool_EmberCat5L",            "Serok Ember Kecil",             0, 17000,   5.2f, 16, 0.36f, 0.00f, 0.00f, "-Z", "Wire-bailed 5L paint pail for shallow clusters."),
            new ToolDefinition(6,  ToolRole.Serok, "SM_Tool_GayungSaringanBambu",  "Serok Saringan",    1, 57000,  6.2f, 24, 0.34f, 0.00f, 0.00f, "+Z", "Perforated dipper on 3m bamboo pole."),
            new ToolDefinition(7,  ToolRole.Serok, "SM_Tool_SerokanWaring3m",       "Serok Jaring",        1, 140000,  6.8f, 40, 0.32f, 0.00f, 0.00f, "+Z", "Woven nylon hand net for bottle clusters."),
            new ToolDefinition(8,  ToolRole.Ganco, "SM_Tool_GancoBesi1Mata",        "Ganco Kecil",        0, 6000,   7.0f, 4, 0.34f, 0.00f, 0.00f, "+Z", "Short hand hook (gancu): grabs a drum handle up close."),
            new ToolDefinition(9,  ToolRole.Serok, "SM_Tool_EmberCat20L",           "Serok Ember Besar",            1, 286000,  7.4f, 60, 0.32f, 0.00f, 0.00f, "-Z", "Weighted 20L bucket on rope for eddy pockets."),
            new ToolDefinition(10, ToolRole.Capit, "SM_Tool_CapitanUlar",           "Capit Ular",             1, 250000,  7.8f, 16, 0.28f, 0.00f, 0.00f, "+Z", "Long B3 snake grabber (0% medical prick risk!)."),
            new ToolDefinition(11, ToolRole.Ganco, "SM_Tool_AritSabitPanjang",      "Ganco Arit",       1, 50000,   8.0f, 10, 0.32f, 0.00f, 0.00f, "+Z", "Long sickle hooking several drums at once."),
            new ToolDefinition(12, ToolRole.Serok, "SM_Tool_SerokanJumbo4_5m",      "Serok Jumbo",       2, 699000,  8.8f, 120, 0.26f, 0.00f, 0.00f, "+Z", "4.5m Petung bamboo jumbo net for dense drift."),
            new ToolDefinition(13, ToolRole.Ganco, "SM_Tool_GancoGandaWinch",       "Ganco Derek",        2, 350000,  9.0f, 20, 0.30f, 0.00f, 0.06f, "+Z", "Twin grappling hook + winch for Biohazard drums."),
            new ToolDefinition(14, ToolRole.Serok, "SM_Tool_JalaCincinLempar",      "Serok Jala",       2, 1200000, 9.6f, 300, 0.25f, 0.00f, 0.00f, "-Z", "Weighted cast ring net sweeping wide trash zones."),
            new ToolDefinition(15, ToolRole.Capit, "SM_Tool_PompaSiphonManual",     "Pompa Sedot",      2, 500000,  9.8f, 30, 0.24f, 0.00f, 0.00f, "-Z", "Manual PVC siphon drawing up medical waste, no contact."),
            new ToolDefinition(16, ToolRole.Ganco, "SM_Tool_BlokMagnet50kg",        "Ganco Magnet",         3, 2348000, 10.4f, 32, 0.24f, 0.00f, 0.08f, "-Z", "50kg salvage magnet hauling drums."),
            new ToolDefinition(17, ToolRole.Ganco, "SM_Tool_SenapanPanahTali",      "Ganco Tombak",       3, 1600000, 12.6f, 80, 0.17f, 0.00f, 0.10f, "+Z", "Long pike pole: hooks the rim and drags a whole raft of tied drums."),
            new ToolDefinition(18, ToolRole.Capit, "SM_Tool_PompaMesinRumput49cc",  "Pompa Mesin",  2, 900000, 11.6f, 60, 0.20f, 0.00f, 0.00f, "-Z", "49cc vacuum pump gulping medical waste, no contact."),
            new ToolDefinition(19, ToolRole.Ganco, "SM_Tool_PenebasGergajiGanda",   "Ganco Gergaji",    3, 3230000, 12.2f, 48, 0.18f, 0.00f, 0.09f, "+Z", "Twin reciprocating hooks hauling drum clusters."),
            new ToolDefinition(20, ToolRole.Capit, "SM_Tool_GarukSkimmerHidrolik",  "Pompa Skimmer",   3, 1600000, 13.0f, 120, 0.16f, 0.00f, 0.00f, "+Z", "Hydraulic bow skimmer for mass medical cleanup.")
        };

        public static IReadOnlyList<ToolDefinition> AllTools => Tools;

        public static ToolDefinition GetTool(int index)
        {
            if (index < 1) return Tools[0];
            if (index > Tools.Length) return Tools[Tools.Length - 1];
            return Tools[index - 1];
        }

        // Highest index whose price is reached. Role ladders are not sorted by index, so use IsToolUnlocked for "can buy".
        public static int GetHighestUnlockedIndex(int cumulativeRupiah)
        {
            int highest = 1;
            for (int i = 0; i < Tools.Length; i++)
            {
                if (cumulativeRupiah >= Tools[i].UnlockRupiah)
                {
                    highest = Tools[i].Index;
                }
            }
            return highest;
        }

        public static bool IsSnakeGrabber(int index) => index == SnakeGrabberIndex;

        public static string RoleName(ToolRole role) => role switch
        {
            ToolRole.Capit => "CAPIT",
            ToolRole.Ganco => "GANCO",
            _ => "SEROK"
        };

        // Role that waste class needs (Normal: any role works, Serok is just much better at it).
        public static ToolRole RoleFor(WasteClass wc) => wc switch
        {
            WasteClass.Medical => ToolRole.Capit,
            WasteClass.Biohazard => ToolRole.Ganco,
            _ => ToolRole.Serok
        };

        // Recycled materials a shop tool consumes on top of its Rupiah price: (plastik, APD, logam). Trade-in credit never
        // refunds them. Plastik from Bank Sampah, logam from Karantina drums. APD is not a tool cost: Regu Warga hires need it.
        // Only six tools cost any.
        public static (int Plastik, int Apd, int Logam) MaterialCost(int index) => index switch
        {
            9 => (600, 0, 0),
            12 => (1600, 0, 80),
            14 => (4000, 0, 160),
            17 => (1000, 0, 360),
            18 => (800, 0, 240),
            20 => (1800, 0, 260),
            _ => (0, 0, 0)
        };

        // Why a gated tool needs its materials; shown in the missing-material alert.
        public static string MaterialReason(int index) => index switch
        {
            9 => "Plastik: ember, tali",
            12 => "Plastik: jaring · Logam: cincin",
            14 => "Plastik: jaring, tali · Logam: cincin, pemberat",
            17 => "Logam: mata tombak · Plastik: tali",
            18 => "Logam: mesin · Plastik: selang",
            20 => "Logam: rangka · Plastik: pelampung, selang",
            _ => string.Empty
        };
    }
}
