using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// GRAZE (2026-12-05 prototype, general feature, off by default, never in Story): enemy shots that pass close to the
    /// ship without hitting it fill a segmented meter under the ship; a full meter fires a payoff on its own (no button).
    /// PULSE clears every enemy shot and hurts enemies near you; OVERDRIVE speeds up your weapons for a few seconds.
    /// Switched on in the sandbox (HOOKS page, GRAZE row) or by the autoplay scenario key graze:pulse / graze:overdrive.
    /// </summary>
    public static class ArenaGrazeTuning
    {
        public static readonly string[] ModeNames = { "OFF", "PULSE", "OVERDRIVE" };

        /// <summary>
        /// Centre-to-centre distances. The ship is a 28 px box and an enemy shot a 10 px box, so they touch at 19 px
        /// straight on (up to ~27 px corner to corner, but a shot that touches is removed before its closest approach,
        /// so it never counts). 42 px = the shot passes within about 23 px of the hull.
        /// </summary>
        public const float InnerRadius = 19f;
        public const float OuterRadius = 42f;
        /// <summary>Grazes to fill the meter (one pip each).</summary>
        public const int MeterPips = 8;
        /// <summary>A volley passing at once counts one graze per this many seconds (Sprayer fans, boss rings).</summary>
        public const float MinInterval = .09f;
        /// <summary>
        /// Taking damage costs this share of the meter (whole pips, rounded down). Off: with 1/2 (and then 1/3) the
        /// autoplay bots got hit about as often as they grazed, and the meter never filled in 40 s of crowded play.
        /// </summary>
        public const float HitDrain = 0f;

        // PULSE
        public const float PulseRadius = 190f;
        public const float PulseDamage = 4f;
        public const float PulseBossDamage = 6f;
        /// <summary>The visible wave expands to this radius (it clears shots everywhere at once; the ring is the read).</summary>
        public const float PulseRingRadius = 720f;
        public const float PulseRingSeconds = .42f;

        // OVERDRIVE
        public const float OverdriveSeconds = 6f;
        /// <summary>Weapon cooldowns are multiplied by this (.55 = ~80% more shots).</summary>
        public const float OverdriveCooldownScale = .55f;

        // Feedback
        public const float SparkSeconds = .2f;
        /// <summary>The meter row sits this far below the ship's centre (the EARNED echo meter rings the ship at 25 px).</summary>
        public const float MeterOffsetY = 31f;
        public const float PipWidth = 4f, PipHeight = 3f, PipGap = 1.5f;
        /// <summary>An empty meter fades out after this long without a graze.</summary>
        public const float MeterIdleFadeSeconds = 2.5f;
        public const float BreakSeconds = .32f;

        public static readonly Color GrazeColor = new Color(255, 226, 150);
        public static readonly Color PulseColor = new Color(255, 244, 214);
        public static readonly Color OverdriveColor = new Color(255, 168, 72);
    }
}
