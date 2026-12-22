using System;
using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.SideScroller.Systems
{
    /// <summary>
    /// SWIM rules: in water, move in any direction at <see cref="SideSwimComponent.Speed"/>; no input drifts up; at the
    /// surface jump climbs out. Leaving the water returns to plain motion.
    /// </summary>
    public static class SideSwim
    {
        public static void Enter(ref SideScrollerBodyComponent body, ref SideMoveStateComponent state, in SideSwimComponent swim)
        {
            SideMoves.SetMove(ref state, SideMove.Swim);
            body.Velocity *= swim.EntryDamping;
            body.Rising = false;
            state.Events |= SideMoveEvents.SwimEnter;
        }

        public static void Step(ref SideScrollerBodyComponent body, in SideScrollerIntentComponent intent, in SideMoveIntentComponent moves,
            in SideScrollerTuning tuning, ref SideMoveStateComponent state, in SideSwimComponent swim, TileCollisionMap map, ISideScrollerEnvironment env, float dt)
        {
            bool inWater = env != null && SideMoves.WaterAtCenter(env, body);
            bool headOut = env == null || !env.IsWater(body.Pixel.X + body.Box.Width / 2, body.Pixel.Y + 2);
            if (!inWater)
            {
                SideMoves.SetMove(ref state, SideMove.None);
                state.Events |= SideMoveEvents.SwimExit;
                if (intent.JumpHeld && body.Velocity.Y < 0f) JumpOut(ref body, tuning, swim);
                SideMoves.MoveBody(ref body, map, dt, allowGroundSnap: false);
                return;
            }
            if (intent.JumpPressed && headOut)
            {
                SideMoves.SetMove(ref state, SideMove.None);
                state.Events |= SideMoveEvents.SwimExit;
                JumpOut(ref body, tuning, swim);
                SideMoves.MoveBody(ref body, map, dt, allowGroundSnap: false);
                body.Events |= SideScrollerEvents.Jumped;
                return;
            }
            float mx = Math.Clamp(intent.MoveX, -1f, 1f);
            if (Math.Abs(mx) > .3f) body.Facing = Math.Sign(mx);
            var want = new Vector2(mx, Math.Clamp(moves.MoveY, -1f, 1f));
            if (intent.JumpHeld && want.Y > -.1f) want.Y = -1f;
            var target = want * swim.Speed;
            if (Math.Abs(want.Y) < .1f) target.Y = headOut ? 0f : -swim.Buoyancy;
            body.Velocity = new Vector2(
                SideScrollerMotion.Approach(body.Velocity.X, target.X, swim.Acceleration * dt),
                SideScrollerMotion.Approach(body.Velocity.Y, target.Y, swim.Acceleration * dt));
            // Don't bob out of the surface on buoyancy alone.
            if (headOut && body.Velocity.Y < 0f && !intent.JumpHeld && want.Y >= -.1f) body.Velocity.Y = 0f;
            SideMoves.MoveBody(ref body, map, dt, allowGroundSnap: false);
        }

        private static void JumpOut(ref SideScrollerBodyComponent body, in SideScrollerTuning tuning, in SideSwimComponent swim)
        {
            body.Velocity.Y = -tuning.JumpSpeed * swim.JumpMultiplier;
            body.Rising = true;
            body.BufferTimer = 0f;
            body.CoyoteTimer = 0f;
            body.Remainder.Y = 0f;
        }
    }
}
