using ECS_Base.Mechanics.AI.Components;

namespace ECS_Base.Mechanics.Hazards.Components
{
    /// <summary>
    /// An axis-aligned wall that advances across the play area. <see cref="Axis"/> 0 = a vertical wall moving along X,
    /// 1 = a horizontal wall moving along Y; <see cref="Direction"/> +1 / -1 is the way it advances. Everything on the
    /// solid side of <see cref="Face"/> (between <see cref="SpanMin"/> and <see cref="SpanMax"/> across) is wall: marked
    /// bodies (<see cref="WallPushableComponent"/>) are pushed out to the open side, and those of <see cref="Hurts"/> take
    /// <see cref="ContactDamage"/> (the game's invulnerability rules apply). The face stops at <see cref="Limit"/>.
    /// </summary>
    public struct AdvancingWallComponent
    {
        public int Axis;
        public int Direction;
        public float Face, Limit, Speed;
        /// <summary>Thickness drawn behind the face (presentation; the solid side is everything behind the face).</summary>
        public float Depth;
        public float SpanMin, SpanMax;
        public float ContactDamage;
        public Faction Hurts;
        /// <summary>Gap left between the face and a pushed body.</summary>
        public float PushMargin;
        public bool Active;

        public AdvancingWallComponent(int axis, int direction, float face, float limit, float speed, float spanMin, float spanMax,
            float contactDamage, Faction hurts, float depth = 80f)
        {
            Axis = axis == 1 ? 1 : 0; Direction = direction >= 0 ? 1 : -1; Face = face; Limit = limit; Speed = speed;
            SpanMin = spanMin; SpanMax = spanMax; ContactDamage = contactDamage; Hurts = hurts; Depth = depth; PushMargin = 1f; Active = true;
        }

        /// <summary>The face has reached its limit.</summary>
        public readonly bool AtLimit => Direction > 0 ? Face >= Limit : Face <= Limit;

        /// <summary>True when coordinate <paramref name="along"/> (on the wall's axis) is on the solid side.</summary>
        public readonly bool IsSolid(float along) => Direction > 0 ? along < Face : along > Face;
    }

    /// <summary>Advancing walls push this body out (players, minions). Walls never push their own parts.</summary>
    public struct WallPushableComponent { }
}
