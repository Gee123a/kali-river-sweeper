using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace KaliRiverSweeper.Core
{
    /// <summary>
    /// Named villager lines from Resources/NPC_DIALOGUE_KALI (copy of docs/NPC_DIALOGUE_KALI.csv).
    /// Pick returns null when there is no row, so callers keep their built-in lines.
    /// </summary>
    public static class KaliNpcDialogue
    {
        private struct Row
        {
            public string Name, Category, State, Line;
            public int Order;
        }

        private static List<Row> rows;
        private static readonly Dictionary<string, int> Cursor = new Dictionary<string, int>();

        /// <summary>A new run starts every villager's lines from the top.</summary>
        public static void Restart() => Cursor.Clear();

        /// <summary>River recovery stage from the Gunung Sampah only, so villager lines never flicker with waterClarity.</summary>
        public static int RiverStage(RiverGameManager gm)
        {
            if (gm == null) return 0;
            float progress = 1f - Mathf.Clamp01(gm.gunungSampahHealth);
            if (progress >= 0.999f) return 4;
            if (progress >= 0.75f) return 3;
            if (progress >= 0.5f) return 2;
            if (progress >= 0.25f) return 1;
            return 0;
        }

        public static string RiverState(int stage) => "river_" + Mathf.Clamp(stage, 0, 4);

        /// <summary>Next state line for this stage, or null so the caller keeps its dirty/calm fallback.</summary>
        public static string PickRiver(string npcName, int stage) => Pick(npcName, "state", RiverState(stage));

        /// <summary>True when the villager has at least one line for the stage (does not consume a cursor).</summary>
        public static bool HasRiver(string npcName, int stage)
        {
            if (string.IsNullOrEmpty(npcName)) return false;
            string state = RiverState(stage);
            return Rows.Exists(r => r.Name == npcName && r.Category == "state" && r.State == state);
        }

        private static List<Row> Rows
        {
            get
            {
                if (rows != null) return rows;
                rows = new List<Row>();
                TextAsset csv = Resources.Load<TextAsset>("NPC_DIALOGUE_KALI");
                if (csv == null) return rows;
                foreach (string[] f in ParseCsv(csv.text))
                {
                    // Header and blank lines fail the speaker_order parse (or have too few columns) and are skipped.
                    if (f.Length < 8 || !int.TryParse(f[5], out int order)) continue;
                    rows.Add(new Row { Name = f[1], Category = f[3], State = f[4], Order = order, Line = f[6] });
                }
                return rows;
            }
        }

        // Minimal RFC 4180 reader: quoted fields may hold commas, newlines and doubled quotes.
        private static List<string[]> ParseCsv(string text)
        {
            var records = new List<string[]>();
            var fields = new List<string>();
            var field = new StringBuilder();
            bool quoted = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (quoted)
                {
                    if (c != '"') field.Append(c);
                    else if (i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; }
                    else quoted = false;
                }
                else if (c == '"') quoted = true;
                else if (c == ',') { fields.Add(field.ToString()); field.Length = 0; }
                else if (c == '\n' || c == '\r')
                {
                    if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                    fields.Add(field.ToString());
                    field.Length = 0;
                    records.Add(fields.ToArray());
                    fields.Clear();
                }
                else field.Append(c);
            }
            if (field.Length > 0 || fields.Count > 0)
            {
                fields.Add(field.ToString());
                records.Add(fields.ToArray());
            }
            return records;
        }

        /// <summary>Next line for this villager, state and category in speaker_order, cycling; null if none.</summary>
        public static string Pick(string npcName, string category, string state)
        {
            if (string.IsNullOrEmpty(npcName)) return null;
            List<Row> matches = Rows.FindAll(r => r.Name == npcName && r.Category == category && r.State == state);
            if (matches.Count == 0) return null;
            matches.Sort((a, b) => a.Order.CompareTo(b.Order));
            string key = npcName + "|" + category + "|" + state;
            Cursor.TryGetValue(key, out int n);
            Cursor[key] = n + 1;
            return matches[n % matches.Count].Line;
        }

        /// <summary>First quest line for this villager whose quest state holds right now, or null.</summary>
        public static string PickQuest(string npcName)
        {
            KaliQuestManager quests = KaliQuestManager.Instance;
            if (quests == null || string.IsNullOrEmpty(npcName)) return null;
            foreach (Row r in Rows)
            {
                if (r.Name != npcName || r.Category != "quest" || !QuestStateHolds(quests, r.State)) continue;
                // A finished quest's lines play once, then the villager goes back to state lines.
                if (r.State.EndsWith("_done") && Cursor.TryGetValue(npcName + "|quest|" + r.State, out int said) &&
                    said >= Rows.FindAll(x => x.Name == npcName && x.State == r.State).Count) continue;
                return Pick(npcName, "quest", r.State);
            }
            return null;
        }

        // state_or_quest is "<quest id>_<stage>". Only stages readable through KaliQuestManager are used; _fail has no public read.
        private static bool QuestStateHolds(KaliQuestManager quests, string state)
        {
            int cut = state.LastIndexOf('_');
            if (cut < 0) return false;
            string id = state.Substring(0, cut);
            string stage = state.Substring(cut + 1);
            int index = -1;
            for (int i = 0; i < KaliQuestCatalog.All.Length; i++)
                if (KaliQuestCatalog.All[i].Id == id) index = i;
            if (index < 0) return false;

            switch (stage)
            {
                case "offer": return quests.OfferTitle(KaliQuestCatalog.All[index].GiverGroup) == KaliQuestCatalog.All[index].Title;
                case "progress": return quests.IsActive(index);
                case "done": return quests.IsDone(index);
                default: return false;
            }
        }
    }
}
