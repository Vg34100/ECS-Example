using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// HEALTH DROPS (2026-12-14 prototype, kept 2026-12-15): rare repair capsules. On in ARCADE and BLITZ runs
    /// (<see cref="ArenaModeDefinition.HealthDrops"/>), never in DAILY, BOSS RUSH or Story; in the sandbox through the FEATURES
    /// page (HEALTH DROPS row); the scenario key health:on forces them. Earned, not ambient: only VOLTAGE elites and escorts (Shielder, Warder) can drop one, and every boss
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

        /// <summary>Size of the capsule (px, about a small enemy's half size), mint like the HUD's heal colour.</summary>
        public const float CapsuleSize = 22f;
        public static readonly Color Color = new Color(132, 246, 168);
    }

    /// <summary>
    /// Candidate looks for the repair capsule (2026-12-15, the user disliked the old pill sprite; awaiting a pick). All are
    /// thin glowing vector lines in the heal mint with a white-hot "+" core, so none reads as an XP diamond (filled, small),
    /// an enemy (filled glyphs) or a shot (round dots). Scenario key healthlook:A|B|C.
    /// </summary>
    public enum ArenaHealthLook
    {
        /// <summary>A: a hollow hexagon frame (crisp line over a soft glow) with a bold "+" inside.</summary>
        HexCell,
        /// <summary>B: a hollow medical cross outline with a solid "+" core and four lock-on corner brackets that breathe in and out.</summary>
        CrossBrackets,
        /// <summary>C: a tiny ship hull outline (the player's rounded square) holding a "+", four segment pips orbiting it.</summary>
        HullKit,
    }

    /// <summary>Which capsule look draws (presentation only, not saved; set by the scenario key healthlook:).</summary>
    public static class ArenaHealthLooks
    {
        /// <summary>The recommended look (B: the cross shape says "repair" before the colour does; brackets say "pick me up").</summary>
        public const ArenaHealthLook Default = ArenaHealthLook.CrossBrackets;
        public static ArenaHealthLook Current { get; set; } = Default;

        /// <summary>"A" / "B" / "C" (or the enum name) to a look.</summary>
        public static bool TryParse(string text, out ArenaHealthLook look)
        {
            text = (text ?? string.Empty).Trim().ToUpperInvariant();
            look = text switch { "A" => ArenaHealthLook.HexCell, "B" => ArenaHealthLook.CrossBrackets, "C" => ArenaHealthLook.HullKit, _ => Default };
            if (text is "A" or "B" or "C") return true;
            return System.Enum.TryParse(text, true, out look);
        }
    }
}
