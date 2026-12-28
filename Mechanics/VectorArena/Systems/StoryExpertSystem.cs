using System;
using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Combat.Data;
using ECS_Base.Mechanics.Conversion.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Story;
using ECS_Base.Mechanics.VectorArena.Story.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>A hostile EXPERT MODE has already looked at (remixed or left alone).</summary>
    public struct StoryExpertSeenComponent { }
    /// <summary>An EXPERT elite (x2 health, gold rim).</summary>
    public struct StoryExpertEliteComponent { }
    /// <summary>An EXPERT reinforcement (counts toward the live cap).</summary>
    public struct StoryExpertReinforcementComponent { }

    /// <summary>
    /// EXPERT MODE's remix over a running mission: every new plain hostile is looked at once; every
    /// <see cref="StoryExpertTuning.EliteEvery"/>th becomes an elite, every <see cref="StoryExpertTuning.ReinforceEvery"/>th
    /// brings a harder reinforcement; the Story's own bosses run a remixed recipe (others come HARD from SpawnBoss).
    /// Mission-critical units (held shapes, guards, couriers, casters, objects, allies) are never touched.
    /// </summary>
    public class StoryExpertSystem
    {
        public void Update(World world, float deltaTime)
        {
            if (!StoryExpert.IsActive(world)) return;
            if (!ArenaStorySystem.TryGetStory(world, out var storyEntity, out var story) || !story.Active || story.DebriefRemaining > 0f) return;
            var run = world.GetComponent<StoryExpertRunComponent>(storyEntity);
            var mission = ArenaStorySystem.CurrentMission(world);
            int act = mission?.Act ?? 1;
            bool changed = false;
            foreach (var enemy in world.QueryExcluding<ArenaEnemyComponent, StoryExpertSeenComponent>().ToList())
            {
                world.AddComponent(enemy, new StoryExpertSeenComponent());
                if (world.HasComponent<ArenaBossComponent>(enemy)) { RemixBoss(world, enemy); continue; }
                if (!IsPlain(world, enemy)) continue;
                run.Seen++;
                changed = true;
                if (run.Seen % StoryExpertTuning.EliteEvery == 0) { MakeElite(world, enemy); run.Elites++; }
                if (run.Seen % StoryExpertTuning.ReinforceEvery == 0 && LiveReinforcements(world) < StoryExpertTuning.MaxLiveReinforcements)
                {
                    var roles = StoryExpertTuning.Reinforcements(act);
                    if (Reinforce(world, enemy, roles[run.Reinforcements % roles.Length]) != null) run.Reinforcements++;
                }
            }
            if (changed) world.AddComponent(storyEntity, run);
        }

        /// <summary>A hostile that is just a hostile: no mission role, not an ally, not a boss.</summary>
        public static bool IsPlain(World world, Entity e)
        {
            if (!world.TryGetComponent<FactionComponent>(e, out var faction) || faction.Value != Faction.Enemy) return false;
            if (world.TryGetComponent<StatsComponent>(e, out var stats) && stats.IsDead) return false;
            return !world.HasComponent<ArenaBossComponent>(e) && !world.HasComponent<ArenaRewrittenComponent>(e) && !world.HasComponent<ArenaHeldShapeComponent>(e)
                && !world.HasComponent<ArenaShipUnitComponent>(e) && !world.HasComponent<ArenaStoryGateGuardComponent>(e) && !world.HasComponent<ArenaThroneGuardComponent>(e)
                && !world.HasComponent<ArenaClusterKeeperComponent>(e) && !world.HasComponent<RewritableComponent>(e) && !world.HasComponent<RewriteCasterComponent>(e)
                && !world.HasComponent<ArenaStoryCourierComponent>(e) && !world.HasComponent<ArenaNoExperienceDropComponent>(e) && !world.HasComponent<ArenaHatchlingComponent>(e)
                && !world.HasComponent<StoryExpertReinforcementComponent>(e);
        }

        public static void MakeElite(World world, Entity e)
        {
            world.AddComponent(e, new StoryExpertEliteComponent());
            if (world.TryGetComponent<StatsComponent>(e, out var stats))
            {
                stats.MaxHealth *= StoryExpertTuning.EliteHealthScale;
                stats.Health *= StoryExpertTuning.EliteHealthScale;
                world.AddComponent(e, stats);
            }
            if (world.TryGetComponent<ArenaVisualComponent>(e, out var visual))
            {
                visual.OutlineColor = StoryExpertTuning.EliteRim;
                visual.OutlineThickness = StoryExpertTuning.EliteOutline;
                world.AddComponent(e, visual);
            }
        }

        private static int LiveReinforcements(World world) =>
            world.Query<StoryExpertReinforcementComponent, StatsComponent>().Count(e => !world.GetComponent<StatsComponent>(e).IsDead);

        public static Entity Reinforce(World world, Entity near, ArenaEnemyRole role)
        {
            if (!world.TryGetComponent<PositionComponent>(near, out var pos)) return null;
            var sector = Rectangle.Empty;
            foreach (var cam in world.Query<SectorCameraComponent>()) { sector = world.GetComponent<SectorCameraComponent>(cam).SectorBounds; break; }
            float angle = (near.Id * 2.399f) % MathHelper.TwoPi; // spread round the hostile, no shared random
            var at = pos.Value + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * StoryExpertTuning.ReinforceOffset;
            if (sector != Rectangle.Empty)
                at = new Vector2(MathHelper.Clamp(at.X, sector.Left + 40, sector.Right - 40), MathHelper.Clamp(at.Y, sector.Top + 40, sector.Bottom - 40));
            if (role == ArenaEnemyRole.Sweeper || role == ArenaEnemyRole.Walls) role = ArenaEnemyRole.Hunter; // paired / wall roles need a builder
            var spawned = ArenaRunSystem.SpawnEnemyAt(world, role, at);
            if (spawned == null) return null;
            world.AddComponent(spawned, new StoryExpertSeenComponent());
            world.AddComponent(spawned, new StoryExpertReinforcementComponent());
            return spawned;
        }

        /// <summary>THE WATCHER, ECHO, THE KING: the remixed recipe and a little more health (StoryExpertTuning.Remixed).</summary>
        public static bool RemixBoss(World world, Entity boss)
        {
            if (!world.TryGetComponent<BossPatternRunnerComponent>(boss, out var runner) || runner.Recipe == null) return false;
            string name = runner.Recipe.Name ?? string.Empty;
            foreach (var (prefix, healthScale) in StoryExpertTuning.Remixed)
            {
                if (!name.StartsWith(prefix, StringComparison.Ordinal)) continue;
                runner.Recipe = BossPatternRemix.Apply(runner.Recipe, StoryExpertTuning.BossRemix);
                world.AddComponent(boss, runner);
                if (world.TryGetComponent<StatsComponent>(boss, out var stats))
                {
                    stats.MaxHealth *= healthScale;
                    stats.Health = stats.MaxHealth;
                    world.AddComponent(boss, stats);
                }
                Console.WriteLine($"[expert] {name} remixed ({runner.Recipe.Phases.Length} phases)");
                return true;
            }
            return false;
        }
    }
}
