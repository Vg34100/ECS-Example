using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Combat.Components
{
    /// <summary>
    /// One-frame event entity: a player projectile hit a target. <see cref="Systems.CombatSystem"/> creates one per hit
    /// (after its collision loops) and clears the previous frame's events at the start of its next update, so
    /// consumers must run after it in the pipeline. Prototypes read it for hit feedback (e.g. a crit spark).
    /// </summary>
    public struct ProjectileHitEventComponent
    {
        /// <summary>Centre of the target when it was hit.</summary>
        public Vector2 Position;
        /// <summary>Normalized travel direction of the projectile (zero if unknown).</summary>
        public Vector2 Direction;
        public int TargetId;
        public float Damage;
        /// <summary>The hit rolled a <see cref="CriticalHitComponent"/> crit.</summary>
        public bool IsCritical;
        public bool Killed;
        /// <summary>The hit did no damage (the target was shielded or invulnerable): prototypes show a "no damage" cue.</summary>
        public bool Blocked;

        public ProjectileHitEventComponent(Vector2 position, Vector2 direction, int targetId, float damage, bool isCritical, bool killed)
        { Position = position; Direction = direction; TargetId = targetId; Damage = damage; IsCritical = isCritical; Killed = killed; }
    }
}
