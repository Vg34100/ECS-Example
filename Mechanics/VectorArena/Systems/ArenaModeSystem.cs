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
            if (mode.Bosses == ArenaModeBosses.Rush) UpdateRush(world, runEntity, run);
        }

        /// <summary>The BLITZ clock stops with the game (cards, pause, the home screen, the tutorial).</summary>
        private static bool IsClockStopped(World world) => ArenaEnemyAi.IsSuspended(world) || TutorialSequenceSystem.IsRunning(world);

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
