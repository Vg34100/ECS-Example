using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Conversion.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Input.Rumble;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// Round-1 juice on game time: moves and retires kill sparks, watches the player and bosses for rumble events that
    /// have no single call site (dash, ability, slow-weapon shots, REWRITE channel, boss health breaking a phase gate),
    /// and measures clutter around the ship each frame (the spark governor reads it).
    /// </summary>
    public class ArenaJuiceSystem
    {
        private bool _wasDashing;
        private float _lastAbilityCooldown, _lastFireCooldown;
        private readonly Dictionary<int, int> _bossGates = new Dictionary<int, int>();
        private float _channelClock;
        private float _logTimer;

        public void Update(World world, float deltaTime)
        {
            if (!ArenaJuice.TryGet(world, out var holder, out var state)) return;
            UpdateSparks(world, deltaTime);
            if (!state.Classic && deltaTime > 0f) WatchEvents(world, deltaTime);

            if (ArenaWorld.TryGetPlayer(world, out _, out var ship))
            {
                state.NearClutter = ArenaClutterMeter.Measure(world, ship, ArenaJuiceTuning.ClutterRadius);
                state.PeakNearClutter = MathF.Max(state.PeakNearClutter, state.NearClutter);
            }
            world.AddComponent(holder, state);
            if (state.ClutterLog) LogClutter(world, state, deltaTime);
        }

        private static void UpdateSparks(World world, float deltaTime)
        {
            if (deltaTime <= 0f) return;
            var removals = new List<Entity>();
            int live = 0;
            float drag = MathF.Exp(-deltaTime * ArenaJuiceTuning.SparkDrag);
            foreach (var entity in world.Query<ArenaSparkComponent, PositionComponent>())
            {
                var spark = world.GetComponent<ArenaSparkComponent>(entity);
                spark.Life -= deltaTime;
                if (spark.Life <= 0f) { removals.Add(entity); continue; }
                var position = world.GetComponent<PositionComponent>(entity);
                position.Value += spark.Velocity * deltaTime;
                spark.Velocity *= drag;
                world.AddComponent(entity, spark);
                world.AddComponent(entity, position);
                live++;
            }
            if (live - removals.Count > ArenaJuiceTuning.MaxLiveSparks)
            {
                // Retire the oldest first.
                var removing = new HashSet<int>(removals.Select(e => e.Id));
                int excess = live - ArenaJuiceTuning.MaxLiveSparks;
                foreach (var entity in world.Query<ArenaSparkComponent>().Where(e => !removing.Contains(e.Id))
                             .OrderBy(e => world.GetComponent<ArenaSparkComponent>(e).Serial).Take(excess).ToList())
                    removals.Add(entity);
            }
            foreach (var entity in removals) world.RemoveEntity(entity);
        }

        private void WatchEvents(World world, float deltaTime)
        {
            if (ArenaRunSystem.IsGameOver(world) || ArenaPauseSystem.IsPaused(world)) return;
            foreach (var player in world.Query<PlayerComponent>().ToList())
            {
                if (world.TryGetComponent<ArenaDashComponent>(player, out var dash))
                {
                    if (dash.IsDashing && !_wasDashing) Rumble.Request(world, ArenaJuiceTuning.Dash);
                    _wasDashing = dash.IsDashing;
                }
                if (world.TryGetComponent<ArenaWeaponComponent>(player, out var weapon))
                {
                    // A cooldown that jumped up this frame = it just fired.
                    if (weapon.AbilityCooldown > _lastAbilityCooldown + .5f) Rumble.Request(world, ArenaJuiceTuning.Ability);
                    if (weapon.FireCooldown > _lastFireCooldown + .05f && weapon.FireInterval >= ArenaJuiceTuning.SlowShotInterval)
                        Rumble.Request(world, ArenaJuiceTuning.SlowShot);
                    _lastAbilityCooldown = weapon.AbilityCooldown;
                    _lastFireCooldown = weapon.FireCooldown;
                }
                if (world.TryGetComponent<ChannelComponent>(player, out var channel) && channel.IsChanneling)
                {
                    _channelClock += deltaTime;
                    Rumble.Request(world, ArenaJuiceTuning.Channel(channel.Fraction, _channelClock));
                }
                else _channelClock = 0f;
                break;
            }
            WatchBossGates(world);
        }

        /// <summary>A boss whose health fell past one of its recipe's phase gates (ExitBelowHealth) broke a phase.</summary>
        private void WatchBossGates(World world)
        {
            var seen = new HashSet<int>();
            foreach (var boss in world.Query<ArenaBossComponent, BossPatternRunnerComponent, StatsComponent>().ToList())
            {
                var stats = world.GetComponent<StatsComponent>(boss);
                if (stats.IsDead || stats.MaxHealth <= 0f) continue;
                var runner = world.GetComponent<BossPatternRunnerComponent>(boss);
                int crossed = GatesCrossed(runner.Recipe, stats.Health / stats.MaxHealth);
                seen.Add(boss.Id);
                if (_bossGates.TryGetValue(boss.Id, out int before) && crossed > before) ArenaJuice.BossPhaseBroke(world, boss);
                _bossGates[boss.Id] = crossed;
            }
            foreach (int gone in _bossGates.Keys.Where(id => !seen.Contains(id)).ToList()) _bossGates.Remove(gone);
        }

        /// <summary>How many of the recipe's distinct health gates lie above <paramref name="fraction"/>.</summary>
        internal static int GatesCrossed(BossPatternRecipe recipe, float fraction)
        {
            if (recipe == null) return 0;
            return recipe.Phases.Select(p => p.ExitBelowHealth).Where(g => g > 0f && g < 1f).Distinct().Count(g => fraction < g);
        }

        private float _screenSum, _screenPeak, _nearSum;
        private int _samples;

        private void LogClutter(World world, ArenaJuiceStateComponent state, float deltaTime)
        {
            float frameScreen = ArenaClutterMeter.MeasureScreen(world);
            _screenSum += frameScreen; _nearSum += state.NearClutter; _samples++;
            _screenPeak = MathF.Max(_screenPeak, frameScreen);
            _logTimer += deltaTime;
            if (_logTimer < 1f) return;
            _logTimer = 0f;
            Console.WriteLine($"[juice-clutter] frames={_samples} screen-avg={_screenSum / Math.Max(1, _samples) * 100f:0.00}% screen-peak={_screenPeak * 100f:0.0}% near-avg={_nearSum / Math.Max(1, _samples) * 100f:0.00}% near-peak={state.PeakNearClutter * 100f:0.0}%");
            int sparks = world.Query<ArenaSparkComponent>().Count();
            int others = world.Query<ArenaShardComponent>().Count() + world.Query<ArenaDeathFragmentComponent>().Count() + world.Query<ArenaDeathRingComponent>().Count();
            int enemies = world.Query<ArenaEnemyComponent>().Count();
            float screen = ArenaClutterMeter.MeasureScreen(world);
            Console.WriteLine($"[juice] enemies={enemies} sparks={sparks} effects={others} screen={screen * 100f:0.0}% near={state.NearClutter * 100f:0.0}% peak-near={state.PeakNearClutter * 100f:0.0}% classic={state.Classic}");
        }
    }

    /// <summary>
    /// Round-1 juice on real time (keeps going through hit stops and slow motion): the clock, impact frame safety, the boss
    /// wreck sequence and the death beat.
    /// </summary>
    public class ArenaJuiceRealtimeSystem : IRealtimeSystem
    {
        /// <summary>Real-time updates since the process started (stdout timestamps: under autoplay, frames / 60 = video seconds).</summary>
        public static int Frames;

        public void Update(World world, float deltaTime)
        {
            Frames++;
            if (!ArenaJuice.TryGet(world, out var holder, out var state)) return;
            state.Clock += deltaTime;
            if (state.DeathBeatLeft > 0f)
            {
                state.DeathBeatLeft = MathF.Max(0f, state.DeathBeatLeft - deltaTime);
                if (state.DeathBeatLeft <= 0f) Console.WriteLine("[juice] death beat over: game over card");
            }
            world.AddComponent(holder, state);

            var removals = new List<Entity>();
            foreach (var entity in world.Query<ArenaImpactFrameComponent>())
            {
                var frame = world.GetComponent<ArenaImpactFrameComponent>(entity);
                frame.SafetySeconds -= deltaTime;
                if (frame.FramesLeft <= 0 || frame.SafetySeconds <= 0f) removals.Add(entity); else world.AddComponent(entity, frame);
            }
            foreach (var entity in removals) world.RemoveEntity(entity);

            if (!ArenaPauseSystem.IsPaused(world)) UpdateWrecks(world, deltaTime);
        }

        private static void UpdateWrecks(World world, float deltaTime)
        {
            foreach (var entity in world.Query<ArenaBossWreckComponent>().ToList())
            {
                var wreck = world.GetComponent<ArenaBossWreckComponent>(entity);
                wreck.Elapsed += deltaTime;
                wreck.FlashLeft = MathF.Max(0f, wreck.FlashLeft - deltaTime);
                var random = new Random(wreck.Seed * 31 + wreck.Pops);
                while (wreck.Elapsed >= wreck.NextPop && wreck.NextPop < wreck.Duration)
                {
                    // A flash somewhere on the outline, a few sparks and pieces shed outward.
                    float angle = (float)random.NextDouble() * MathF.Tau;
                    Vector2 direction = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
                    Vector2 at = wreck.Center + direction * wreck.Size * .45f;
                    ArenaJuice.SpawnSparks(world, at, Color.Lerp(wreck.Color, Color.White, .4f), 6, 1.1f, wreck.Seed + wreck.Pops);
                    for (int i = 0; i < ArenaJuiceTuning.BossWreckPiecesPerPop; i++)
                    {
                        float spread = angle + ((float)random.NextDouble() - .5f) * 1.2f;
                        Vector2 velocity = new Vector2(MathF.Cos(spread), MathF.Sin(spread)) * (90f + (float)random.NextDouble() * 90f);
                        var piece = world.CreateEntity();
                        float size = 8f + (float)random.NextDouble() * 8f;
                        world.AddComponent(piece, new PositionComponent(at.X - size * .5f, at.Y - size * .5f));
                        world.AddComponent(piece, new ArenaDeathFragmentComponent(velocity, wreck.Color, .5f));
                        world.AddComponent(piece, new ArenaVisualComponent(new Vector2(size), wreck.Color, Color.Transparent, 0f, ArenaGlyphType.Triangle) { Rotation = spread });
                    }
                    var ring = world.CreateEntity();
                    world.AddComponent(ring, new PositionComponent(at.X, at.Y));
                    world.AddComponent(ring, new ArenaDeathRingComponent(4f, 70f, Color.Lerp(wreck.Color, Color.White, .5f), .22f));
                    Rumble.Request(world, ArenaJuiceTuning.BossWreckPop);
                    wreck.FlashLeft = .06f;
                    wreck.Pops++;
                    // Pops come faster toward the end.
                    float t = wreck.Elapsed / wreck.Duration;
                    wreck.NextPop += ArenaJuiceTuning.BossWreckPopInterval * MathHelper.Lerp(1.3f, .55f, t);
                }
                if (wreck.Elapsed >= wreck.Duration)
                {
                    FinalBurst(world, wreck);
                    world.RemoveEntity(entity);
                    continue;
                }
                world.AddComponent(entity, wreck);
            }
        }

        private static void FinalBurst(World world, ArenaBossWreckComponent wreck)
        {
            ArenaJuice.SpawnSparks(world, wreck.Center, Color.Lerp(wreck.Color, Color.White, .3f), ArenaJuiceTuning.BossFinalSparks, 2.4f, wreck.Seed + 999);
            for (int i = 0; i < ArenaJuiceTuning.BossFinalFragments; i++)
            {
                float angle = i * MathF.Tau / ArenaJuiceTuning.BossFinalFragments + wreck.Seed * .13f;
                Vector2 velocity = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * 210f;
                float size = wreck.Size * .22f;
                var piece = world.CreateEntity();
                world.AddComponent(piece, new PositionComponent(wreck.Center.X - size * .5f, wreck.Center.Y - size * .5f));
                world.AddComponent(piece, new ArenaDeathFragmentComponent(velocity, wreck.Color, .7f));
                world.AddComponent(piece, new ArenaVisualComponent(new Vector2(size), wreck.Color, Color.Transparent, 0f, wreck.Glyph) { Rotation = angle });
            }
            foreach (float growth in new[] { 260f, 170f })
            {
                var ring = world.CreateEntity();
                world.AddComponent(ring, new PositionComponent(wreck.Center.X, wreck.Center.Y));
                world.AddComponent(ring, new ArenaDeathRingComponent(wreck.Size * .3f, growth, growth > 200f ? Color.White : wreck.Color, .55f));
            }
            ArenaJuice.ImpactFrameForced(world, wreck.Center, wreck.Size, wreck.Glyph, wreck.Rotation, wreck.Color, ArenaJuiceTuning.ImpactFramesBig);
            ArenaImpactFeedback.Shake(world, .7f);
            Rumble.Request(world, ArenaJuiceTuning.BossFinal);
            ECS_Base.Mechanics.Audio.VectorAudioService.PlayExplosion();
        }
    }
}
