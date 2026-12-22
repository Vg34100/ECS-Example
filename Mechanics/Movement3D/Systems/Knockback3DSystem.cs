using System;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement3D.Components;
using ECS_Base.Mechanics.Rendering3D.Components;

namespace ECS_Base.Mechanics.Movement3D.Systems
{
    /// <summary>Applies and fades <see cref="Knockback3DComponent"/> shoves.</summary>
    public class Knockback3DSystem
    {
        private readonly Func<World, bool> _isSuspended;
        public Knockback3DSystem(Func<World, bool> isSuspended = null) { _isSuspended = isSuspended; }

        public void Update(World world, float deltaTime)
        {
            if (_isSuspended?.Invoke(world) ?? false) return;
            foreach (var e in world.Query<Knockback3DComponent>().ToList())
            {
                var k = world.GetComponent<Knockback3DComponent>(e);
                if (world.TryGetComponent<Transform3DComponent>(e, out var t))
                {
                    t.Position += new Microsoft.Xna.Framework.Vector3(k.Velocity.X, 0f, k.Velocity.Z) * deltaTime;
                    world.AddComponent(e, t);
                }
                k.Time -= deltaTime;
                k.Velocity *= MathF.Max(0f, 1f - 6f * deltaTime);
                if (k.Time <= 0f) world.RemoveComponent<Knockback3DComponent>(e);
                else world.AddComponent(e, k);
            }
        }
    }
}
