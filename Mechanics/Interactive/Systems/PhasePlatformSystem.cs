using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Interactive.Components;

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
