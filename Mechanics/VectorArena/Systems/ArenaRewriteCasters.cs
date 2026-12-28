using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Conversion.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Story;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// Act III, the Chorus writes back (approved revision), Vector side of the generic
    /// <see cref="Conversion.Systems.RewriteCasterSystem"/>: who casts (an M13 Shooter, the Chorus core in SPLIT) with which
    /// numbers (<see cref="ArenaRewriteTuning"/>), what a landed channel does to your ally (it shatters magenta and the
    /// same shape stands there again as an enemy, at the health it had), and what a broken channel or a refused rewrite
    /// look like. Drawing: ArenaRewritePresentationSystem.
    /// </summary>
    public static class ArenaRewriteCasters
    {
        /// <summary>A regular enemy that writes your allies back (M13).</summary>
        public static RewriteCasterComponent EnemyCaster() =>
            new(ArenaRewriteTuning.CasterRange, ArenaRewriteTuning.CasterBreakRange, ArenaRewriteTuning.CasterSeconds,
                ArenaRewriteTuning.CasterCooldown, Faction.Player, ArenaRewriteTuning.CasterFirstDelay);

        /// <summary>The Chorus core (M15 SPLIT): the whole hall in reach.</summary>
        public static RewriteCasterComponent ChorusCaster() =>
            new(ArenaRewriteTuning.ChorusCasterRange, ArenaRewriteTuning.ChorusCasterRange + 60f, ArenaRewriteTuning.ChorusCasterSeconds,
                ArenaRewriteTuning.ChorusCasterCooldown, Faction.Player, 2f);

        /// <summary>Makes <paramref name="enemy"/> a caster (null-safe). Returns it.</summary>
        public static Entity MakeCaster(World world, Entity enemy, RewriteCasterComponent caster)
        {
            if (enemy == null) return null;
            world.AddComponent(enemy, caster);
            return enemy;
        }

        public static bool IsSuspended(World world) => ArenaEnemyAi.IsSuspended(world);

        /// <summary>
        /// A caster's channel landed on <paramref name="ally"/>: its group shatters in magenta and each unit stands up again
        /// as the enemy it was (same role, same spot, the health share it had; no XP when killed again, so writing back and
        /// forth is not a farm). A Sweeper lane cannot be rebuilt from one end: it only shatters.
        /// </summary>
        public static void TakeBack(World world, Entity caster, Entity ally)
        {
            if (ally == null || !world.GetEntities().Contains(ally)) return;
            int group = world.TryGetComponent<ConvertedComponent>(ally, out var converted) ? converted.Group : -1;
            var members = world.Query<ConvertedComponent>().Where(e => e == ally || (group >= 0 && world.GetComponent<ConvertedComponent>(e).Group == group &&
                world.GetComponent<ConvertedComponent>(e).ConverterId == converted.ConverterId)).ToList();
            foreach (var member in members)
            {
                if (!world.GetEntities().Contains(member) || !world.HasComponent<PositionComponent>(member)) continue;
                Vector2 center = ArenaWorld.GetCenter(world, member, world.GetComponent<PositionComponent>(member).Value);
                bool known = world.TryGetComponent<ArenaRewrittenComponent>(member, out var rewritten);
                float share = world.TryGetComponent<StatsComponent>(member, out var stats) && stats.MaxHealth > 0f ? stats.Health / stats.MaxHealth : 1f;
                Shatter(world, member, center);
                world.RemoveEntity(member);
                if (!known || rewritten.Role == ArenaEnemyRole.Sweeper) continue;
                var enemy = ArenaRunSystem.SpawnEnemyAt(world, rewritten.Role, center);
                if (enemy == null) continue;
                world.AddComponent(enemy, new ArenaNoExperienceDropComponent());
                var fresh = world.GetComponent<StatsComponent>(enemy);
                fresh.Health = System.Math.Max(.5f, fresh.MaxHealth * MathHelper.Clamp(share, .2f, 1f));
                world.AddComponent(enemy, fresh);
                Ring(world, center, Radius(world, enemy));
            }
            System.Console.WriteLine($"[rewrite] the Chorus wrote an ally back ({members.Count} unit(s))");
            VectorAudioService.PlayRewriteShatter();
            ArenaImpactFeedback.Shake(world, .1f);
            if (ArenaStorySystem.TryGetStory(world, out var storyEntity, out var story)) { story.TakenBack++; world.AddComponent(storyEntity, story); }
            StoryMedalTracker.NoteAllyLost(world); // KEEP medal
        }

        /// <summary>A caster's channel broke (you hit it): the magenta ring round the ally snaps apart.</summary>
        public static void OnBroken(World world, Entity caster, Entity target)
        {
            if (target != null && world.GetEntities().Contains(target) && world.HasComponent<PositionComponent>(target))
            {
                Vector2 center = ArenaWorld.GetCenter(world, target, world.GetComponent<PositionComponent>(target).Value);
                RingShatter(world, center, Radius(world, target) + ArenaRewriteTuning.ChannelRingRadiusPad, ArenaRewriteTuning.ChorusColor);
            }
            System.Console.WriteLine("[rewrite] enemy channel broken");
            if (ArenaStorySystem.TryGetStory(world, out var storyEntity, out var story)) { story.ChannelsBroken++; world.AddComponent(storyEntity, story); }
        }

        /// <summary>
        /// Your channel was refused (M11's real False Mind): your cyan ring snaps apart, a magenta cross marks the target,
        /// and the ship is shoved back a little. Read: that one is not a copy.
        /// </summary>
        public static void OnRejected(World world, Entity player, Entity target)
        {
            if (target != null && world.HasComponent<PositionComponent>(target))
            {
                Vector2 center = ArenaWorld.GetCenter(world, target, world.GetComponent<PositionComponent>(target).Value);
                float radius = Radius(world, target) + ArenaRewriteTuning.ChannelRingRadiusPad;
                RingShatter(world, center, radius, ArenaRewriteTuning.AllyColor);
                var cross = world.CreateEntity();
                world.AddComponent(cross, new ArenaRewriteBurstComponent
                {
                    Center = center, Radius = radius, Expired = false, Duration = .7f, Glyph = ArenaGlyphType.Circle,
                    Size = new Vector2(radius * 2f), Tint = ArenaRewriteTuning.ChorusColor, Cross = true
                });
                if (player != null && world.HasComponent<PositionComponent>(player))
                {
                    Vector2 away = ArenaWorld.GetCenter(world, player, world.GetComponent<PositionComponent>(player).Value) - center;
                    away = away.LengthSquared() > .01f ? Vector2.Normalize(away) : Vector2.UnitY;
                    world.AddComponent(player, new KnockbackComponent(away * ArenaPlayerKnockback.RewriteRejected, 9f));
                }
            }
            System.Console.WriteLine("[rewrite] REJECTED: that one is real");
            VectorAudioService.PlayRewriteShatter();
            ArenaImpactFeedback.Shake(world, .14f);
            if (ArenaStorySystem.TryGetStory(world, out var storyEntity, out var story)) { story.Rejections++; world.AddComponent(storyEntity, story); }
        }

        private static float Radius(World world, Entity entity) =>
            world.TryGetComponent<ArenaVisualComponent>(entity, out var visual) ? System.Math.Max(visual.BaseSize.X, visual.BaseSize.Y) * .5f : 14f;

        /// <summary>The unit's outline flies apart in the Chorus's magenta.</summary>
        internal static void Shatter(World world, Entity unit, Vector2 center)
        {
            world.TryGetComponent<ArenaVisualComponent>(unit, out var visual);
            var burst = world.CreateEntity();
            world.AddComponent(burst, new ArenaRewriteBurstComponent
            {
                Center = center, Radius = visual.BaseSize.X > 0f ? visual.BaseSize.X * .5f : 14f, Expired = true, Duration = ArenaRewriteTuning.ShatterSeconds,
                Glyph = visual.Glyph, Size = visual.DisplaySize == Vector2.Zero ? visual.BaseSize : visual.DisplaySize, Rotation = visual.Rotation,
                Tint = ArenaRewriteTuning.ChorusColor
            });
        }

        private static void Ring(World world, Vector2 center, float radius)
        {
            var burst = world.CreateEntity();
            world.AddComponent(burst, new ArenaRewriteBurstComponent
            {
                Center = center, Radius = radius, Expired = false, Duration = ArenaRewriteTuning.BurstSeconds, Glyph = ArenaGlyphType.Circle,
                Tint = ArenaRewriteTuning.ChorusColor
            });
        }

        /// <summary>A channel ring snapping: its segments fly out (the shatter of a circle).</summary>
        private static void RingShatter(World world, Vector2 center, float radius, Color color)
        {
            var burst = world.CreateEntity();
            world.AddComponent(burst, new ArenaRewriteBurstComponent
            {
                Center = center, Radius = radius, Expired = true, Duration = ArenaRewriteTuning.ShatterSeconds, Glyph = ArenaGlyphType.Octagon,
                Size = new Vector2(radius * 1.8f), Tint = color
            });
        }
    }
}
