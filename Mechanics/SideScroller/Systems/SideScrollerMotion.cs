using System;
using ECS_Base.Mechanics.PixelTerrain.Data;
using ECS_Base.Mechanics.PixelTerrain.Systems;
using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.SideScroller.Systems
{
    /// <summary>
    /// One frame of side-view motion for one body (pure: no world, easy to test): run acceleration, jump with coyote time,
    /// buffer, variable height and apex hang, air jumps, wall slide and wall jump, one-way drop-through, external forces,
    /// then a whole-pixel move through <see cref="PixelMover"/> (step-up, snap-down, corner correction).
    /// </summary>
    public static class SideScrollerMotion
    {
        public static PixelMoveSettings MoveSettings = new PixelMoveSettings
        {
            StepUp = 2,
            AirStepUp = 2,
            AirStepMaxFallSpeed = 60f,
            SnapDown = 3,
            CornerCorrection = 4,
        };

        public static void Step(ref SideScrollerBodyComponent body, in SideScrollerIntentComponent intent, in SideScrollerTuning t,
            TileCollisionMap map, float dt)
        {
            body.Events = SideScrollerEvents.None;
            if (dt <= 0f) return;
            body.WasGrounded = body.Grounded;

            // Something solid moved into the body (a platform, a closing switch block): ease out of it.
            var solidOnly = new SideScrollerGrid(map, int.MaxValue, true);
            if (PixelMover.Unembed(solidOnly, ref body.Pixel, body.Box, 18, 6, out _)) body.Remainder = Vector2.Zero;

            // Timers
            body.CoyoteTimer = body.Grounded ? t.CoyoteTime : Math.Max(0f, body.CoyoteTimer - dt);
            body.BufferTimer = intent.JumpPressed ? t.JumpBufferTime + dt : Math.Max(0f, body.BufferTimer - dt);
            body.WallJumpLock = Math.Max(0f, body.WallJumpLock - dt);
            body.DropTimer = Math.Max(0f, body.DropTimer - dt);
            if (body.Grounded) { body.AirJumpsUsed = 0; body.AirTime = 0f; }
            else body.AirTime += dt;

            // Horizontal
            float input = Math.Clamp(intent.MoveX, -1f, 1f);
            if (Math.Abs(input) < 0.2f) input = 0f;
            if (input != 0f) body.Facing = Math.Sign(input);
            float target = input * t.RunSpeed;
            bool windSteers = t.ForceToSpeed > 0f && body.ExternalAcceleration.X != 0f;
            if (windSteers) target += body.ExternalAcceleration.X * t.ForceToSpeed;
            float accel;
            if (input == 0f) accel = body.Grounded ? t.GroundDeceleration : t.AirDeceleration;
            else if (body.Velocity.X != 0f && Math.Sign(body.Velocity.X) != Math.Sign(input)) accel = body.Grounded ? t.TurnAcceleration : t.AirAcceleration;
            else accel = body.Grounded ? t.GroundAcceleration : t.AirAcceleration;
            if (body.WallJumpLock > 0f) accel *= 0.15f;
            // Above run speed (wall kick, bounce, wind) the air keeps momentum instead of braking hard.
            if (!body.Grounded && Math.Abs(body.Velocity.X) > t.RunSpeed && Math.Sign(body.Velocity.X) == Math.Sign(target)) accel = t.AirDeceleration;
            body.Velocity.X = Approach(body.Velocity.X, target, accel * dt);

            // Walls (airborne only)
            body.WallSide = 0;
            body.WallSliding = false;
            if (!body.Grounded && (t.WallSlide || t.WallJump))
            {
                var probe = new SideScrollerGrid(map, int.MaxValue, true);
                int left = PixelMover.WallContact(probe, body.Pixel, body.Box, -1);
                int right = PixelMover.WallContact(probe, body.Pixel, body.Box, 1);
                if (left >= t.WallContactPixels && (right < t.WallContactPixels || input < 0f)) body.WallSide = -1;
                else if (right >= t.WallContactPixels) body.WallSide = 1;
            }

            // Drop through a one-way floor: down + jump while standing on one.
            bool dropped = false;
            if (body.Grounded && intent.DownHeld && body.BufferTimer > 0f && t.DropThroughTime > 0f && StandsOnOneWayOnly(body, map))
            {
                body.DropTimer = t.DropThroughTime;
                body.BufferTimer = 0f;
                body.Grounded = false;
                body.CoyoteTimer = 0f;
                body.Pixel.Y += 1;
                dropped = true;
                body.Events |= SideScrollerEvents.DroppedThrough;
            }

            // Jumps
            if (!dropped && body.BufferTimer > 0f)
            {
                if (body.Grounded || body.CoyoteTimer > 0f)
                {
                    body.Velocity.Y = -t.JumpSpeed;
                    body.Events |= SideScrollerEvents.Jumped;
                    Launch(ref body);
                }
                else if (t.WallJump && body.WallSide != 0)
                {
                    body.Velocity.Y = -t.WallJumpSpeedY;
                    body.Velocity.X = -body.WallSide * t.WallJumpSpeedX;
                    body.Facing = -body.WallSide;
                    body.WallJumpLock = t.WallJumpControlLock;
                    body.Events |= SideScrollerEvents.WallJumped;
                    Launch(ref body);
                }
                else if (intent.JumpPressed && body.AirJumpsUsed < t.AirJumps)
                {
                    body.AirJumpsUsed++;
                    body.Velocity.Y = -t.AirJumpSpeed;
                    body.Events |= SideScrollerEvents.AirJumped;
                    Launch(ref body);
                }
            }

            // Variable jump height: release while rising cuts the jump once.
            if (body.Rising && !intent.JumpHeld && body.Velocity.Y < 0f)
            {
                body.Velocity.Y *= t.JumpCutMultiplier;
                body.Rising = false;
            }
            if (body.Velocity.Y >= 0f) body.Rising = false;

            // Gravity
            if (!body.Grounded || body.Velocity.Y < 0f)
            {
                float g = t.Gravity * body.GravityScale;
                if (Math.Abs(body.Velocity.Y) < t.ApexThreshold && intent.JumpHeld) g *= t.ApexGravityMultiplier;
                else if (body.Velocity.Y > 0f) g *= t.FallGravityMultiplier;
                body.Velocity.Y += g * dt;
            }
            if (windSteers) body.Velocity.Y += body.ExternalAcceleration.Y * dt;
            else body.Velocity += body.ExternalAcceleration * dt;
            body.ExternalAcceleration = Vector2.Zero;

            float maxFall = t.MaxFallSpeed;
            if (t.HeldJumpMaxFall > 0f && intent.JumpHeld) maxFall = Math.Min(maxFall, t.HeldJumpMaxFall);
            if (t.WallSlide && body.WallSide != 0 && body.Velocity.Y > 0f && input == body.WallSide)
            {
                maxFall = Math.Min(maxFall, t.WallSlideSpeed);
                body.WallSliding = true;
            }
            if (body.GravityScale > 0f && body.Velocity.Y > maxFall) body.Velocity.Y = Approach(body.Velocity.Y, maxFall, 2400f * dt);

            // Move
            float fallSpeed = body.Velocity.Y;
            bool ignoreOneWay = body.DropTimer > 0f || body.Velocity.Y < 0f;
            var grid = new SideScrollerGrid(map, body.Pixel.Y + body.Box.Height - 1, ignoreOneWay);
            bool stick = body.Grounded && body.Velocity.Y >= 0f;
            var result = PixelMover.Move(grid, ref body.Pixel, ref body.Remainder, ref body.Velocity, body.Box, MoveSettings, stick, dt);
            if (result.HitCeiling) { body.Events |= SideScrollerEvents.HitHead; body.Rising = false; }
            if (result.HitWall) body.Events |= SideScrollerEvents.HitWall;

            // Ground state with the post-move one-way rule (feet now at the new bottom).
            var after = new SideScrollerGrid(map, body.Pixel.Y + body.Box.Height - 1, body.DropTimer > 0f);
            body.Grounded = body.Velocity.Y >= 0f && PixelMover.IsGrounded(after, body.Pixel, body.Box);
            if (body.Grounded)
            {
                if (body.Velocity.Y > 0f) body.Velocity.Y = 0f;
                if (!body.WasGrounded)
                {
                    body.Events |= SideScrollerEvents.Landed;
                    body.LandingSpeed = Math.Max(0f, fallSpeed);
                }
                body.Remainder.Y = Math.Min(body.Remainder.Y, 0f);
            }
            else if (body.WasGrounded) body.Events |= SideScrollerEvents.LeftGround;
        }

        private static void Launch(ref SideScrollerBodyComponent body)
        {
            body.BufferTimer = 0f;
            body.CoyoteTimer = 0f;
            body.Grounded = false;
            body.Rising = true;
            body.Remainder.Y = 0f;
        }

        /// <summary>True if every floor pixel under the body is a one-way surface (so down + jump can drop through).</summary>
        public static bool StandsOnOneWayOnly(in SideScrollerBodyComponent body, TileCollisionMap map)
        {
            var full = new SideScrollerGrid(map, body.Pixel.Y + body.Box.Height - 1, false);
            var walls = new SideScrollerGrid(map, int.MaxValue, true);
            int y = body.Pixel.Y + body.Box.Height;
            bool any = false;
            for (int x = body.Pixel.X; x < body.Pixel.X + body.Box.Width; x++)
            {
                if (walls.IsSolid(x, y)) return false;
                if (full.IsSolid(x, y)) any = true;
            }
            return any;
        }

        /// <summary>
        /// Moves a body by whole pixels without changing its velocity (carried by a platform, pushed by a wall).
        /// Stops at terrain. Returns the pixels actually moved.
        /// </summary>
        public static Point Push(ref SideScrollerBodyComponent body, Point delta, TileCollisionMap map)
        {
            var walls = new SideScrollerGrid(map, int.MaxValue, true);
            var start = body.Pixel;
            for (int i = 0; i < Math.Abs(delta.X); i++)
            {
                var next = new Point(body.Pixel.X + Math.Sign(delta.X), body.Pixel.Y);
                if (PixelMover.Overlaps(walls, next, body.Box)) break;
                body.Pixel = next;
            }
            for (int i = 0; i < Math.Abs(delta.Y); i++)
            {
                var next = new Point(body.Pixel.X, body.Pixel.Y + Math.Sign(delta.Y));
                if (PixelMover.Overlaps(walls, next, body.Box)) break;
                body.Pixel = next;
            }
            return new Point(body.Pixel.X - start.X, body.Pixel.Y - start.Y);
        }

        /// <summary>Is there floor (tile, one-way or solid) just below the point (x, y)? For ledge checks.</summary>
        public static bool FloorAt(TileCollisionMap map, int x, int y) => map.Grid().IsSolid(x, y);

        public static float Approach(float value, float target, float maxDelta)
        {
            if (value < target) return Math.Min(value + maxDelta, target);
            if (value > target) return Math.Max(value - maxDelta, target);
            return value;
        }
    }
}
