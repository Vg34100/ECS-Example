using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// ECHOES as the ECHO ship flies them (EARNED, 2026-12-05; the WAKE / CLASSIC variants and CLOSE THE SHAPE were cut
    /// 2026-12-12). Every number the echoes use lives here, plus the world popups' length.
    /// </summary>
    public static class ArenaHookTuning
    {
        /// <summary>World popups ("PULSE") last this long.</summary>
        public const float PopupSeconds = 1.1f;

        // EARNED: a kill chain earns one shooting echo; a hit shatters it.
        /// <summary>
        /// Kills without being hit to earn an echo. Kills, not "15 s without a hit": a no-hit timer pays you for hiding
        /// (kiting at range, idling between waves), kills pay you for engaging, and a hit resets the chain either way.
        /// </summary>
        public const int EarnedKillsNeeded = 10;
        /// <summary>The earned echo loops your last N seconds until you are hit.</summary>
        public const float EarnedReplaySeconds = 10f;
        public const int EarnedMaxEchoes = 1;
        public const float EchoShatterSeconds = .6f;
        /// <summary>Echo shots deal this share of the same shot's damage.</summary>
        public const float EchoDamage = .5f;
        public const float EchoSampleInterval = 1f / 60f;
        /// <summary>
        /// "You, in the past": a pale, faintly blue ghost of the white player ship. Was ECHO amber (255,186,96), which read as
        /// a Seeker (245,156,89). No enemy is this pale and unsaturated (the palette is saturated reds, pinks, purples,
        /// oranges, teals, blues and greens); the nearest are the Sweeper's grey rim (196,202,222, on a black, static body)
        /// and THE CHORUS (246,244,255, Story only).
        /// </summary>
        public static readonly Color EchoColor = new Color(208, 220, 255);
        public const float EchoFadeSeconds = .5f;
        /// <summary>A looping echo fades out over the end of its path and back in over the start (no jump at the seam).</summary>
        public const float EchoSeamFadeSeconds = .25f;

        /// <summary>Fire slots recorded for echoes.</summary>
        public const int PrimarySlot = 0, SecondarySlot = 1;
    }
}
