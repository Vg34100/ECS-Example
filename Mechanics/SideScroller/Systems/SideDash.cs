using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.SideScroller.Systems
{
    /// <summary>
    /// DASH rules: a straight burst at <see cref="SideDashComponent.Speed"/> for <see cref="SideDashComponent.Time"/>
    /// seconds, no gravity, one per airtime. Running into a wall ends it and reports the pixel just past the wall
    /// (<see cref="SideMoveStateComponent.DashWallPoint"/>), so a game can break what it hit.
    /// </summary>
    public static class SideDash
    {
        public static bool CanStart(in SideScrollerBodyComponent body, in SideMoveStateComponent state) =>
            state.DashCooldown <= 0f && (body.Grounded || !state.AirDashUsed);

        public static void Start(ref SideScrollerBodyComponent body, in SideScrollerIntentComponent intent, ref SideMoveStateComponent state, in SideDashComponent dash)
        {
            SideMoves.SetMove(ref state, SideMove.Dash);
            state.Direction = intent.MoveX > .3f ? 1 : intent.MoveX < -.3f ? -1 : body.Facing;
            body.Facing = state.Direction;
            if (!body.Grounded) state.AirDashUsed = true;
            state.DashCooldown = dash.Cooldown + dash.Time;
            body.Rising = false;
            state.Events |= SideMoveEvents.DashStart;
        }

        public static void Step(ref SideScrollerBodyComponent body, in SideScrollerTuning tuning, ref SideMoveStateComponent state, in SideDashComponent dash,
            TileCollisionMap map, float dt)
        {
            body.Velocity = new Vector2(state.Direction * dash.Speed, 0f);
            var result = SideMoves.MoveBody(ref body, map, dt, allowGroundSnap: body.Grounded);
            if (result.HitWall)
            {
                int x = state.Direction > 0 ? body.Pixel.X + body.Box.Width : body.Pixel.X - 1;
                state.DashWallPoint = new Point(x, body.Pixel.Y + body.Box.Height / 2);
                state.Events |= SideMoveEvents.DashHitWall;
                SideMoves.SetMove(ref state, SideMove.None);
                body.Velocity = Vector2.Zero;
                return;
            }
            if (state.MoveTime >= dash.Time)
            {
                SideMoves.SetMove(ref state, SideMove.None);
                body.Velocity = new Vector2(state.Direction * tuning.RunSpeed * 1.1f, 0f);
            }
        }
    }
}
