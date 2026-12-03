namespace ECS_Base.Mechanics.Movement.Components
{
    /// <summary>
    /// The entity never moves on its own: AnchoredSystem clears its velocity at the start of each
    /// frame. Forces applied later in the same frame (knockback, impulses) still move it, so it can
    /// be batted around but never drifts.
    /// </summary>
    public struct AnchoredComponent { }
}
