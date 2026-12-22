using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Combat.Components
{
    /// <summary>
    /// Marks an entity as a projectile that can damage enemies or players
    /// Projectiles are automatically destroyed on collision
    /// </summary>
    public struct ProjectileComponent
    {
        public enum ProjectileOwner
        {
            Player,
            Enemy
        }

        public float Damage;
        public float Lifetime; // How long before auto-destroy (seconds)
        public float TimeAlive;
        public Vector2 InitialVelocity; // Store initial velocity to detect collisions
        public ProjectileOwner Owner; // Who shot this projectile

        public ProjectileComponent(float damage = 1f, float lifetime = 3.0f, Vector2 initialVelocity = default,
                                  ProjectileOwner owner = ProjectileOwner.Player)
        {
            Damage = damage;
            Lifetime = lifetime;
            TimeAlive = 0f;
            InitialVelocity = initialVelocity;
            Owner = owner;
        }
    }
}

namespace ECS_Base.Mechanics.Combat.Components
{
    /// <summary>Per-shooter state of <see cref="Systems.ProjectileSystem"/>: shot cooldown and the aim locked while shoot is held.</summary>
    public struct ShooterStateComponent
    {
        public float Cooldown;
        public Microsoft.Xna.Framework.Vector2 Aim;
        public bool AimLocked;
    }
}
