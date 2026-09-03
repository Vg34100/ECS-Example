using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Interactive.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Rendering.Components;

namespace ECS_Base.Mechanics.Interactive.Systems
{
    public class PhasePlatformSystem
    {
        public void Update(World world, float deltaTime)
        {
            foreach (var entity in world.Query<PhasePlatformComponent>())
            {
                if (!world.TryGetComponent<PhasePlatformComponent>(entity, out var phase))
                    continue;

                phase.Timer += deltaTime;
                if (phase.Timer >= phase.PhaseInterval)
                {
                    phase.Timer = 0f;
                    phase.IsSolid = !phase.IsSolid;

                    if (phase.IsSolid)
                    {
                        if (!world.HasComponent<ColliderComponent>(entity))
                        {
                            world.AddComponent(entity, new ColliderComponent(new Rectangle(0, 0, phase.Width, phase.Height), ColliderComponent.ColliderType.Static));
                        }
                    }
                    else
                    {
                        if (world.HasComponent<ColliderComponent>(entity))
                        {
                            world.RemoveComponent<ColliderComponent>(entity);
                        }
                    }

                    world.AddComponent(entity, phase);
                }
                else
                {
                    world.AddComponent(entity, phase);
                }
            }
        }
    }
}
