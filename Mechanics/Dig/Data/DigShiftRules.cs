using System;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Stats.Components;

namespace ECS_Base.Mechanics.Dig.Data
{
    /// <summary>
    /// What a shift carries from one level to the next (a new world is built per level). Held by the screen request,
    /// so nothing global: the player snapshot keeps gold, iron, fuel, bombs, the relic and every shop item.
    /// </summary>
    public sealed class DigShiftState
    {
        public int Seed;
        /// <summary>0-based index of the level to build (0..<see cref="DigShiftRules.LevelCount"/>-1).</summary>
        public int Level;
        /// <summary>The player as they stepped into the lift; null on the first level (fresh loadout).</summary>
        public DigPlayerComponent? Player;
        public float Health;
        public float MaxHealth;
        public float Time;
        public int Kills;
        /// <summary>World pixels descended in the levels already left (depth readout and records).</summary>
        public float DepthOffset;
        /// <summary>First-sighting callouts already shown this shift (DigClaritySystem): each enemy / pocket type names
        /// its job once per shift, not once per level.</summary>
        public System.Collections.Generic.HashSet<string> SeenCallouts = new System.Collections.Generic.HashSet<string>();

        public static DigShiftState New(int seed, int level = 0) => new DigShiftState { Seed = seed, Level = Math.Max(0, level) };

        /// <summary>The level's own seed (same shift seed and level = same level).</summary>
        public int LevelSeed => unchecked(Seed * 31 + Level * 7919 + 17);
    }

    /// <summary>
    /// The shift's rules and numbers (one table, tune here). A shift is 3 biomes x 3 levels (THE OLD WORKS later). At
    /// each lift: CLOCK OUT banks carried gold at 100% plus the depth bonus and iron at 100% (the shift ends) or GO
    /// DEEPER keeps carrying into the next level. Every 3rd lift is a station (shop, free fuel refill, heal for gold).
    /// Death loses everything carried; banked gold (debt paid) and hub iron stay. The drill burns fuel, bombs are
    /// charges, the pickaxe is free and unlimited.
    /// </summary>
    public static class DigShiftRules
    {
        public static readonly DigBiome[] Biomes = { DigBiomes.Topsoil, DigBiomes.Caverns, DigBiomes.Deep };
        public const int LevelsPerBiome = 3;
        public static int LevelCount => Biomes.Length * LevelsPerBiome;
        public const int StationEvery = 3;
        /// <summary>Gold bonus at CLOCK OUT per level descended past the first (+25% each: the first lift pays none, the
        /// 4th +75%, the 9th +200%). Was +10% per level from the first (economy pass 2026-12-15: depth pays the debt).</summary>
        public const float DepthBonusPerLevel = 0.25f;
        /// <summary>No banking between lifts any more, so the satchel holds more than the old run's (loadout cap x this).</summary>
        public const int CarryCapMultiplier = 6; // 4 before the economy pass: a shift satchel of 900 holds ~4 TOPSOIL levels or one good caverns level
        /// <summary>Ore pockets scale up inside a biome (level 1, 2, 3 of the biome).</summary>
        public const float RichnessPerLevel = 0.15f;

        // Drill fuel (units). The tank refills at stations; canisters are found or bought.
        public const float FuelTank = 100f;
        /// <summary>Burned per second of drilling (a full tank = 25 s of drill).</summary>
        public const float FuelPerSecond = 4f;
        public const float CanisterFuel = 35f;
        public const float ShopCanisterFuel = 60f;
        public const int ShopCanisterCost = 12;
        // Bomb charges: the loadout's bombs at the start (DigToolTuning.Bombs), +2 per charge found (1 before 2026-12-15), +3 per shop pack.
        public const int BombChargePickup = 2;
        // Station heal.
        public const int HealCost = 15;
        public const float HealAmount = 1f;

        /// <summary>Iron a nest heart pays when destroyed in a shift level (carried: banked at a lift, lost on death).</summary>
        public const int NestIron = 50;

