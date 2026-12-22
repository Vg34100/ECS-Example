namespace ECS_Base.Mechanics.Core
{
    /// <summary>Small shared lookup helper for components that store a stable entity ID relationship.</summary>
    public static class EntityLookup
    {
        public static Entity Find(World world, int id)
        {
            return world.TryGetEntity(id, out var entity) ? entity : null;
        }
    }
}
