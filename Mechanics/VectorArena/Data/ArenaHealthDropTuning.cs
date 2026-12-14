using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// HEALTH DROPS (2026-12-14 PROTOTYPE, design not approved): rare repair capsules. OFF by default in ranked Arcade;
    /// on through the sandbox FEATURES page (HEALTH DROPS row) or the scenario key health:on; never in Story (no mission
    /// asks for them). Earned, not ambient: only VOLTAGE elites and escorts (Shielder, Warder) can drop one, and every boss
    /// leaves one when it goes down. A capsule heals <see cref="HealAmount"/> (or <see cref="HealMaxShare"/> of a big pool),
    /// never above max; VOLTAGE SCARCE REPAIRS halves it like the Hull repair card. It waits for a hurt ship (a full ship
    /// neither pulls nor takes it), blinks for its last <see cref="WarnSeconds"/> and is gone after <see cref="Lifetime"/>.
    /// Every number here is untuned. Generic pieces: Mechanics/Pickups. Glue: Systems/ArenaHealthDrops.cs; drawn by
    /// ArenaFeaturePresentationSystem.
    /// </summary>
    public static class ArenaHealthDropTuning
    {
        /// <summary>Chance a killed VOLTAGE elite drops a capsule.</summary>
        public const float EliteChance = .25f;
        /// <summary>Chance a killed escort (Shielder, Warder) drops a capsule.</summary>
        public const float EscortChance = .10f;
        /// <summary>A boss going down always leaves one (where it was last seen, pulled inside the arena).</summary>
        public const bool BossAlwaysDrops = true;
        /// <summary>Seconds after a random drop before the next random one can happen (boss drops ignore it).</summary>
        public const float MinSecondsBetweenDrops = 20f;
        /// <summary>At most this many capsules in the arena (a boss drop still comes).</summary>
        public const int MaxOnField = 2;

        /// <summary>Health per capsule, or this share of max health when that is more (Arcade starts at 10 HP: 1 HP).</summary>
        public const float HealAmount = 1f, HealMaxShare = .1f;

        /// <summary>Seconds on the floor; the last <see cref="WarnSeconds"/> it blinks (faster near the end).</summary>
        public const float Lifetime = 8f, WarnSeconds = 2.5f;
        /// <summary>Small magnet (px from the ship's centre, px/s) and how close counts as collected.</summary>
        public const float MagnetRadius = 44f, MagnetSpeed = 240f, CollectRadius = 18f;

        /// <summary>Look: a vector capsule (px), a "+" inside, mint like the HUD's heal colour.</summary>
        public const float CapsuleWidth = 14f, CapsuleHeight = 22f;
        public static readonly Color Color = new Color(132, 246, 168);
    }
}
