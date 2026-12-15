using System;
using System.Collections.Generic;

namespace ECS_Base.Mechanics.Dig.Data
{
    public enum DigRewardKind { License, Standing, TunnelRoute, Iron, Relics }

    /// <summary>One thing a milestone gives.</summary>
    public readonly struct DigMilestoneReward
    {
        public readonly DigRewardKind Kind;
        public readonly DigLicense License;
        public readonly int Amount;

        private DigMilestoneReward(DigRewardKind kind, DigLicense license, int amount) { Kind = kind; License = license; Amount = amount; }

        public static DigMilestoneReward Grant(DigLicense license) => new DigMilestoneReward(DigRewardKind.License, license, 0);
        /// <summary>Hub standing (0 cell, 1 work crew, 2 trustee): the hub screen changes.</summary>
        public static DigMilestoneReward Standing(int standing) => new DigMilestoneReward(DigRewardKind.Standing, DigLicense.None, standing);
        /// <summary>The tunneller can now dig toward biome <paramref name="biome"/> (1 = STONE CAVERNS, 2 = MAGMA DEEP).</summary>
        public static DigMilestoneReward Route(int biome) => new DigMilestoneReward(DigRewardKind.TunnelRoute, DigLicense.None, biome);
        public static DigMilestoneReward Iron(int amount) => new DigMilestoneReward(DigRewardKind.Iron, DigLicense.None, amount);
        public static DigMilestoneReward Relics(int amount) => new DigMilestoneReward(DigRewardKind.Relics, DigLicense.None, amount);

        /// <summary>The line on the warden card.</summary>
        public string Text => Kind switch
        {
            DigRewardKind.License => $"LICENSE: {DigLicenses.Info(License)?.Name}{(DigLicenses.Info(License)?.ToolBuilt == false ? " (TOOL COMING)" : "")}",
            DigRewardKind.Standing => $"MOVED TO: {DigMilestones.StandingName(Amount)}",
            DigRewardKind.TunnelRoute => $"TUNNELLER: ROUTE TO {DigShiftRules.Biomes[Math.Clamp(Amount, 0, DigShiftRules.Biomes.Length - 1)].Name}",
            DigRewardKind.Iron => $"+{Amount} IRON",
            DigRewardKind.Relics => $"+{Amount} RELIC{(Amount == 1 ? "" : "S")}",
            _ => string.Empty,
        };
    }

    /// <summary>A debt milestone: a percentage of the sentence paid (or a number of shifts worked), the warden's words and its rewards.</summary>
    public sealed class DigMilestone
    {
        /// <summary>Save id (never rename).</summary>
        public string Id { get; init; }
        /// <summary>Debt paid, in percent of the sentence's total (ignored when <see cref="AfterShifts"/> is set).</summary>
        public int Percent { get; init; }
        /// <summary>Fires once this many shifts have ended (any outcome) instead of at a debt share.</summary>
        public int AfterShifts { get; init; }
        public string Title { get; init; }
        public string Warden { get; init; }
        public DigMilestoneReward[] Rewards { get; init; } = Array.Empty<DigMilestoneReward>();
    }

    /// <summary>A card on the hub: the warden's message and what changed.</summary>
    public sealed class DigWardenCard
    {
        public string Id;
        public string Title;
        public string Message;
        public List<string> Rewards = new List<string>();
    }

