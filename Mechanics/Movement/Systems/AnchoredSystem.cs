using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;

namespace ECS_Base.Mechanics.Movement.Systems
{
    /// <summary>Place before force/knockback systems so this frame's impulses still apply.</summary>
    public class AnchoredSystem
    {
        public void Update(World world)
        {
            foreach (var entity in world.Query<AnchoredComponent, VelocityComponent>())
            {
                var velocity = world.GetComponent<VelocityComponent>(entity);
                if (velocity.Value == Vector2.Zero) continue;
                velocity.Value = Vector2.Zero;
                world.AddComponent(entity, velocity);
            }
        }
    }
}
