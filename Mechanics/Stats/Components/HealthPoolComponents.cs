namespace ECS_Base.Mechanics.Stats.Components
{
    /// <summary>
    /// The owner's <see cref="StatsComponent"/> mirrors the summed health of its members (a boss made of
    /// separately damageable parts, e.g. body segments). It dies when every member is dead or gone.
    /// </summary>
    public struct HealthPoolComponent { }

    /// <summary>Counts toward the health pool of entity <see cref="OwnerId"/>.</summary>
    public struct HealthPoolMemberComponent
    {
        public int OwnerId;
        public HealthPoolMemberComponent(int ownerId) { OwnerId = ownerId; }
    }

    /// <summary>
    /// Optional on a <see cref="HealthPoolComponent"/> owner: the bar's maximum never drops below the largest total seen
    /// (<see cref="Maximum"/>), so destroying and removing a part (a severed hand) lowers the bar instead of refilling it.
    /// </summary>
    public struct HealthPoolKeepsMaximumComponent
    {
        public float Maximum;
    }
}
