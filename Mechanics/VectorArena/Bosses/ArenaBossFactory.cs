using System;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Bosses
{
    /// <summary>VECTOR-only construction recipes for boss-owned actors and telegraphs.</summary>
    public static class ArenaBossFactory
    {
        /// <summary>Builds the Divider from equal, independently damageable linked segments (members of the controller's health pool).</summary>
        public static void SpawnWormSegments(World world, Entity controller, Vector2 center)
        {
            int leaderId = controller.Id;
            for (int i = 0; i < 30; i++)
            {
                var segment = world.CreateEntity();
                Vector2 size = new Vector2(52, 52);
                float angle = i * MathF.Tau / 30f;
                Vector2 start = center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * 155f;
                world.AddComponent(segment, new PositionComponent(start.X - size.X * .5f, start.Y - size.Y * .5f));
                world.AddComponent(segment, new VelocityComponent());
                world.AddComponent(segment, new ColliderComponent(new Rectangle(0, 0, 52, 52), ColliderComponent.ColliderType.Dynamic));
                world.AddComponent(segment, new StatsComponent(28f, 1f, 0f, 1f));
                world.AddComponent(segment, new EnemyComponent());
                world.AddComponent(segment, new FactionComponent(Faction.Enemy));
                world.AddComponent(segment, new DeathDespawnComponent(1f));
                world.AddComponent(segment, new ArenaEnemyComponent(ArenaEnemyRole.Tank, 138f));
                if (i == 0) ArenaEnemyRecipes.AddWormHead(world, segment, 138f, .85f);
                else world.AddComponent(segment, new FollowEntityComponent(leaderId, 205f, 46f));
                world.AddComponent(segment, new ArenaWormSegmentComponent(138f));
                world.AddComponent(segment, new HealthPoolMemberComponent(controller.Id));
                world.AddComponent(segment, new ArenaVisualComponent(size, new Color(113, 205, 123), Color.Black, 2f, ArenaGlyphType.Hexagon));
                world.AddComponent(segment, new ArenaVisualMotionComponent(ArenaVisualMotionMode.Wave, bankAngle: .17f, pulseFrequency: 2.4f, phase: i * .48f));
                leaderId = segment.Id;
            }
        }

        /// <summary>Places the real False Mind in a random cell and mirrors it with ghosts (three by default; more cells
        /// = a ring of them). Returns the ghosts. The body is 92x92, like the ghosts.</summary>
        public static System.Collections.Generic.List<Entity> SpawnBrainGhosts(World world, Entity brain, Vector2 center, int cellCount = 4)
        {
            var spawned = new System.Collections.Generic.List<Entity>();
            Vector2[] cells = cellCount <= 4
                ? new[]
                {
                    new Vector2(-58f, -58f), new Vector2(58f, -58f),
                    new Vector2(-58f, 58f), new Vector2(58f, 58f)
                }
                : RingCells(cellCount, 30f * cellCount);
            int realIndex = Random.Shared.Next(cells.Length);
            if (world.TryGetComponent<PositionComponent>(brain, out var brainPosition))
            {
                brainPosition.Value = center + cells[realIndex] - new Vector2(46f, 46f);
                world.AddComponent(brain, brainPosition);
            }
            for (int i = 0; i < cells.Length; i++)
            {
                if (i == realIndex) continue;
                var ghost = world.CreateEntity();
                Vector2 offset = cells[i] - cells[realIndex];
                Vector2 ghostPosition = center + cells[i] - new Vector2(46f, 46f);
                world.AddComponent(ghost, new PositionComponent(ghostPosition.X, ghostPosition.Y));
                world.AddComponent(ghost, new ColliderComponent(new Rectangle(0, 0, 92, 92), ColliderComponent.ColliderType.Dynamic));
                world.AddComponent(ghost, new ArenaBrainGhostComponent(brain.Id, offset, 2.5f));
                world.AddComponent(ghost, new ArenaVisualComponent(new Vector2(92, 92), new Color(164, 92, 220), Color.Black, 3f, ArenaGlyphType.Octagon));
                spawned.Add(ghost);
            }
            return spawned;
        }

        private static Vector2[] RingCells(int count, float radius)
        {
            var cells = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                float angle = -MathF.PI / 2f + i * MathF.Tau / count;
                cells[i] = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius;
            }
            return cells;
        }

        public static readonly Color ChorusMagenta = new(236, 92, 214);

        /// <summary>A Chorus fragment: a magenta shard that holds up the core's shield while it lives.</summary>
        public static Entity SpawnChorusFragment(World world, Entity core, Vector2 center, int slot, int slots, float size, float health, bool splits, ArenaGlyphType glyph)
        {
            var fragment = world.CreateEntity();
            world.AddComponent(fragment, new PositionComponent(center.X - size * .5f, center.Y - size * .5f));
            world.AddComponent(fragment, new ColliderComponent(new Rectangle(0, 0, (int)size, (int)size), ColliderComponent.ColliderType.Dynamic));
            world.AddComponent(fragment, new StatsComponent(health, 1f, 0f, 1f));
            world.AddComponent(fragment, new EnemyComponent());
            world.AddComponent(fragment, new FactionComponent(Faction.Enemy));
            world.AddComponent(fragment, new DeathDespawnComponent(1f));
            world.AddComponent(fragment, new DamageFlashOnHitComponent(Color.White, .12f));
            world.AddComponent(fragment, new ArenaEnemyComponent(ArenaEnemyRole.Seeker, 0f));
            world.AddComponent(fragment, new ArenaNoExperienceDropComponent());
            world.AddComponent(fragment, new ShieldLinkComponent(core.Id));
            world.AddComponent(fragment, new ArenaChorusFragmentComponent(core.Id, slot, slots, splits));
            world.AddComponent(fragment, new ArenaVisualComponent(new Vector2(size), ChorusMagenta, Color.Black, 2.5f, glyph));
            world.AddComponent(fragment, new ArenaVisualMotionComponent(ArenaVisualMotionMode.ConstantSpin | ArenaVisualMotionMode.Pulse, 1.3f, pulseAmount: .08f, pulseFrequency: 3.1f));
            SpawnTelegraph(world, center, size * .6f, .3f);
            return fragment;
        }

        /// <summary>Creates the Brain's phase-one, orbiting minion ring.</summary>
        public static void SpawnBrainCreepers(World world, Entity brain, Vector2 center)
        {
            for (int i = 0; i < 20; i++)
            {
                var creeper = world.CreateEntity();
                float angle = i * MathF.Tau / 20f;
                world.AddComponent(creeper, new PositionComponent(center.X + MathF.Cos(angle) * 118f - 9f, center.Y + MathF.Sin(angle) * 118f - 9f));
                world.AddComponent(creeper, new VelocityComponent());
                world.AddComponent(creeper, new ColliderComponent(new Rectangle(0, 0, 18, 18), ColliderComponent.ColliderType.Dynamic));
                world.AddComponent(creeper, new StatsComponent(5f, 1f, 0f, 1f));
                world.AddComponent(creeper, new EnemyComponent());
                world.AddComponent(creeper, new FactionComponent(Faction.Enemy));
                world.AddComponent(creeper, new ArenaBrainCreeperComponent(brain.Id, angle));
                world.AddComponent(creeper, new ArenaVisualComponent(new Vector2(18, 18), new Color(203, 104, 221), Color.Black, 2f, ArenaGlyphType.Circle));
            }
        }

        public static void SpawnEyeMinions(World world, Vector2 center)
        {
            int currentMinions = 0;
            foreach (var e in world.Query<ArenaEnemyComponent, ArenaNoExperienceDropComponent, StatsComponent>())
            {
                if (!world.GetComponent<StatsComponent>(e).IsDead) currentMinions++;
            }
            if (currentMinions >= 3) return;

            int toSpawn = Math.Min(2, 3 - currentMinions);
            int[] offsets = toSpawn == 1 ? new[] { 0 } : new[] { -1, 1 };
            for (int k = 0; k < offsets.Length; k++)
            {
                int i = offsets[k];
                var minion = world.CreateEntity();
                Vector2 spawn = center + new Vector2(i * 24f, 18f);
                world.AddComponent(minion, new PositionComponent(spawn.X - 6f, spawn.Y - 6f));
                world.AddComponent(minion, new VelocityComponent());
                world.AddComponent(minion, new ColliderComponent(new Rectangle(0, 0, 12, 12), ColliderComponent.ColliderType.Dynamic));
                world.AddComponent(minion, new StatsComponent(2f, 1f, 0f, 1f));
                world.AddComponent(minion, new EnemyComponent());
                world.AddComponent(minion, new FactionComponent(Faction.Enemy));
                world.AddComponent(minion, new DeathDespawnComponent(1f));
                world.AddComponent(minion, new ArenaEnemyComponent(ArenaEnemyRole.Seeker, 118f));
                ArenaEnemyRecipes.AddChase(world, minion, 118f);
                world.AddComponent(minion, new ArenaNoExperienceDropComponent());
                world.AddComponent(minion, new ArenaVisualComponent(new Vector2(12, 12), new Color(238, 103, 119), Color.Black, 2f, ArenaGlyphType.Triangle));
                world.AddComponent(minion, new ArenaVisualMotionComponent(ArenaVisualMotionMode.ConstantSpin, 2.1f));
                SpawnTelegraph(world, spawn, 16f);
            }
        }

        public static void SpawnTelegraph(World world, Vector2 center, float radius, float lifetime = .28f)
        {
            var telegraph = world.CreateEntity();
            world.AddComponent(telegraph, new PositionComponent(center.X, center.Y));
            world.AddComponent(telegraph, new ArenaSpawnTelegraphComponent(lifetime, radius));
        }
    }
}
