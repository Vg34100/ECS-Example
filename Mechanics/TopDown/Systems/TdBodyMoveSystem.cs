using System;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PixelTerrain.Data;
using ECS_Base.Mechanics.PixelTerrain.Systems;
using ECS_Base.Mechanics.TopDown.Components;
using ECS_Base.Mechanics.TopDown.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.TopDown.Systems
{
    /// <summary>
    /// Moves every <see cref="TdBodyComponent"/> by its velocity through the area grid with the shared
    /// <see cref="PixelSlideMover"/> (pixel steps, corner sliding). Walkers keep out of pits, flyers cross water and
    /// pits, the player walks over pits (falling is a rule in <see cref="TdRoomSystem"/>). Bodies never leave their room
    /// except the player (room edges are handled by the scroll).
    /// </summary>
    public class TdBodyMoveSystem
    {
        public void Update(World world, float deltaTime)
        {
            var session = TdQuery.Session(world);
            if (session == null || session.Grid == null || TdQuery.Frozen(world, session)) return;
            var roomRect = TdSession.RoomRect(session.Room);
            foreach (var e in world.Query<TdBodyComponent, PositionComponent, VelocityComponent>())
            {
                var body = world.GetComponent<TdBodyComponent>(e);
                var pos = world.GetComponent<PositionComponent>(e);
                var vel = world.GetComponent<VelocityComponent>(e);
                var size = world.TryGetComponent<ColliderComponent>(e, out var col) ? new Point(col.Bounds.Width, col.Bounds.Height) : new Point(8, 8);
                body.HitWallThisFrame = false;
                if (body.NoClip)
                {
                    pos.Value += vel.Value * deltaTime;
                    world.AddComponent(e, pos);
                    world.AddComponent(e, body);
                    continue;
                }
                var at = new Point((int)MathF.Round(pos.Value.X), (int)MathF.Round(pos.Value.Y));
                var remainder = body.Remainder;
                var v = vel.Value;
                var box = new PixelHitbox(size.X, size.Y, 1, 1);
                int nudge = body.Kind == TdBodyKind.Player ? 6 : 2;
                var grid = new TdSolidGrid(session, body.Kind);
                var result = PixelSlideMover.Move(grid, ref at, ref remainder, ref v, box, nudge, deltaTime);
                if (body.Kind != TdBodyKind.Player)
                {
                    // Keep enemies in their room.
                    var clamped = new Point(Math.Clamp(at.X, roomRect.Left + 1, roomRect.Right - size.X - 1), Math.Clamp(at.Y, roomRect.Top + 1, roomRect.Bottom - size.Y - 1));
                    if (clamped.X != at.X) { result.HitX = true; v.X = 0; }
                    if (clamped.Y != at.Y) { result.HitY = true; v.Y = 0; }
                    at = clamped;
                }
                body.HitWallThisFrame = result.HitX || result.HitY;
                if (body.BounceOnWalls)
                {
                    var before = vel.Value;
                    if (result.HitX) v.X = -before.X; else v.X = before.X;
                    if (result.HitY) v.Y = -before.Y; else v.Y = before.Y;
                }
                body.Remainder = remainder;
                pos.Value = new Vector2(at.X, at.Y);
                world.AddComponent(e, pos);
                world.AddComponent(e, body);
                if (body.BounceOnWalls || body.HitWallThisFrame) { vel.Value = body.BounceOnWalls ? v : vel.Value; world.AddComponent(e, vel); }
            }
        }
    }
}
