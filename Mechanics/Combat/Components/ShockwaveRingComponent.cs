using ECS_Base.Mechanics.AI.Components;

namespace ECS_Base.Mechanics.Combat.Components
{
    /// <summary>
    /// An expanding ring hazard centred on the entity's PositionComponent: after <see cref="Delay"/> it grows at
    /// <see cref="Speed"/> until <see cref="MaxRadius"/>. A target of <see cref="TargetFaction"/> whose centre lies within
    /// <see cref="Thickness"/>/2 of the rim takes <see cref="Damage"/> once (each ring hurts at most once), unless it is
    /// inside the gap: <see cref="GapWidth"/> radians centred on <see cref="GapAngle"/> (0 = no gap). Run by ShockwaveRingSystem.
    /// </summary>
    public struct ShockwaveRingComponent
    {
        public float Radius, Speed, MaxRadius, Thickness, Damage, Delay;
        public float GapAngle, GapWidth;
        public Faction TargetFaction;
        public bool HasHit;

        public ShockwaveRingComponent(float speed, float maxRadius, float thickness, float damage, Faction targetFaction,
            float startRadius = 0f, float delay = 0f, float gapAngle = 0f, float gapWidth = 0f)
        {
            Radius = startRadius; Speed = speed; MaxRadius = maxRadius; Thickness = thickness; Damage = damage;
            TargetFaction = targetFaction; Delay = delay; GapAngle = gapAngle; GapWidth = gapWidth; HasHit = false;
        }

        public bool IsExpanding => Delay <= 0f;
        /// <summary>0 while waiting, then how far the ring has grown (for presentation).</summary>
        public float Progress => MaxRadius > 0f ? Microsoft.Xna.Framework.MathHelper.Clamp(Radius / MaxRadius, 0f, 1f) : 1f;
    }
}
