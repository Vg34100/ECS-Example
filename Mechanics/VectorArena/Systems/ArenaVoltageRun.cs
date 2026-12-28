using System;
using System.Linq;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Difficulty.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Story;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// VOLTAGE in a live world: which tier the run plays at (a <see cref="DifficultyTierComponent"/> on the run entity,
    /// set from the selected tier when the run starts), the tier's stats, the clear/unlock rule, and the run-end reward.
    /// Story runs and sandbox runs always play at tier 0 and are never ranked.
    /// </summary>
    public static class ArenaVoltageRun
    {
        public static bool TryGetRun(World world, out Entity entity, out ArenaRunComponent run)
        {
            foreach (var candidate in world.Query<ArenaRunComponent>())
            {
                entity = candidate;
                run = world.GetComponent<ArenaRunComponent>(candidate);
                return true;
            }
            entity = null;
            run = default;
            return false;
        }

        /// <summary>Sandbox in use now or at any point of this run: no CORE, no best score, no tier unlock.</summary>
        public static bool IsUnranked(World world) =>
            ArenaSandboxTools.IsActive(world) || (TryGetRun(world, out _, out var run) && run.Unranked);

        /// <summary>Flags the run as unranked (called every frame the sandbox is active).</summary>
        public static void MarkUnranked(World world)
        {
            foreach (var entity in world.Query<ArenaRunComponent>().ToList())
            {
                var run = world.GetComponent<ArenaRunComponent>(entity);
                if (run.Unranked) continue;
                run.Unranked = true;
                world.AddComponent(entity, run);
            }
        }

        /// <summary>The tier the next Arcade run would use: the selected tier, if still unlocked.</summary>
        public static int SelectedTier()
        {
            var record = ArenaArcadeProgress.Data.Voltage;
            return Math.Clamp(record.SelectedTier, 0, VectorDemo.CapTier(record.UnlockedTier)); // the demo stops at VOLTAGE 3
        }

        /// <summary>The tier the current run plays at (0 in Story, in the sandbox, or before the run has a tier).</summary>
        public static int ActiveTier(World world)
        {
            if (ArenaStorySystem.IsInStoryRun(world) || ArenaSandboxTools.IsActive(world)) return 0;
            foreach (var entity in world.Query<ArenaRunComponent, DifficultyTierComponent>())
                return ArenaVoltage.Ladder.Clamp(world.GetComponent<DifficultyTierComponent>(entity).Tier);
            return 0;
        }

        /// <summary>Tier for loadout effects applied before the run starts (THIN HULL): the run's tier, else the selected one.</summary>
        public static int PendingTier(World world)
        {
            if (ArenaStorySystem.IsInStoryRun(world) || ArenaSandboxTools.IsActive(world)) return 0;
            foreach (var entity in world.Query<ArenaRunComponent, DifficultyTierComponent>())
                return ArenaVoltage.Ladder.Clamp(world.GetComponent<DifficultyTierComponent>(entity).Tier);
            return ArenaModeRun.TierFor(ArenaModeRun.PendingMode(world), SelectedTier()); // DAILY: always tier 0
        }

        /// <summary>A stat at the current run's tier.</summary>
        public static float Stat(World world, string statId, float baseValue) => ArenaVoltage.Ladder.Resolve(ActiveTier(world), statId, baseValue);

        /// <summary>Starts the run at <paramref name="tier"/> (BEGIN ENDLESS RUN). Replaces any earlier tier on the run.</summary>
        public static void BeginRun(World world, int tier)
        {
            foreach (var entity in world.Query<ArenaRunComponent>().ToList())
                world.AddComponent(entity, new DifficultyTierComponent(ArenaVoltage.Ladder.Clamp(tier)));
        }

        /// <summary>A run without a tier yet (restart straight into gameplay) takes the selected mode and tier (DAILY: tier 0).</summary>
        public static void EnsureTier(World world, Entity runEntity)
        {
            ArenaModeRun.Ensure(world, runEntity);
            if (!world.HasComponent<DifficultyTierComponent>(runEntity))
                world.AddComponent(runEntity, new DifficultyTierComponent(ArenaModeRun.TierFor(ArenaModeRun.PendingMode(world), SelectedTier())));
        }

        /// <summary>Cards a level-up offers (NARROW CHOICE: 2).</summary>
        public static int UpgradeChoices(World world) =>
            Math.Clamp((int)MathF.Round(Stat(world, ArenaVoltageStats.UpgradeChoices, ArenaVoltage.BaseUpgradeChoices)), 1, ArenaVoltage.BaseUpgradeChoices);

        /// <summary>HARD BOSSES (tier 5+).</summary>
        public static bool HardBosses(World world) => Stat(world, ArenaVoltageStats.HardBosses, 0f) >= 1f;

        /// <summary>
        /// The clear rule: the run's wave-<see cref="ArenaVoltage.UnlockWave"/> boss has been spawned and is gone (defeated)
        /// while the player is alive. Marks the run cleared and unlocks the next tier if this was the highest one. Ranked
        /// Arcade runs only. Returns true the frame the run is marked cleared.
        /// </summary>
        public static bool CheckCleared(World world, bool bossAlive)
        {
            if (bossAlive || ArenaStorySystem.IsInStoryRun(world) || IsUnranked(world)) return false;
            if (!ArenaModeRun.Current(world).UnlocksVoltage) return false; // only ARCADE runs clear tiers
            foreach (var entity in world.Query<ArenaRunComponent, DifficultyTierComponent>().ToList())
            {
                var run = world.GetComponent<ArenaRunComponent>(entity);
                var tier = world.GetComponent<DifficultyTierComponent>(entity);
                if (tier.Cleared || run.IsGameOver || run.BossSpawnedWave < ArenaVoltage.UnlockWave) return false;
                tier.Cleared = true;
                var record = ArenaArcadeProgress.Data.Voltage;
                int unlocked = record.UnlockedTier;
                if (!VectorDemo.AllowsTier(tier.Tier + 1)) { world.AddComponent(entity, tier); Console.WriteLine("[demo] last demo tier cleared"); return true; }
                if (ArenaVoltage.Ladder.TryUnlockNext(ref unlocked, tier.Tier))
                {
                    record.UnlockedTier = unlocked;
                    tier.UnlockedTier = unlocked;
                    ArenaArcadeProgress.Persist();
                }
                world.AddComponent(entity, tier);
                return true;
            }
            return false;
        }

        /// <summary>Tier that this run unlocked (0 = none).</summary>
        public static int UnlockedThisRun(World world)
        {
            foreach (var entity in world.Query<ArenaRunComponent, DifficultyTierComponent>())
                return world.GetComponent<DifficultyTierComponent>(entity).UnlockedTier;
            return 0;
        }

        /// <summary>
        /// Arcade game over: the CORE reward (the mode's share of the formula, scaled by the tier) and the record: ARCADE's
        /// best overall (meta save) and per tier (arcade save), the DAILY's best for its day, other modes' best per mode.
        /// An unranked (sandbox) run or a DAILY practice run pays nothing and records nothing. Returns true when saves must
        /// be written.
        /// </summary>
        public static bool SettleRun(World world, ref ArenaMetaProgressionComponent meta, int baseReward)
        {
            meta.RunRewarded = true;
            bool ranked = !IsUnranked(world) && !ArenaModeRun.IsPractice(world);
            int tier = ActiveTier(world);
            var mode = ArenaModeRun.Mode(world);
            meta.LastRunReward = ranked ? ArenaVoltage.Ladder.ScaleReward((int)MathF.Round(ArenaModeRun.ScaleCore(world, baseReward) * ArenaRoundUpgrades.CoreScale(world)), tier) : 0; // DIVIDEND cards
            // vr2 goals: CORE they earned since the last ranked game over is added to this payout. Only with the game's own
            // challenge save: the in-memory store is shared by parallel tests, so it never pays there.
            if (ranked && ArenaChallengeProgress.Store is ECS_Base.Mechanics.SaveLoad.FileTextSaveStore)
            {
                int goalCore = ArenaChallengeProgress.Data.PendingCore;
                if (goalCore > 0) { meta.LastRunReward += goalCore; ArenaChallengeProgress.Data.PendingCore = 0; ArenaChallengeProgress.Persist(); }
            }
            if (ranked) Economy.Systems.CurrencyWallet.Earn(ref meta.Currency, meta.LastRunReward);
            foreach (var runEntity in world.Query<ArenaRunComponent>().ToList())
            {
                var run = world.GetComponent<ArenaRunComponent>(runEntity);
                run.IsNewHighScore = false;
                if (ranked)
                {
                    var data = ArenaArcadeProgress.Data;
                    switch (mode)
                    {
                        case ArenaMode.Arcade:
                            run.IsNewHighScore = data.Voltage.RecordScore(tier, run.Score);
                            if (run.Score > meta.BestScore) meta.BestScore = run.Score;
                            break;
                        case ArenaMode.Daily:
                            run.IsNewHighScore = data.Daily.RecordScore(ArenaModeRun.PendingDay(world), run.Score, ArenaModes.DailyHistoryDays);
                            break;
                        default:
                            run.IsNewHighScore = data.RecordModeScore(mode, run.Score);
                            break;
                    }
                }
                world.AddComponent(runEntity, run);
                break;
            }
            return ranked;
        }

        /// <summary>Elites (tier 6): rolls a fresh enemy; an elite gets double health and a ring.</summary>
        internal static void ApplyToSpawnedEnemy(World world, Entity enemy, ArenaEnemyRole role)
        {
            float telegraph = Stat(world, ArenaVoltageStats.TelegraphScale, 1f);
            if (telegraph < 1f)
            {
                if (world.TryGetComponent<AttackWindupComponent>(enemy, out var windup)) { windup.Duration *= telegraph; world.AddComponent(enemy, windup); }
                if (world.TryGetComponent<TimedLineAttackComponent>(enemy, out var line)) { line.ChargeTime *= telegraph; world.AddComponent(enemy, line); }
            }
            float eliteChance = Stat(world, ArenaVoltageStats.EliteChance, 0f);
            // Sweepers are linked pairs and Spikes are hazards: never elite.
            if (eliteChance <= 0f || role == ArenaEnemyRole.Sweeper || role == ArenaEnemyRole.Spikes) return;
            if (WorldRandom.NextFloat(world) >= eliteChance) return;
            MakeElite(world, enemy);
        }

        internal static void MakeElite(World world, Entity enemy)
        {
            if (world.TryGetComponent<StatsComponent>(enemy, out var stats))
            {
                stats.MaxHealth *= ArenaVoltage.EliteHealthMultiplier;
                stats.Health = stats.MaxHealth;
                world.AddComponent(enemy, stats);
            }
            world.AddComponent(enemy, new ArenaEliteComponent());
        }
    }
}
