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

    /// <summary>Bomb numbers at one CHARGE RACK rank.</summary>
    public readonly struct DigBombTier
    {
        /// <summary>Blast radius (px): everything but bedrock inside it is cleared, ore drops as nuggets.</summary>
        public readonly int Radius;
        /// <summary>Bombs at the start of a run.</summary>
        public readonly int Charges;
        /// <summary>Damage to every creature in the blast.</summary>
        public readonly float Damage;

        public DigBombTier(int radius, int charges, float damage)
        {
            Radius = radius; Charges = charges; Damage = damage;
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

        /// <summary>
        /// Index = CHARGE RACK rank (2026-12-15 "bombs worth using", untuned). Before: 11 px radius (+2 per rank),
        /// 2 bombs a run (+2 per rank), 6 damage, and the blast destroyed any ore it touched.
        /// </summary>
        public static readonly DigBombTier[] Bombs =
        {
            new DigBombTier(radius: 16, charges: 4, damage: 8f),   // base
            new DigBombTier(radius: 18, charges: 6, damage: 9f),   // 1
            new DigBombTier(radius: 20, charges: 8, damage: 10f),  // 2
            new DigBombTier(radius: 23, charges: 10, damage: 12f), // 3
        };

        // ---- bomb throw and fuse (px, px/s, px/s², s) ----
        /// <summary>Fuse from the throw to the blast.</summary>
        public const float BombFuse = 1.4f;
        /// <summary>The bomb blinks hot for the last part of its fuse.</summary>
        public const float BombHotFuse = 0.6f;
        /// <summary>The blast radius ring shows for the last part of the fuse.</summary>
        public const float BombRingFuse = 0.7f;
        /// <summary>Throw speed along the aim, plus a lift upward so a level throw still arcs.</summary>
        public const float BombThrowSpeed = 110f, BombThrowLift = 40f;
        public const float BombGravity = 260f, BombMaxFall = 200f;
        /// <summary>Speed kept on a wall hit (sideways: a bomb thrown at a wall drops at its foot instead of bouncing back at you) and a floor bounce (upward).</summary>
        public const float BombWallBounce = 0.05f, BombFloorBounce = 0.2f;
        /// <summary>Sideways speed kept per frame rolling on a floor.</summary>
        public const float BombRollFriction = 0.82f;
        /// <summary>Wait between throws.</summary>
        public const float BombCooldown = 0.35f;

        // ---- ore knocked loose by a blast (nuggets) ----
        /// <summary>Ore cells in a blast are grouped into one nugget per square of this many px (same ore only).</summary>
        public const int NuggetGrid = 4;
        /// <summary>Nuggets fly out from the blast at up to this speed (plus <see cref="NuggetLift"/> upward).</summary>
        public const float NuggetSpray = 40f, NuggetLift = 30f, NuggetGravity = 300f, NuggetMaxFall = 200f;
        /// <summary>After this long a nugget is pulled to a miner within <see cref="NuggetMagnetRadius"/> (through rock) and taken at <see cref="NuggetTakeRadius"/>.</summary>
        public const float NuggetPickupDelay = 0.35f, NuggetMagnetRadius = 40f, NuggetMagnetSpeed = 170f, NuggetTakeRadius = 6f;

        public static DigBombTier BombAt(int rank) => Bombs[Math.Clamp(rank, 0, Bombs.Length - 1)];

        public static DigGrappleTier GrappleAt(int rank) => Grapple[Math.Clamp(rank, 0, Grapple.Length - 1)];
        public static DigScannerTier ScannerAt(int rank) => Scanner[Math.Clamp(rank, 0, Scanner.Length - 1)];
    }
}
