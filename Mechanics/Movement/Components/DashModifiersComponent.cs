using ECS_Base.Mechanics.Combat.Data;

namespace ECS_Base.Mechanics.Movement.Components
{
    /// <summary>
    /// Rules layered on an entity's dash (the dash itself belongs to the prototype; <see cref="Data.DashRules"/> applies these):
    /// stored extra dashes, a distance multiplier, ending the dash by firing, and getting the dash back when hit.
    /// </summary>
    public struct DashModifiersComponent
    {
        /// <summary>Extra dashes on top of the base one, each recharging on its own timer.</summary>
        public ChargeBank Charges;
        /// <summary>Dash distance multiplier (1 = unchanged). Speed and duration each take its square root.</summary>
        public float DistanceScale;
        /// <summary>A fresh fire press during a dash ends it on that frame.</summary>
        public bool CancelOnFire;
        /// <summary>Seconds between hit restores (0 = taking damage does not restore the dash).</summary>
        public float RestoreOnHitCooldown;
        /// <summary>Seconds until a hit can restore the dash again.</summary>
        public float RestoreOnHitTimer;
        /// <summary>Health seen last frame (negative = not seen yet), to notice damage.</summary>
        public float LastHealth;
        /// <summary>Times a hit restored the dash (for feedback and counters).</summary>
        public int Restores;

        public DashModifiersComponent(int extraDashes, float distanceScale, bool cancelOnFire, float restoreOnHitCooldown)
        {
            Charges = new ChargeBank(extraDashes);
            DistanceScale = distanceScale <= 0f ? 1f : distanceScale;
            CancelOnFire = cancelOnFire;
            RestoreOnHitCooldown = restoreOnHitCooldown < 0f ? 0f : restoreOnHitCooldown;
            RestoreOnHitTimer = 0f;
            LastHealth = -1f;
            Restores = 0;
        }
    }
}
