using System.Collections.Generic;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;

namespace ECS_Base.Mechanics.Combat.Systems
{
    /// <summary>Removes expired temporary entities without a prototype-specific timer system.</summary>
    public class ExpireAfterSystem
    {
        public void Update(World world, float deltaTime)
        {
            var remove = new List<Entity>();
            foreach (var entity in world.Query<ExpireAfterComponent>())
            {
                var expiry = world.GetComponent<ExpireAfterComponent>(entity);
                expiry.Remaining -= deltaTime;
                if (expiry.Remaining <= 0f) remove.Add(entity);
                else world.AddComponent(entity, expiry);
            }
            foreach (var entity in remove) world.RemoveEntity(entity);
        }
    }
}
