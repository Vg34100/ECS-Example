using System;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Stats.Components;

namespace ECS_Base.Mechanics.Dig.Data
{
    public enum DigPerk { WideBit, FastBit, DeepLungs, Plating, BlastCaps, HardBit, StrongPick }

    /// <summary>
    /// Rules of the two variant loops.
    /// DIVE: oxygen drains 1/s (75 s to start); every 25 m down the dive pauses for a pick of 1 of 3 perks, which also
    /// gives back 15 s of air. Out of air ends the dive; the score is the depth reached.
    /// CONTRACT: bank a gold quota (80, +40 per contract) and leave by the surface lift before the clock runs out
    /// (160 s, -10 s per contract, min 90). Terminals bank at 100% here. Time up = contract failed, carried gold lost,
    /// the chain restarts at 1. The score is the contract number reached.
    /// </summary>
    public static class DigVariantRules
    {
        public const float PerkAirRefill = 15f;

        public static string PerkName(DigPerk perk) => perk switch
        {
            DigPerk.WideBit => "WIDE BIT",
            DigPerk.FastBit => "FAST BIT",
            DigPerk.DeepLungs => "DEEP LUNGS",
            DigPerk.Plating => "PLATING",
            DigPerk.BlastCaps => "BLAST CAPS",
            DigPerk.HardBit => "HARD BIT",
            DigPerk.StrongPick => "STRONG PICK",
            _ => perk.ToString(),
        };

        public static string PerkText(DigPerk perk) => perk switch
        {
            DigPerk.WideBit => "Drill radius +1",
            DigPerk.FastBit => "Drill 20% faster",
            DigPerk.DeepLungs => "+20 s max air, refill",
            DigPerk.Plating => "+1 max health, heal",
            DigPerk.BlastCaps => "+3 bombs",
            DigPerk.HardBit => "Drill cuts stone",
            DigPerk.StrongPick => "Pickaxe radius +1",
            _ => string.Empty,
        };

        /// <summary>Three different perks (HARD BIT only while the drill can't cut stone yet).</summary>
        public static (DigPerk, DigPerk, DigPerk) Roll(Random random, bool drillCutsStone)
        {
            var pool = new System.Collections.Generic.List<DigPerk>((DigPerk[])Enum.GetValues(typeof(DigPerk)));
            if (drillCutsStone) pool.Remove(DigPerk.HardBit);
            DigPerk Take() { int i = random.Next(pool.Count); var p = pool[i]; pool.RemoveAt(i); return p; }
            return (Take(), Take(), Take());
        }

        public static void ApplyPerk(DigPerk perk, ref DigPlayerComponent player, ref StatsComponent stats, ref DigRunComponent run)
        {
            switch (perk)
            {
                case DigPerk.WideBit: player.DrillRadius = Math.Min(player.DrillRadius + 1, 6); break;
                case DigPerk.FastBit: player.DrillInterval *= 0.8f; break;
                case DigPerk.DeepLungs: run.OxygenMax += 20f; run.Oxygen = run.OxygenMax; break;
                case DigPerk.Plating: stats.MaxHealth += 1f; stats.Health = Math.Min(stats.Health + 1f, stats.MaxHealth); break;
                case DigPerk.BlastCaps: player.Bombs += 3; break;
                case DigPerk.HardBit: player.DrillCutsStone = true; break;
                case DigPerk.StrongPick: player.MiningRadius = Math.Min(player.MiningRadius + 1, 9); break;
            }
            run.Oxygen = Math.Min(run.OxygenMax, run.Oxygen + PerkAirRefill);
            run.PerksTaken++;
            run.PerkPending = false;
        }

        /// <summary>DIVE clock: drains air, queues a perk pick each 25 m. Returns true when the air ran out this step.</summary>
        public static bool StepDive(ref DigRunComponent run, float depth, float deltaTime)
        {
            if (run.PerkPending || run.Ended) return false;
            run.Oxygen = Math.Max(0f, run.Oxygen - deltaTime);
            if (depth >= run.NextPerkDepth)
            {
                run.NextPerkDepth += Systems.DigRunFactory.DivePerkEvery;
                run.PerkPending = true;
            }
            return run.Oxygen <= 0f;
        }

        public static float ContractTimeLeft(DigRunComponent run) => Math.Max(0f, run.TimeLimit - run.Time);

        /// <summary>Banked plus carried reaches the quota (the lift then lets you leave).</summary>
        public static bool QuotaMet(DigRunComponent run, DigPlayerComponent player) => run.GoldBanked + player.Gold >= run.Quota;

        /// <summary>CONTRACT clock ran out before extraction: everything carried is lost.</summary>
        public static void TimeUp(ref DigPlayerComponent player, ref DigRunComponent run)
        {
            if (run.Ended) return;
            run.GoldLost += player.Gold;
            player.Gold = 0;
            player.Iron = 0;
            run.Outcome = DigRunOutcome.TimeUp;
            run.Cause = "the contract clock";
        }
    }
}
