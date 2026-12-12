using System;
using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Story
{
    /// <summary>
    /// REWRITE in Story (approved revision, docs/story-bible-rewrite.md): always on from the M1 handover onward,
    /// whatever the Arcade hook toggle says. Before the handover mission it is off; in it, off until the script calls
    /// <see cref="Unlock"/> (a replay has it from the start); after it, on from the first frame. Each mission sets its
    /// own ally cap (<see cref="StoryMission.RewriteAllyCap"/>). Rewrites are counted per attempt for objectives.
    /// </summary>
    public static class StoryRewrite
    {
        /// <summary>REWRITE is on in the running Story mission (false outside a running mission).</summary>
        public static bool IsOn(World world)
        {
            if (!ArenaStorySystem.TryGetStory(world, out _, out var story)) return false;
            if (!story.InRun || !story.Active || story.AwaitingBriefing) return false;
            return IsUnlocked(StoryProgress.Campaign, story);
        }

        /// <summary>The rule on its own (tests): by the mission's place relative to the handover mission.</summary>
        public static bool IsUnlocked(StoryCampaign campaign, ArenaStoryComponent story)
        {
            if (campaign == null || !campaign.IsValidIndex(story.Mission)) return false;
            int handover = Array.FindIndex(campaign.Missions, m => m.RewriteHandover);
            if (handover < 0 || story.Mission > handover) return true;
            if (story.Mission < handover) return false;
            return story.Replay || story.RewriteUnlocked;
        }

        /// <summary>NOVA hands REWRITE over (the handover mission's script calls this). True the first time.</summary>
        public static bool Unlock(ref ArenaStoryComponent story)
        {
            if (story.RewriteUnlocked) return false;
            story.RewriteUnlocked = true;
            return true;
        }

        /// <summary>The running mission's ally cap.</summary>
        public static int AllyCap(World world)
        {
            var mission = ArenaStorySystem.CurrentMission(world);
            return Math.Max(1, mission?.RewriteAllyCap ?? ArenaRewriteTuning.MaxAllies);
        }

        /// <summary>ArenaRewrite calls this when a rewrite lands in Story (counts it for this attempt's objectives).</summary>
        internal static void NoteRewrite(World world, bool freedCaptive)
        {
            foreach (var entity in world.Query<ArenaStoryComponent>().ToList())
            {
                var story = world.GetComponent<ArenaStoryComponent>(entity);
                if (!story.Active) continue;
                story.Rewrites++;
                if (freedCaptive) story.CaptivesFreed++;
                world.AddComponent(entity, story);
            }
        }

        // ---------------- held shapes (M1's damaged Chaser, M4's captives) ----------------

        /// <summary>
        /// Spawns a shape held out of the fight until it is rewritten (<see cref="ArenaHeldShapeComponent"/>): wounded to
        /// <paramref name="healthFraction"/> (its channel is short), still, neutral and unhurtable. Null if it could not spawn.
        /// </summary>
        public static Entity SpawnHeldShape(World world, ArenaEnemyRole role, Vector2 center, float healthFraction, bool caged, Color cageColor)
        {
            var shape = ArenaRunSystem.SpawnEnemyAt(world, role, center);
            if (shape == null) return null;
            world.RemoveComponent<EnemyComponent>(shape);           // player shots pass through it
            world.AddComponent(shape, new FactionComponent(Faction.Neutral)); // nobody targets or rams it
            world.RemoveComponent<TargetableComponent>(shape);
            var stats = world.GetComponent<StatsComponent>(shape);
            stats.Health = Math.Max(.1f, stats.MaxHealth * MathHelper.Clamp(healthFraction, .05f, 1f));
            stats.InvulnerableOverride = true;
            world.AddComponent(shape, stats);
            world.AddComponent(shape, new ArenaHeldShapeComponent(caged, cageColor));
            if (world.TryGetComponent<ArenaVisualComponent>(shape, out var visual))
            {
                visual.FillColor = Color.Lerp(visual.FillColor, Color.Black, .55f); // powered down
                world.AddComponent(shape, visual);
            }
            world.AddComponent(shape, new ArenaVisualMotionComponent(ArenaVisualMotionMode.Pulse, pulseAmount: .08f, pulseFrequency: .9f));
            Hold(world, shape);
            return shape;
        }

        /// <summary>Keeps held shapes still and harmless (a Time Slow or anything else that touched their lock is undone).</summary>
        public static void HoldShapes(World world)
        {
            foreach (var shape in world.Query<ArenaHeldShapeComponent, ArenaEnemyComponent>().ToList()) Hold(world, shape);
        }

        private static void Hold(World world, Entity shape)
        {
            world.AddComponent(shape, new ActionLockComponent(1000f));
            if (world.TryGetComponent<VelocityComponent>(shape, out var velocity)) { velocity.Value = Vector2.Zero; world.AddComponent(shape, velocity); }
            var enemy = world.GetComponent<ArenaEnemyComponent>(shape);
            enemy.ContactCooldown = 1000f; // no contact damage while held
            world.AddComponent(shape, enemy);
        }

        /// <summary>Held shapes still waiting (caged ones only when <paramref name="caged"/>).</summary>
        public static int HeldShapes(World world, bool? caged = null) =>
            world.Query<ArenaHeldShapeComponent, ArenaEnemyComponent>().Count(e => caged == null || world.GetComponent<ArenaHeldShapeComponent>(e).Caged == caged.Value);
    }
}
