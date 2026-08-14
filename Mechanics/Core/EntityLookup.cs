namespace ECS_Base.Mechanics.Core
{
    /// <summary>Small shared lookup helper for components that store a stable entity ID relationship.</summary>
    public static class EntityLookup
    {
        public static Entity Find(World world, int id)
        {
            foreach (var entity in world.GetEntities())
                if (entity.Id == id) return entity;
            return null;
        }
    }
}
