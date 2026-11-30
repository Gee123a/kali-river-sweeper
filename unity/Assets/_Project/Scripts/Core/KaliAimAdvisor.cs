using UnityEngine;

namespace KaliRiverSweeper.Core
{
    /// <summary>What is under the crosshair and what a click would do about it.</summary>
    public struct AimAdvice
    {
        public bool Show;
        public bool Blocked;      // the click cannot take what is aimed at
        public WasteClass Class;
        public bool Jammed;
        public string Title;
        public string Action;
        public string Detail;
        public int SwitchSlot;    // hotbar slot that would handle it, -1 = none to suggest
    }

    /// <summary>
    /// Read-only: mirrors the pickup rules (RiverGameManager.TryGetScoopTarget) to explain them before the click.
    /// Never moves a bundle.
    /// </summary>
    public static class KaliAimAdvisor
    {
        public static string ClassName(WasteClass wc, bool jammed = false) => wc == WasteClass.Medical ? "Limbah medis"
            : wc == WasteClass.Biohazard ? "Drum biohazard" : jammed ? "Sampah tersangkut" : "Sampah Normal";

        public static string RoleName(ToolRole role) => role == ToolRole.Capit ? "Capit"
            : role == ToolRole.Ganco ? "Ganco" : role == ToolRole.Garuk ? "Garuk" : "Serok";

        public static AimAdvice Evaluate(RiverGameManager gm, KaliBundleField field, Vector3 aim, Vector3 player, bool inBoat)
        {
            var advice = new AimAdvice { SwitchSlot = -1 };
            if (gm == null || field == null) return advice;

            float bonus = gm.ScoopReach(inBoat) - gm.EquippedTool.Reach;
            float longest = gm.ScoopReach(inBoat);
            foreach (int index in gm.hotbar)
                if (index > 0) longest = Mathf.Max(longest, ToolCatalog.GetTool(index).Reach + bonus);
            float radius = gm.ScoopRadius;
            if (!field.TryFindNearest(aim, out Vector3 at, out WasteClass wc, null, radius, false, player, longest)) return advice;

            bool jammed = wc == WasteClass.Normal && field.TryFindNearest(at, out _, out _, WasteClass.Normal, 0.05f, true, player, longest);
            ToolDefinition tool = gm.EquippedTool;
            advice.Show = true;
            advice.Class = wc;
            advice.Jammed = jammed;
            advice.Title = ClassName(wc, jammed);

            int space = gm.cargoCapacity - gm.cargoCount;
            if (space <= 0)
            {
                advice.Blocked = true;
                advice.Action = "Muatan penuh";
                advice.Detail = "Setor dulu di stasiun atau kotak.";
                return advice;
            }

            bool canGrab = gm.TryGetScoopTarget(aim, radius, player, inBoat, out WasteClass grabbed, out bool jammedOnly);
            ToolRole wanted = wc == WasteClass.Medical ? ToolRole.Capit : wc == WasteClass.Biohazard ? ToolRole.Ganco
                : jammed && gm.hotbar[(int)ToolRole.Garuk] > 0 ? ToolRole.Garuk : ToolRole.Serok;

            // Same rule as GrabFromRiver: a non-Serok tool falling back to loose Normal takes a single bundle.
            bool fallback = grabbed == WasteClass.Normal && tool.Role != ToolRole.Serok && !jammedOnly;
            int most = fallback ? 1 : Mathf.Min(tool.BatchCount, space);

            if (canGrab && grabbed == wc)
            {
                advice.Action = $"Klik kiri / tahan · Angkat maks. {most}";
                if (wc == WasteClass.Medical)
                {
                    int risk = Mathf.RoundToInt(gm.GetEffectiveMedicalPrickChance() * 100f);
                    if (risk > 0) advice.Detail = $"Risiko tertusuk {risk}%";
                }
                else if (fallback && gm.hotbar[(int)wanted] > 0)
                {
                    advice.SwitchSlot = (int)wanted;
                    advice.Detail = $"[{(int)wanted + 1}] {RoleName(wanted)} mengangkat lebih banyak";
                }
                return advice;
            }

            advice.Blocked = true;
            string mine = RoleName(tool.Role);
            string refused = canGrab ? $"Klik mengambil Normal, maks. {most}" : $"{mine} tidak bisa mengambil ini.";
            int slot = (int)wanted;
            int owned = gm.hotbar[slot];
            if (slot == gm.activeSlot && owned > 0)
            {
                advice.Action = canGrab ? refused : "Terlalu jauh";
                advice.Detail = canGrab ? "Dekati sasaran." : "Maju mendekati sasaran.";
            }
            else if (owned <= 0)
            {
                advice.Action = $"Butuh {RoleName(wanted)} — cari di Kopdes";
                advice.Detail = refused;
            }
            else if (!field.TryFindNearest(at, out _, out _, wc, 0.05f, false, player, ToolCatalog.GetTool(owned).Reach + bonus))
            {
                advice.Action = "Terlalu jauh";
                advice.Detail = $"Mendekat, lalu pakai {RoleName(wanted)}.";
            }
            else
            {
                advice.SwitchSlot = slot;
                advice.Action = $"Ganti ke {RoleName(wanted)}";
                advice.Detail = refused;
            }
            return advice;
        }
    }
}