        /// <summary>The wrist display's objective line in a shift (see DigShiftSystem.ObjectiveText).</summary>
        public static string ObjectiveText(bool carryingRelic, bool relicInLevel, bool nestInLevel, bool shopNook)
        {
            if (carryingRelic) return "BANK THE RELIC AT A LIFT";
            var detours = new System.Collections.Generic.List<string>();
            if (relicInLevel) detours.Add("RELIC");
            if (nestInLevel) detours.Add("NEST");
            if (shopNook) detours.Add("SHOP");
            return detours.Count == 0 ? "FIND THE LIFT BELOW" : "DETOURS: " + string.Join(" ", detours);
        }

        /// <summary>The drill's tank for a loadout: the base tank plus FUEL TANK ranks.</summary>
        public static float TankSize(DigLoadout loadout) => FuelTank + Math.Max(0f, loadout?.FuelTankBonus ?? 0f);

        public static DigBiome BiomeOf(int level) => Biomes[BiomeIndexOf(level)];
        public static int BiomeIndexOf(int level) => Math.Clamp(level / LevelsPerBiome, 0, Biomes.Length - 1);
        /// <summary>1, 2 or 3: which level of its biome.</summary>
        public static int LevelInBiome(int level) => Math.Max(0, level) % LevelsPerBiome + 1;
        public static bool IsStation(int level) => (level + 1) % StationEvery == 0;
        public static bool IsLast(int level) => level >= LevelCount - 1;
        public static float Richness(int level) => 1f + RichnessPerLevel * (LevelInBiome(level) - 1);

        /// <summary>Depth bonus for <paramref name="gold"/> after <paramref name="levelsDescended"/> lifts.</summary>
        public static int DepthBonus(int gold, int levelsDescended) =>
            gold <= 0 || levelsDescended <= 1 ? 0 : (int)MathF.Floor(gold * DepthBonusPercent(levelsDescended) / 100f);

        /// <summary>The depth bonus in whole percent after <paramref name="levelsDescended"/> lifts (0 at the first).</summary>
        public static int DepthBonusPercent(int levelsDescended) =>
            levelsDescended <= 1 ? 0 : (int)MathF.Round(DepthBonusPerLevel * 100f * (levelsDescended - 1));

        public struct ClockOutResult
        {
            public int Carried;
            public int Bonus;
            public int Banked;
            public int DebtPaid;
            public int Iron;
            /// <summary>Gems banked (gems:resource; 0 in gems:gold).</summary>
            public int Gems;
            public bool Relic;
            /// <summary>Gold the tunneller took (DIVERT share; not paid to the debt).</summary>
            public int TunnelGold;
            /// <summary>Debt milestones this clock-out fired (their cards wait on the hub).</summary>
            public int Milestones;
        }

        /// <summary>CLOCK OUT at the lift of level <paramref name="level"/> (0-based): banks carried gold at 100% plus the
        /// depth bonus (it pays the debt), iron and a carried relic to the hub, and ends the shift.</summary>
        public static ClockOutResult ClockOut(DigMetaState meta, ref DigPlayerComponent player, ref DigRunComponent run, int level)
        {
            int descended = level + 1;
            var result = new ClockOutResult { Carried = player.Gold, Bonus = DepthBonus(player.Gold, descended), Iron = player.Iron, Gems = player.Gems, Relic = player.CarryingRelic };
            result.Banked = result.Carried + result.Bonus;
            int relicIron = result.Relic ? DigRunRules.ObjectiveIron(DigObjectiveType.Relic) : 0;
            if (meta != null)
            {
                result.TunnelGold = DigShortcuts.Divert(meta, result.Banked);
                result.DebtPaid = Math.Min(result.Banked - result.TunnelGold, meta.DebtRemaining);
                meta.DebtPaid += result.DebtPaid;
                meta.Iron += player.Iron + relicIron;
                meta.Gems += player.Gems;
                if (result.Relic) meta.Relics++;
                if (meta.DebtRemaining == 0) meta.SentenceServed = true;
                meta.Runs++;
                meta.Extractions++;
                result.Milestones = DigMilestones.Check(meta).Count;
            }
            else result.DebtPaid = result.Banked;
            run.GoldBanked += result.Banked;
            run.IronBanked += player.Iron + relicIron;
            if (result.Relic) run.RelicsBanked++;
            run.DepthBonusGold = result.Bonus;
            run.LevelsDescended = descended;
            run.Outcome = DigRunOutcome.Extracted;
            run.Cause = string.Empty;
            player.Gold = 0;
            player.Iron = 0;
            player.Gems = 0;
            player.CarryingRelic = false;
            return result;
        }

