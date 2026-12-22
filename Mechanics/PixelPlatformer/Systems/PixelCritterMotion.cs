using System;
using ECS_Base.Mechanics.PixelPlatformer.Components;
using ECS_Base.Mechanics.PixelPlatformer.Data;
using ECS_Base.Mechanics.PixelTerrain.Data;
using ECS_Base.Mechanics.PixelTerrain.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.PixelPlatformer.Systems
{
    /// <summary>Movement for small side-view critters on a pixel grid (walkers, hoppers, flyers). No game types.</summary>
    public static class PixelCritterMotion
    {
        private static readonly PixelMoveSettings CritterMove = new PixelMoveSettings { StepUp = 1, AirStepUp = 1, AirStepMaxFallSpeed = 40f, SnapDown = 3, CornerCorrection = 2 };

        /// <summary>
        /// Walker: walks at <see cref="PixelWalkerComponent.Speed"/>, turns at walls and (optionally) ledges and water.
        /// Hopper (HopSpeedY above 0): waits on the ground, then hops, toward <paramref name="target"/> when it is in range.
        /// </summary>
        public static void StepWalker<TTerrain>(in TTerrain terrain, ref PixelBodyComponent body, ref PixelWalkerComponent w,
            Vector2? target, float dt) where TTerrain : struct, IPlatformerTerrain
        {
            if (dt <= 0f) return;
            if (w.Direction == 0) w.Direction = 1;
            var grid = new OneWayGrid<TTerrain>(terrain, body.Position.Y + body.Box.Height - 1, false);
            bool grounded = PixelMover.IsGrounded(grid, body.Position, body.Box);
            var v = body.Velocity;

            bool chasing = target.HasValue && w.AggroRange > 0f && Vector2.Distance(target.Value, body.Center) < w.AggroRange;
            if (w.HopSpeedY > 0f)
            {
                if (grounded)
                {
                    v.X = 0f;
                    w.HopTimer -= dt;
                    if (chasing) w.Direction = target.Value.X < body.Center.X ? -1 : 1;
                    if (w.HopTimer <= 0f)
                    {
                        if (!chasing && BlockedAhead(terrain, grid, body, w.Direction, w.TurnAtLedges)) w.Direction = -w.Direction;
                        w.HopTimer = w.HopEvery * (chasing ? .6f : 1f);
                        v.Y = -w.HopSpeedY;
                        v.X = w.Direction * w.HopSpeedX;
                    }
                }
            }
            else if (grounded)
            {
                if (BlockedAhead(terrain, grid, body, w.Direction, w.TurnAtLedges)) w.Direction = -w.Direction;
                v.X = w.Direction * w.Speed;
            }

            v.Y = Math.Min(v.Y + w.Gravity * dt, w.MaxFall > 0f ? w.MaxFall : 300f);
            var position = body.Position;
            var remainder = body.Remainder;
            var result = PixelMover.Move(grid, ref position, ref remainder, ref v, body.Box, CritterMove, grounded && v.Y >= 0f, dt);
            if (result.HitWall && w.HopSpeedY <= 0f) w.Direction = -w.Direction;
            body.Position = position;
            body.Remainder = remainder;
            body.Velocity = v;
            body.Grounded = PixelMover.IsGrounded(new OneWayGrid<TTerrain>(terrain, position.Y + body.Box.Height - 1, false), position, body.Box);
        }

        private static bool BlockedAhead<TTerrain>(in TTerrain terrain, in OneWayGrid<TTerrain> grid, in PixelBodyComponent body, int dir, bool ledges)
            where TTerrain : struct, IPlatformerTerrain
        {
            if (PixelMover.WallContact(grid, body.Position, body.Box, dir) > 0) return true;
            if (!ledges) return false;
            int x = dir > 0 ? body.Position.X + body.Box.Width + 1 : body.Position.X - 2;
            int feet = body.Position.Y + body.Box.Height;
            for (int k = 0; k < 6; k++)
            {
                if (terrain.IsHazard(x, feet + k - 1) || terrain.IsWater(x, feet + k)) return true;
                if (grid.IsSolid(x, feet + k)) return false;
            }
            return true;
        }

        /// <summary>Flyer: figure-eight around home; swoops toward <paramref name="target"/> in range; slides along walls.</summary>
        public static void StepFlyer<TTerrain>(in TTerrain terrain, ref PixelBodyComponent body, ref PixelFlyerComponent f,
            Vector2? target, float time, float dt) where TTerrain : struct, IPlatformerTerrain
        {
            if (dt <= 0f) return;
            float t = time * f.Speed + f.Phase;
            var goal = f.Home + new Vector2(MathF.Sin(t) * f.RadiusX, MathF.Sin(t * 2f) * f.RadiusY);
            float speed = 60f;
            if (target.HasValue && f.ChaseRange > 0f && Vector2.Distance(target.Value, f.Home) < f.ChaseRange)
            {
                goal = target.Value;
                speed = f.ChaseSpeed;
            }
            var to = goal - body.Center;
            var want = to.LengthSquared() > 1f ? Vector2.Normalize(to) * Math.Min(speed, to.Length() * 4f) : Vector2.Zero;
            var v = Vector2.Lerp(body.Velocity, want, Math.Min(1f, dt * 4f));
            var grid = new OneWayGrid<TTerrain>(terrain, int.MinValue / 2, true);
            var position = body.Position;
            var remainder = body.Remainder;
            PixelMover.Move(grid, ref position, ref remainder, ref v, body.Box, CritterMove, false, dt);
            body.Position = position;
            body.Remainder = remainder;
            body.Velocity = v;
        }
    }
}
