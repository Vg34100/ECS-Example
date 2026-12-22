using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.SideScroller.Systems
{
    /// <summary>
    /// SLAM rules: in the air, hang still for <see cref="SideSlamComponent.Windup"/>, then drop at
    /// <see cref="SideSlamComponent.Speed"/> until landing; reports the pixel under the feet
    /// (<see cref="SideMoveStateComponent.SlamPoint"/>), so a game can break the floor or shake critters off.
    /// </summary>
    public static class SideSlam
    {
        public static void Start(ref SideScrollerBodyComponent body, ref SideMoveStateComponent state)
        {
            SideMoves.SetMove(ref state, SideMove.Slam);
            body.Velocity = Vector2.Zero;
            body.Rising = false;
            body.Events = SideScrollerEvents.None;
            state.Events |= SideMoveEvents.SlamStart;
        }

        public static void Step(ref SideScrollerBodyComponent body, ref SideMoveStateComponent state, in SideSlamComponent slam, TileCollisionMap map, float dt)
        {
            if (state.MoveTime < slam.Windup) { body.Velocity = Vector2.Zero; body.Events = SideScrollerEvents.None; return; }
            body.Velocity = new Vector2(0f, slam.Speed);
            SideMoves.MoveBody(ref body, map, dt, allowGroundSnap: false);
            if (body.Grounded)
            {
                state.SlamPoint = new Point(body.Pixel.X + body.Box.Width / 2, body.Pixel.Y + body.Box.Height);
                state.Events |= SideMoveEvents.SlamLand;
                body.LandingSpeed = slam.Speed;
                SideMoves.SetMove(ref state, SideMove.None);
                body.Velocity = Vector2.Zero;
            }
        }
    }
}
