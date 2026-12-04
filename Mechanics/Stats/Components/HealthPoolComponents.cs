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
}
