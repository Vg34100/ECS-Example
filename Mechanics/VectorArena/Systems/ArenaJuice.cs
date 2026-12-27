using System;
using System.Linq;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Input.Rumble;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Story;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// Round-1 juice events (numbers in <see cref="ArenaJuiceTuning"/>): kill sparks sized to the enemy, slow motion on the
    /// final boss kill / the last enemy of a wave / the player's death, impact frames, the boss wreck and the death beat.
    /// Everything respects Settings (FLASHES reduces impact frames and bright flashes; shake and rumble have their own
    /// scales). Worlds without <see cref="ArenaJuiceStateComponent"/> (most unit tests) get none of the new effects, so
    /// older behavior is unchanged there; the footage key juice:classic turns them off in the game.
    /// </summary>
    public static class ArenaJuice
    {
        // ---------------- state ----------------

        /// <summary>Creates the world's juice state (and rumble state). Call while building the world.</summary>
        public static void Ensure(World world)
        {
            Rumble.Ensure(world);
            if (TryGet(world, out _, out _)) return;
            world.AddComponent(world.CreateEntity(), new ArenaJuiceStateComponent { LastWaveClearAt = -1f, LastImpactAt = -10f });
        }

        internal static bool TryGet(World world, out Entity holder, out ArenaJuiceStateComponent state)
        {
            foreach (var entity in world.Query<ArenaJuiceStateComponent>())
            {
                holder = entity;
                state = world.GetComponent<ArenaJuiceStateComponent>(entity);
                return true;
            }
            holder = null;
            state = default;
            return false;
        }

        /// <summary>The new effects run (a juice state exists and the footage switch juice:classic is off).</summary>
        public static bool IsOn(World world) => TryGet(world, out _, out var state) && !state.Classic;

        public static void SetClassic(World world, bool classic) => Edit(world, (ref ArenaJuiceStateComponent s) => s.Classic = classic);

        private delegate void StateEdit(ref ArenaJuiceStateComponent state);

        private static void Edit(World world, StateEdit edit)
        {
            if (!TryGet(world, out var holder, out var state)) return;
            edit(ref state);
            world.AddComponent(holder, state);
        }

        /// <summary>A [juice] stdout line with the world's real clock (footage cuts find the moment from it).</summary>
        private static void Log(World world, string text)
        {
            float clock = TryGet(world, out _, out var state) ? state.Clock : 0f;
            Console.WriteLine($"[juice] t={clock:0.00} video={ArenaJuiceRealtimeSystem.Frames / 60f:0.00} {text}");
        }

        private static bool Reduced(World world) => ArenaImpactFeedback.ReducedFlashing(world);

        // ---------------- spawn warnings ----------------

        /// <summary>Lead time of an Arcade spawn marker; <paramref name="scale"/> is VOLTAGE's telegraph scale.</summary>
        public static float SpawnWarning(World world, float scale) =>
            (IsClassicFootage(world) ? ArenaRunSystem.ClassicSpawnWarning : ArenaJuiceTuning.SpawnWarningSeconds) * scale;

        /// <summary>The marker for an arriving <paramref name="role"/>: sized to it, in its color.</summary>
        public static ArenaSpawnTelegraphComponent SpawnMarker(World world, ArenaEnemyRole role, float lifetime)
        {
            var definition = ArenaArchetypes.Enemy(role);
            float radius = MathF.Max(ArenaJuiceTuning.SpawnMinRadius, definition.Size.Length() * .55f);
            return new ArenaSpawnTelegraphComponent(lifetime, radius, MarkerColor(definition.Color));
        }

        /// <summary>Very dark enemies (Spikes, Sweeper ends) get a light marker so it reads on the dark floor.</summary>
        internal static Color MarkerColor(Color enemy)
        {
            float luma = (enemy.R * .299f + enemy.G * .587f + enemy.B * .114f) / 255f;
            return luma < .35f ? new Color(214, 220, 232) : enemy;
        }

        /// <summary>The converging marker at <paramref name="progress"/> (0 = just placed, 1 = the enemy arrives): ring
        /// radius as a multiple of the marker radius, and opacity. Brightest at arrival (the old marker faded out there).</summary>
        public static (float RingScale, float Alpha) SpawnMarkerLook(float progress)
        {
            float t = Math.Clamp(progress, 0f, 1f);
            float eased = 1f - (1f - t) * (1f - t);
            float ring = MathHelper.Lerp(ArenaJuiceTuning.SpawnRingStart, 1f, eased);
            float alpha = MathHelper.Lerp(.45f, 1f, t);
            return (ring, alpha);
        }

        private static bool IsClassicFootage(World world) => TryGet(world, out _, out var state) && state.Classic;

        // ---------------- kills ----------------

        /// <summary>
        /// A kill's new layer: sparks scaled to the enemy, a kill rumble, and an impact frame for big kills. Returns the burst
        /// scale (1 when the new effects are off) so the death system can scale the old shards/rings too.
        /// </summary>
        public static float OnKill(World world, Vector2 center, Color color, ArenaGlyphType glyph, float size, float maxHealth, float rotation, bool isBoss, int seed)
        {
            if (!IsOn(world)) return 1f;
            float scale = ArenaJuiceTuning.BurstScale(size, maxHealth);
            if (isBoss) scale = ArenaJuiceTuning.BurstMax;
            // Near the ship the extra size and most sparks are held back, so the hull and the shots around it stay clear.
            float far = NearShipDamp(world, center);
            int sparks = (int)MathF.Round(ArenaJuiceTuning.SparkCount(scale) * MathHelper.Lerp(ArenaJuiceTuning.NearShipSparkShare, 1f, far));
            SpawnSparks(world, center, color, sparks, scale, seed);
            Rumble.Request(world, ArenaJuiceTuning.Kill(scale));
            if (scale >= ArenaJuiceTuning.BigKillScale && !isBoss)
                ImpactFrame(world, center, size, glyph, rotation, color, ArenaJuiceTuning.ImpactFramesBig);
            return 1f + (scale - 1f) * far;
        }

        /// <summary>Thin sparks flying out of <paramref name="center"/>. Near the ship the clutter governor thins them.</summary>
        public static int SpawnSparks(World world, Vector2 center, Color color, int count, float scale, int seed)
        {
            if (count <= 0 || !TryGet(world, out var holder, out var state)) return 0;
            float keep = GovernorKeep(world, center, state.NearClutter);
            var random = new Random(seed * 7919 + state.SparkSerial);
            int spawned = 0;
            for (int i = 0; i < count; i++)
            {
                if (keep < 1f && random.NextDouble() > keep) continue;
                float angle = (i + (float)random.NextDouble() * .8f) * MathF.Tau / count;
                float speed = MathHelper.Lerp(ArenaJuiceTuning.SparkSpeedMin, ArenaJuiceTuning.SparkSpeedMax, (float)random.NextDouble()) * MathF.Sqrt(scale);
                float life = ArenaJuiceTuning.SparkLife + ((float)random.NextDouble() - .5f) * 2f * ArenaJuiceTuning.SparkLifeJitter;
                Color tint = Color.Lerp(color, Color.White, (float)random.NextDouble() * .45f);
                var spark = world.CreateEntity();
                world.AddComponent(spark, new PositionComponent(center.X, center.Y));
                world.AddComponent(spark, new ArenaSparkComponent(new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * speed, tint, life, ArenaJuiceTuning.SparkWidth, state.SparkSerial++));
                spawned++;
            }
            world.AddComponent(holder, state);
            return spawned;
        }

        /// <summary>0 right next to the ship, 1 from <see cref="ArenaJuiceTuning.GovernorRadius"/> away (or without a ship).</summary>
        internal static float NearShipDamp(World world, Vector2 at)
        {
            if (!ArenaWorld.TryGetPlayer(world, out _, out var ship)) return 1f;
            float distance = Vector2.Distance(at, ship);
            return Math.Clamp((distance - ArenaJuiceTuning.ClearBubble) / (ArenaJuiceTuning.GovernorRadius - ArenaJuiceTuning.ClearBubble), 0f, 1f);
        }

        /// <summary>Share of new sparks kept at <paramref name="at"/>: 1 away from the ship or when the area around it is clear;
        /// falls to 0 as the measured clutter near the ship climbs from GovernorStart x limit to the limit.</summary>
        internal static float GovernorKeep(World world, Vector2 at, float nearClutter)
        {
            if (!ArenaWorld.TryGetPlayer(world, out _, out var ship)) return 1f;
            if (Vector2.Distance(at, ship) > ArenaJuiceTuning.GovernorRadius) return 1f;
            float start = ArenaJuiceTuning.ClutterLimit * ArenaJuiceTuning.GovernorStart;
            if (nearClutter <= start) return 1f;
            return Math.Clamp(1f - (nearClutter - start) / (ArenaJuiceTuning.ClutterLimit - start), 0f, 1f);
        }

        /// <summary>Opacity multiplier of an effect at <paramref name="at"/>: fades inside the clear bubble around the ship.</summary>
        public static float BubbleFade(Vector2 at, Vector2 ship)
        {
            float distance = Vector2.Distance(at, ship);
            const float inner = 16f;
            return Math.Clamp((distance - inner) / (ArenaJuiceTuning.ClearBubble - inner), .15f, 1f);
        }

        // ---------------- impact frames ----------------

        /// <summary>
        /// A localized impact frame over <paramref name="center"/> for <paramref name="frames"/> rendered frames (rate limited).
        /// FLASHES REDUCED: no dark disc or white silhouette, only a thin ring (the presentation draws it that way).
        /// </summary>
        public static bool ImpactFrame(World world, Vector2 center, float size, ArenaGlyphType glyph, float rotation, Color color, int frames) =>
            AddImpactFrame(world, center, size, glyph, rotation, color, frames, force: false);

        /// <summary>An impact frame that ignores the rate limit (the boss wreck's final burst).</summary>
        public static bool ImpactFrameForced(World world, Vector2 center, float size, ArenaGlyphType glyph, float rotation, Color color, int frames) =>
            AddImpactFrame(world, center, size, glyph, rotation, color, frames, force: true);

        private static bool AddImpactFrame(World world, Vector2 center, float size, ArenaGlyphType glyph, float rotation, Color color, int frames, bool force)
        {
            if (!TryGet(world, out var holder, out var state) || state.Classic) return false;
            if (!force && state.Clock - state.LastImpactAt < ArenaJuiceTuning.ImpactMinGap) return false;
            state.LastImpactAt = state.Clock;
            world.AddComponent(holder, state);
            Log(world, $"impact frame ({frames} frames, r {size:0})");
            float radius = Math.Clamp(size * .5f * ArenaJuiceTuning.ImpactRadiusScale, ArenaJuiceTuning.ImpactRadiusMin, ArenaJuiceTuning.ImpactRadiusMax);
            world.AddComponent(world.CreateEntity(), new ArenaImpactFrameComponent
            {
                Center = center, Radius = radius, FramesLeft = frames, Glyph = glyph, Size = size, Rotation = rotation, Color = color, SafetySeconds = .25f
            });
            return true;
        }

        // ---------------- slow motion moments ----------------

        /// <summary>The final part of a boss encounter died: slow motion, the wreck sequence (outline, pops, final burst),
        /// an impact frame and the boss rumble.</summary>
        public static void BossDefeated(World world, Vector2 center, ArenaVisualComponent visual, int seed)
        {
            if (!IsOn(world)) return;
            HitStop.SlowMotion(world, ArenaJuiceTuning.BossKillSlowSeconds, ArenaJuiceTuning.BossKillSlowScale);
            Log(world, "boss defeated: slow motion + wreck");
            float size = MathF.Max(visual.BaseSize.X, visual.BaseSize.Y);
            ImpactFrame(world, center, size, visual.Glyph, visual.Rotation, visual.FillColor, ArenaJuiceTuning.ImpactFramesHuge);
            world.AddComponent(world.CreateEntity(), new ArenaBossWreckComponent
            {
                Center = center, Size = size, Color = visual.FillColor, Glyph = visual.Glyph, Rotation = visual.Rotation,
                Duration = ArenaJuiceTuning.BossWreckSeconds, NextPop = .05f, Seed = seed
            });
            Rumble.Request(world, ArenaJuiceTuning.BossWreckRoll);
        }

        /// <summary>The last enemy of an Arcade wave died at <paramref name="at"/>: brief slow motion (rate limited by run time).</summary>
        public static bool WaveCleared(World world, Vector2 at, float runTime)
        {
            if (!TryGet(world, out var holder, out var state) || state.Classic) return false;
            if (world.Query<ArenaBossWreckComponent>().Any()) return false; // the boss's own slow motion is running
            if (state.LastWaveClearAt >= 0f && runTime - state.LastWaveClearAt < ArenaJuiceTuning.WaveClearMinGap) return false;
            state.LastWaveClearAt = runTime;
            world.AddComponent(holder, state);
            HitStop.SlowMotion(world, ArenaJuiceTuning.WaveClearSlowSeconds, ArenaJuiceTuning.WaveClearSlowScale);
            Log(world, "last enemy of the wave: slow motion");
            return true;
        }

        /// <summary>
        /// The player's ship was destroyed: slow motion, a big burst, an impact frame, rumble, and the death beat (the Arcade
        /// game over card waits <see cref="ArenaJuiceTuning.DeathBeatSeconds"/> of real time while the ship breaks apart).
        /// </summary>
        public static void PlayerDied(World world, Vector2 center, Color color)
        {
            Rumble.Request(world, ArenaJuiceTuning.PlayerDeath);
            if (!TryGet(world, out var holder, out var state) || state.Classic || state.DeathBeatLeft > 0f) return;
            // Story respawns at a checkpoint instead of a game over card: the burst only, no beat (the ship comes straight back).
            bool beat = !ArenaStorySystem.IsInStoryRun(world);
            state.DeathBeatLeft = beat ? ArenaJuiceTuning.DeathBeatSeconds : 0f;
            state.DeathAt = center;
            world.AddComponent(holder, state);
            HitStop.SlowMotion(world, ArenaJuiceTuning.DeathSlowSeconds, ArenaJuiceTuning.DeathSlowScale);
            Log(world, beat ? "ship destroyed: death beat" : "ship destroyed (Story)");
            SpawnSparks(world, center, Color.Lerp(color, Color.White, .3f), ArenaJuiceTuning.DeathSparks, 1.8f, 977);
            var ring = world.CreateEntity();
            world.AddComponent(ring, new PositionComponent(center.X, center.Y));
            world.AddComponent(ring, new ArenaDeathRingComponent(10f, 150f, new Color(245, 58, 72), .6f));
            ImpactFrame(world, center, 28f, ArenaGlyphType.Triangle, 0f, color, ArenaJuiceTuning.ImpactFramesHuge);
        }

        /// <summary>The ship is breaking apart: the game over card is held back and the ship is not drawn.</summary>
        public static bool DeathBeatRunning(World world) => TryGet(world, out _, out var state) && state.DeathBeatLeft > 0f;

        /// <summary>The Arcade game over card (and its input) is live: the run is over and the death beat has finished.</summary>
        public static bool GameOverScreen(World world) => ArenaRunSystem.IsGameOver(world) && !DeathBeatRunning(world);

        // ---------------- other hooks ----------------

        /// <summary>A REWRITE landed on <paramref name="target"/>: the thump and a short impact frame on the new ally.</summary>
        public static void RewriteLanded(World world, Entity target)
        {
            Rumble.Request(world, ArenaJuiceTuning.RewriteLanded);
            if (target == null || !world.TryGetComponent<PositionComponent>(target, out var position)) return;
            var visual = world.TryGetComponent<ArenaVisualComponent>(target, out var v) ? v : new ArenaVisualComponent(new Vector2(24f), Color.White, Color.Black);
            Vector2 center = ArenaWorld.GetCenter(world, target, position.Value);
            ImpactFrame(world, center, MathF.Max(visual.BaseSize.X, visual.BaseSize.Y), visual.Glyph, visual.Rotation, new Color(110, 232, 255), ArenaJuiceTuning.ImpactFramesBig);
        }

        /// <summary>A boss entered a new pattern phase (its health broke a threshold): impact frame and a heavy rumble.</summary>
        public static void BossPhaseBroke(World world, Entity boss)
        {
            Rumble.Request(world, ArenaJuiceTuning.BossPhase);
            if (!world.TryGetComponent<PositionComponent>(boss, out var position)) return;
            var visual = world.TryGetComponent<ArenaVisualComponent>(boss, out var v) ? v : new ArenaVisualComponent(new Vector2(60f), Color.White, Color.Black);
            Vector2 center = ArenaWorld.GetCenter(world, boss, position.Value);
            ImpactFrame(world, center, MathF.Max(visual.BaseSize.X, visual.BaseSize.Y), visual.Glyph, visual.Rotation, visual.FillColor, ArenaJuiceTuning.ImpactFramesHuge);
        }

        /// <summary>True when no other boss part is still alive besides <paramref name="dying"/>.</summary>
        internal static bool IsLastBossPart(World world, Entity dying)
        {
            foreach (var entity in world.Query<ArenaBossComponent, StatsComponent>())
            {
                if (entity.Id == dying.Id) continue;
                if (!world.GetComponent<StatsComponent>(entity).IsDead) return false;
            }
            return true;
        }

        /// <summary>Arcade (not Story, not the sandbox) and the run's spawns are all out with nothing left alive.</summary>
        internal static bool IsArcadeWaveClear(World world, out float runTime)
        {
            runTime = 0f;
            if (ArenaStorySystem.IsInStoryRun(world) || ArenaSandboxTools.IsActive(world)) return false;
            foreach (var entity in world.Query<ArenaRunComponent>())
            {
                var run = world.GetComponent<ArenaRunComponent>(entity);
                runTime = run.ElapsedTime;
                return !run.IsGameOver && run.SpawnRemaining <= 0 && run.Wave > 0 && ArenaRunSystem.CountEnemies(world) == 0;
            }
            return false;
        }
    }
}
