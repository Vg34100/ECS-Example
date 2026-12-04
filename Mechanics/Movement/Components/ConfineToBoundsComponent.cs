namespace ECS_Base.Mechanics.Movement.Components
{
    /// <summary>
    /// Keeps the entity's collider inside the play area no matter what pushed it (collision with a big
    /// body, knockback, dashes). Enforced by ConfineToBoundsSystem after collision.
    /// </summary>
    public struct ConfineToBoundsComponent { }
}
