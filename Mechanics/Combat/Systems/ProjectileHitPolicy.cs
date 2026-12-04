using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;

namespace ECS_Base.Mechanics.Combat.Systems
{
    /// <summary>
    /// Prototype-specific rules for what happens when a player projectile hits an enemy in
    /// <see cref="CombatSystem"/>. Lets prototypes customise piercing and knockback without
    /// the shared system knowing about their components.
    /// </summary>
    public interface IProjectileHitPolicy
    {
        /// <summary>True to ignore this hit entirely (e.g. the projectile already hit this target).</summary>
        bool ShouldSkipHit(World world, Entity projectile, Entity target);

        /// <summary>React to the hit with knockback; <paramref name="direction"/> is normalized.</summary>
        void ApplyKnockback(World world, Entity target, Vector2 direction);

        /// <summary>True when the projectile is used up by this hit and should be removed.</summary>
        bool ConsumeProjectile(World world, Entity projectile, Entity target);

        /// <summary>False to make a target ignore <c>HitKnockbackComponent</c> pushes (e.g. bosses with authored movement).</summary>
        bool AllowsModifierKnockback(World world, Entity target) => true;
    }

    /// <summary>Legacy shared behaviour: fixed knockback, every projectile is used up on its first hit.</summary>
    public sealed class DefaultProjectileHitPolicy : IProjectileHitPolicy
    {
        public static readonly DefaultProjectileHitPolicy Instance = new DefaultProjectileHitPolicy();

        public bool ShouldSkipHit(World world, Entity projectile, Entity target) => false;

        public void ApplyKnockback(World world, Entity target, Vector2 direction)
        {
            world.AddComponent(target, new KnockbackComponent(direction * 140f, decay: 10f));
        }

        public bool ConsumeProjectile(World world, Entity projectile, Entity target) => true;
    }
}