        /// <summary>GO DEEPER: what the next level is built from (everything carried, the clock, the depth so far).</summary>
        public static DigShiftState NextLevel(DigShiftState current, DigPlayerComponent player, StatsComponent stats, DigRunComponent run, float levelHeightPixels)
        {
            return new DigShiftState
            {
                Seed = current.Seed,
                Level = current.Level + 1,
                Player = player,
                Health = stats.Health,
                MaxHealth = stats.MaxHealth,
                Time = run.Time,
                Kills = run.Kills,
                DepthOffset = current.DepthOffset + levelHeightPixels,
                SeenCallouts = current.SeenCallouts ?? new System.Collections.Generic.HashSet<string>(),
            };
        }

        /// <summary>The new level's player: the fresh loadout's body, then the carried snapshot on top (position-bound
        /// state like grapple, spawn and sub-pixel remainder starts over).</summary>
        public static void Restore(DigShiftState shift, ref DigPlayerComponent player, ref StatsComponent stats, float tank = FuelTank)
        {
            if (shift?.Player is not DigPlayerComponent carried)
            {
                player.CarryCap *= CarryCapMultiplier;
                player.FuelMax = tank;
                player.Fuel = tank;
                return;
            }
            var spawn = player.Spawn;
            player = carried;
            player.Spawn = spawn;
            player.Remainder = Microsoft.Xna.Framework.Vector2.Zero;
            player.GrappleAttached = false;
            player.IsGrounded = false;
            player.PreviousVelocityY = 0f;
            player.InventoryOpen = false;
            player.HazardTimer = 0f;
            stats.MaxHealth = Math.Max(1f, shift.MaxHealth);
            stats.Health = Math.Clamp(shift.Health, 1f, stats.MaxHealth);
        }

        /// <summary>The drill's fuel gate: burns one shot's worth (<paramref name="seconds"/> of drilling). A player
        /// without a tank (DIVE, CONTRACT) drills free. False = empty, the drill does not fire.</summary>
        public static bool TryBurnFuel(ref DigPlayerComponent player, float seconds)
        {
            if (player.FuelMax <= 0f) return true;
            if (player.Fuel <= 0f) return false;
            player.Fuel = Math.Max(0f, player.Fuel - FuelPerSecond * Math.Max(0f, seconds));
            return true;
        }

        private static float _emptyNoticeCooldown;

        /// <summary><see cref="TryBurnFuel(ref DigPlayerComponent, float)"/> plus an "out of fuel" notice (rate limited).</summary>
        public static bool TryBurnFuel(World world, ref DigPlayerComponent player, float seconds)
        {
            if (TryBurnFuel(ref player, seconds)) return true;
            long now = Environment.TickCount64;
            if (now / 1000f > _emptyNoticeCooldown)
            {
                _emptyNoticeCooldown = now / 1000f + 3f;
                ECS_Base.Mechanics.Dig.Systems.DigFeedbackUtils.Announce(world, ECS_Base.Mechanics.Dig.Systems.DigDive.IsDive(world) ? DigDiveRules.OutOfFuelText : "DRILL OUT OF FUEL  -  REFILL AT A STATION");
            }
            return false;
        }

        public static void AddFuel(ref DigPlayerComponent player, float amount)
        {
            if (player.FuelMax <= 0f) return;
            player.Fuel = Math.Min(player.FuelMax, player.Fuel + Math.Max(0f, amount));
        }

        public static void RefillFuel(ref DigPlayerComponent player)
        {
            if (player.FuelMax > 0f) player.Fuel = player.FuelMax;
        }

        /// <summary>Station heal: +1 HP for <see cref="HealCost"/> carried gold. False if full or too poor.</summary>
        public static bool TryHeal(ref DigPlayerComponent player, ref StatsComponent stats)
        {
            if (stats.Health >= stats.MaxHealth || player.Gold < HealCost) return false;
            player.Gold -= HealCost;
            stats.Health = Math.Min(stats.MaxHealth, stats.Health + HealAmount);
            return true;
        }
    }
}
