using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>What a shift session chose for the reasons-to-dig rules (kept on the config across level rebuilds).</summary>
    public sealed class DigReasonsPreference
    {
        /// <summary>HEAVY POCKETS (hook 3): load slows you (scenario heavy:off|on, dev key F8).</summary>
        public bool HeavyPockets = true;
        /// <summary>Seconds on a level before tremors start (scenario tremor:N; tremor:off = never).</summary>
        public float TremorStart = DigReasonsRules.TremorStart;
        /// <summary>Which rockfall (scenario tremorstyle:classic|A|B|C|D). D CAVE-IN since 2026-12-15 (the others stay behind the key).</summary>
        public DigTremorStyle TremorStyle = DigTremorStyle.CaveIn;
        /// <summary>Footage (frontgap:N): the C/D front starts N px behind the player (0 = the rule's gap).</summary>
        public float FrontGap;
        /// <summary>Footage (failevery:N): D's failures come every N s (0 = the rule's interval).</summary>
        public float FailEvery;
    }

    /// <summary>
    /// Level pressure: TREMORS (IDigLevelPressure). After <see cref="DigReasonsRules.TremorStart"/> s on a level the
    /// mine shakes (camera, dust, wrist text) for <see cref="DigReasonsRules.TremorWarning"/> s, then pieces of ceiling
    /// near the player come down as falling bodies (DigRubble, so they hurt by momentum and crush enemies), each one
    /// cracked and trickling for <see cref="DigReasonsRules.TremorDropWarning"/> s first, bigger and more often as time
    /// goes on. Drops never start inside the player (they are ceiling cells) and never in bedrock or magma. Enough to
    /// make "one more vein" a gamble, not a death sentence.
    /// </summary>
    public sealed partial class DigTremorPressure : IDigLevelPressure
    {
        private readonly Random _random;

        public DigTremorPressure(int seed = 0) { _random = seed == 0 ? new Random() : new Random(seed); }

        public static DigTremorComponent Get(World world, Entity levelEntity, float startAt)
        {
            if (world.TryGetComponent<DigTremorComponent>(levelEntity, out var tremor)) return tremor;
            return new DigTremorComponent { StartAt = startAt, NextDrop = 0f };
        }

        public void Step(World world, ref DigLevelComponent level, float deltaTime)
        {
            if (!DigShiftSystem.TryGetLevel(world, out var levelEntity, out _)) return;
            float start = world.TryGetComponent<DigTremorComponent>(levelEntity, out var existing) ? existing.StartAt : DigReasonsRules.TremorStart;
            var tremor = Get(world, levelEntity, start);
            Advance(world, ref tremor, level.LevelTime, deltaTime, _random);
            world.AddComponent(levelEntity, tremor);
        }

        /// <summary>One frame of the tremor clock (public for tests).</summary>
        public static void Advance(World world, ref DigTremorComponent tremor, float levelTime, float dt, Random random)
        {
            if (DigTremorRules.HasFailures(tremor.Style)) RecordTrail(world, ref tremor, dt);
            if (tremor.StartAt >= float.MaxValue / 2f || levelTime < tremor.StartAt) return;
            if (tremor.Phase == DigTremorPhase.Calm)
            {
                tremor.Phase = DigTremorPhase.Warning;
                tremor.SinceStart = 0f;
                tremor.NextDrop = DigReasonsRules.TremorWarning;
                DigFeedbackUtils.Announce(world, AnnounceText(tremor.Style));
                Console.WriteLine($"[dig-tremor] warning at {levelTime:0.0}s (style {DigTremorRules.Letter(tremor.Style)})");
            }
            tremor.SinceStart += dt;
            tremor.RumbleTimer -= dt;
            if (tremor.RumbleTimer <= 0f)
            {
                tremor.RumbleTimer = tremor.Phase == DigTremorPhase.Warning ? 0.25f : 0.6f;
                CameraShakeSystem.TriggerShake(world, tremor.Phase == DigTremorPhase.Warning ? 0.09f : 0.05f);
                var player = DigCritterSystem.FindTarget(world);
                if (player.Exists)
                    DigFeedbackUtils.EmitDust(world, player.Center + new Vector2((float)(random.NextDouble() - 0.5) * 60f, -16f), new Color(140, 112, 90), 1);
            }
            if (tremor.Phase == DigTremorPhase.Warning && tremor.SinceStart >= DigReasonsRules.TremorWarning) tremor.Phase = DigTremorPhase.Falling;
            if (tremor.Phase != DigTremorPhase.Falling) return;

            if (!DigWorldUtils.TryGetWorld(world, out var mapEntity, out var map)) return;
            if (tremor.Style != DigTremorStyle.Classic)
            {
                StepStyle(world, ref tremor, mapEntity, ref map, dt, random);
                return;
            }
            if (tremor.PendingCells != null)
            {
                tremor.PendingTimer -= dt;
                if (random.NextDouble() < 0.45) DigCollapseFeedback.Trickle(world, tremor.PendingAt + new Vector2((float)(random.NextDouble() - 0.5) * 6f, 1f), DigCellType.Stone, 1f - tremor.PendingTimer / DigReasonsRules.TremorDropWarning);
                if (tremor.PendingTimer <= 0f)
                {
                    var state = DigCollapse.GetState(world);
                    if (DigRubble.Detach(world, ref map, state, tremor.PendingCells))
                    {
                        world.AddComponent(mapEntity, map);
                        tremor.Drops++;
                        if (tremor.Drops == 1) CameraShakeSystem.TriggerShake(world, 0.22f); // the first slab: everyone feels it
                        Console.WriteLine($"[dig-tremor] drop {tremor.Drops}: {tremor.PendingCells.Length} cells at {tremor.PendingAt.X:0},{tremor.PendingAt.Y:0}");
                    }
                    tremor.PendingCells = null;
                }
                return;
            }
            float sinceFalling = tremor.SinceStart - DigReasonsRules.TremorWarning;
            if (tremor.SinceStart < tremor.NextDrop) return;
            tremor.NextDrop = tremor.SinceStart + DigReasonsRules.TremorInterval(sinceFalling);
            var target = DigCritterSystem.FindTarget(world);
            if (!target.Exists) return;
            var size = DigReasonsRules.TremorSize(sinceFalling);
            // The first drop is the loud one: a slab landing a short way to the side, so nobody misses that the
            // ceiling is coming down (and it never lands on the player).
            bool first = tremor.Drops == 0;
            if (first) size = (DigClarityRules.FirstDropWidth, DigClarityRules.FirstDropHeight);
            bool picked = first
                ? TryPickDrop(map, target.Bounds, size.Width, size.Height, random, out var cells, out var at, DigClarityRules.FirstDropMinOffset, DigClarityRules.FirstDropMaxOffset)
                    || TryPickDrop(map, target.Bounds, DigReasonsRules.TremorMinWidth + 4, DigReasonsRules.TremorMinHeight + 2, random, out cells, out at, DigClarityRules.FirstDropMinOffset * 0.6f, DigReasonsRules.TremorReach)
                : TryPickDrop(map, target.Bounds, size.Width, size.Height, random, out cells, out at);
            if (picked)
            {
                tremor.PendingCells = cells;
                tremor.PendingTimer = DigReasonsRules.TremorDropWarning;
                tremor.PendingAt = at;
                foreach (int i in cells) map.SetDamage(i % map.Width, i / map.Width, Math.Max(map.DamageAt(i % map.Width, i / map.Width), DigMaterials.Toughness((DigCellType)map.Cells[i]) / 2));
                world.AddComponent(mapEntity, map);
            }
        }

        /// <summary>
        /// A piece of ceiling near the player: a random column within reach, the first rock above an air gap there, a
        /// <paramref name="width"/> x <paramref name="height"/> block of cuttable cells above that. Never cells inside
        /// the player, never bedrock or magma (public for tests).
        /// </summary>
        public static bool TryPickDrop(in DigWorldComponent map, Rectangle player, int width, int height, Random random, out int[] cells, out Vector2 at) =>
            TryPickDrop(map, player, width, height, random, out cells, out at, 0f, DigReasonsRules.TremorReach);

        /// <param name="minOffset">The drop's centre lands at least this far to the side of the player's centre (and,
        /// when above 0, its whole width clears the player's body sideways).</param>
        public static bool TryPickDrop(in DigWorldComponent map, Rectangle player, int width, int height, Random random, out int[] cells, out Vector2 at, float minOffset, float maxOffset)
        {
            cells = null;
            at = Vector2.Zero;
            int attempts = minOffset > 0f ? 32 : 16;
            for (int attempt = 0; attempt < attempts; attempt++)
            {
                int x;
                if (minOffset <= 0f) x = player.Center.X + (int)((random.NextDouble() * 2 - 1) * maxOffset);
                else
                {
                    float offset = minOffset + (float)random.NextDouble() * Math.Max(0f, maxOffset - minOffset);
                    offset = Math.Max(offset, player.Width / 2f + width / 2f + 4f);
                    x = player.Center.X + (int)((random.Next(2) == 0 ? -1 : 1) * offset);
                }
                if (TryPickCeiling(map, x, player.Bottom - 1, player, width, height, 12, out cells, out at)) return true;
            }
            return false;
        }

        /// <summary>
        /// The ceiling over column <paramref name="x"/>: up through air from <paramref name="fromY"/> (which must be air,
        /// with at least <paramref name="minAir"/> px of it) to the first rock, then a <paramref name="width"/> x
        /// <paramref name="height"/> block of cuttable cells above that, minus any cell inside <paramref name="avoid"/>.
        /// False on bedrock/magma, the map edge or fewer than 4 cells (public for tests).
        /// </summary>
        public static bool TryPickCeiling(in DigWorldComponent map, int x, int fromY, Rectangle avoid, int width, int height, int minAir, out int[] cells, out Vector2 at)
        {
            cells = null;
            at = Vector2.Zero;
            if (x < 0 || x >= map.Width || fromY < 0 || fromY >= map.Height) return false;
            int y = fromY;
            // Up through air to the ceiling (need at least a body's height of air under it).
            int air = 0;
            while (y > map.SurfaceY + 4 && !DigWorldUtils.IsSolid(map, x, y)) { y--; air++; }
            if (air < minAir || y <= map.SurfaceY + 4) return false;
            return TryCutBlock(map, x, y, avoid, width, height, out cells, out at);
        }

        /// <summary>A <paramref name="width"/> x <paramref name="height"/> block whose bottom row is <paramref name="bottomY"/>, centred on x.</summary>
        public static bool TryCutBlock(in DigWorldComponent map, int x, int bottomY, Rectangle avoid, int width, int height, out int[] cells, out Vector2 at)
        {
            cells = null;
            at = Vector2.Zero;
            var list = new List<int>();
            for (int yy = bottomY - height + 1; yy <= bottomY; yy++)
                for (int xx = x - width / 2; xx < x - width / 2 + width; xx++)
                {
                    if (xx < 0 || yy < 0 || xx >= map.Width || yy >= map.Height) return false;
                    if (avoid.Contains(xx, yy)) continue;
                    var cell = (DigCellType)map.Cells[yy * map.Width + xx];
                    if (DigLevelSolver.IsBlocking((byte)cell)) return false;
                    if (cell != DigCellType.Empty) list.Add(yy * map.Width + xx);
                }
            if (list.Count < 4) return false;
            cells = list.ToArray();
            at = new Vector2(x, bottomY + 1);
            return true;
        }

        /// <summary>Seconds until the tremors start, while inside the wrist's countdown window (null = not counting).</summary>
        public static float? Countdown(World world)
        {
            if (!DigShiftSystem.TryGetLevel(world, out _, out var level)) return null;
            foreach (var e in world.Query<DigTremorComponent>())
            {
                var t = world.GetComponent<DigTremorComponent>(e);
                return CountdownFor(t, level.LevelTime);
            }
            return null;
        }

        public static float? CountdownFor(in DigTremorComponent t, float levelTime)
        {
            if (t.Phase != DigTremorPhase.Calm || t.StartAt >= float.MaxValue / 2f) return null;
            float left = t.StartAt - levelTime;
            return left > 0f && left <= DigClarityRules.TremorCountdown ? left : (float?)null;
        }

        /// <summary>Lit pips on the wrist countdown (one per <see cref="DigClarityRules.TremorPipSeconds"/> s left).</summary>
        public static int CountdownPips(float secondsLeft) => Math.Clamp((int)MathF.Ceiling(secondsLeft / DigClarityRules.TremorPipSeconds), 0, DigClarityRules.TremorPips);

        /// <summary>0..1 how hard the screen edges shake with dust: a faint start in the last 10 s of the countdown,
        /// full during the warning, a steady half while rock falls.</summary>
        public static float EdgeDust(World world)
        {
            foreach (var e in world.Query<DigTremorComponent>())
            {
                var t = world.GetComponent<DigTremorComponent>(e);
                if (t.Phase == DigTremorPhase.Warning) return 1f;
                if (t.Phase == DigTremorPhase.Falling && DigTremorRules.HasFront(t.Style)) return FrontEdgeDust(world, t);
                if (t.Phase == DigTremorPhase.Falling) return t.Drops == 0 ? 1f : 0.55f;
                var left = Countdown(world);
                return left.HasValue && left.Value < 10f ? 0.35f * (1f - left.Value / 10f) : 0f;
            }
            return 0f;
        }

        /// <summary>The wrist line while the level shakes (null = calm).</summary>
        public static string WristText(World world)
        {
            foreach (var e in world.Query<DigTremorComponent>())
            {
                var t = world.GetComponent<DigTremorComponent>(e);
                if (t.Phase == DigTremorPhase.Calm) return null;
                return t.Style switch
                {
                    DigTremorStyle.Hunted => t.Phase == DigTremorPhase.Warning ? "TREMORS: GET TO A LIFT" : "ROCKFALL AHEAD OF YOU: GET TO A LIFT",
                    DigTremorStyle.Failing => t.Phase == DigTremorPhase.Warning ? "TREMORS: GET TO A LIFT" : "TUNNELS CAVING IN: GET TO A LIFT",
                    DigTremorStyle.Front or DigTremorStyle.CaveIn => FrontWristText(world, t),
                    _ => t.Phase == DigTremorPhase.Warning ? "TREMORS: GET TO A LIFT" : "ROCKFALL: GET TO A LIFT",
                };
            }
            return null;
        }
    }
}
