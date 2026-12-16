using System;
using ECS_Base.Mechanics.Combat.Data;
using ECS_Base.Mechanics.Movement.Components;

namespace ECS_Base.Mechanics.Movement.Data
{
    /// <summary>
    /// The rules of <see cref="DashModifiersComponent"/>, for a prototype's dash code: when a dash may start (base cooldown
    /// or a stored charge), how far it goes, when firing ends it, and when a hit gives it back.
    /// </summary>
    public static class DashRules
    {
        /// <summary>Earliest moment (seconds into a dash) a fire press may end it, so the dash always moves a little.</summary>
        public const float MinDashBeforeCancel = .03f;

        /// <summary>Speed (and duration) multiplier for a distance multiplier: both take the square root, so distance scales by it.</summary>
        public static float SpeedScale(float distanceScale) => MathF.Sqrt(Math.Max(.1f, distanceScale <= 0f ? 1f : distanceScale));

        /// <summary>Timers: the stored dashes recharge and the hit-restore cooldown runs down.</summary>
        public static void Tick(ref DashModifiersComponent mods, float deltaTime, bool baseReady)
        {
            mods.Charges.Tick(deltaTime, baseReady);
            mods.RestoreOnHitTimer = Math.Max(0f, mods.RestoreOnHitTimer - deltaTime);
        }

        /// <summary>Starts a dash if the base dash or a stored one is ready (see <see cref="ChargeBank.TryConsume"/>).</summary>
        public static bool TryStart(ref float baseCooldown, ref DashModifiersComponent mods, float recharge) =>
            ChargeBank.TryConsume(ref baseCooldown, ref mods.Charges, recharge);

        /// <summary>A fresh fire press ends the dash (only with <see cref="DashModifiersComponent.CancelOnFire"/>, after <see cref="MinDashBeforeCancel"/>).</summary>
        public static bool ShouldCancel(in DashModifiersComponent mods, bool dashing, float secondsDashed, bool firePressed) =>
            mods.CancelOnFire && dashing && firePressed && secondsDashed >= MinDashBeforeCancel;

        /// <summary>
        /// Health watch: true when health dropped since last frame, a restore is off cooldown and the dash is not already
        /// full (<paramref name="dashSpent"/>). Then the caller resets its dash cooldown and calls <see cref="ChargeBank.Refill"/>;
        /// this starts the restore cooldown.
        /// </summary>
        public static bool TakeHitRestore(ref DashModifiersComponent mods, float health, bool dashSpent)
        {
            bool hit = mods.LastHealth >= 0f && health < mods.LastHealth - .001f;
            mods.LastHealth = health;
            if (!hit || mods.RestoreOnHitCooldown <= 0f || mods.RestoreOnHitTimer > 0f || !dashSpent) return false;
            mods.RestoreOnHitTimer = mods.RestoreOnHitCooldown;
            mods.Charges.Refill();
            mods.Restores++;
            return true;
        }
    }
}
