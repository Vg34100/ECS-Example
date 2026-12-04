namespace ECS_Base.Mechanics.Combat.Components
{
    /// <summary>
    /// The entity cannot be damaged (StatsComponent.IsInvulnerable) while any living <see cref="ShieldLinkComponent"/>
    /// points at it: a boss core behind its fragments, a gate behind its generators. Run by LinkedShieldSystem.
    /// </summary>
    public struct LinkedShieldComponent
    {
        /// <summary>Living links counted on the last update.</summary>
        public int LinksAlive;
        public bool Shielded;
        /// <summary>How many times the shield went down (links ran out) so far.</summary>
        public int TimesBroken;
    }

    /// <summary>Holds up the <see cref="LinkedShieldComponent"/> of entity <see cref="OwnerId"/> while it lives.</summary>
    public struct ShieldLinkComponent
    {
        public int OwnerId;
        public ShieldLinkComponent(int ownerId) { OwnerId = ownerId; }
    }
}
