using System;
using System.Collections.Generic;

namespace ECS_Base.Mechanics.Dig.Data
{
    /// <summary>One tunneller shortcut: start a shift in <see cref="Biome"/> (its first level) once paid off.</summary>
    public sealed class DigShortcut
    {
        /// <summary>Biome index the shift starts in (1 = STONE CAVERNS, 2 = MAGMA DEEP).</summary>
        public int Biome { get; init; }
        public int Gold { get; init; }
        public int Iron { get; init; }
        public string Name => DigShiftRules.Biomes[Math.Clamp(Biome, 0, DigShiftRules.Biomes.Length - 1)].Name;
    }

    /// <summary>
    /// The tunneller (plan "Progression" item 7): pay gold + iron over several shifts to start a shift at biome 2 or 3.
    /// Shortcuts are bought in order, one project at a time, and only once a debt milestone has opened the route
    /// (<see cref="DigMetaState.TunnelRoutes"/>). Iron is paid from the hub's bank (PAY IRON); gold can't be spent in the
    /// hub (banked gold pays the debt), so the hub sets a DIVERT share: at clock-out that share of the banked gold goes
    /// to the tunneller instead of the debt, until the project's gold is paid. Partial payments persist in the save.
    /// The chosen start biome (<see cref="DigMetaState.StartBiome"/>) sets the first level of the next shift.
    /// </summary>
    public static class DigShortcuts
    {
        public static readonly IReadOnlyList<DigShortcut> All = new List<DigShortcut>
        {
            new DigShortcut { Biome = 1, Gold = 2000, Iron = 200 }, // 300 / 60 before the economy pass
            new DigShortcut { Biome = 2, Gold = 5000, Iron = 400 }, // 600 / 120 before
        };

        /// <summary>DIVERT choices (percent of banked gold at clock-out).</summary>
        public static readonly int[] DivertSteps = { 0, 25, 50, 100 };

        public const string CardPrefix = "shortcut-";

        public static string CardId(DigShortcut s) => CardPrefix + s.Biome;

        public static DigShortcut FromCardId(string id)
        {
            if (id == null || !id.StartsWith(CardPrefix)) return null;
            foreach (var s in All) if (CardId(s) == id) return s;
            return null;
        }

        /// <summary>The tunneller takes work at all (the first route is open).</summary>
        public static bool Open(DigMetaState meta) => meta != null && meta.TunnelRoutes > 0;

        /// <summary>The project being paid for: the next shortcut not owned, if its route is open; else null.</summary>
        public static DigShortcut Project(DigMetaState meta)
        {
            if (meta == null || meta.Shortcuts >= All.Count) return null;
            var next = All[Math.Max(0, meta.Shortcuts)];
            return next.Biome <= meta.TunnelRoutes ? next : null;
        }

        public static int GoldOwed(DigMetaState meta) => Project(meta) is DigShortcut p ? Math.Max(0, p.Gold - meta.TunnelGold) : 0;
        public static int IronOwed(DigMetaState meta) => Project(meta) is DigShortcut p ? Math.Max(0, p.Iron - meta.TunnelIron) : 0;

        /// <summary>Pays as much hub iron as the project still needs (all of it if short). Returns iron paid.</summary>
        public static int PayIron(DigMetaState meta)
        {
            int pay = Math.Min(meta?.Iron ?? 0, IronOwed(meta));
            if (pay <= 0) return 0;
            meta.Iron -= pay;
            meta.TunnelIron += pay;
            TryComplete(meta);
            return pay;
        }

        /// <summary>Pays gold toward the project directly (capped at what is owed). Returns gold taken.</summary>
        public static int PayGold(DigMetaState meta, int gold)
        {
            int pay = Math.Min(Math.Max(0, gold), GoldOwed(meta));
            if (pay <= 0) return 0;
            meta.TunnelGold += pay;
            TryComplete(meta);
            return pay;
        }

        /// <summary>Clock-out: the DIVERT share of <paramref name="banked"/> gold goes to the tunneller (capped at what the
        /// project still needs). Returns gold diverted (the caller pays the rest to the debt).</summary>
        public static int Divert(DigMetaState meta, int banked)
        {
            if (meta == null || banked <= 0 || meta.TunnelDivert <= 0) return 0;
            int share = (int)MathF.Floor(banked * Math.Clamp(meta.TunnelDivert, 0, 100) / 100f);
            return PayGold(meta, share);
        }

        /// <summary>Opens the shortcut when both gold and iron are paid: owned +1, the counters reset, a card queues, the
        /// next shift starts there. True if it completed.</summary>
        public static bool TryComplete(DigMetaState meta)
        {
            var p = Project(meta);
            if (p == null || meta.TunnelGold < p.Gold || meta.TunnelIron < p.Iron) return false;
            meta.Shortcuts++;
            meta.TunnelGold = 0;
            meta.TunnelIron = 0;
            meta.StartBiome = p.Biome;
            meta.PendingCards ??= new List<string>();
            meta.PendingCards.Add(CardId(p));
            if (meta.Shortcuts >= All.Count) meta.TunnelDivert = 0;
            return true;
        }

        public static int NextDivert(int current)
        {
            int i = Array.IndexOf(DivertSteps, current);
            return DivertSteps[(i + 1 + DivertSteps.Length) % DivertSteps.Length];
        }

        /// <summary>The start biome, clamped to what is owned.</summary>
        public static int StartBiome(DigMetaState meta) => meta == null ? 0 : Math.Clamp(meta.StartBiome, 0, Math.Min(meta.Shortcuts, DigShiftRules.Biomes.Length - 1));

        /// <summary>First level (0-based) of a new shift.</summary>
        public static int StartLevel(DigMetaState meta) => StartBiome(meta) * DigShiftRules.LevelsPerBiome;

        /// <summary>Steps the start biome through the owned ones (wraps).</summary>
        public static void CycleStart(DigMetaState meta, int delta)
        {
            int count = Math.Min(meta.Shortcuts, DigShiftRules.Biomes.Length - 1) + 1;
            meta.StartBiome = ((StartBiome(meta) + delta) % count + count) % count;
        }
    }
}
