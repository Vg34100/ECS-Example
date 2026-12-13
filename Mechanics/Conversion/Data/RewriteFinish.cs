using System.Linq;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Conversion.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;

namespace ECS_Base.Mechanics.Conversion.Data
{
    /// <summary>
    /// The boss "rewrite finish" (<see cref="RewriteFinishComponent"/>), recipe-driven: a recipe with
    /// <see cref="BossPatternRecipe.RewriteFinishSeconds"/> gets the component at spawn; at 0 health the boss is pinned
    /// (not dead, unhurtable, a sliver of health so bars read empty, its runner switched to
    /// <see cref="BossPatternRecipe.FinishPhase"/> alone); a completed channel finishes it. Nothing here knows a game:
    /// the game's channel asks <see cref="CanFinish"/> and calls <see cref="Finish"/>, then removes or frees the boss.
    /// </summary>
    public static class RewriteFinish
    {
        /// <summary>Health a pinned boss is held at (above 0 so nothing treats it as dead; reads as an empty bar).</summary>
        public const float PinnedHealth = .001f;

        /// <summary>The component a recipe asks for, or null when it has no rewrite finish.</summary>
        public static RewriteFinishComponent? FromRecipe(BossPatternRecipe recipe) =>
            recipe != null && recipe.RewriteFinishSeconds > 0f ? new RewriteFinishComponent(recipe.RewriteFinishSeconds) : null;

        public static bool IsPinned(World world, Entity entity) =>
            entity != null && world.TryGetComponent<RewriteFinishComponent>(entity, out var finish) && finish.Pinned && !finish.Finished;

        /// <summary>Pinned and waiting for the finishing channel.</summary>
        public static bool CanFinish(World world, Entity entity) => IsPinned(world, entity);

        public static bool IsFinished(World world, Entity entity) =>
            entity != null && world.TryGetComponent<RewriteFinishComponent>(entity, out var finish) && finish.Finished;

        /// <summary>The finishing channel's length (<paramref name="fallback"/> without the component).</summary>
        public static float Seconds(World world, Entity entity, float fallback) =>
            world.TryGetComponent<RewriteFinishComponent>(entity, out var finish) && finish.ChannelSeconds > 0f ? finish.ChannelSeconds : fallback;

        /// <summary>Pins <paramref name="entity"/> now (it reached 0). False if it has no rewrite finish or is already pinned.</summary>
        public static bool Pin(World world, Entity entity)
        {
            if (!world.TryGetComponent<RewriteFinishComponent>(entity, out var finish) || finish.Pinned || finish.Finished) return false;
            finish.Pinned = true;
            world.AddComponent(entity, finish);
            Hold(world, entity);
            if (world.TryGetComponent<BossPatternRunnerComponent>(entity, out var runner) && runner.Recipe?.FinishPhase != null)
            {
                // The finish phase runs alone from here (it never hands back to the fight).
                runner.Recipe = new BossPatternRecipe { Name = runner.Recipe.Name, Phases = new[] { runner.Recipe.FinishPhase } };
                runner.PhaseIndex = 0; runner.StepIndex = 0; runner.Loop = 0; runner.StepStarted = false;
                runner.RequestedPhase = -1; runner.InterruptStep = false; runner.PhasesEntered++;
                world.AddComponent(entity, runner);
                if (world.TryGetComponent<AttackWindupComponent>(entity, out var windup)) { windup.Remaining = 0f; world.AddComponent(entity, windup); }
            }
            return true;
        }

        /// <summary>Keeps a pinned boss alive, unhurtable and at <see cref="PinnedHealth"/>.</summary>
        private static void Hold(World world, Entity entity)
        {
            if (!world.TryGetComponent<StatsComponent>(entity, out var stats)) return;
            stats.IsDead = false;
            stats.Health = PinnedHealth;
            stats.InvulnerableOverride = true;
            world.AddComponent(entity, stats);
        }

        /// <summary>The finishing channel landed. False if it was not pinned (nothing happens).</summary>
        public static bool Finish(World world, Entity entity)
        {
            if (!CanFinish(world, entity)) return false;
            var finish = world.GetComponent<RewriteFinishComponent>(entity);
            finish.Finished = true;
            world.AddComponent(entity, finish);
            return true;
        }

        /// <summary>
        /// Pins bosses that reached 0 this frame and keeps pinned ones held. Run it after damage and before anything
        /// that removes the dead (pinning always happens, even while the game is suspended; only the timer waits).
        /// </summary>
        public static void Update(World world, float deltaTime, bool live = true)
        {
            foreach (var entity in world.Query<RewriteFinishComponent, StatsComponent>().ToList())
            {
                var finish = world.GetComponent<RewriteFinishComponent>(entity);
                if (finish.Finished) continue;
                var stats = world.GetComponent<StatsComponent>(entity);
                if (!finish.Pinned)
                {
                    if (stats.IsDead || stats.Health <= 0f) Pin(world, entity);
                    continue;
                }
                Hold(world, entity);
                if (live && deltaTime > 0f)
                {
                    finish.PinnedSeconds += deltaTime;
                    world.AddComponent(entity, finish);
                }
            }
        }
    }
}
