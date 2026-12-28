using ECS_Base.Mechanics.AI.Components;

namespace ECS_Base.Mechanics.Movement.Components
{
    /// <summary>
    /// A field that drags bodies of one faction toward the entity's center (a magnet, a whirlpool). The pull is
    /// <see cref="Strength"/> px/s at the center and fades to nothing at <see cref="Radius"/>. Bodies inside
    /// <see cref="CoreRadius"/> are not pulled further (they sit in the core). Flip <see cref="Pulls"/> to change sides.
    /// </summary>
    public struct PullFieldComponent
    {
        public float Radius, Strength, CoreRadius;
        public Faction Pulls;
        public bool Active;

        public PullFieldComponent(float radius, float strength, Faction pulls, float coreRadius = 24f)
        {
            Radius = radius; Strength = strength; Pulls = pulls; CoreRadius = coreRadius; Active = true;
        }

        /// <summary>Pull speed (px/s) at a distance from the center: full at the core, zero at the edge.</summary>
        public float SpeedAt(float distance)
        {
            if (!Active || distance >= Radius || distance <= CoreRadius || Radius <= CoreRadius) return 0f;
            float t = 1f - (distance - CoreRadius) / (Radius - CoreRadius);
            return Strength * t;
        }
    }
}
