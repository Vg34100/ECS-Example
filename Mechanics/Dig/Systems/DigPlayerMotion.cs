using System;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.PixelTerrain.Data;
using ECS_Base.Mechanics.PixelTerrain.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>One frame of player intent (from keyboard, pad or a test).</summary>
    public struct DigMotionInput
    {
        /// <summary>-1..1 run input.</summary>
        public float MoveX;
        public bool JumpPressed;
        public bool JumpHeld;
        /// <summary>Holding down: drops off a wall slide and reels the grapple out.</summary>
        public bool Down;
        /// <summary>A continuous tool (drill) is running: slower walk.</summary>
        public bool Drilling;
    }

    /// <summary>What happened to the player this frame.</summary>
    public struct DigMotionEvents
    {
        public bool Jumped;
        public bool WallJumped;
        public bool Landed;
        /// <summary>Pixels fallen when <see cref="Landed"/>.</summary>
        public float FallDistance;
        public float LandingSpeed;
        public bool Unembedded;
        /// <summary>No free spot near: the caller clears the cells inside the body.</summary>
        public bool Buried;
        public PixelMoveResult Move;
    }

    /// <summary>
    /// Dig platforming on the PixelTerrain mover: acceleration curves, coyote time, jump buffer, variable jump height,
    /// apex hang, faster fall with a cap, wall slide + wall jump (shafts you dig are the main geometry: a wall jump
    /// works on any carved wall, a ledge grab needs a clean corner that organic pixel terrain rarely has), grapple
    /// rope (swing + reel), un-embed, landing data for the art (LandImpact, AnimState). Pure: tests drive it directly.
    /// </summary>
    public static class DigPlayerMotion
    {
        /// <summary>The player's hitbox shape: rounded corners so one-pixel specks do not snag.</summary>
        public static PixelHitbox Hitbox(Rectangle collider) => new PixelHitbox(collider.Width, collider.Height, topCornerCut: 2, bottomCornerCut: 1);

        public static PixelMoveSettings Settings(in DigPlayerComponent player) => new PixelMoveSettings
        {
            StepUp = player.StepHeight,
            AirStepUp = player.AirStepUp,
            AirStepMaxFallSpeed = 40f,
            SnapDown = player.SnapDown,
            CornerCorrection = player.CornerCorrection,
        };

        /// <summary>Top-left hitbox pixel for a position + collider offset.</summary>
        public static Point TopLeft(Vector2 position, Rectangle collider)
            => new Point((int)MathF.Floor(position.X + collider.X), (int)MathF.Floor(position.Y + collider.Y));

        public static bool IsGrounded(in DigWorldComponent world, Vector2 position, Rectangle collider)
            => PixelMover.IsGrounded(new DigSolidGrid(world), TopLeft(position, collider), Hitbox(collider));

        /// <summary>One frame: timers, run, jump, wall, gravity or rope, move, landing. Writes position (whole pixels) and velocity.</summary>
        public static DigMotionEvents Step(ref DigPlayerComponent p, ref Vector2 position, ref Vector2 velocity, Rectangle collider,
            in DigWorldComponent world, DigMotionInput input, float dt)
        {
            var events = new DigMotionEvents();
            var grid = new DigSolidGrid(world);
            var box = Hitbox(collider);
            var settings = Settings(p);

            // Whole-pixel position; any fraction moves into the remainder.
            var at = TopLeft(position, collider);
            p.Remainder += new Vector2(position.X + collider.X - at.X, position.Y + collider.Y - at.Y);

            // Terrain appeared inside the body (collapse, a bomb, a test): glide out, 2 px a frame at most.
            if (PixelMover.Unembed(grid, ref at, box, 8, 2, out bool buried))
            {
                events.Unembedded = true;
                events.Buried = buried;
                p.Remainder = Vector2.Zero;
                velocity *= 0.5f;
                position = new Vector2(at.X - collider.X, at.Y - collider.Y);
                p.LastVelocity = velocity;
                return events;
            }

            bool grounded = PixelMover.IsGrounded(grid, at, box);
            p.CoyoteTimer = grounded ? p.CoyoteTime : Math.Max(0f, p.CoyoteTimer - dt);
            p.JumpBufferTimer = input.JumpPressed ? p.JumpBufferTime : Math.Max(0f, p.JumpBufferTimer - dt);
            p.WallJumpLockTimer = Math.Max(0f, p.WallJumpLockTimer - dt);
            p.LandImpact = Math.Max(0f, p.LandImpact - dt * 4f);
            p.LandTimer = Math.Max(0f, p.LandTimer - dt);
            if (grounded || p.GrappleAttached || p.FallStartY > position.Y) p.FallStartY = position.Y;

            if (p.GrappleAttached)
                StepRope(ref p, ref velocity, at, box, input, dt, events);
            else
                StepPlatforming(ref p, ref velocity, grid, at, box, grounded, input, dt, ref events);
            if (p.IsWallSliding) p.FallStartY = position.Y; // a wall slide breaks the fall

            float speedBefore = velocity.Y;
            bool rising = velocity.Y < 0f;
            var move = PixelMover.Move(grid, ref at, ref p.Remainder, ref velocity, box, settings, grounded && !rising && !p.GrappleAttached, dt);
            events.Move = move;
            position = new Vector2(at.X - collider.X, at.Y - collider.Y);

            if (!grounded && move.Grounded)
            {
                events.Landed = true;
                events.LandingSpeed = Math.Max(0f, speedBefore);
                events.FallDistance = position.Y - p.FallStartY;
                p.FallStartY = position.Y;
                p.LandImpact = MathHelper.Clamp((events.LandingSpeed - 50f) / (p.MaxFallSpeed - 50f), 0f, 1f);
                if (p.LandImpact > 0.2f) p.LandTimer = 0.12f;
                p.JumpCutAvailable = false;
            }
            p.IsGrounded = move.Grounded;
            if (move.Grounded && velocity.Y > 0f) { velocity.Y = 0f; p.Remainder.Y = 0f; } // resting: no creeping fall speed
            if (move.HitCeiling) p.JumpCutAvailable = false;
            p.LastVelocity = velocity;
            p.IsDigging = p.DigActiveTimer > 0f;
            p.AnimState = Anim(p, velocity);
            return events;
        }

        private static void StepPlatforming(ref DigPlayerComponent p, ref Vector2 velocity, in DigSolidGrid grid, Point at, in PixelHitbox box,
            bool grounded, DigMotionInput input, float dt, ref DigMotionEvents events)
        {
            // Run: accelerate toward the input speed (turning is quicker than starting, stopping quicker still).
            float moveSpeed = p.MoveSpeed * (1f - Math.Clamp(p.LoadSlow, 0f, 0.9f)); // heavy pockets (hook 3): 0 = unloaded
            float target = input.MoveX * moveSpeed * (input.Drilling ? p.DrillMoveMultiplier : 1f);
            bool steering = MathF.Abs(input.MoveX) > 0.05f;
            float accel;
            if (grounded)
                accel = !steering ? p.Deceleration : (velocity.X != 0f && MathF.Sign(target) != MathF.Sign(velocity.X)) ? p.TurnAcceleration : p.Acceleration;
            else
                accel = !steering ? p.AirDeceleration : MathF.Abs(velocity.X) > moveSpeed && MathF.Sign(target) == MathF.Sign(velocity.X) ? p.AirDeceleration : p.AirAcceleration;
            if (p.WallJumpLockTimer > 0f) accel *= 0.35f; // the kick reads, then you can steer back to the same wall (SteamWorld Dig climbing)
            velocity.X = MoveTowards(velocity.X, target, accel * dt);
            if (steering) p.Facing = input.MoveX < 0f ? -1 : 1;

            // Walls: contact on either side (for the wall jump), sliding when pushing into one while falling.
            int left = PixelMover.WallContact(grid, at, box, -1), right = PixelMover.WallContact(grid, at, box, 1);
            int touching = right >= 3 ? 1 : left >= 3 ? -1 : 0;
            if (!grounded && touching != 0) { p.WallContactTimer = 0.08f; p.WallDirection = touching; }
            else p.WallContactTimer = Math.Max(0f, p.WallContactTimer - dt);
            int pushing = input.MoveX > 0.05f ? 1 : input.MoveX < -0.05f ? -1 : 0;
            p.IsWallSliding = !grounded && pushing != 0 && pushing == touching && velocity.Y > 0f && !input.Down;

            // Jump (buffered; coyote after walking off a ledge), else a wall jump.
            if (p.JumpBufferTimer > 0f)
            {
                if (grounded || p.CoyoteTimer > 0f)
                {
                    velocity.Y = -p.JumpSpeed * (1f - Math.Clamp(p.LoadJumpLoss, 0f, 0.9f));
                    p.JumpBufferTimer = 0f;
                    p.CoyoteTimer = 0f;
                    p.JumpCutAvailable = true;
                    events.Jumped = true;
                }
                else if (p.WallContactTimer > 0f && p.WallDirection != 0)
                {
                    velocity.Y = -p.WallJumpSpeedY * (1f - Math.Clamp(p.LoadJumpLoss, 0f, 0.9f));
                    velocity.X = -p.WallDirection * p.WallJumpSpeedX;
                    p.Facing = -p.WallDirection;
                    p.WallJumpLockTimer = p.WallJumpLockTime;
                    p.WallContactTimer = 0f;
                    p.JumpBufferTimer = 0f;
                    p.JumpCutAvailable = true;
                    p.IsWallSliding = false;
                    events.Jumped = true;
                    events.WallJumped = true;
                }
            }

            // Variable height: let go early and the jump is cut.
            if (p.JumpCutAvailable && !input.JumpHeld && velocity.Y < 0f)
            {
                velocity.Y *= p.JumpCutMultiplier;
                p.JumpCutAvailable = false;
            }
            if (velocity.Y >= 0f) p.JumpCutAvailable = false;

            float gravity = p.Gravity;
            if (velocity.Y > 0f) gravity *= p.FallGravityMultiplier;
            else if (input.JumpHeld && MathF.Abs(velocity.Y) < p.ApexThreshold) gravity *= p.ApexGravityMultiplier;
            velocity.Y = Math.Min(velocity.Y + gravity * dt, p.MaxFallSpeed);
            if (p.IsWallSliding) velocity.Y = Math.Min(velocity.Y, p.WallSlideSpeed);
        }

        /// <summary>Grapple: gravity + swing input, the rope reels in (down = let out) and holds the player on a circle round the anchor.</summary>
        private static void StepRope(ref DigPlayerComponent p, ref Vector2 velocity, Point at, in PixelHitbox box, DigMotionInput input, float dt, DigMotionEvents events)
        {
            var center = new Vector2(at.X + box.Width / 2f, at.Y + box.Height / 2f);
            p.GrappleLength = input.Down
                ? p.GrappleLength + p.GrappleReelSpeed * 0.4f * dt
                : Math.Max(p.GrappleMinLength, p.GrappleLength - p.GrappleReelSpeed * dt);
            velocity.Y += p.Gravity * dt;
            velocity.X += input.MoveX * p.GrappleSwingAcceleration * dt;
            if (MathF.Abs(input.MoveX) > 0.05f) p.Facing = input.MoveX < 0f ? -1 : 1;

            Vector2 toAnchor = p.GrappleAnchor - center;
            float distance = toAnchor.Length();
            if (distance > 0.001f)
            {
                Vector2 n = toAnchor / distance;
                float radial = Vector2.Dot(velocity, n); // + toward the anchor
                if (distance > p.GrappleLength)
                {
                    float needed = Math.Min((distance - p.GrappleLength) / Math.Max(dt, 1f / 120f), p.GrappleMaxSpeed); // taut: back on the circle this frame
                    if (radial < needed) velocity += n * (needed - radial);
                }
            }
            if (velocity.LengthSquared() > p.GrappleMaxSpeed * p.GrappleMaxSpeed)
                velocity = Vector2.Normalize(velocity) * p.GrappleMaxSpeed;
            p.IsWallSliding = false;
        }

        private static DigPlayerAnim Anim(in DigPlayerComponent p, Vector2 velocity)
        {
            if (p.GrappleAttached) return DigPlayerAnim.Grapple;
            if (p.DigActiveTimer > 0f) return p.SelectedTool == DigToolType.Drill ? DigPlayerAnim.Drill : DigPlayerAnim.Dig;
            if (p.IsWallSliding) return DigPlayerAnim.WallSlide;
            if (!p.IsGrounded) return velocity.Y < 0f ? DigPlayerAnim.Jump : DigPlayerAnim.Fall;
            if (p.LandTimer > 0f) return DigPlayerAnim.Land;
            return MathF.Abs(velocity.X) > 4f ? DigPlayerAnim.Run : DigPlayerAnim.Idle;
        }

        public static float MoveTowards(float value, float target, float maxDelta)
        {
            if (MathF.Abs(target - value) <= maxDelta) return target;
            return value + MathF.Sign(target - value) * maxDelta;
        }
    }
}
