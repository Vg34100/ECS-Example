using System;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Movement.Systems
{
    /// <summary>
    /// Applies knockback velocity and decays it. During a hit stop (deltaTime 0) nothing happens: adding the push every
    /// frozen frame without decaying it stacked a 0.09 s stop into a push five times too strong (vr3-bossfeel).
    /// Bodies with a <see cref="KnockbackProfileComponent"/> take it the way the profile says (impulse, speed cap).
    /// </summary>
    public class KnockbackSystem
    {
        public void Update(World world, float deltaTime)
        {
            if (deltaTime <= 0f) return;
            foreach (var entity in world.Query<KnockbackComponent, VelocityComponent>())
            {
                if (!world.TryGetComponent<KnockbackComponent>(entity, out var knockback))
                    continue;

                if (!world.TryGetComponent<VelocityComponent>(entity, out var velocity))
                    continue;

                if (world.TryGetComponent<KnockbackProfileComponent>(entity, out var profile))
                {
                    velocity.Value = Push(velocity.Value, knockback.Velocity, profile.MaxSpeed);
                    world.AddComponent(entity, velocity);
                    if (profile.Impulse)
                    {
                        world.RemoveComponent<KnockbackComponent>(entity);
                        continue;
                    }
                }
                else
                {
                    velocity.Value += knockback.Velocity;
                    world.AddComponent(entity, velocity);
                }

                // Exponential decay
                float decayFactor = MathHelper.Clamp(1f - knockback.Decay * deltaTime, 0f, 1f);
                knockback.Velocity *= decayFactor;

                if (knockback.Velocity.LengthSquared() < 1f)
                {
                    world.RemoveComponent<KnockbackComponent>(entity);
                }
                else
                {
                    world.AddComponent(entity, knockback);
                }
            }
        }

        /// <summary>
        /// <paramref name="velocity"/> plus <paramref name="push"/>, never faster than <paramref name="maxSpeed"/> (0 = no cap)
        /// unless the body was already faster before the push (then it keeps its old speed).
        /// </summary>
        public static Vector2 Push(Vector2 velocity, Vector2 push, float maxSpeed)
        {
            Vector2 result = velocity + push;
            if (maxSpeed <= 0f) return result;
            float cap = Math.Max(maxSpeed, velocity.Length());
            float speed = result.Length();
            return speed > cap ? result * (cap / speed) : result;
        }
    }
}
