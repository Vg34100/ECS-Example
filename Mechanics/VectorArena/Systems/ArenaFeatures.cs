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
    /// and WRECKAGE (a killed enemy leaves its whole outline as a hollow wreck that stops enemy shots). The generic halves are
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

        /// <summary>
        /// The GRAZE payoff in play right now: the sandbox/Arcade switch when it is on (never in Story), else the NEEDLE's
        /// rule (PULSE). A ship rule and its switch never stack: one meter, one payoff.
        /// </summary>
        public static ArenaGrazeMode GrazeMode(World world)
        {
            var toggle = ArenaGrazeMode.Off;
            if (TryGet(world, out _, out var features) && !ArenaStorySystem.IsInStoryRun(world))
                toggle = ArenaSandboxTools.IsActive(world) ? features.SandboxGraze : features.ArcadeGraze;
            if (toggle != ArenaGrazeMode.Off) return toggle;
            return ArenaShips.Is(world, ArenaShip.Needle) ? ArenaGrazeMode.Pulse : ArenaGrazeMode.Off;
        }

        /// <summary>WRECKAGE: the switch (never in Story) or the ANCHOR's rule.</summary>
        public static bool IsWreckageOn(World world)
        {
            if (ArenaShips.Is(world, ArenaShip.Anchor)) return true;
            if (!TryGet(world, out _, out var features) || ArenaStorySystem.IsInStoryRun(world)) return false;
            return ArenaSandboxTools.IsActive(world) ? features.SandboxWreckage : features.ArcadeWreckage;
        }

        /// <summary>A grazer with no meter (every ship: a graze is worth <see cref="ArenaShipTuning.GrazeScore"/>, nothing fills).</summary>
        public static GrazerComponent ScoreOnlyGrazer()
        {
            var grazer = NewGrazer();
            grazer.MeterMax = 0f;
            return grazer;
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
            new GrazerComponent(ArenaGrazeTuning.InnerRadius, ArenaGrazeTuning.OuterRadius, ArenaGrazeTuning.MeterPips, ArenaGrazeTuning.MinInterval, ArenaGrazeTuning.DashPhaseWorth);

        /// <summary>
        /// No grazing through the blink after a hit (or while dead). A dash's i-frames are different: dashing through a
        /// shot is a deliberate risk, so grazes keep counting while dashing (see <see cref="IsPhasing"/>).
        /// </summary>
        public static bool CanGraze(World world, Entity grazer)
        {
            if (!world.TryGetComponent<StatsComponent>(grazer, out var stats)) return true;
            if (stats.IsDead) return false;
            return !stats.IsInvulnerable || IsDashing(world, grazer);
        }

        /// <summary>Dashing with dash i-frames: a shot the ship passes through counts as a graze (worth <see cref="ArenaGrazeTuning.DashPhaseWorth"/>).</summary>
        public static bool IsPhasing(World world, Entity grazer) =>
            IsDashing(world, grazer) && world.TryGetComponent<StatsComponent>(grazer, out var stats) && stats.IsInvulnerable && !stats.IsDead;

        private static bool IsDashing(World world, Entity entity) =>
            world.TryGetComponent<ArenaDashComponent>(entity, out var dash) && dash.IsDashing;

        /// <summary>A graze: a spark where the shot passed, a tick that rises with the meter.</summary>
        public static void OnGraze(World world, GrazeEvent graze)
        {
            // Every ship: a graze that counts is worth a little score (no meter unless the ship or switch has one).
            if (graze.Counted)
                foreach (var entity in world.Query<ArenaStyleChainComponent>().ToList())
                {
                    var chain = world.GetComponent<ArenaStyleChainComponent>(entity);
                    chain.BonusScore += ArenaShipTuning.GrazeScore;
                    world.AddComponent(entity, chain);
                    break;
                }
            bool hasMeter = world.TryGetComponent<GrazerComponent>(graze.Grazer, out var meter) && meter.MeterMax > 0f;
            if (!hasMeter) return; // score-only grazes: no spark, no tick (low noise)
            var spark = world.CreateEntity();
            Vector2 center = ArenaHooks.Center(world, graze.Grazer);
            Vector2 away = graze.Point - center;
            world.AddComponent(spark, new ArenaGrazeSparkComponent
            {
                Point = graze.Point,
                Away = away.LengthSquared() > .01f ? Vector2.Normalize(away) : Vector2.UnitY,
                Counted = graze.Counted,
                Phased = graze.Phased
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
            foreach (var shot in EnemyShots(world).ToList())
            {
                // Each cleared shot blinks out where it was (a small crisp tick, capped so a bullet storm stays readable).
                if (result.ShotsCleared < 40 && world.TryGetComponent<PositionComponent>(shot, out var shotPosition))
                {
                    var blink = world.CreateEntity();
                    world.AddComponent(blink, new ArenaWreckageBurstComponent { A = ArenaHooks.Center(world, shot), Color = ArenaGrazeTuning.PulseColor, Duration = ArenaWreckageTuning.ImpactSeconds });
                }
                world.RemoveEntity(shot);
                result.ShotsCleared++;
            }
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
            world.AddComponent(popup, new UITextComponent(null, text, Presentation.Systems.ArenaHookPresentationSystem.ClampOnScreen(ArenaHooks.WorldToScreen(world, at), text, 1.3f)) { Color = color, Scale = 1.1f, Alignment = TextAlignment.Center });
        }

        // ---------------- WRECKAGE ----------------

        /// <summary>
        /// The glyph's outline as it is drawn (ArenaVisualSystem's masks), centre-relative and before rotation, for a
        /// glyph of <paramref name="size"/>. Closed polygons; the Plus is its 12-corner cross, round glyphs an octagon.
        /// </summary>
        internal static Vector2[] Outline(ArenaGlyphType glyph, Vector2 size)
        {
            // Mask units: 1 = half the drawn width (the Triangle is drawn 1.25x bigger). Corners sit a little out from
            // the masks' sharp polygons, where their rounded edges reach.
            float scale = glyph == ArenaGlyphType.Triangle ? 1.25f : 1f;
            Vector2 half = size * .5f * scale;
            Vector2[] unit = glyph switch
            {
                ArenaGlyphType.Triangle => new[] { new Vector2(0f, -.68f), new Vector2(.74f, .6f), new Vector2(-.74f, .6f) },
                ArenaGlyphType.Diamond or ArenaGlyphType.Pickup => new[] { new Vector2(0f, -.82f), new Vector2(.82f, 0f), new Vector2(0f, .82f), new Vector2(-.82f, 0f) },
                ArenaGlyphType.Square => new[] { new Vector2(-.97f, -.97f), new Vector2(.97f, -.97f), new Vector2(.97f, .97f), new Vector2(-.97f, .97f) },
                ArenaGlyphType.Pentagon => Regular(5, .8f, -MathF.PI / 2f),
                ArenaGlyphType.Hexagon => Regular(6, .8f, MathF.PI / 6f),
                ArenaGlyphType.Plus => new[]
                {
                    new Vector2(-.32f, -.75f), new Vector2(.32f, -.75f), new Vector2(.32f, -.32f), new Vector2(.75f, -.32f),
                    new Vector2(.75f, .32f), new Vector2(.32f, .32f), new Vector2(.32f, .75f), new Vector2(-.32f, .75f),
                    new Vector2(-.32f, .32f), new Vector2(-.75f, .32f), new Vector2(-.75f, -.32f), new Vector2(-.32f, -.32f)
                },
                // Octagon / Circle: the octagon mask (flat sides on the axes, inradius .82).
                _ => Regular(8, .82f / MathF.Cos(MathF.PI / 8f), MathF.PI / 8f)
            };
            var points = new Vector2[unit.Length];
            for (int i = 0; i < unit.Length; i++) points[i] = unit[i] * half;
            return points;
        }

        private static Vector2[] Regular(int sides, float radius, float start)
        {
            var points = new Vector2[sides];
            for (int i = 0; i < sides; i++)
            {
                float angle = start + i * MathF.Tau / sides;
                points[i] = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius;
            }
            return points;
        }

        /// <summary>The wreck a dying enemy would leave: its outline, rotated like the glyph, in place.</summary>
        internal static DebrisShapeComponent WreckShape(ArenaVisualComponent visual, Vector2 center)
        {
            float cos = MathF.Cos(visual.Rotation), sin = MathF.Sin(visual.Rotation);
            var points = Outline(visual.Glyph, visual.BaseSize);
            for (int i = 0; i < points.Length; i++)
            {
                Vector2 v = points[i];
                points[i] = center + new Vector2(v.X * cos - v.Y * sin, v.X * sin + v.Y * cos);
            }
            return new DebrisShapeComponent(points, true, ArenaWreckageTuning.HalfThickness, ArenaWreckageTuning.Lifetime, ArenaWreckageTuning.HitsPerWreck);
        }

        /// <summary>
        /// A killed enemy leaves one wreck: its whole outline, where it died. Bosses and tiny enemies leave none, and a
        /// wreck that would sit on top of another is skipped (no piles). The oldest wreck beyond the cap goes. Returns the
        /// wreck, or null.
        /// </summary>
        public static Entity DropWreckage(World world, Entity enemy)
        {
            if (world.HasComponent<ArenaBossComponent>(enemy) || world.HasComponent<ArenaWreckageDroppedComponent>(enemy)) return null;
            if (!world.TryGetComponent<ArenaVisualComponent>(enemy, out var visual) || !world.TryGetComponent<PositionComponent>(enemy, out var position)) return null;
            world.AddComponent(enemy, new ArenaWreckageDroppedComponent());
            if (Math.Max(visual.BaseSize.X, visual.BaseSize.Y) < ArenaWreckageTuning.MinEnemySize) return null;

            var shape = WreckShape(visual, ArenaWorld.GetCenter(world, enemy, position.Value));
            if (DebrisSystem.Overlaps(world, shape)) return null;
            var entity = DebrisSystem.Spawn(world, shape, ArenaWreckageTuning.MaxWrecks);
            world.AddComponent(entity, new ArenaWreckageComponent(ArenaWreckageTuning.PieceColor(visual.FillColor)));
            return entity;
        }

        /// <summary>An enemy shot hit a wreck's edge: the shot is gone, a small spark, the wreck flashes.</summary>
        public static void OnShotBlocked(World world, Entity shot, Entity wreckEntity, Vector2 point)
        {
            world.RemoveEntity(shot);
            Set(world, f => { f.WreckBlocks++; return f; });
            Color color = Color.White;
            if (world.TryGetComponent<ArenaWreckageComponent>(wreckEntity, out var wreck))
            {
                color = wreck.Color;
                wreck.HitFlash = 1f;
                world.AddComponent(wreckEntity, wreck);
            }
            var burst = world.CreateEntity();
            world.AddComponent(burst, new ArenaWreckageBurstComponent { A = point, Color = color, Duration = ArenaWreckageTuning.ImpactSeconds });
            VectorFeatureSounds.WreckBlock();
        }

        /// <summary>A wreck took its last shot: it shatters (presentation, the only time it breaks into pieces) before it is removed.</summary>
        public static void OnPieceBroken(World world, Entity wreckEntity)
        {
            if (!world.TryGetComponent<DebrisShapeComponent>(wreckEntity, out var shape)) return;
            Color color = world.TryGetComponent<ArenaWreckageComponent>(wreckEntity, out var wreck) ? wreck.Color : Color.White;
            var burst = world.CreateEntity();
            world.AddComponent(burst, new ArenaWreckageBurstComponent
            {
                A = shape.Center, Points = (Vector2[])shape.Points.Clone(), Closed = shape.Closed,
                Color = color, Duration = ArenaWreckageTuning.ShatterSeconds, Shatter = true
            });
            VectorFeatureSounds.WreckShatter();
        }
    }
}
