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
using ECS_Base.Mechanics.VectorArena.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Bosses
{
    /// <summary>VECTOR-only construction recipes for boss-owned actors and telegraphs.</summary>
    public static class ArenaBossFactory
    {
        /// <summary>The Divider's body (its health bar is the sum of the segments) and the False Mind's shield ring.</summary>
        public const int DividerSegments = 30, BrainCreepers = 20;
        public const float DividerSegmentHealth = 28f;

        /// <summary>Builds the Divider from equal, independently damageable linked segments (members of the controller's health pool).</summary>
        public static void SpawnWormSegments(World world, Entity controller, Vector2 center)
        {
            int leaderId = controller.Id;
            for (int i = 0; i < DividerSegments; i++)
            {
                var segment = world.CreateEntity();
                Vector2 size = new Vector2(52, 52);
                float angle = i * MathF.Tau / DividerSegments;
                Vector2 start = center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * 155f;
                world.AddComponent(segment, new PositionComponent(start.X - size.X * .5f, start.Y - size.Y * .5f));
                world.AddComponent(segment, new VelocityComponent());
                world.AddComponent(segment, new ColliderComponent(new Rectangle(0, 0, 52, 52), ColliderComponent.ColliderType.Dynamic));
                world.AddComponent(segment, new StatsComponent(DividerSegmentHealth, 1f, 0f, 1f));
                world.AddComponent(segment, new EnemyComponent());
                world.AddComponent(segment, new FactionComponent(Faction.Enemy));
                world.AddComponent(segment, new DeathDespawnComponent(1f));
                world.AddComponent(segment, new ArenaEnemyComponent(ArenaEnemyRole.Tank, 138f));
                world.AddComponent(segment, new DamageFlashOnHitComponent(Color.White, .12f)); // vr3-bossfeel: segments had no hit flash
                if (i == 0) ArenaEnemyRecipes.AddWormHead(world, segment, 138f, .85f);
                else world.AddComponent(segment, new FollowEntityComponent(leaderId, 205f, 46f));
                world.AddComponent(segment, new ArenaWormSegmentComponent(138f));
                world.AddComponent(segment, new HealthPoolMemberComponent(controller.Id));
                world.AddComponent(segment, new ArenaVisualComponent(size, new Color(113, 205, 123), Color.Black, 2f, ArenaGlyphType.Hexagon));
                world.AddComponent(segment, new ArenaVisualMotionComponent(ArenaVisualMotionMode.Wave, bankAngle: .17f, pulseFrequency: 2.4f, phase: i * .48f));
                leaderId = segment.Id;
            }
        }

        /// <summary>Half the size of a False Mind body or ghost (92x92).</summary>
        public const float BrainHalf = 46f;
        /// <summary>Radius of the destination telegraph: a ring just around one 92x92 body.</summary>
        public const float BrainTelegraphRadius = 52f;
        /// <summary>Ghost lunge: wind-up, then a locked straight dash.</summary>
        public const float GhostLungeWindup = .35f, GhostLungeTime = .46f, GhostLungeSpeed = 345f;

        /// <summary>
        /// Where the bodies of a clone split appear (centers): a 2x2 block for up to four cells, else a ring, each kept
        /// inside <paramref name="bounds"/> when given. The telegraph and the split both use this, so every destination
        /// is marked before anything appears there.
        /// </summary>
        public static Vector2[] BrainCloneCells(Vector2 center, int cellCount, Rectangle? bounds = null)
        {
            Vector2[] offsets = cellCount <= 4
                ? new[]
                {
                    new Vector2(-58f, -58f), new Vector2(58f, -58f),
                    new Vector2(-58f, 58f), new Vector2(58f, 58f)
                }
                : RingCells(cellCount, 30f * cellCount);
            var cells = new Vector2[offsets.Length];
            if (bounds is Rectangle area)
            {
                // Shift the whole layout inside first (keeps the cells apart); per-cell clamping is only the fallback.
                float extentX = 0f, extentY = 0f;
                foreach (var offset in offsets) { extentX = Math.Max(extentX, Math.Abs(offset.X)); extentY = Math.Max(extentY, Math.Abs(offset.Y)); }
                float marginX = extentX + BrainHalf + 4f, marginY = extentY + BrainHalf + 4f;
                if (area.Width > marginX * 2f) center.X = MathHelper.Clamp(center.X, area.Left + marginX, area.Right - marginX);
                if (area.Height > marginY * 2f) center.Y = MathHelper.Clamp(center.Y, area.Top + marginY, area.Bottom - marginY);
            }
            for (int i = 0; i < offsets.Length; i++)
            {
                Vector2 cell = center + offsets[i];
                if (bounds is Rectangle box && box.Width > BrainHalf * 2f + 8f && box.Height > BrainHalf * 2f + 8f)
                {
                    cell.X = MathHelper.Clamp(cell.X, box.Left + BrainHalf + 4f, box.Right - BrainHalf - 4f);
                    cell.Y = MathHelper.Clamp(cell.Y, box.Top + BrainHalf + 4f, box.Bottom - BrainHalf - 4f);
                }
                cells[i] = cell;
            }
            return cells;
        }

        /// <summary>
        /// Marks every spot a False Mind body is about to appear on with the same boss landing telegraph, so the real
        /// one cannot be told from the fakes and each threat can be read before it exists.
        /// </summary>
        public static void TelegraphBrainCells(World world, Vector2[] cells, float lifetime, Color color)
        {
            foreach (var cell in cells)
            {
                var telegraph = world.CreateEntity();
                world.AddComponent(telegraph, new PositionComponent(cell.X, cell.Y));
                world.AddComponent(telegraph, new ArenaBossTelegraphComponent(ArenaBossTelegraphShape.Landing, lifetime, BrainTelegraphRadius, color));
            }
        }

        /// <summary>Places the real False Mind in a random cell and mirrors it with ghosts (three by default; more cells
        /// = a ring of them). Returns the ghosts. The body is 92x92, like the ghosts.</summary>
        public static System.Collections.Generic.List<Entity> SpawnBrainGhosts(World world, Entity brain, Vector2 center, int cellCount = 4, Rectangle? bounds = null)
        {
            var spawned = new System.Collections.Generic.List<Entity>();
            Vector2[] cells = BrainCloneCells(center, cellCount, bounds);
            int realIndex = WorldRandom.Get(world).Next(cells.Length);
            if (world.TryGetComponent<PositionComponent>(brain, out var brainPosition))
            {
                brainPosition.Value = cells[realIndex] - new Vector2(BrainHalf, BrainHalf);
                world.AddComponent(brain, brainPosition);
            }
            for (int i = 0; i < cells.Length; i++)
            {
                if (i == realIndex) continue;
                var ghost = world.CreateEntity();
                Vector2 offset = cells[i] - cells[realIndex];
                Vector2 ghostPosition = cells[i] - new Vector2(BrainHalf, BrainHalf);
                world.AddComponent(ghost, new PositionComponent(ghostPosition.X, ghostPosition.Y));
                world.AddComponent(ghost, new ColliderComponent(new Rectangle(0, 0, 92, 92), ColliderComponent.ColliderType.Dynamic));
                world.AddComponent(ghost, new ArenaBrainGhostComponent(brain.Id, offset, 2.5f));
                world.AddComponent(ghost, new AttackWindupComponent(GhostLungeWindup));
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
            for (int i = 0; i < BrainCreepers; i++)
            {
                var creeper = world.CreateEntity();
                float angle = i * MathF.Tau / BrainCreepers;
                world.AddComponent(creeper, new PositionComponent(center.X + MathF.Cos(angle) * 118f - 9f, center.Y + MathF.Sin(angle) * 84f - 9f));
                // No VelocityComponent on purpose: creepers are kinematic (see ArenaBrainCreeperComponent).
                world.AddComponent(creeper, new AttackWindupComponent(ArenaBrainSystem.CreeperWindup));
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
