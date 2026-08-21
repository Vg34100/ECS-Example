using System.Collections.Generic;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;

namespace ECS_Base.Mechanics.Combat.Systems
{
    public class ActionLockSystem
    {
        public void Update(World world, float deltaTime)
        {
            var remove = new List<Entity>();
            foreach (var entity in world.Query<ActionLockComponent>())
            {
                var lockState = world.GetComponent<ActionLockComponent>(entity);
                lockState.Remaining -= deltaTime;
                if (lockState.Remaining <= 0f) remove.Add(entity);
                else world.AddComponent(entity, lockState);
            }
            foreach (var entity in remove) world.RemoveComponent<ActionLockComponent>(entity);
        }
    }
}
