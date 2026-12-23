using System;
using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Data;

namespace ECS_Base.Mechanics.SideScroller.Systems
{
    /// <summary>
    /// SLIDE rules: a belly slide that slows by <see cref="SideSlideComponent.Friction"/> and ends below
    /// <see cref="SideSlideComponent.MinSpeed"/>, at a wall, or off a ledge (a normal fall that keeps the speed and gives
    /// the air dash back). Jump during it = SLIDE HOP (keeps and boosts the speed). Holding back brakes.
    /// </summary>
    public static class SideSlide
    {
        public static void Start(ref SideScrollerBodyComponent body, in SideScrollerIntentComponent intent, ref SideMoveStateComponent state, in SideSlideComponent slide)
        {
            SideMoves.SetMove(ref state, SideMove.Slide);
            int dir = SideMoves.InputDirection(intent, body);
            state.Direction = dir;
            body.Facing = dir;
            body.Velocity.X = dir * Math.Max(dir * body.Velocity.X, slide.GroundSpeed);
            state.Events |= SideMoveEvents.SlideStart;
        }

        public static void Step(ref SideScrollerBodyComponent body, in SideScrollerIntentComponent intent, in SideScrollerTuning t, ref SideMoveStateComponent state,
            in SideSlideComponent slide, TileCollisionMap map, float dt)
        {
            if (!body.Grounded)
            {
                End(ref state, giveDashBack: true);
                SideScrollerMotion.Step(ref body, intent, t, map, dt);
                return;
            }
            if (intent.JumpPressed || state.HopBufferTimer > 0f)
            {
                Hop(ref body, ref state, t, slide);
                var air = intent;
                air.JumpPressed = false;
                SideScrollerMotion.Step(ref body, air, t, map, dt);
                return;
            }
            float input = SideMoves.DeadZoned(intent.MoveX);
            var t2 = t;
            t2.GroundDeceleration = slide.Friction;
            t2.GroundAcceleration = slide.Friction;
            t2.TurnAcceleration = slide.Friction * 3f;
            var i2 = new SideScrollerIntentComponent { MoveX = Math.Sign(input) == -state.Direction ? input : 0f, JumpHeld = intent.JumpHeld };
            body.BufferTimer = 0f;
            SideScrollerMotion.Step(ref body, i2, t2, map, dt);
            body.Facing = state.Direction;
            bool slow = Math.Abs(body.Velocity.X) < slide.MinSpeed || Math.Sign(body.Velocity.X) != state.Direction;
            if (!body.Grounded) End(ref state, giveDashBack: true);
            else if (slow || body.Has(SideScrollerEvents.HitWall)) End(ref state, giveDashBack: false);
        }

        /// <summary>Jump out of the slide: keeps and boosts the speed, gives the air dash back.</summary>
        public static void Hop(ref SideScrollerBodyComponent body, ref SideMoveStateComponent state, in SideScrollerTuning t, in SideSlideComponent slide)
        {
            float speed = Math.Clamp(Math.Abs(body.Velocity.X) * slide.HopBoost, t.RunSpeed, slide.HopMaxX);
            body.Velocity.X = state.Direction * speed;
            body.Velocity.Y = -slide.HopSpeedY;
            SideMoves.Launch(ref body);
            state.HopBufferTimer = 0f;
            state.AirDashUsed = false;
            SideMoves.SetMove(ref state, SideMove.None);
            state.Events |= SideMoveEvents.SlideHop;
        }

        private static void End(ref SideMoveStateComponent state, bool giveDashBack)
        {
            SideMoves.SetMove(ref state, SideMove.None);
            if (giveDashBack) state.AirDashUsed = false;
            state.Events |= SideMoveEvents.SlideEnd;
        }
    }
}
