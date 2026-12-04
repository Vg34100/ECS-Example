using System;
using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Navigation.Systems;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Bosses
{
    /// <summary>
    /// Vector adapter for the action IDs in <see cref="ArenaBossRecipes"/> (Watcher, False Mind, King, Insect and
    /// the Hard Mode extras): turns content-neutral boss action requests into telegraphs, velocities, minions and hazards.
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
            Rectangle area = AreaOf(world, source);
            switch (request.ActionId)
            {
                case ArenaBossRecipes.EyeTell:
                {
                    Vector2 dashDir = WatcherDashDirection(world, source, sourceCenter);
                    ArenaBossFactory.SpawnTelegraph(world, sourceCenter, 48f);
                    var warning = world.CreateEntity();
                    world.AddComponent(warning, new PositionComponent(sourceCenter.X, sourceCenter.Y));
                    world.AddComponent(warning, new ArenaDashTelegraphComponent(dashDir));
                    SetVelocity(world, source, Vector2.Zero);
                    return true;
                }
                case ArenaBossRecipes.EyeDash:
                    SetVelocity(world, source, WatcherDashDirection(world, source, sourceCenter) * 340f);
                    ArenaBossFactory.SpawnEyeMinions(world, sourceCenter);
                    return true;
                case ArenaBossRecipes.EyeRecover:
                    SetVelocity(world, source, WatcherDashDirection(world, source, sourceCenter) * 35f);
                    return true;
                case ArenaBossRecipes.MindTeleportTell:
                    BeginBrainTeleportTell(world, source, 210f, 275f, request.Magnitude, area, color, clones: false);
                    return true;
                case ArenaBossRecipes.MindCloneTell:
                    BeginBrainTeleportTell(world, source, 185f, 245f, request.Magnitude, area, color, clones: true);
                    return true;
                case ArenaBossRecipes.MindTeleport:
                    if (source != null && world.TryGetComponent<ArenaBrainStateComponent>(source, out var teleporting) && world.TryGetComponent<PositionComponent>(source, out var position))
                    {
                        position.Value = teleporting.PendingDestination - new Vector2(46f, 46f);
                        world.AddComponent(source, position);
                    }
                    return true;
                case ArenaBossRecipes.MindClones:
                    if (source != null && world.TryGetComponent<ArenaBrainStateComponent>(source, out var cloning))
                    {
                        ArenaBossFactory.SpawnBrainGhosts(world, source, cloning.PendingDestination, cloning.GhostCells, area);
                        cloning.PendingDestination = Vector2.Zero;
                        world.AddComponent(source, cloning);
                    }
                    return true;
                case ArenaBossRecipes.MindDrift:
                    return true; // marks the drift step; ArenaBrainSystem moves the body while it runs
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
                    SpawnMinions(world, ArenaEnemyRole.Shooter, (int)request.Magnitude, sourceCenter, 0f, true, area);
                    return true;
                case ArenaBossRecipes.InsectLane:
                    // From where the body really is (Reposition may end short of the lane start).
                    Telegraph(world, sourceCenter, new ArenaBossTelegraphComponent(ArenaBossTelegraphShape.Lane, request.Magnitude + .15f, half, color, request.Direction, area.Width - half * 2f - 16f));
                    VectorAudioService.PlayWarning();
                    return true;
                case ArenaBossRecipes.InsectSeekers:
                    SpawnMinions(world, ArenaEnemyRole.Seeker, (int)request.Magnitude, sourceCenter, half + 26f, false, area);
                    return true;
                case ArenaBossRecipes.EchoRay:
                {
                    // The beam line telegraphs along the locked aim for the whole wind-up, then fires; pinned to ECHO.
                    var beam = world.CreateEntity();
                    world.AddComponent(beam, new PositionComponent(sourceCenter.X, sourceCenter.Y));
                    world.AddComponent(beam, new TelegraphedLineHazardComponent(request.Direction, 1150f, 11f, 1f, Faction.Player,
                        chargeTime: Math.Max(.3f, request.Magnitude), activeTime: .25f));
                    if (source != null) world.AddComponent(beam, new ArenaAttachedSourceComponent(source.Id));
                    VectorAudioService.PlayWarning();
                    return true;
                }
                case ArenaBossRecipes.EchoDashTell:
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
                case ArenaBossRecipes.ChorusRing:
                    ArenaChorusSystem.SpawnRing(world, source, Math.Max(1, (int)request.Magnitude), splits: false);
                    VectorAudioService.PlayWarning();
                    return true;
                case ArenaBossRecipes.ChorusSplit:
                    ArenaChorusSystem.SpawnRing(world, source, Math.Max(1, (int)request.Magnitude), splits: true);
                    VectorAudioService.PlayWarning();
                    return true;
                case ArenaBossRecipes.ChorusDash:
                    ArenaChorusSystem.SendDashChain(world, source, Math.Max(1, (int)request.Magnitude));
                    return true;
                case ArenaBossRecipes.ChorusRelease:
                    ArenaChorusSystem.ReleaseChaser(world, source);
                    return true;
                case ArenaBossRecipes.ChorusChoir:
                    ArenaChorusSystem.EnterChoir(world, source);
                    CameraShakeSystem.TriggerShake(world, .3f);
                    VectorAudioService.PlayExplosion(1.4f);
                    return true;
                case ArenaBossRecipes.ChorusBlinkTell:
                    BeginChorusBlinkTell(world, source, request.Magnitude, area);
                    return true;
                case ArenaBossRecipes.ChorusBlink:
                    ArenaChorusSystem.Blink(world, source);
                    return true;
                case ArenaBossRecipes.ChorusWaveTell:
                    Telegraph(world, sourceCenter, new ArenaBossTelegraphComponent(ArenaBossTelegraphShape.Landing, request.Magnitude, half + 22f, ArenaBossFactory.ChorusMagenta));
                    VectorAudioService.PlayWarning();
                    return true;
                case ArenaBossRecipes.ChorusShockwave:
                    ArenaChorusSystem.EmitShockwaves(world, source, sourceCenter, request.Magnitude > 0f ? (int)request.Magnitude : 0);
                    CameraShakeSystem.TriggerShake(world, .2f);
                    VectorAudioService.PlayThunk(.6f);
                    return true;
            }
            return false;
        }

        /// <summary>Where a boss may act: its pattern runner's bounds (Story sectors), else the Arcade arena.</summary>
        internal static Rectangle AreaOf(World world, Entity source) =>
            source != null && world.TryGetComponent<BossPatternRunnerComponent>(source, out var runner) && runner.Bounds.Width > 0 && runner.Bounds.Height > 0
                ? runner.Bounds : Arena;

        /// <summary>Picks the Chorus blink spot near the player and telegraphs it (like the False Mind teleport).</summary>
        private static void BeginChorusBlinkTell(World world, Entity core, float telegraphSeconds, Rectangle area)
        {
            if (core == null || !world.TryGetComponent<ArenaChorusStateComponent>(core, out var state)) return;
            state.PendingDestination = PickSpotNear(world, 200f, 270f, area);
            world.AddComponent(core, state);
            // Same telegraph on every cell the core and its ghost cores will appear on (see ArenaChorusSystem.Blink).
            ArenaBossFactory.TelegraphBrainCells(world, ArenaBossFactory.BrainCloneCells(state.PendingDestination, state.Hard ? 6 : 4, area),
                telegraphSeconds, ArenaBossFactory.ChorusMagenta);
        }

        private static Vector2 PickSpotNear(World world, float minimumDistance, float maximumDistance, Rectangle area)
        {
            Vector2 playerPosition = ArenaWorld.TryGetPlayer(world, out _, out var player) ? player : area.Center.ToVector2();
            Vector2 destination = playerPosition;
            for (int attempt = 0; attempt < 12; attempt++)
            {
                float angle = (float)Random.Shared.NextDouble() * MathF.Tau;
                float distance = minimumDistance + (float)Random.Shared.NextDouble() * (maximumDistance - minimumDistance);
                destination = playerPosition + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * distance;
                destination.X = MathHelper.Clamp(destination.X, area.Left + 60f, area.Right - 60f);
                destination.Y = MathHelper.Clamp(destination.Y, area.Top + 60f, area.Bottom - 60f);
                if (Vector2.Distance(destination, playerPosition) >= minimumDistance * .75f) break;
            }
            return destination;
        }

        /// <summary>
        /// Where a Watcher dash goes: from its top-left toward its target's top-left (as the old phase clock aimed),
        /// then routed around walls by the navigation field from the body's center.
        /// </summary>
        private static Vector2 WatcherDashDirection(World world, Entity source, Vector2 center)
        {
            Vector2 direction = Vector2.UnitX;
            if (source != null && world.TryGetComponent<SeekTargetComponent>(source, out var seek) && world.TryGetComponent<PositionComponent>(source, out var self))
            {
                var target = EntityLookup.Find(world, seek.TargetId);
                if (target != null && world.TryGetComponent<PositionComponent>(target, out var targetPosition))
                {
                    direction = targetPosition.Value - self.Value;
                    if (direction.LengthSquared() > .001f) direction.Normalize(); else direction = Vector2.UnitX;
                }
            }
            Vector2 targetPos = ArenaWorld.TryGetPlayer(world, out _, out var player) ? player : center + direction * 100f;
            if (NavigationFieldSystem.TryGetField(world, out var field))
            {
                Vector2 routed = field.SteerToward(center, targetPos, direction, 52f);
                if (routed != Vector2.Zero) direction = routed;
            }
            return direction;
        }

        /// <summary>
        /// Picks a False Mind teleport spot near the player (12 tries to keep its distance) and telegraphs every spot a
        /// body will appear on: the one destination for a teleport, every cell for a clone split (the real body and
        /// each ghost get the same marker, so none can be told apart). The body itself glows through the wind-up
        /// (the tell steps are Windup steps and the body has an AttackWindupComponent).
        /// </summary>
        private static void BeginBrainTeleportTell(World world, Entity brain, float minimumDistance, float maximumDistance, float telegraphSeconds, Rectangle area, Color color, bool clones)
        {
            if (brain == null || !world.TryGetComponent<ArenaBrainStateComponent>(brain, out var state)) return;
            Vector2 destination = PickSpotNear(world, minimumDistance, maximumDistance, area);
            state.PendingDestination = destination;
            world.AddComponent(brain, state);
            Vector2[] cells = clones ? ArenaBossFactory.BrainCloneCells(destination, state.GhostCells, area) : new[] { destination };
            ArenaBossFactory.TelegraphBrainCells(world, cells, telegraphSeconds, color);
            VectorAudioService.PlayWarning();
        }

        private static void SetVelocity(World world, Entity entity, Vector2 value)
        {
            if (entity == null || !world.TryGetComponent<VelocityComponent>(entity, out var velocity)) return;
            velocity.Value = value;
            world.AddComponent(entity, velocity);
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
        internal static void SpawnMinions(World world, ArenaEnemyRole role, int count, Vector2 center, float ringRadius, bool atEdges, Rectangle? bounds = null)
        {
            Rectangle box = bounds ?? Arena;
            count = Math.Min(count, MinionCap - LiveMinions(world));
            Vector2 player = ArenaWorld.TryGetPlayer(world, out _, out var p) ? p : new Vector2(box.Center.X, box.Center.Y);
            float start = (float)Random.Shared.NextDouble() * MathF.Tau;
            for (int i = 0; i < count; i++)
            {
                Vector2 spawn;
                if (atEdges)
                {
                    // Corner-ish points on the side away from the player.
                    float x = player.X < box.Center.X ? box.Right - 70 : box.Left + 70;
                    float y = box.Top + 70 + (box.Height - 140) * (count == 1 ? .5f : i / (float)(count - 1));
                    spawn = new Vector2(x, y);
                }
                else
                {
                    float angle = start + i * MathF.Tau / Math.Max(1, count);
                    spawn = center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * ringRadius;
                    spawn.X = MathHelper.Clamp(spawn.X, box.Left + 24, box.Right - 24);
                    spawn.Y = MathHelper.Clamp(spawn.Y, box.Top + 24, box.Bottom - 24);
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
