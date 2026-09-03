using System;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Interactive.Components;
using ECS_Base.Mechanics.Movement.Components;

namespace ECS_Base.Mechanics.Interactive.Systems
{
    public class StalactiteSystem
    {
        public void Update(World world, float deltaTime)
        {
            foreach (var stEntity in world.Query<StalactiteHazardComponent, PositionComponent>())
            {
                if (!world.TryGetComponent<PositionComponent>(stEntity, out var stPos) ||
                    !world.TryGetComponent<StalactiteHazardComponent>(stEntity, out var st))
                    continue;

                if (st.HasFallen) continue;

                // Trigger stalactite when player walks beneath it
                if (!st.IsTriggered)
                {
                    foreach (var pEntity in world.Query<PlayerController.Components.PlayerComponent, PositionComponent>())
                    {
                        if (world.TryGetComponent<PositionComponent>(pEntity, out var pPos))
                        {
                            if (MathF.Abs(pPos.Value.X - stPos.Value.X) <= 45f && pPos.Value.Y > stPos.Value.Y)
                            {
                                st.IsTriggered = true;
                                world.AddComponent(stEntity, st);
                                break;
                            }
                        }
                    }
                }
                else
                {
                    st.DelayTimer += deltaTime;
                    if (st.DelayTimer >= st.FallDelay)
                    {
                        stPos.Value.Y += st.FallSpeed * deltaTime;
                        if (stPos.Value.Y > 800f) st.HasFallen = true;

                        world.AddComponent(stEntity, stPos);
                        world.AddComponent(stEntity, st);
                    }
                    else
                    {
                        // Subtle shake warning before drop
                        stPos.Value.X += (float)(MathF.Sin(st.DelayTimer * 50f) * 2.0f);
                        world.AddComponent(stEntity, stPos);
                        world.AddComponent(stEntity, st);
                    }
                }
            }
        }
    }
}
