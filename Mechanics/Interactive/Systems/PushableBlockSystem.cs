using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Interactive.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Collision.Components;

namespace ECS_Base.Mechanics.Interactive.Systems
{
    public class PushableBlockSystem
    {
        public void Update(World world, float deltaTime)
        {
            foreach (var blockEntity in world.Query<PushableBlockComponent, PositionComponent>())
            {
                if (!world.TryGetComponent<PositionComponent>(blockEntity, out var bPos) ||
                    !world.TryGetComponent<PushableBlockComponent>(blockEntity, out var block))
                    continue;

                Rectangle blockRect = new Rectangle((int)bPos.Value.X, (int)bPos.Value.Y, block.Width, block.Height);

                foreach (var playerEntity in world.Query<PlayerController.Components.PlayerComponent, PositionComponent, VelocityComponent>())
                {
                    if (!world.TryGetComponent<PositionComponent>(playerEntity, out var pPos) ||
                        !world.TryGetComponent<VelocityComponent>(playerEntity, out var pVel))
                        continue;

                    Rectangle playerRect = new Rectangle((int)pPos.Value.X, (int)pPos.Value.Y, 26, 34);

                    if (playerRect.Intersects(blockRect))
                    {
                        // Push block horizontally
                        if (pPos.Value.X < bPos.Value.X && pVel.Value.X > 0)
                        {
                            bPos.Value.X += pVel.Value.X * deltaTime * 0.70f;
                            pPos.Value.X = bPos.Value.X - 26f;
                        }
                        else if (pPos.Value.X > bPos.Value.X && pVel.Value.X < 0)
                        {
                            bPos.Value.X += pVel.Value.X * deltaTime * 0.70f;
                            pPos.Value.X = bPos.Value.X + block.Width;
                        }

                        world.AddComponent(blockEntity, bPos);
                        world.AddComponent(playerEntity, pPos);
                    }
                }
            }
        }
    }
}
