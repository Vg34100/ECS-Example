namespace ECS_Base.Mechanics.Combat.Components
{
    /// <summary>
    /// Marks an entity that died by its own attack (a fuse, a kamikaze), not by being hit.
    /// Death handling can use it to withhold kill credit and rewards.
    /// </summary>
    public struct SelfDestructedComponent { }
}
