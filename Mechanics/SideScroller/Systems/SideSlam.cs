using System;
using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.SideScroller.Systems
{
    /// <summary>
    /// SLAM rules (a ground pound): in the air, hang still for <see cref="SideSlamComponent.Windup"/>, then drop at
    /// <see cref="SideSlamComponent.Speed"/> until landing; reports the pixel under the feet
    /// (<see cref="SideMoveStateComponent.SlamPoint"/>), so a game can break the floor or shake critters off. With a
    /// <see cref="SideSlamComponent.JumpWindow"/> the landing holds the body for <see cref="SideSlamComponent.Recover"/>
    /// and a jump in the window (or buffered just before landing) is a SLAM JUMP.
    /// </summary>
    public static class SideSlam
    {
        public static bool CanStart(in SideScrollerBodyComponent body, in SideSlamComponent slam) =>
            !body.Grounded && !body.WallSliding && body.AirTime >= slam.MinAirTime;

        public static void Start(ref SideScrollerBodyComponent body, ref SideMoveStateComponent state)
        {
            SideMoves.SetMove(ref state, SideMove.Slam);
            body.Velocity = Vector2.Zero;
            body.Rising = false;
            body.Events = SideScrollerEvents.None;
            state.Events |= SideMoveEvents.SlamStart;
        }

        public static void Step(ref SideScrollerBodyComponent body, in SideScrollerIntentComponent intent, in SideScrollerTuning t, ref SideMoveStateComponent state,
            in SideSlamComponent slam, TileCollisionMap map, float dt)
        {
            if (state.MoveTime < slam.Windup)
            {
                body.Velocity = Vector2.Zero;
                body.ExternalAcceleration = Vector2.Zero;
                body.Events = SideScrollerEvents.None;
                body.AirTime += dt;
                if (intent.JumpPressed) state.HopBufferTimer = 0f; // no buffered jump out of the hang
                return;
            }

            // The drop: straight down at a constant speed, no steering.
            if (intent.JumpPressed && slam.JumpWindow > 0f) state.HopBufferTimer = slam.JumpBuffer;
            body.ExternalAcceleration = Vector2.Zero;
            body.Velocity = new Vector2(0f, Math.Max(body.Velocity.Y, slam.Speed) + slam.Acceleration * dt);
            SideMoves.MoveBody(ref body, map, dt, allowGroundSnap: false);
            if (!body.Grounded) return;

            state.SlamPoint = new Point(body.Pixel.X + body.Box.Width / 2, body.Pixel.Y + body.Box.Height);
            state.Events |= SideMoveEvents.SlamLand;
            state.AirDashUsed = false;
            body.LandingSpeed = Math.Max(body.LandingSpeed, slam.Speed);
            body.Velocity = Vector2.Zero;
            if (slam.JumpWindow > 0f || slam.Recover > 0f)
            {
                SideMoves.SetMove(ref state, SideMove.SlamLand);
                state.SlamJumpTimer = slam.JumpWindow;
            }
            else SideMoves.SetMove(ref state, SideMove.None);
        }

        /// <summary>The landing: stuck for the recovery, a jump in the window is the slam jump.</summary>
        public static void StepLand(ref SideScrollerBodyComponent body, in SideScrollerIntentComponent intent, in SideScrollerTuning t, ref SideMoveStateComponent state,
            in SideSlamComponent slam, TileCollisionMap map, float dt)
        {
            if ((intent.JumpPressed || state.HopBufferTimer > 0f) && state.SlamJumpTimer > 0f && body.Grounded)
            {
                body.Velocity.Y = -slam.JumpSpeed;
                SideMoves.Launch(ref body);
                state.HopBufferTimer = 0f;
                state.SlamJumpTimer = 0f;
                SideMoves.SetMove(ref state, SideMove.None);
                state.Events |= SideMoveEvents.SlamJump;
                var air = intent;
                air.JumpPressed = false;
                SideScrollerMotion.Step(ref body, air, t, map, dt);
                return;
            }
            float input = SideMoves.DeadZoned(intent.MoveX);
            var i2 = new SideScrollerIntentComponent { MoveX = state.MoveTime >= slam.Recover ? input : 0f, JumpHeld = intent.JumpHeld };
            body.BufferTimer = 0f;
            SideScrollerMotion.Step(ref body, i2, t, map, dt);
            if (!body.Grounded || state.MoveTime >= Math.Max(slam.JumpWindow, slam.Recover)) SideMoves.SetMove(ref state, SideMove.None);
        }
    }
}
