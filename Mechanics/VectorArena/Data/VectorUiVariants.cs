using System;
using ECS_Base.Mechanics.UI.Systems;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// Which layout variant (prototypes, 2026-12-14) the Arcade loadout, the results card and the shop / module inventory
    /// use: 0 = the standard layout, 1-3 = A-C (<see cref="UIMenuVariantGeometry"/>). A dev setting, not saved: set by the
    /// scenario key <c>ui:</c> (e.g. <c>ui:B</c> or <c>ui:loadout@B+results@C+inventory@A</c>) or cycled with F9 in DevMode
    /// on the screen being shown. Tests pass variants explicitly and never touch these.
    /// </summary>
    public static class VectorUiVariants
    {
        public static int Loadout { get; set; }
        public static int Results { get; set; }
        public static int Inventory { get; set; }

        /// <summary>"A".."C" (or 0-3 / "standard") to a variant number; -1 if unknown.</summary>
        public static int ParseLetter(string text)
        {
            text = (text ?? string.Empty).Trim().ToUpperInvariant();
            if (text == "STANDARD" || text == "0" || text == "-") return 0;
            if (text.Length == 1 && text[0] >= 'A' && text[0] < 'A' + UIMenuVariantGeometry.VariantCount - 1) return text[0] - 'A' + 1;
            if (int.TryParse(text, out int number) && number >= 0 && number < UIMenuVariantGeometry.VariantCount) return number;
            return -1;
        }

        /// <summary>
        /// Applies a spec: one letter for every screen ("B"), or screen@letter pairs joined by '+' ("loadout@B+results@C").
        /// Returns false (and changes nothing for that part) for an unknown screen or letter.
        /// </summary>
        public static bool Apply(string spec)
        {
            if (string.IsNullOrWhiteSpace(spec)) return false;
            bool ok = true;
            foreach (string part in spec.Split('+', StringSplitOptions.RemoveEmptyEntries))
            {
                int at = part.IndexOf('@');
                if (at < 0)
                {
                    int all = ParseLetter(part);
                    if (all < 0) { ok = false; continue; }
                    Loadout = Results = Inventory = all;
                    continue;
                }
                int variant = ParseLetter(part.Substring(at + 1));
                if (variant < 0) { ok = false; continue; }
                switch (part.Substring(0, at).Trim().ToLowerInvariant())
                {
                    case "loadout": Loadout = variant; break;
                    case "results": case "gameover": Results = variant; break;
                    case "inventory": case "shop": Inventory = variant; break;
                    default: ok = false; break;
                }
            }
            return ok;
        }

        public static int Next(int variant) => (variant + 1) % UIMenuVariantGeometry.VariantCount;
    }
}
