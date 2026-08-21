using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
namespace ECS_Base.Mechanics.Combat.Systems
{
    public class TimedCombatModifierSystem
    {
        public void Update(World world, float deltaTime)
        {
            foreach (var entity in world.Query<TimedCombatModifierComponent>())
            {
                var modifier = world.GetComponent<TimedCombatModifierComponent>(entity);
                modifier.Remaining -= deltaTime;
                if (modifier.Remaining <= 0f) world.RemoveComponent<TimedCombatModifierComponent>(entity);
                else world.AddComponent(entity, modifier);
            }
        }
    }
}
