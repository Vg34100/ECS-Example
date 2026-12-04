using System;
using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Bosses
{
    /// <summary>
    /// Vector adapter for the action IDs in <see cref="ArenaBossRecipes"/> (King, Insect and the Hard Mode
    /// extras): turns content-neutral boss action requests into telegraphs, minions and hazards.
    /// </summary>
    public static class ArenaBossPatternActions
    {
        /// <summary>Upper bound on live boss-summoned minions, so summons never flood the arena.</summary>
        public const int MinionCap = 10;
        private static readonly Rectangle Arena = new(0, 0, 960, 540);

        public static bool TryHandle(World world, BossActionRequestComponent request, Entity source, Vector2 sourceCenter)
        {
            Color color = source != null && world.TryGetComponent<ArenaBossComponent>(source, out var boss)
                ? ArenaBossArchetypes.Boss(boss.Kind).Color : new Color(255, 214, 120);
            float half = source != null && world.TryGetComponent<ColliderComponent>(source, out var collider)
                ? Math.Max(collider.Bounds.Width, collider.Bounds.Height) * .5f : 40f;
            switch (request.ActionId)
            {
                case ArenaBossRecipes.KingHopTell:
                    // Marks the exact landing footprint for the wind-up and the hop itself.
                    Telegraph(world, request.Position, new ArenaBossTelegraphComponent(ArenaBossTelegraphShape.Landing, request.Magnitude + .42f, half, color));
                    return true;
                case ArenaBossRecipes.KingLand:
                    Telegraph(world, request.Position, new ArenaBossTelegraphComponent(ArenaBossTelegraphShape.Shockwave, .32f, half * 1.35f, color));
                    CameraShakeSystem.TriggerShake(world, .22f);
                    VectorAudioService.PlayThunk(.55f);
                    return true;
                case ArenaBossRecipes.KingCharge:
                    Telegraph(world, sourceCenter, new ArenaBossTelegraphComponent(ArenaBossTelegraphShape.Fan, request.Magnitude, half, new Color(255, 120, 96), request.Direction, half + 130f, 6, 1.25f));
                    VectorAudioService.PlayWarning();
                    return true;
                case ArenaBossRecipes.KingShooters:
                    SpawnMinions(world, ArenaEnemyRole.Shooter, (int)request.Magnitude, sourceCenter, 0f, true);
                    return true;
                case ArenaBossRecipes.InsectLane:
                    // From where the body really is (Reposition may end short of the lane start).
                    Telegraph(world, sourceCenter, new ArenaBossTelegraphComponent(ArenaBossTelegraphShape.Lane, request.Magnitude + .15f, half, color, request.Direction, Arena.Width - half * 2f - 16f));
                    VectorAudioService.PlayWarning();
                    return true;
                case ArenaBossRecipes.InsectSeekers:
                    SpawnMinions(world, ArenaEnemyRole.Seeker, (int)request.Magnitude, sourceCenter, half + 26f, false);
                    return true;
                case ArenaBossRecipes.InsectSwoop:
                {
                    var warning = world.CreateEntity();
                    world.AddComponent(warning, new PositionComponent(sourceCenter.X, sourceCenter.Y));
                    world.AddComponent(warning, new ArenaDashTelegraphComponent(request.Direction, request.Magnitude));
                    return true;
                }
                case ArenaBossRecipes.MindConfuse:
                    SpawnConfusionZones(world, Math.Max(1, (int)request.Magnitude));
                    return true;
                case ArenaBossRecipes.WormBrood:
                    SpawnBrood(world, Math.Max(2, (int)request.Magnitude));
                    return true;
            }
            return false;
        }

        private static void Telegraph(World world, Vector2 position, ArenaBossTelegraphComponent telegraph)
        {
            var entity = world.CreateEntity();
            world.AddComponent(entity, new PositionComponent(position.X, position.Y));
            world.AddComponent(entity, telegraph);
        }

        internal static int LiveMinions(World world)
        {
            int count = 0;
            foreach (var e in world.Query<ArenaEnemyComponent, ArenaNoExperienceDropComponent, StatsComponent>())
                if (!world.GetComponent<StatsComponent>(e).IsDead) count++;
            return count;
        }

        /// <summary>Spawns boss minions (no XP drop). <paramref name="ringRadius"/> 0 places them at arena edges away from the player.</summary>
        internal static void SpawnMinions(World world, ArenaEnemyRole role, int count, Vector2 center, float ringRadius, bool atEdges)
        {
            count = Math.Min(count, MinionCap - LiveMinions(world));
            Vector2 player = ArenaWorld.TryGetPlayer(world, out _, out var p) ? p : new Vector2(Arena.Center.X, Arena.Center.Y);
            float start = (float)Random.Shared.NextDouble() * MathF.Tau;
            for (int i = 0; i < count; i++)
            {
                Vector2 spawn;
                if (atEdges)
                {
                    // Corner-ish points on the side away from the player.
                    float x = player.X < Arena.Center.X ? Arena.Right - 70 : Arena.Left + 70;
                    float y = Arena.Top + 70 + (Arena.Height - 140) * (count == 1 ? .5f : i / (float)(count - 1));
                    spawn = new Vector2(x, y);
                }
                else
                {
                    float angle = start + i * MathF.Tau / Math.Max(1, count);
                    spawn = center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * ringRadius;
                    spawn.X = MathHelper.Clamp(spawn.X, Arena.Left + 24, Arena.Right - 24);
                    spawn.Y = MathHelper.Clamp(spawn.Y, Arena.Top + 24, Arena.Bottom - 24);
                }
                var minion = ArenaRunSystem.SpawnEnemyAt(world, role, spawn);
                world.AddComponent(minion, new ArenaNoExperienceDropComponent());
                ArenaBossFactory.SpawnTelegraph(world, spawn, 18f, .4f);
            }
        }

        private static void SpawnConfusionZones(World world, int count)
        {
            if (!ArenaWorld.TryGetPlayer(world, out _, out var player)) return;
            // One zone right on the player (they get an arm delay to step out), the rest nearby.
            for (int i = 0; i < count; i++)
            {
                Vector2 center = player;
                if (i > 0)
                {
                    float angle = (float)Random.Shared.NextDouble() * MathF.Tau;
                    center += new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (110f + (float)Random.Shared.NextDouble() * 70f);
                }
                center.X = MathHelper.Clamp(center.X, Arena.Left + 40, Arena.Right - 40);
                center.Y = MathHelper.Clamp(center.Y, Arena.Top + 40, Arena.Bottom - 40);
                var zone = world.CreateEntity();
                world.AddComponent(zone, new PositionComponent(center.X, center.Y));
                world.AddComponent(zone, new ConfusionZoneComponent(64f, .95f, 3.6f, 1.1f));
            }
            VectorAudioService.PlayWarning();
        }

        /// <summary>Hard Mode Divider: a five-piece worm whose head occasionally shoots. Not part of the boss health pool.</summary>
        private static void SpawnBrood(World world, int followers)
        {
            int live = 0;
            foreach (var e in world.Query<ArenaWormBroodComponent, StatsComponent>()) if (!world.GetComponent<StatsComponent>(e).IsDead) live++;
            if (live > 12) return;
            Vector2 player = ArenaWorld.TryGetPlayer(world, out _, out var p) ? p : new Vector2(Arena.Center.X, Arena.Center.Y);
            Vector2 start = new Vector2(player.X < Arena.Center.X ? Arena.Right - 60 : Arena.Left + 60, player.Y < Arena.Center.Y ? Arena.Bottom - 60 : Arena.Top + 60);
            int leaderId = -1;
            var color = new Color(150, 232, 150);
            for (int i = 0; i <= followers; i++)
            {
                var segment = world.CreateEntity();
                Vector2 size = new Vector2(26, 26);
                Vector2 at = start + new Vector2(i * 6f, 0f);
                world.AddComponent(segment, new PositionComponent(at.X - size.X * .5f, at.Y - size.Y * .5f));
                world.AddComponent(segment, new VelocityComponent());
                world.AddComponent(segment, new ColliderComponent(new Rectangle(0, 0, 26, 26), ColliderComponent.ColliderType.Dynamic));
                world.AddComponent(segment, new StatsComponent(6f, 1f, 0f, 1f));
                world.AddComponent(segment, new EnemyComponent());
                world.AddComponent(segment, new FactionComponent(Faction.Enemy));
                world.AddComponent(segment, new SeekTargetComponent(Faction.Player));
                world.AddComponent(segment, new DeathDespawnComponent(1f));
                world.AddComponent(segment, new DamageFlashOnHitComponent(Color.White, .12f));
                world.AddComponent(segment, new ArenaEnemyComponent(ArenaEnemyRole.Seeker, 150f));
                world.AddComponent(segment, new ArenaNoExperienceDropComponent());
                world.AddComponent(segment, new ArenaWormBroodComponent());
                world.AddComponent(segment, new ArenaWormSegmentComponent(150f));
                if (i == 0)
                {
                    ArenaEnemyRecipes.AddWormHead(world, segment, 150f, 1.4f);
                    world.AddComponent(segment, new TimedTargetedFireComponent(2.8f, 380f, 1f, 150f, Faction.Player));
                    world.AddComponent(segment, new AttackWindupComponent(.45f));
                }
                else world.AddComponent(segment, new FollowEntityComponent(leaderId, 215f, 24f));
                world.AddComponent(segment, new ArenaVisualComponent(size, color, Color.Black, 2f, ArenaGlyphType.Hexagon));
                world.AddComponent(segment, new ArenaVisualMotionComponent(ArenaVisualMotionMode.Wave, bankAngle: .17f, pulseFrequency: 2.4f, phase: i * .48f));
                leaderId = segment.Id;
            }
            ArenaBossFactory.SpawnTelegraph(world, start, 36f, .5f);
        }
    }
}