    /// <summary>
    /// The debt as the campaign spine (plan "Progression" item 1): paying past a milestone fires a prison event: a warden
    /// card and rewards (a license, a hub standing, a tunneller route, iron). Checked at clock-out and whenever a shift
    /// ends (<see cref="Check"/>); several can fire at once (cards queue in <see cref="DigMetaState.PendingCards"/>, the hub
    /// shows them one by one). Milestones fire once per save: a later (NG+) sentence keeps every license and standing.
    /// One table: tune or add rows here.
    /// </summary>
    public static class DigMilestones
    {
        // Ids are save keys (never rename): "debt-10" etc. keep their old names after the economy pass (2026-12-15)
        // moved the percentages earlier (5/12/20/30/40/50/62/75/88) for the 20000 debt: a milestone every shift or two.
        public static readonly IReadOnlyList<DigMilestone> All = new List<DigMilestone>
        {
            new DigMilestone { Id = "first-shift", AfterShifts = 1, Title = "FIRST SHIFT LOGGED",
                Warden = "FIRST SHIFT DONE. YOU'VE BEEN ISSUED A GRAPPLE FOR CLIMBING TALL SHAFTS.",
                Rewards = new[] { DigMilestoneReward.Grant(DigLicense.Grapple) } },
            new DigMilestone { Id = "debt-10", Percent = 5, Title = "5% OF THE DEBT PAID",
                Warden = "BOMBS UNLOCKED. USE THEM TO BLAST THROUGH HARD ROCK.",
                Rewards = new[] { DigMilestoneReward.Grant(DigLicense.Bombs) } },
            new DigMilestone { Id = "debt-20", Percent = 12, Title = "12%: WORK CREW",
                Warden = "YOU'VE MOVED TO THE WORK CREW BUNKS. THE TUNNELLER WILL NOW DIG SHORTCUTS FOR IRON.",
                Rewards = new[] { DigMilestoneReward.Standing(1), DigMilestoneReward.Route(1) } },
            new DigMilestone { Id = "debt-30", Percent = 20, Title = "20% OF THE DEBT PAID",
                Warden = "DRILL UNLOCKED. IT RUNS ON FUEL, WHICH YOU CAN REFILL AT STATIONS.",
                Rewards = new[] { DigMilestoneReward.Grant(DigLicense.Drill) } },
            new DigMilestone { Id = "debt-40", Percent = 30, Title = "30% OF THE DEBT PAID",
                Warden = "SCANNER LICENSE GRANTED. THE WORKSHOP HASN'T BUILT ONE YET.",
                Rewards = new[] { DigMilestoneReward.Grant(DigLicense.Scanner) } },
            new DigMilestone { Id = "debt-50", Percent = 40, Title = "40% OF THE DEBT PAID",
                Warden = "THE TUNNELLER CAN NOW DIG A ROUTE TO THE MAGMA DEEP. BONUS RATION ADDED.",
                Rewards = new[] { DigMilestoneReward.Route(2), DigMilestoneReward.Iron(150) } },
            new DigMilestone { Id = "debt-60", Percent = 50, Title = "HALF PAID: TRUSTEE",
                Warden = "YOU'RE A TRUSTEE NOW: YOUR OWN ROOM, AND YOU KEEP THE KEY.",
                Rewards = new[] { DigMilestoneReward.Standing(2) } },
            new DigMilestone { Id = "debt-70", Percent = 62, Title = "62% OF THE DEBT PAID",
                Warden = "THE MINING BOARD SENT YOU A BONUS: IRON ADDED TO YOUR BANK.",
                Rewards = new[] { DigMilestoneReward.Iron(250) } },
            new DigMilestone { Id = "debt-80", Percent = 75, Title = "75% OF THE DEBT PAID",
                Warden = "A RELIC FROM THE EVIDENCE LOCKER HAS BEEN ADDED TO YOUR STASH.",
                Rewards = new[] { DigMilestoneReward.Relics(1) } },
            new DigMilestone { Id = "debt-90", Percent = 88, Title = "88% OF THE DEBT PAID",
                Warden = "ONLY 12% OF THE DEBT LEFT TO PAY.",
                Rewards = new[] { DigMilestoneReward.Iron(300) } },
        };

        public const int MaxStanding = 2;

        public static string StandingName(int standing) => standing switch { 1 => "WORK CREW", 2 => "TRUSTEE", _ => "CELL BLOCK" };

        /// <summary>The hub's name plate at a standing.</summary>
        public static string HubName(int standing) => standing switch { 1 => "WORK CREW BARRACKS", 2 => "TRUSTEE QUARTERS", _ => "CELL BLOCK D" };

        public static DigMilestone Get(string id)
        {
            foreach (var m in All) if (m.Id == id) return m;
            return null;
        }

        public static bool Fired(DigMetaState meta, DigMilestone m) => meta?.Milestones != null && meta.Milestones.Contains(m.Id);

        /// <summary>The milestone's condition holds for <paramref name="meta"/> (debt share in whole percent, or shifts worked).</summary>
        public static bool Reached(DigMilestone m, DigMetaState meta)
        {
            if (meta == null) return false;
            if (m.AfterShifts > 0) return meta.Runs >= m.AfterShifts;
            if (meta.DebtTotal <= 0) return false;
            return (long)meta.DebtPaid * 100 >= (long)m.Percent * meta.DebtTotal;
        }

