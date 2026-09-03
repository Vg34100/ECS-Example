using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Interactive.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Collision.Components;

namespace ECS_Base.Mechanics.Interactive.Systems
{
    public class ConveyorBeltSystem
    {
        public void Update(World world, float deltaTime)
        {
            foreach (var beltEntity in world.Query<ConveyorBeltComponent, PositionComponent>())
            {
                if (!world.TryGetComponent<PositionComponent>(beltEntity, out var beltPos) ||
                    !world.TryGetComponent<ConveyorBeltComponent>(beltEntity, out var belt))
                    continue;

                Rectangle beltRect = new Rectangle((int)beltPos.Value.X, (int)beltPos.Value.Y - 6, belt.Width, belt.Height + 10);

                foreach (var entity in world.Query<PositionComponent, VelocityComponent, GroundedComponent>())
                {
                    if (!world.TryGetComponent<PositionComponent>(entity, out var pos) ||
                        !world.TryGetComponent<VelocityComponent>(entity, out var vel) ||
                        !world.TryGetComponent<GroundedComponent>(entity, out var grounded) ||
                        !grounded.IsGrounded)
                        continue;

                    Rectangle feetRect = new Rectangle((int)pos.Value.X, (int)pos.Value.Y + 30, 26, 10);

                    if (feetRect.Intersects(beltRect))
                    {
                        pos.Value.X += belt.BeltSpeed * deltaTime;
                        world.AddComponent(entity, pos);
                    }
                }
            }
        }
    }
}
