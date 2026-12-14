using ECS_Base.Mechanics.Core;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Combat.Components
{
    /// <summary>
    /// A lens: a projectile of <see cref="Owner"/>'s side that crosses this entity splits into a fan of
    /// <see cref="Count"/> shots (<c>ProjectileRefractionSystem</c>). The projectile itself carries on as the middle
    /// shot (odd counts) and the others are spawned by the prototype; every shot of the fan deals
    /// <see cref="DamageMultiplier"/> x the projectile's damage and is marked <see cref="RefractedShotComponent"/>,
    /// so it never refracts again. Dead lenses (StatsComponent.IsDead) do nothing.
    /// </summary>
    public struct ProjectileRefractorComponent
    {
        /// <summary>Shots in the fan (the projectile included). 3 = the projectile plus one on each side.</summary>
        public int Count;
        /// <summary>Radians between neighbouring shots of the fan.</summary>
        public float AngleStep;
        /// <summary>Each shot's damage as a share of the projectile's damage when it crossed.</summary>
        public float DamageMultiplier;
        /// <summary>Lens radius in px; 0 = half the larger side of the lens's collider.</summary>
        public float Radius;
        /// <summary>Whose projectiles it splits.</summary>
        public ProjectileComponent.ProjectileOwner Owner;

        public ProjectileRefractorComponent(int count, float angleStep, float damageMultiplier,
            ProjectileComponent.ProjectileOwner owner = ProjectileComponent.ProjectileOwner.Player, float radius = 0f)
        { Count = count; AngleStep = angleStep; DamageMultiplier = damageMultiplier; Owner = owner; Radius = radius; }
    }

    /// <summary>A shot that already went through a lens (or was born from one): it never refracts again.</summary>
    public struct RefractedShotComponent
    {
        /// <summary>The lens it came through (-1 when unknown).</summary>
        public int RefractorId;
        public RefractedShotComponent(int refractorId) { RefractorId = refractorId; }
    }

    /// <summary>Where a projectile's centre was last frame, for the swept lens test (added by the refraction system).</summary>
    public struct RefractionTrackComponent
    {
        public Vector2 LastCenter;
        public RefractionTrackComponent(Vector2 lastCenter) { LastCenter = lastCenter; }
    }

    /// <summary>One side shot the prototype must spawn (the prototype owns what a projectile is and looks like).</summary>
    public struct RefractionSpawn
    {
        /// <summary>The projectile that crossed the lens (carries on as the middle shot), or null for a line or blast refracted by hand.</summary>
        public Entity Parent;
        public Entity Refractor;
        /// <summary>The lens centre: side shots leave from it.</summary>
        public Vector2 Origin;
        /// <summary>Unit direction of this side shot.</summary>
        public Vector2 Direction;
        public float Damage;
    }

    /// <summary>A refraction that just happened (for flashes and sounds).</summary>
    public struct RefractionEvent
    {
        public Entity Refractor;
        /// <summary>The projectile that crossed, or null (line/blast).</summary>
        public Entity Parent;
        public Vector2 Position;
        /// <summary>The fan's middle direction.</summary>
        public Vector2 Direction;
        public int Count;
        /// <summary>Damage of each shot of the fan.</summary>
        public float Damage;
    }
}
