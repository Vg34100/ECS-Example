using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Debris.Components;
using ECS_Base.Mechanics.Debris.Systems;
using ECS_Base.Mechanics.Graze.Components;
using ECS_Base.Mechanics.Graze.Systems;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Story;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// PROTOTYPE general features, Vector side: GRAZE (enemy shots passing close fill a meter; full = PULSE or OVERDRIVE)
    /// and WRECKAGE (killed enemies leave pieces of their outline that stop enemy shots). The generic halves are
    /// <see cref="GrazeSystem"/> and <see cref="DebrisSystem"/>; per-frame sync and drops are <see cref="ArenaFeatureSystem"/>,
    /// drawing ArenaFeaturePresentationSystem. Tuning: <see cref="ArenaGrazeTuning"/>, <see cref="ArenaWreckageTuning"/>.
    /// </summary>
    public static class ArenaFeatures
    {
        internal static bool TryGet(World world, out Entity entity, out ArenaFeaturesComponent features)
        {
            foreach (var candidate in world.Query<ArenaFeaturesComponent>())
            {
                entity = candidate;
                features = world.GetComponent<ArenaFeaturesComponent>(candidate);
                return true;
            }
            entity = null;
            features = default;
            return false;
        }

        /// <summary>Changes the feature switches (creates the holder entity when the world has none).</summary>
        public static void Set(World world, Func<ArenaFeaturesComponent, ArenaFeaturesComponent> change)
        {
            if (!TryGet(world, out var entity, out var features)) entity = world.CreateEntity();
            world.AddComponent(entity, change(features));
        }

        /// <summary>The GRAZE payoff in play right now (Off outside the switches, and always Off in Story).</summary>
        public static ArenaGrazeMode GrazeMode(World world)
        {
            if (!TryGet(world, out _, out var features) || ArenaStorySystem.IsInStoryRun(world)) return ArenaGrazeMode.Off;
            return ArenaSandboxTools.IsActive(world) ? features.SandboxGraze : features.ArcadeGraze;
        }

        public static bool IsWreckageOn(World world)
        {
            if (!TryGet(world, out _, out var features) || ArenaStorySystem.IsInStoryRun(world)) return false;
            return ArenaSandboxTools.IsActive(world) ? features.SandboxWreckage : features.ArcadeWreckage;
        }

        /// <summary>Same gate as the hooks and the weapons: live play only.</summary>
        public static bool IsSuspended(World world) => ArenaHooks.IsSuspended(world);

        /// <summary>Enemy shots (what grazes count and what wreckage stops). Rays, beams and Sweeper lines are not shots.</summary>
        public static IEnumerable<Entity> EnemyShots(World world)
        {
            foreach (var shot in world.Query<ArenaProjectileComponent, PositionComponent>())
                if (!world.GetComponent<ArenaProjectileComponent>(shot).IsPlayerOwned) yield return shot;
        }

        // ---------------- GRAZE ----------------

        public static GrazerComponent NewGrazer() =>
            new GrazerComponent(ArenaGrazeTuning.InnerRadius, ArenaGrazeTuning.OuterRadius, ArenaGrazeTuning.MeterPips, ArenaGrazeTuning.MinInterval);

        /// <summary>No grazing through i-frames (a dash or the blink after a hit): the meter is for dodging, not phasing.</summary>
        public static bool CanGraze(World world, Entity grazer) =>
            !(world.TryGetComponent<StatsComponent>(grazer, out var stats) && (stats.IsDead || stats.IsInvulnerable));

        /// <summary>A graze: a spark where the shot passed, a tick that rises with the meter.</summary>
        public static void OnGraze(World world, GrazeEvent graze)
        {
            var spark = world.CreateEntity();
            Vector2 center = ArenaHooks.Center(world, graze.Grazer);
            Vector2 away = graze.Point - center;
            world.AddComponent(spark, new ArenaGrazeSparkComponent
            {
                Point = graze.Point,
                Away = away.LengthSquared() > .01f ? Vector2.Normalize(away) : Vector2.UnitY,
                Counted = graze.Counted
            });
            if (world.TryGetComponent<ArenaGrazeWatchComponent>(graze.Grazer, out var watch))
            {
                watch.SinceGraze = 0f;
                world.AddComponent(graze.Grazer, watch);
            }
            VectorFeatureSounds.GrazeTick(graze.Fill, graze.Counted);
        }

        /// <summary>The meter filled: the chosen payoff fires on its own. Returns what it did (for tests).</summary>
        public static PayoffResult OnMeterFull(World world, Entity player, StatsSystem statsSystem)
        {
            var mode = GrazeMode(world);
            Set(world, f => { f.GrazePayoffs++; return f; });
            var result = mode == ArenaGrazeMode.Overdrive ? Overdrive(world, player) : mode == ArenaGrazeMode.Pulse ? Pulse(world, player, statsSystem) : default;
            if (world.TryGetComponent<ArenaGrazeWatchComponent>(player, out var watch))
            {
                watch.Break = 1f;
                watch.BreakColor = mode == ArenaGrazeMode.Overdrive ? ArenaGrazeTuning.OverdriveColor : ArenaGrazeTuning.PulseColor;
                if (mode == ArenaGrazeMode.Overdrive) watch.OverdriveLeft = ArenaGrazeTuning.OverdriveSeconds;
                world.AddComponent(player, watch);
            }
            return result;
        }

        public struct PayoffResult
        {
            public ArenaGrazeMode Mode;
            public int ShotsCleared, EnemiesHit;
        }

        /// <summary>PULSE: every enemy shot in the arena is gone, enemies near you take damage (kills credited by ArenaDeathSystem).</summary>
        public static PayoffResult Pulse(World world, Entity player, StatsSystem statsSystem)
        {
            var result = new PayoffResult { Mode = ArenaGrazeMode.Pulse };
            Vector2 center = ArenaHooks.Center(world, player);
            foreach (var shot in EnemyShots(world).ToList()) { world.RemoveEntity(shot); result.ShotsCleared++; }
            foreach (var enemy in world.Query<ArenaEnemyComponent, PositionComponent>().ToList())
            {
                if (!world.TryGetComponent<StatsComponent>(enemy, out var stats) || stats.IsDead) continue;
                if (Vector2.Distance(ArenaHooks.Center(world, enemy), center) > ArenaGrazeTuning.PulseRadius) continue;
                float damage = world.HasComponent<ArenaBossComponent>(enemy) ? ArenaGrazeTuning.PulseBossDamage : ArenaGrazeTuning.PulseDamage;
                if (statsSystem != null) statsSystem.ApplyDamage(world, enemy, damage, player);
                else { stats.TakeDamage(damage); world.AddComponent(enemy, stats); }
                result.EnemiesHit++;
            }
            var wave = world.CreateEntity();
            world.AddComponent(wave, new ArenaGrazePulseComponent { Center = center });
            HitStop.Trigger(world, .05f, .2f);
            ArenaImpactFeedback.Shake(world, .35f);
            VectorFeatureSounds.Pulse();
            Popup(world, center, "PULSE", ArenaGrazeTuning.PulseColor);
            return result;
        }

        /// <summary>OVERDRIVE: weapon cooldowns shrink for a few seconds (stacks with the Overdrive ability as the stronger of the two). The meter is locked meanwhile.</summary>
        public static PayoffResult Overdrive(World world, Entity player)
        {
            float seconds = ArenaGrazeTuning.OverdriveSeconds, scale = ArenaGrazeTuning.OverdriveCooldownScale;
            if (world.TryGetComponent<TimedCombatModifierComponent>(player, out var current))
            {
                seconds = Math.Max(seconds, current.Remaining);
                scale = Math.Min(scale, current.FireRateMultiplier);
            }
            world.AddComponent(player, new TimedCombatModifierComponent(seconds, scale));
            if (world.TryGetComponent<GrazerComponent>(player, out var grazer))
            {
                grazer.MeterLock = ArenaGrazeTuning.OverdriveSeconds;
                world.AddComponent(player, grazer);
            }
            VectorFeatureSounds.Overdrive();
            Popup(world, ArenaHooks.Center(world, player), "OVERDRIVE", ArenaGrazeTuning.OverdriveColor);
            return new PayoffResult { Mode = ArenaGrazeMode.Overdrive };
        }

        /// <summary>A short text over a world point (moved and faded by ArenaHookPresentationSystem, like the SHAPE popups).</summary>
        private static void Popup(World world, Vector2 at, string text, Color color)
        {
            var popup = world.CreateEntity();
            world.AddComponent(popup, new ArenaShapePopupComponent { WorldPosition = at, Duration = ArenaHookTuning.PopupSeconds, Color = color });
            world.AddComponent(popup, new UITextComponent(null, text, ArenaHooks.WorldToScreen(world, at)) { Color = color, Scale = 1.1f, Alignment = TextAlignment.Center });
        }

        // ---------------- WRECKAGE ----------------

        /// <summary>
        /// The glyph's outline as edges (centre-relative, before rotation), sized like the drawn glyph. Round glyphs are
        /// octagons; the Plus is its four arms.
        /// </summary>
        internal static List<(Vector2 A, Vector2 B)> OutlineEdges(ArenaGlyphType glyph, Vector2 size)
        {
            float w = size.X, h = size.Y;
            Vector2[] points = glyph switch
            {
                ArenaGlyphType.Triangle => new[] { new Vector2(0, -h * .62f), new Vector2(w * .6f, h * .5f), new Vector2(-w * .6f, h * .5f) },
                ArenaGlyphType.Diamond or ArenaGlyphType.Pickup => new[] { new Vector2(0, -h * .55f), new Vector2(w * .55f, 0), new Vector2(0, h * .55f), new Vector2(-w * .55f, 0) },
                ArenaGlyphType.Square => new[] { new Vector2(-w * .5f, -h * .5f), new Vector2(w * .5f, -h * .5f), new Vector2(w * .5f, h * .5f), new Vector2(-w * .5f, h * .5f) },
                ArenaGlyphType.Pentagon => Regular(5, Math.Max(w, h) * .52f),
                ArenaGlyphType.Hexagon => Regular(6, Math.Max(w, h) * .52f),
                ArenaGlyphType.Plus => null,
                _ => Regular(8, Math.Max(w, h) * .52f)
            };
            var edges = new List<(Vector2, Vector2)>();
            if (points == null)
            {
                float arm = Math.Max(w, h) * .5f, inner = arm * .22f;
                edges.Add((new Vector2(inner, 0), new Vector2(arm, 0)));
                edges.Add((new Vector2(0, inner), new Vector2(0, arm)));
                edges.Add((new Vector2(-inner, 0), new Vector2(-arm, 0)));
                edges.Add((new Vector2(0, -inner), new Vector2(0, -arm)));
                return edges;
            }
            for (int i = 0; i < points.Length; i++) edges.Add((points[i], points[(i + 1) % points.Length]));
            return edges;
        }

        private static Vector2[] Regular(int sides, float radius)
        {
            var points = new Vector2[sides];
            for (int i = 0; i < sides; i++)
            {
                float angle = -MathF.PI / 2f + i * MathF.Tau / sides;
                points[i] = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius;
            }
            return points;
        }

        /// <summary>2-4 of the outline's edges, spread round the shape (a broken outline, not a random scatter).</summary>
        internal static List<(Vector2 A, Vector2 B)> PickPieces(List<(Vector2 A, Vector2 B)> edges, Random random)
        {
            int n = edges.Count;
            int count = Math.Clamp(n, ArenaWreckageTuning.MinPieces, ArenaWreckageTuning.MaxPieces);
            if (n == 4 && random.Next(3) == 0) count = 3; // squares and diamonds sometimes lose a side
            if (n > ArenaWreckageTuning.MaxPieces) count = n % 4 == 0 ? 4 : 3;
            int offset = random.Next(n);
            var picked = new List<(Vector2, Vector2)>();
            var used = new HashSet<int>();
            for (int i = 0; i < count; i++)
            {
                int index = (offset + (int)MathF.Round(i * n / (float)count)) % n;
                if (used.Add(index)) picked.Add(edges[index]);
            }
            return picked;
        }

        /// <summary>
        /// A killed enemy breaks into wreckage: pieces of its outline (scaled, rotated like the glyph) fly out a little and
        /// settle. Bosses and tiny enemies leave none. Returns the pieces made.
        /// </summary>
        public static int DropWreckage(World world, Entity enemy)
        {
            if (world.HasComponent<ArenaBossComponent>(enemy) || world.HasComponent<ArenaWreckageDroppedComponent>(enemy)) return 0;
            if (!world.TryGetComponent<ArenaVisualComponent>(enemy, out var visual) || !world.TryGetComponent<PositionComponent>(enemy, out var position)) return 0;
            if (Math.Max(visual.BaseSize.X, visual.BaseSize.Y) < ArenaWreckageTuning.MinEnemySize) return 0;
            world.AddComponent(enemy, new ArenaWreckageDroppedComponent());

            var random = WorldRandom.Get(world);
            Vector2 center = ArenaWorld.GetCenter(world, enemy, position.Value);
            Color color = ArenaWreckageTuning.PieceColor(visual.FillColor);
            float cos = MathF.Cos(visual.Rotation), sin = MathF.Sin(visual.Rotation);
            Vector2 Turn(Vector2 v) => new Vector2(v.X * cos - v.Y * sin, v.X * sin + v.Y * cos) * ArenaWreckageTuning.OutlineScale;
            var pieces = PickPieces(OutlineEdges(visual.Glyph, visual.BaseSize), random);
            foreach (var (a, b) in pieces)
            {
                Vector2 pa = center + Turn(a), pb = center + Turn(b);
                Vector2 outward = (pa + pb) * .5f - center;
                outward = outward.LengthSquared() > .01f ? Vector2.Normalize(outward) : Vector2.UnitY;
                float speed = MathHelper.Lerp(ArenaWreckageTuning.BurstSpeedMin, ArenaWreckageTuning.BurstSpeedMax, (float)random.NextDouble());
                var segment = new DebrisSegmentComponent(pa, pb, ArenaWreckageTuning.HalfThickness, ArenaWreckageTuning.Lifetime, ArenaWreckageTuning.HitsPerPiece)
                {
                    Velocity = outward * speed,
                    Spin = ((float)random.NextDouble() * 2f - 1f) * ArenaWreckageTuning.BurstSpin,
                    Drag = ArenaWreckageTuning.Drag
                };
                var entity = DebrisSystem.Spawn(world, segment, ArenaWreckageTuning.MaxSegments);
                if (world.HasComponent<DebrisSegmentComponent>(entity)) world.AddComponent(entity, new ArenaWreckageComponent(color));
            }
            return pieces.Count;
        }

        /// <summary>An enemy shot hit wreckage: the shot is gone, a small spark, the piece flashes.</summary>
        public static void OnShotBlocked(World world, Entity shot, Entity piece, Vector2 point)
        {
            world.RemoveEntity(shot);
            Set(world, f => { f.WreckBlocks++; return f; });
            Color color = world.TryGetComponent<ArenaWreckageComponent>(piece, out var wreck) ? wreck.Color : Color.White;
            if (world.HasComponent<ArenaWreckageComponent>(piece))
            {
                wreck.HitFlash = 1f;
                world.AddComponent(piece, wreck);
            }
            var burst = world.CreateEntity();
            world.AddComponent(burst, new ArenaWreckageBurstComponent { A = point, B = point, Color = color, Duration = ArenaWreckageTuning.ImpactSeconds });
            VectorFeatureSounds.WreckBlock();
        }

        /// <summary>A piece took its last shot: it shatters (presentation) before it is removed.</summary>
        public static void OnPieceBroken(World world, Entity piece)
        {
            if (!world.TryGetComponent<DebrisSegmentComponent>(piece, out var segment)) return;
            Color color = world.TryGetComponent<ArenaWreckageComponent>(piece, out var wreck) ? wreck.Color : Color.White;
            var burst = world.CreateEntity();
            world.AddComponent(burst, new ArenaWreckageBurstComponent { A = segment.A, B = segment.B, Color = color, Duration = ArenaWreckageTuning.ShatterSeconds, Shatter = true });
            VectorFeatureSounds.WreckShatter();
        }
    }
}
