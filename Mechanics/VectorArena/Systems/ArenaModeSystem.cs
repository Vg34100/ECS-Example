using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.RunModes.Systems;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Tutorial.Systems;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Story;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// The modes' own run rules, each frame of live Arcade play: the BLITZ clock (time up ends the run) and BOSS RUSH
    /// (a beaten boss banks its points and opens a level-up card; the fifth ends the run). ARCADE and DAILY need nothing
    /// here (their differences are in the director, the boss schedule and the seeds). Runs after ArenaBossSystem and
    /// ArenaChallengeSystem.
    /// </summary>
    public class ArenaModeSystem
    {
        public const string TimeUp = "TIME UP", RushCleared = "BOSS RUSH CLEAR";

        public void Update(World world, float deltaTime)
        {
            if (ArenaStorySystem.IsInStoryRun(world) || ArenaSandboxTools.IsActive(world) || ArenaMetaSystem.IsHomeOpen(world)) return;
            if (!ArenaVoltageRun.TryGetRun(world, out var runEntity, out var run) || run.IsGameOver) return;
            ArenaModeRun.Ensure(world, runEntity);
            var mode = ArenaModeRun.Current(world);

            if (mode.TimeLimit > 0f && RunCountdownSystem.Tick(world, deltaTime, IsClockStopped).Count > 0)
            {
                ArenaModeRun.Finish(world, TimeUp);
                return;
            }
            if (mode.TimeLimit > 0f) UpdateTimeBonus(world, runEntity, run, mode, deltaTime);
            if (mode.Bosses == ArenaModeBosses.Rush) UpdateRush(world, runEntity, run);
        }

        /// <summary>The BLITZ clock stops with the game (cards, pause, the home screen, the tutorial).</summary>
        private static bool IsClockStopped(World world) => ArenaEnemyAi.IsSuspended(world) || TutorialSequenceSystem.IsRunning(world);

        /// <summary>
        /// BLITZ: the frame a wave is cleared (nothing left to spawn, no enemy or queued spawn alive, its boss down on a boss
        /// wave) puts <see cref="ArenaModeDefinition.WaveTimeBonus"/> back on the clock (a boss wave
        /// <see cref="ArenaModeDefinition.BossWaveTimeBonus"/>), capped at <see cref="ArenaModeDefinition.MaxClock"/>. Once per
        /// wave. The HUD reads <see cref="ArenaModeRunComponent.TimeBonusAge"/> for the "+10s" and the clock flash.
        /// </summary>
        internal static void UpdateTimeBonus(World world, Entity runEntity, ArenaRunComponent run, ArenaModeDefinition mode, float deltaTime)
        {
            if (!world.TryGetComponent<ArenaModeRunComponent>(runEntity, out var state)) return;
            bool changed = false;
            if (state.TimeBonusAge >= 0f && deltaTime > 0f) { state.TimeBonusAge += deltaTime; changed = true; }
            if (mode.WaveTimeBonus > 0f && IsWaveCleared(world, run) && state.TimeBonusWave != run.Wave && PlayerAlive(world))
            {
                bool bossWave = IsBossWave(run.Wave);
                float bonus = bossWave && mode.BossWaveTimeBonus > 0f ? mode.BossWaveTimeBonus : mode.WaveTimeBonus;
                state.TimeBonusWave = run.Wave;
                state.LastTimeBonus = RunCountdownSystem.AddTime(world, runEntity, bonus, mode.MaxClock);
                state.TimeBonusAge = 0f;
                state.TimeBonuses++;
                changed = true;
                System.Console.WriteLine($"[mode] blitz: wave {run.Wave} cleared, +{state.LastTimeBonus:0.#}s (of {bonus:0}s){(bossWave ? " boss wave" : "")}");
            }
            if (changed) world.AddComponent(runEntity, state);
        }

        /// <summary>Waves with a boss (the Arcade rotation: every 5th from 5).</summary>
        private static bool IsBossWave(int wave) => wave >= 5 && wave % 5 == 0;

        /// <summary>The run's current wave is over: all of it spawned and dead (its boss too).</summary>
        internal static bool IsWaveCleared(World world, in ArenaRunComponent run) =>
            run.Wave >= 1 && run.SpawnRemaining <= 0 && ArenaRunSystem.CountEnemies(world) == 0 && !ArenaBossSystem.HasBoss(world) &&
            (!IsBossWave(run.Wave) || run.BossSpawnedWave == run.Wave);

        private static void UpdateRush(World world, Entity runEntity, ArenaRunComponent run)
        {
            if (!world.TryGetComponent<ArenaModeRunComponent>(runEntity, out var state)) return;
            bool bossUp = ArenaBossSystem.HasBoss(world);
            if (bossUp && state.FightWave != run.BossSpawnedWave)
            {
                state.FightWave = run.BossSpawnedWave;
                state.FightStart = run.ElapsedTime;
                world.AddComponent(runEntity, state);
                return;
            }
            bool beaten = !bossUp && run.Wave >= 5 && run.BossSpawnedWave == run.Wave && state.FightWave == run.Wave && state.LastClearedWave != run.Wave;
            if (!beaten || !PlayerAlive(world)) return;
            state.LastClearedWave = run.Wave;
            state.BossesBeaten++;
            int points = ArenaModes.RushBossScore(run.ElapsedTime - state.FightStart);
            state.BankedScore += points;
            world.AddComponent(runEntity, state);
            // The run system scored this frame before the bank grew: bring the score up to date now (the last boss ends the run).
            run.Score = (int)(state.BankedScore * ArenaRunSystem.ScoreMultiplier(world, ArenaVoltageRun.ActiveTier(world)));
            world.AddComponent(runEntity, run);
            System.Console.WriteLine($"[mode] boss rush: boss {state.BossesBeaten} down in {run.ElapsedTime - state.FightStart:0.0}s (+{points})");
            if (state.BossesBeaten >= ArenaModes.RushBosses) { ArenaModeRun.Finish(world, RushCleared); return; }
            foreach (var player in world.Query<PlayerComponent, ArenaExperienceComponent>().ToList())
                ArenaPickupSystem.GrantLevelUp(world, player);
        }

        private static bool PlayerAlive(World world)
        {
            foreach (var player in world.Query<PlayerComponent, StatsComponent>())
            {
                var stats = world.GetComponent<StatsComponent>(player);
                return !stats.IsDead && stats.Health > 0f;
            }
            return false;
        }
    }
}