        /// <summary>The highest standing any fired milestone gave (0 = cell).</summary>
        public static int Standing(DigMetaState meta)
        {
            int standing = 0;
            if (meta?.Milestones == null) return 0;
            foreach (var m in All)
                if (meta.Milestones.Contains(m.Id))
                    foreach (var r in m.Rewards)
                        if (r.Kind == DigRewardKind.Standing) standing = Math.Max(standing, r.Amount);
            return Math.Min(standing, MaxStanding);
        }

        /// <summary>The next milestone not fired yet (for the hub's "NEXT" line), or null.</summary>
        public static DigMilestone Next(DigMetaState meta)
        {
            foreach (var m in All) if (!Fired(meta, m)) return m;
            return null;
        }

        /// <summary>
        /// Fires every reached milestone not fired yet, in table order: applies its rewards and queues its card (unless
        /// <paramref name="queueCards"/> is false: save migration). Returns what fired (empty = nothing new).
        /// </summary>
        public static List<DigMilestone> Check(DigMetaState meta, bool queueCards = true)
        {
            var fired = new List<DigMilestone>();
            if (meta == null) return fired;
            meta.Milestones ??= new List<string>();
            meta.PendingCards ??= new List<string>();
            foreach (var m in All)
            {
                if (Fired(meta, m) || !Reached(m, meta)) continue;
                meta.Milestones.Add(m.Id);
                foreach (var r in m.Rewards) Apply(meta, r, grantCurrency: queueCards);
                if (queueCards) meta.PendingCards.Add(m.Id);
                fired.Add(m);
            }
            return fired;
        }

        /// <summary>Applies one reward. Currency rewards are skipped in migration (an old save gets the unlocks, not a payout).</summary>
        public static void Apply(DigMetaState meta, DigMilestoneReward reward, bool grantCurrency = true)
        {
            switch (reward.Kind)
            {
                case DigRewardKind.License: DigLicenses.Grant(meta, reward.License); break;
                case DigRewardKind.TunnelRoute: meta.TunnelRoutes = Math.Max(meta.TunnelRoutes, reward.Amount); break;
                case DigRewardKind.Iron: if (grantCurrency) meta.Iron += reward.Amount; break;
                case DigRewardKind.Relics: if (grantCurrency) meta.Relics += reward.Amount; break;
                case DigRewardKind.Standing: break; // derived from the fired milestones (Standing)
            }
        }

        /// <summary>
        /// Save migration (version 1 -> 2): an old save keeps what it has earned. Every milestone its debt paid (and shifts
        /// worked) has reached fires silently: licenses, standing and tunneller routes, no cards, no currency. A save past
        /// its first sentence (NG+) had paid a whole debt: it gets every milestone. True if the save changed.
        /// </summary>
        public static bool MigrateToLicenses(DigMetaState meta)
        {
            if (meta == null || meta.Version >= 2) return false;
            meta.Licenses ??= new List<string>();
            meta.Milestones ??= new List<string>();
            meta.PendingCards ??= new List<string>();
            if (meta.Sentence > 1)
            {
                foreach (var m in All)
                {
                    if (Fired(meta, m)) continue;
                    meta.Milestones.Add(m.Id);
                    foreach (var r in m.Rewards) Apply(meta, r, grantCurrency: false);
                }
            }
            else Check(meta, queueCards: false);
            meta.Version = 2; // DigEconomy.MigrateEconomy takes it on to 3
            return true;
        }

        /// <summary>The card for a queued id (a milestone, or a shortcut opened: <see cref="DigShortcuts.CardId"/>).</summary>
        public static DigWardenCard Card(string id)
        {
            var m = Get(id);
            if (m != null)
            {
                var card = new DigWardenCard { Id = id, Title = m.Title, Message = m.Warden };
                foreach (var r in m.Rewards) card.Rewards.Add(r.Text);
                return card;
            }
            var shortcut = DigShortcuts.FromCardId(id);
            if (shortcut != null)
                return new DigWardenCard
                {
                    Id = id,
                    Title = $"SHORTCUT: {shortcut.Name}",
                    Message = "SHORTCUT FINISHED. SHIFTS CAN NOW START AT THIS DEPTH.",
                    Rewards = { $"START SHIFTS IN {shortcut.Name}" },
                };
            return new DigWardenCard { Id = id, Title = "NOTICE", Message = id.ToUpperInvariant() };
        }
    }
}
