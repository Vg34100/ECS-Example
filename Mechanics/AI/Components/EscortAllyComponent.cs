namespace ECS_Base.Mechanics.AI.Components
{
    /// <summary>How an escort picks the point it guards.</summary>
    public enum EscortMode
    {
        /// <summary>Guard one ally (the ward).</summary>
        Single,
        /// <summary>Guard the centre of the allies clustered around the ward.</summary>
        Group
    }

    /// <summary>
    /// Support movement: picks an ally of <see cref="AllyFaction"/> (the nearest one that is not itself an escort),
    /// then holds a spot <see cref="Distance"/> away from it on the side facing away from the threat
    /// (the entity's SeekTarget / MoveTargetOverride point). With no ally left it keeps
    /// <see cref="FallbackDistance"/> from the threat instead of chasing it.
    /// </summary>
    public struct EscortAllyComponent
    {
        public Faction AllyFaction;
        public EscortMode Mode;
        public float Speed;
        public float Distance;
        public float FallbackDistance;
        /// <summary>Group mode: allies within this radius of the ward count as the group.</summary>
        public float GroupRadius;
        /// <summary>The current ward, or -1. Written by EscortAllySystem; other systems may read it.</summary>
        public int AllyId;
        /// <summary>
        /// Stand between the ward and the threat (a bodyguard that takes shots) instead of behind the ward, away from it
        /// (a support unit staying safe).
        /// </summary>
        public bool GuardInFront;

        public EscortAllyComponent(Faction allyFaction, float speed, float distance, float fallbackDistance,
            EscortMode mode = EscortMode.Single, float groupRadius = 160f)
        {
            AllyFaction = allyFaction; Speed = speed; Distance = distance; FallbackDistance = fallbackDistance;
            Mode = mode; GroupRadius = groupRadius; AllyId = -1; GuardInFront = false;
        }
    }
}
