using System;
using ECS_Base.Mechanics.PixelTerrain.Data;
using ECS_Base.Mechanics.PixelTerrain.Systems;
using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Data;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.SideScroller.Systems
{
    /// <summary>The move add-ons one body owns this frame (null = not owned).</summary>
    public struct SideMoveSet
    {
        public SideClimbComponent? Climb;
        public SideGlideComponent? Glide;
        public SideDashComponent? Dash;
        public SideSlamComponent? Slam;
        public SideSwimComponent? Swim;
        public SideSlideComponent? Slide;
    }

    /// <summary>
    /// One frame of a side-scroller body with move add-ons (pure, testable): water entry, then the current move
    /// (<see cref="SideClimb"/>, <see cref="SideGlide"/>, <see cref="SideDash"/>, <see cref="SideSlam"/>,
    /// <see cref="SideSwim"/>), falling back to <see cref="SideScrollerMotion.Step"/> for plain running and jumping.
    /// Stamina comes back on the ground and in water. Hazards and cold water only raise events: the game decides.
    /// </summary>
    public static class SideMoves
    {
        public static void Step(ref SideScrollerBodyComponent body, in SideScrollerIntentComponent intent, in SideMoveIntentComponent moves,
            in SideScrollerTuning tuning, ref SideMoveStateComponent state, in SideMoveSet set, ref StaminaComponent stamina,
            TileCollisionMap map, ISideScrollerEnvironment env, float dt)
        {
            state.Events = SideMoveEvents.None;
            if (dt <= 0f) { body.Events = SideScrollerEvents.None; return; }
            state.MoveTime += dt;
            state.RegrabTimer = Math.Max(0f, state.RegrabTimer - dt);
            state.DashCooldown = Math.Max(0f, state.DashCooldown - dt);
            state.HopBufferTimer = Math.Max(0f, state.HopBufferTimer - dt);
            state.SlamJumpTimer = Math.Max(0f, state.SlamJumpTimer - dt);

            if (env != null && WaterAtCenter(env, body) && state.Move != SideMove.Swim)
            {
                if (set.Swim.HasValue) SideSwim.Enter(ref body, ref state, set.Swim.Value);
                else state.Events |= SideMoveEvents.ColdWater;
            }

            switch (state.Move)
            {
                case SideMove.Climb when set.Climb.HasValue:
                    SideClimb.Step(ref body, intent, moves, tuning, ref state, set.Climb.Value, ref stamina, map, dt);
                    break;
                case SideMove.Vault when set.Climb.HasValue:
                    SideClimb.Vault(ref body, tuning, ref state, set.Climb.Value, map, dt);
                    break;
                case SideMove.Dash when set.Dash.HasValue:
                    if (moves.SlamPressed && set.Slam.HasValue && set.Slam.Value.FromDash && SideSlam.CanStart(body, set.Slam.Value))
                    {
                        SideSlam.Start(ref body, ref state);
                        SideSlam.Step(ref body, intent, tuning, ref state, set.Slam.Value, map, dt);
                    }
                    else SideDash.Step(ref body, intent, tuning, ref state, set.Dash.Value, set, map, dt);
                    break;
                case SideMove.Slam when set.Slam.HasValue:
                    SideSlam.Step(ref body, intent, tuning, ref state, set.Slam.Value, map, dt);
                    break;
                case SideMove.SlamLand when set.Slam.HasValue:
                    SideSlam.StepLand(ref body, intent, tuning, ref state, set.Slam.Value, map, dt);
                    break;
                case SideMove.Slide when set.Slide.HasValue:
                    SideSlide.Step(ref body, intent, tuning, ref state, set.Slide.Value, map, dt);
                    break;
                case SideMove.Swim when set.Swim.HasValue:
                    SideSwim.Step(ref body, intent, moves, tuning, ref state, set.Swim.Value, map, env, dt);
                    break;
                default:
                    Normal(ref body, intent, moves, tuning, ref state, set, ref stamina, map, env, dt);
                    break;
            }

            if (body.Grounded) { state.AirDashUsed = false; state.AirRefreshes = 0; }

            // Stamina comes back on the ground and in water, after a short delay.
            if ((body.Grounded || state.Move == SideMove.Swim) && state.Move != SideMove.Climb)
            {
                if (stamina.RechargeDelayTimer > 0f) stamina.RechargeDelayTimer -= dt;
                else stamina.CurrentStamina = Math.Min(stamina.TotalMaxStamina, stamina.CurrentStamina + stamina.RechargeRatePerSecond * dt);
                state.StaminaEmptyNoted = false;
            }

            if (env != null && TouchesHazard(env, body)) state.Events |= SideMoveEvents.Hazard;
        }

        /// <summary>Plain motion (or gliding), plus the presses that start the other moves.</summary>
        private static void Normal(ref SideScrollerBodyComponent body, in SideScrollerIntentComponent intent, in SideMoveIntentComponent moves,
            in SideScrollerTuning tuning, ref SideMoveStateComponent state, in SideMoveSet set, ref StaminaComponent stamina,
            TileCollisionMap map, ISideScrollerEnvironment env, float dt)
        {
            if (state.Move != SideMove.Glide) state.Move = SideMove.None;

            if (moves.SlamPressed && set.Slam.HasValue && SideSlam.CanStart(body, set.Slam.Value))
            {
                SideSlam.Start(ref body, ref state);
                SideSlam.Step(ref body, intent, tuning, ref state, set.Slam.Value, map, dt);
                return;
            }
            if (moves.DashPressed && body.Grounded && set.Slide.HasValue)
            {
                SideSlide.Start(ref body, intent, ref state, set.Slide.Value);
                SideSlide.Step(ref body, intent, tuning, ref state, set.Slide.Value, map, dt);
                return;
            }
            if (moves.DashPressed && set.Dash.HasValue && SideDash.CanStart(body, state, set.Dash.Value))
            {
                SideDash.Start(ref body, intent, ref state, set.Dash.Value);
                SideDash.Step(ref body, intent, tuning, ref state, set.Dash.Value, set, map, dt);
                return;
            }

            var t = tuning;
            bool gliding = set.Glide.HasValue && SideGlide.Update(ref body, intent, ref state, set.Glide.Value, env, ref t);
            SideScrollerMotion.Step(ref body, intent, t, map, dt);
            if (gliding) SideGlide.AfterStep(ref body, ref state, set.Glide.Value, env);
            // A jump this frame ends the glide (the next frames decide again).
            if (body.Has(SideScrollerEvents.Jumped) && state.Move == SideMove.Glide) SetMove(ref state, SideMove.None);
            if (body.Has(SideScrollerEvents.WallJumped) && set.Dash.HasValue && set.Dash.Value.RefreshOnWallJump) state.AirDashUsed = false;

            if (set.Climb.HasValue) SideClimb.TryGrab(ref body, intent, moves, ref state, set.Climb.Value, stamina, map);
        }

        // ------------------------------------------------------------------ shared helpers

        public static void SetMove(ref SideMoveStateComponent state, SideMove move)
        {
            state.Move = move;
            state.MoveTime = 0f;
        }

        /// <summary>Ends whatever move is running (hurt, respawn, a stomp bounce, a cutscene).</summary>
        public static void Cancel(ref SideMoveStateComponent state)
        {
            SetMove(ref state, SideMove.None);
            state.HopBufferTimer = 0f;
            state.SlamJumpTimer = 0f;
        }

        /// <summary>The same dead zone as <see cref="SideScrollerMotion.Step"/>.</summary>
        public static float DeadZoned(float moveX)
        {
            float input = Math.Clamp(moveX, -1f, 1f);
            return Math.Abs(input) < 0.2f ? 0f : input;
        }

        /// <summary>Direction a move starts in: the held direction, else the facing.</summary>
        public static int InputDirection(in SideScrollerIntentComponent intent, in SideScrollerBodyComponent body)
        {
            int dir = Math.Sign(DeadZoned(intent.MoveX));
            return dir != 0 ? dir : (body.Facing >= 0 ? 1 : -1);
        }

        /// <summary>Leaves the ground with the velocity already set (move-made jumps).</summary>
        public static void Launch(ref SideScrollerBodyComponent body)
        {
            body.Grounded = false;
            body.Rising = true;
            body.CoyoteTimer = 0f;
            body.BufferTimer = 0f;
            body.Remainder.Y = 0f;
        }

        /// <summary>
        /// Moves a body by its velocity through <see cref="PixelMover"/> (for the add-on moves that set the velocity
        /// themselves), then updates Grounded and the motion events like <see cref="SideScrollerMotion.Step"/> does.
        /// </summary>
        public static PixelMoveResult MoveBody(ref SideScrollerBodyComponent body, TileCollisionMap map, float dt, bool allowGroundSnap)
        {
            body.Events = SideScrollerEvents.None;
            body.WasGrounded = body.Grounded;
            float fall = body.Velocity.Y;
            var grid = new SideScrollerGrid(map, body.Pixel.Y + body.Box.Height - 1, body.DropTimer > 0f || body.Velocity.Y < 0f);
            var result = PixelMover.Move(grid, ref body.Pixel, ref body.Remainder, ref body.Velocity, body.Box, SideScrollerMotion.MoveSettings, allowGroundSnap, dt);
            if (result.HitCeiling) body.Events |= SideScrollerEvents.HitHead;
            if (result.HitWall) body.Events |= SideScrollerEvents.HitWall;
            var after = new SideScrollerGrid(map, body.Pixel.Y + body.Box.Height - 1, body.DropTimer > 0f);
            body.Grounded = body.Velocity.Y >= 0f && PixelMover.IsGrounded(after, body.Pixel, body.Box);
            if (body.Grounded)
            {
                body.AirTime = 0f;
                body.AirJumpsUsed = 0;
                if (!body.WasGrounded) { body.Events |= SideScrollerEvents.Landed; body.LandingSpeed = Math.Max(0f, fall); }
            }
            else
            {
                body.AirTime += dt;
                if (body.WasGrounded) body.Events |= SideScrollerEvents.LeftGround;
            }
            return result;
        }

        /// <summary>Solid pixels (walls only, no one-way) in the column beside the body, split into its upper and lower half.</summary>
        public static void ColumnBeside(TileCollisionMap map, in SideScrollerBodyComponent body, int dir, out int upper, out int lower)
        {
            var walls = new SideScrollerGrid(map, int.MaxValue, true);
            int x = dir < 0 ? body.Pixel.X - 1 : body.Pixel.X + body.Box.Width;
            int half = body.Box.Height / 2;
            upper = lower = 0;
            for (int y = 1; y < body.Box.Height - 2; y++)
            {
                if (!walls.IsSolid(x, body.Pixel.Y + y)) continue;
                if (y < half) upper++; else lower++;
            }
        }

        public static bool WaterAtCenter(ISideScrollerEnvironment env, in SideScrollerBodyComponent body) =>
            env.IsWater(body.Pixel.X + body.Box.Width / 2, body.Pixel.Y + body.Box.Height / 2);

        public static bool UpdraftAtCenter(ISideScrollerEnvironment env, in SideScrollerBodyComponent body) =>
            env != null && env.IsUpdraft(body.Pixel.X + body.Box.Width / 2, body.Pixel.Y + body.Box.Height / 2);

        /// <summary>Hazard pixels inside the body (sampled every 2 px, corners left out).</summary>
        public static bool TouchesHazard(ISideScrollerEnvironment env, in SideScrollerBodyComponent body)
        {
            for (int y = 1; y < body.Box.Height; y += 2)
                for (int x = 1; x < body.Box.Width - 1; x += 2)
                    if (env.IsHazard(body.Pixel.X + x, body.Pixel.Y + y)) return true;
            return false;
        }

        public static void Spend(ref StaminaComponent stamina, float amount, float delay)
        {
            stamina.CurrentStamina = Math.Max(0f, stamina.CurrentStamina - amount);
            stamina.RechargeDelayTimer = delay;
        }
    }
}

namespace ECS_Base.Mechanics.SideScroller.Systems
{
    public static class SideScrollerBodyExtensions
    {
        /// <summary>Bottom-center of the hitbox (where the body stands).</summary>
        public static Microsoft.Xna.Framework.Vector2 Feet(this in SideScrollerBodyComponent body) =>
            new Microsoft.Xna.Framework.Vector2(body.Pixel.X + body.Box.Width * .5f, body.Pixel.Y + body.Box.Height);
    }
}
