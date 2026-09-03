using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Interactive.Components;
using ECS_Base.Mechanics.Movement.Components;

namespace ECS_Base.Mechanics.Interactive.Systems
{
    public class WeightSwitchSystem
    {
        public void Update(World world, float deltaTime)
        {
            foreach (var switchEntity in world.Query<WeightSwitchComponent, PositionComponent>())
            {
                if (!world.TryGetComponent<PositionComponent>(switchEntity, out var sPos) ||
                    !world.TryGetComponent<WeightSwitchComponent>(switchEntity, out var wSwitch))
                    continue;

                Rectangle switchRect = new Rectangle((int)sPos.Value.X, (int)sPos.Value.Y, wSwitch.Width, wSwitch.Height);
                bool active = false;

                // Check player standing on switch
                foreach (var playerEntity in world.Query<PlayerController.Components.PlayerComponent, PositionComponent>())
                {
                    if (world.TryGetComponent<PositionComponent>(playerEntity, out var pPos))
                    {
                        Rectangle playerRect = new Rectangle((int)pPos.Value.X, (int)pPos.Value.Y, 26, 34);
                        if (playerRect.Intersects(switchRect))
                        {
                            active = true;
                            break;
                        }
                    }
                }

                // Check pushable block on switch
                if (!active)
                {
                    foreach (var blockEntity in world.Query<PushableBlockComponent, PositionComponent>())
                    {
                        if (world.TryGetComponent<PositionComponent>(blockEntity, out var bPos) &&
                            world.TryGetComponent<PushableBlockComponent>(blockEntity, out var block))
                        {
                            Rectangle blockRect = new Rectangle((int)bPos.Value.X, (int)bPos.Value.Y, block.Width, block.Height);
                            if (blockRect.Intersects(switchRect))
                            {
                                active = true;
                                break;
                            }
                        }
                    }
                }

                wSwitch.IsActivated = active;
                world.AddComponent(switchEntity, wSwitch);
            }
        }
    }
}
