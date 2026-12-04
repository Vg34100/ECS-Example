namespace ECS_Base.Mechanics.Combat.Components
{
    /// <summary>
    /// Sends hostile projectiles back the way they came while the owner's reflector is active
    /// (the game decides when: e.g. during a dash). <see cref="Chance"/> is rolled once per projectile.
    /// </summary>
    public struct ProjectileReflectorComponent
    {
        public float Radius;
        public float Chance;
        /// <summary>Speed multiplier applied to a reflected projectile.</summary>
        public float SpeedMultiplier;

        public ProjectileReflectorComponent(float radius, float chance = 1f, float speedMultiplier = 1.15f)
        {
            Radius = radius;
            Chance = chance;
            SpeedMultiplier = speedMultiplier;
        }
    }

    /// <summary>Marks a projectile already tested by a reflector so a failed chance roll is not re-rolled every frame.</summary>
    public struct ReflectorCheckedComponent { }
}
