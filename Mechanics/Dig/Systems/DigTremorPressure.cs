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
    }

    /// <summary>
    /// Level pressure: TREMORS (IDigLevelPressure). After <see cref="DigReasonsRules.TremorStart"/> s on a level the
    /// mine shakes (camera, dust, wrist text) for <see cref="DigReasonsRules.TremorWarning"/> s, then pieces of ceiling
    /// near the player come down as falling bodies (DigRubble, so they hurt by momentum and crush enemies), each one
    /// cracked and trickling for <see cref="DigReasonsRules.TremorDropWarning"/> s first, bigger and more often as time
    /// goes on. Drops never start inside the player (they are ceiling cells) and never in bedrock or magma. Enough to
    /// make "one more vein" a gamble, not a death sentence.
    /// </summary>
    public sealed class DigTremorPressure : IDigLevelPressure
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
            if (tremor.StartAt >= float.MaxValue / 2f || levelTime < tremor.StartAt) return;
            if (tremor.Phase == DigTremorPhase.Calm)
            {
                tremor.Phase = DigTremorPhase.Warning;
                tremor.SinceStart = 0f;
                tremor.NextDrop = DigReasonsRules.TremorWarning;
                DigFeedbackUtils.Announce(world, "TREMORS  -  THE ROCK IS COMING DOWN, GET TO A LIFT");
                Console.WriteLine($"[dig-tremor] warning at {levelTime:0.0}s");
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
            if (TryPickDrop(map, target.Bounds, size.Width, size.Height, random, out var cells, out var at))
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
        public static bool TryPickDrop(in DigWorldComponent map, Rectangle player, int width, int height, Random random, out int[] cells, out Vector2 at)
        {
            cells = null;
            at = Vector2.Zero;
            for (int attempt = 0; attempt < 16; attempt++)
            {
                int x = player.Center.X + (int)((random.NextDouble() * 2 - 1) * DigReasonsRules.TremorReach);
                int y = player.Bottom - 1;
                // Up through air to the ceiling (need at least a body's height of air under it).
                int air = 0;
                while (y > map.SurfaceY + 4 && !DigWorldUtils.IsSolid(map, x, y)) { y--; air++; }
                if (air < 12 || y <= map.SurfaceY + 4) continue;
                var list = new List<int>();
                bool blocked = false;
                for (int yy = y - height + 1; yy <= y && !blocked; yy++)
                    for (int xx = x - width / 2; xx < x - width / 2 + width; xx++)
                    {
                        if (xx < 0 || yy < 0 || xx >= map.Width || yy >= map.Height) { blocked = true; break; }
                        if (player.Contains(xx, yy)) continue;
                        var cell = (DigCellType)map.Cells[yy * map.Width + xx];
                        if (DigLevelSolver.IsBlocking((byte)cell)) { blocked = true; break; }
                        if (cell != DigCellType.Empty) list.Add(yy * map.Width + xx);
                    }
                if (blocked || list.Count < 4) continue;
                cells = list.ToArray();
                at = new Vector2(x, y + 1);
                return true;
            }
            return false;
        }

        /// <summary>The wrist line while the level shakes (null = calm).</summary>
        public static string WristText(World world)
        {
            foreach (var e in world.Query<DigTremorComponent>())
            {
                var t = world.GetComponent<DigTremorComponent>(e);
                return t.Phase switch { DigTremorPhase.Warning => "TREMORS: GET TO A LIFT", DigTremorPhase.Falling => "ROCKFALL: GET TO A LIFT", _ => null };
            }
            return null;
        }
    }
}
