using System;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.SideScroller.Systems
{
    /// <summary>
    /// Decides where a sensing hopper (<see cref="HopperSenseComponent"/>) hops next, just before its crouch starts:
    /// toward the target when it is in range and that way is clear, else onward while wandering, turning only when the
    /// way ahead is blocked (or on a random idle turn) and never twice within the turn cooldown; when no way is clear
    /// it waits. Run before <see cref="SideScrollerAiSystem"/> (which then performs the hop).
    /// </summary>
    public sealed class HopperSenseSystem
    {
        private readonly Func<World, Vector2?> _target;
        private readonly Func<World, bool> _isSuspended;

        public HopperSenseSystem(Func<World, Vector2?> target, Func<World, bool> isSuspended = null)
        {
            _target = target;
            _isSuspended = isSuspended;
        }

        public void Update(World world, float deltaTime)
        {
            var map = SideScrollerWorld.Map(world);
            if (map == null || (_isSuspended?.Invoke(world) ?? false) || deltaTime <= 0f) return;
            var env = SideMovesSystem.Environment(world);
            Vector2? target = _target?.Invoke(world);
            foreach (var e in world.Query<HopperSenseComponent, HopperComponent>().ToList())
            {
                if (!world.HasComponent<SideScrollerIntentComponent>(e) || !world.TryGetComponent<SideScrollerBodyComponent>(e, out var body)) continue;
                if (world.TryGetComponent<AiStunComponent>(e, out var stun) && stun.Remaining > 0f) continue;
                var sense = world.GetComponent<HopperSenseComponent>(e);
                var hop = world.GetComponent<HopperComponent>(e);
                Step(ref sense, ref hop, ref body, target, map, env, deltaTime);
                world.AddComponent(e, sense);
                world.AddComponent(e, hop);
                world.AddComponent(e, body);
            }
        }

        /// <summary>One frame of the sense (pure, for tests).</summary>
        public static void Step(ref HopperSenseComponent s, ref HopperComponent h, ref SideScrollerBodyComponent body, Vector2? target,
            TileCollisionMap map, ISideScrollerEnvironment env, float dt)
        {
            if (!s.Initialized)
            {
                if (h.Range > 0f && s.Range <= 0f) s.Range = h.Range;
                s.Initialized = true;
            }
            h.Range = 0f; // the sense picks the direction; the hopper must not override it toward the target
            if (h.Direction == 0) h.Direction = body.Facing == 0 ? -1 : body.Facing;
            s.Cooldown = Math.Max(0f, s.Cooldown - dt);

            if (!body.Grounded)
            {
                if (body.Has(SideScrollerEvents.HitWall)) s.BumpedInAir = true;
                return;
            }
            if (body.Has(SideScrollerEvents.Landed))
            {
                if (s.BumpedInAir) Turn(ref s, ref h, force: true);
                s.BumpedInAir = false;
                // Wander pauses: a random wait after each landing while not chasing.
                if (!s.Chasing) h.Timer = Math.Max(h.Timer, Lerp(s.PauseMin, s.PauseMax, Next(ref s.Seed)) + h.Crouch);
            }

            // Decide right before the crouch starts (the crouch is the tell; the direction is fixed during it).
            if (h.Crouching || h.Timer - dt > h.Crouch) return;

            int toward = 0;
            s.Chasing = false;
            if (target.HasValue)
            {
                var d = target.Value - body.Center;
                if (d.Length() <= s.Range && MathF.Abs(d.Y) <= s.RangeHeight && MathF.Abs(d.X) > 6f) toward = Math.Sign(d.X);
            }

            if (toward != 0)
            {
                if (toward != h.Direction && !Turn(ref s, ref h)) { Wait(ref h, 0.35f); return; }
                if (!Clear(body, h.Direction, s, map, env)) { Wait(ref h, 0.5f); body.Facing = h.Direction; return; }
                s.Chasing = true;
                return;
            }

            bool clear = Clear(body, h.Direction, s, map, env);
            if (clear && s.Cooldown <= 0f && Next(ref s.Seed) < s.WanderTurnChance && Clear(body, -h.Direction, s, map, env))
            {
                Turn(ref s, ref h);
                return;
            }
            if (clear) return;
            // Blocked: turn if allowed and the other way is clear, else wait.
            if (Clear(body, -h.Direction, s, map, env) && Turn(ref s, ref h)) return;
            Wait(ref h, 0.6f);
        }

        private static bool Turn(ref HopperSenseComponent s, ref HopperComponent h, bool force = false)
        {
            if (!force && s.Cooldown > 0f) return false;
            h.Direction = -h.Direction;
            s.Cooldown = s.TurnCooldown;
            return true;
        }

        private static void Wait(ref HopperComponent h, float seconds)
        {
            h.Crouching = false;
            h.Timer = h.Crouch + seconds;
        }

        /// <summary>Can one hop in <paramref name="dir"/> land safely: no tall wall in reach, floor within the drop limit, no water or hazard there.</summary>
        public static bool Clear(in SideScrollerBodyComponent body, int dir, in HopperSenseComponent s, TileCollisionMap map, ISideScrollerEnvironment env)
        {
            var walls = new SideScrollerGrid(map, int.MaxValue, true);
            var floors = map.Grid();
            int feet = body.Pixel.Y + body.Box.Height;
            int edge = dir > 0 ? body.Pixel.X + body.Box.Width : body.Pixel.X - 1;
            int reach = Math.Max(4, (int)s.Reach);
            // A wall too tall to hop onto anywhere within reach.
            for (int k = 0; k <= reach; k += 2)
            {
                int x = edge + dir * k;
                if (walls.IsSolid(x, feet - s.ClearHeight) && walls.IsSolid(x, feet - s.ClearHeight / 2)) return false;
            }
            // The landing spot (where the far edge of the body comes down).
            int landX = edge + dir * reach;
            int floorY = -1;
            for (int y = feet - s.ClearHeight; y <= feet + s.MaxDrop; y++)
            {
                if (floors.IsSolid(landX, y) && !floors.IsSolid(landX, y - 1)) { floorY = y; break; }
            }
            if (floorY < 0) return false;
            if (env != null)
            {
                for (int k = 0; k <= reach; k += 4)
                {
                    int x = edge + dir * k;
                    if (env.IsHazard(x, floorY - 2) || env.IsHazard(x, feet - 2)) return false;
                    if (s.AvoidWater && (env.IsWater(x, floorY - 2) || env.IsWater(x, feet - 2))) return false;
                }
            }
            return true;
        }

        private static float Lerp(float a, float b, float t) => a + (b - a) * t;

        /// <summary>xorshift32, 0..1 (deterministic per hopper).</summary>
        private static float Next(ref uint seed)
        {
            seed ^= seed << 13;
            seed ^= seed >> 17;
            seed ^= seed << 5;
            return (seed & 0xFFFFFF) / (float)0x1000000;
        }
    }
}
