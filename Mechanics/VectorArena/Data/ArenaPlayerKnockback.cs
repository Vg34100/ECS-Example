using System;
using ECS_Base.Mechanics.VectorArena.Components;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// vr3-bossfeel: every push the ship takes, in one table. The ship takes knockback as one velocity change
    /// (KnockbackProfileComponent, Impulse) that its own deceleration then bleeds off, so a push of speed s moves an idle
    /// ship s^2 / (2 x deceleration) px and costs s / deceleration seconds of drift. Holding a direction shortens both.
    /// Measured before the fix (BossKnockbackTests): 700-980 px shoves at 1778 px/s (the hit stop stacked the push every
    /// frozen frame) and the minimum-penetration wall check then put the ship on the far side of a 24 px outer wall.
    /// </summary>
    public static class ArenaPlayerKnockback
    {
        /// <summary>The ship's deceleration with no input (VectorArenaConfig: AccelerationMovementComponent(1500, 2050)).</summary>
        public const float ShipDeceleration = 2050f;
        /// <summary>No push raises the ship's speed above this (a dash keeps its own speed). 7 px a frame: far below the
        /// 26 px a frame that carries a 28 px ship through a 24 px wall.</summary>
        public const float MaxSpeed = 420f;
        /// <summary>Longest shove any entry may give an idle ship.</summary>
        public const float MaxDistance = 48f;
        /// <summary>Most drift any entry may cost.</summary>
        public const float MaxSeconds = .25f;

        /// <summary>Touching a boss body (ArenaCombatSystem contact). Big, heavy bodies push a little harder.</summary>
        public static float BossContact(ArenaBossKind kind) => kind switch
        {
            ArenaBossKind.Eye => 340f,
            ArenaBossKind.Worm => 300f,
            ArenaBossKind.Brain => 320f,
            ArenaBossKind.King => 420f,
            ArenaBossKind.Insect => 400f,
            ArenaBossKind.Chorus => 340f,
            ArenaBossKind.Echo => 340f,
            ArenaBossKind.Architect => 380f,
            ArenaBossKind.Firewall => 380f,
            ArenaBossKind.PrismQueen => 360f,
            _ => 340f,
        };

        /// <summary>Touching a Spikes enemy (the only plain enemy that pushes).</summary>
        public const float SpikesContact = 300f;
        /// <summary>A Story hazard laser that hits you.</summary>
        public const float HazardLaser = 330f;
        /// <summary>A REWRITE refused by a real target (the burst throws you back a little).</summary>
        public const float RewriteRejected = 300f;

        /// <summary>Distance an idle ship slides after a push of <paramref name="speed"/>.</summary>
        public static float Distance(float speed) => Math.Min(speed, MaxSpeed) * Math.Min(speed, MaxSpeed) / (2f * ShipDeceleration);
        /// <summary>Seconds an idle ship drifts after a push of <paramref name="speed"/>.</summary>
        public static float Seconds(float speed) => Math.Min(speed, MaxSpeed) / ShipDeceleration;
    }
}
