using System;
using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.SideScroller.Systems
{
    /// <summary>
    /// DASH rules, one per air time (landing gives it back; so can a wall jump or <see cref="Refresh"/>).
    /// <list type="bullet">
    /// <item><see cref="SideDashShape.Burst"/>: straight at <see cref="SideDashComponent.Speed"/> for
    /// <see cref="SideDashComponent.Time"/> seconds, no gravity.</item>
    /// <item><see cref="SideDashShape.Lunge"/>: a forward lunge with a small hop and floaty gravity (the standard motion
    /// step with a changed tuning, so walls and landings stay identical) until it lands or hits a wall. Holding against
    /// it brakes. With a <see cref="SideSlideComponent"/> the landing turns into a slide (a jump just before = slide hop).</item>
    /// </list>
    /// Running into a wall ends it and reports the pixel just past the wall (<see cref="SideMoveStateComponent.DashWallPoint"/>).
    /// </summary>
    public static class SideDash
    {
        public static bool CanStart(in SideScrollerBodyComponent body, in SideMoveStateComponent state, in SideDashComponent dash) =>
            state.DashCooldown <= 0f && !body.WallSliding && (body.Grounded ? !dash.AirOnly : !state.AirDashUsed);

        public static void Start(ref SideScrollerBodyComponent body, in SideScrollerIntentComponent intent, ref SideMoveStateComponent state, in SideDashComponent dash)
        {
            SideMoves.SetMove(ref state, SideMove.Dash);
            state.Direction = SideMoves.InputDirection(intent, body);
            body.Facing = state.Direction;
            if (!body.Grounded) state.AirDashUsed = true;
            body.Rising = false;
            state.Events |= SideMoveEvents.DashStart;
            if (dash.Shape == SideDashShape.Lunge)
            {
                state.DashCooldown = dash.Cooldown;
                int dir = state.Direction;
                body.Velocity.X = dir * Math.Max(dir * body.Velocity.X, dash.Speed);
                body.Velocity.Y = dash.Lift;
            }
            else state.DashCooldown = dash.Cooldown + dash.Time;
        }

        public static void Step(ref SideScrollerBodyComponent body, in SideScrollerIntentComponent intent, in SideScrollerTuning tuning, ref SideMoveStateComponent state,
            in SideDashComponent dash, in SideMoveSet set, TileCollisionMap map, float dt)
        {
            if (dash.Shape == SideDashShape.Lunge) { StepLunge(ref body, intent, tuning, ref state, dash, set, map, dt); return; }

            body.Velocity = new Vector2(state.Direction * dash.Speed, 0f);
            var result = SideMoves.MoveBody(ref body, map, dt, allowGroundSnap: body.Grounded);
            if (result.HitWall)
            {
                HitWall(ref body, ref state);
                body.Velocity = Vector2.Zero;
                return;
            }
            if (state.MoveTime >= dash.Time)
            {
                SideMoves.SetMove(ref state, SideMove.None);
                body.Velocity = new Vector2(state.Direction * tuning.RunSpeed * 1.1f, 0f);
            }
        }

        private static void StepLunge(ref SideScrollerBodyComponent body, in SideScrollerIntentComponent intent, in SideScrollerTuning t, ref SideMoveStateComponent state,
            in SideDashComponent dash, in SideMoveSet set, TileCollisionMap map, float dt)
        {
            float input = SideMoves.DeadZoned(intent.MoveX);
            var t2 = t;
            t2.AirDeceleration = dash.Drag;
            t2.AirAcceleration = dash.Brake;
            t2.Gravity = t.Gravity * dash.GravityScale;
            t2.FallGravityMultiplier = 1f;
            t2.ApexGravityMultiplier = 1f;
            t2.MaxFallSpeed = dash.MaxFall;
            t2.HeldJumpMaxFall = 0f;
            t2.AirJumps = 0;
            t2.WallJump = false;
            t2.WallSlide = false;
            t2.CoyoteTime = 0f;
            if (intent.JumpPressed && set.Slide.HasValue) state.HopBufferTimer = set.Slide.Value.HopBuffer;
            var i2 = new SideScrollerIntentComponent { MoveX = input == -state.Direction ? input : state.Direction * Math.Abs(input), JumpHeld = intent.JumpHeld };
            body.BufferTimer = 0f;
            body.CoyoteTimer = 0f;
            SideScrollerMotion.Step(ref body, i2, t2, map, dt);
            body.Facing = state.Direction;
            if (body.Grounded)
            {
                if (set.Slide.HasValue)
                {
                    SideMoves.SetMove(ref state, SideMove.Slide);
                    state.Events |= SideMoveEvents.SlideStart;
                    if (state.HopBufferTimer > 0f) SideSlide.Hop(ref body, ref state, t, set.Slide.Value);
                }
                else SideMoves.SetMove(ref state, SideMove.None);
                if (state.Move != SideMove.Dash) state.AirDashUsed = false;
            }
            else if (body.Has(SideScrollerEvents.HitWall)) HitWall(ref body, ref state);
        }

        private static void HitWall(ref SideScrollerBodyComponent body, ref SideMoveStateComponent state)
        {
            int x = state.Direction > 0 ? body.Pixel.X + body.Box.Width : body.Pixel.X - 1;
            state.DashWallPoint = new Point(x, body.Pixel.Y + body.Box.Height / 2);
            state.Events |= SideMoveEvents.DashHitWall;
            SideMoves.SetMove(ref state, SideMove.None);
        }

        /// <summary>Gives the air dash back in mid-air with a small pop up (a game calls it when the body catches its thrown partner, bounces...).</summary>
        public static void Refresh(ref SideScrollerBodyComponent body, ref SideMoveStateComponent state, in SideDashComponent dash)
        {
            state.AirDashUsed = false;
            state.AirRefreshes++;
            if (state.Move == SideMove.Dash) SideMoves.SetMove(ref state, SideMove.None);
            body.Velocity.Y = Math.Min(body.Velocity.Y, -dash.RefreshPopSpeed);
            body.Rising = false;
            body.Grounded = false;
            state.Events |= SideMoveEvents.DashRefreshed;
        }
    }
}
