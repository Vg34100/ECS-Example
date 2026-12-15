using System;

namespace ECS_Base.Mechanics.Dig.Data
{
    /// <summary>Grapple numbers at one GRAPPLE CABLE rank (px, px/s, px/s², s).</summary>
    public readonly struct DigGrappleTier
    {
        /// <summary>How far the hook flies.</summary>
        public readonly float Range;
        /// <summary>How fast the rope reels in (down lets it out at 40% of this).</summary>
        public readonly float ReelSpeed;
        /// <summary>Sideways push while hanging.</summary>
        public readonly float SwingAcceleration;
        /// <summary>Speed cap on the rope.</summary>
        public readonly float MaxSpeed;
        /// <summary>Wait after letting go before the hook can fire again.</summary>
        public readonly float Cooldown;

        public DigGrappleTier(float range, float reelSpeed, float swingAcceleration, float maxSpeed, float cooldown)
        {
            Range = range; ReelSpeed = reelSpeed; SwingAcceleration = swingAcceleration; MaxSpeed = maxSpeed; Cooldown = cooldown;
        }
    }

    /// <summary>Scanner numbers at one SCANNER rank.</summary>
    public readonly struct DigScannerTier
    {
        /// <summary>Radius of a ping (px from the miner).</summary>
        public readonly float Range;
        /// <summary>How long a ping shows what it found.</summary>
        public readonly float Duration;
        /// <summary>Wait from the ping until the next one.</summary>
        public readonly float Cooldown;
        /// <summary>Passive compass: the lift and relic edge arrows stay on without pinging.</summary>
        public readonly bool Compass;

        public DigScannerTier(float range, float duration, float cooldown, bool compass)
        {
            Range = range; Duration = duration; Cooldown = cooldown; Compass = compass;
        }
    }

    /// <summary>
    /// Tool tuning by upgrade rank (2026-12-15, untuned). The grapple used to be one fixed kit: 110 px range
    /// (+28 per GRAPPLE CABLE rank), reel 125 px/s, swing 260 px/s², speed cap 230 px/s, no cooldown.
    /// It now starts much weaker and each GRAPPLE CABLE rank improves one part of it.
    /// </summary>
    public static class DigToolTuning
    {
        /// <summary>Index = GRAPPLE CABLE rank (0 = no upgrade).</summary>
        public static readonly DigGrappleTier[] Grapple =
        {
            new DigGrappleTier(range: 64f, reelSpeed: 55f, swingAcceleration: 110f, maxSpeed: 140f, cooldown: 1.0f), // base
            new DigGrappleTier(range: 88f, reelSpeed: 55f, swingAcceleration: 110f, maxSpeed: 140f, cooldown: 1.0f), // 1: longer line
            new DigGrappleTier(range: 88f, reelSpeed: 85f, swingAcceleration: 110f, maxSpeed: 140f, cooldown: 0.6f), // 2: winch (reel, re-fire)
            new DigGrappleTier(range: 88f, reelSpeed: 85f, swingAcceleration: 180f, maxSpeed: 185f, cooldown: 0.6f), // 3: swivel (swing)
            new DigGrappleTier(range: 112f, reelSpeed: 110f, swingAcceleration: 220f, maxSpeed: 215f, cooldown: 0.35f), // 4: all of it
        };

        /// <summary>A shot that hits nothing can fire again after this.</summary>
        public const float GrappleMissCooldown = 0.3f;

        /// <summary>Index = SCANNER rank (0 = license only).</summary>
        public static readonly DigScannerTier[] Scanner =
        {
            new DigScannerTier(range: 180f, duration: 4f, cooldown: 14f, compass: false), // base
            new DigScannerTier(range: 280f, duration: 4f, cooldown: 14f, compass: false), // 1: range
            new DigScannerTier(range: 280f, duration: 7f, cooldown: 12f, compass: false), // 2: duration
            new DigScannerTier(range: 280f, duration: 7f, cooldown: 12f, compass: true),  // 3: passive compass
        };

        public static DigGrappleTier GrappleAt(int rank) => Grapple[Math.Clamp(rank, 0, Grapple.Length - 1)];
        public static DigScannerTier ScannerAt(int rank) => Scanner[Math.Clamp(rank, 0, Scanner.Length - 1)];
    }
}
