using System;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// vr3-bossfeel: how a shot landing on a boss reads. "I attack THE CHORUS and feel no feedback": its core is white,
    /// so the white hit flash changed nothing, and while its fragments shield it every shot vanished without a sign.
    /// Every damaging hit on a boss now flashes in a color that shows on that body, marks the impact point and ticks;
    /// every hit that does no damage shows a gray glance and a dull tick.
    /// </summary>
    public static class ArenaHitFeedbackTuning
    {
        /// <summary>Flash used when the body is already close to its flash color (white bodies: Chorus core, Architect core).</summary>
        public static readonly Color ContrastFlash = new Color(255, 96, 200);
        /// <summary>Summed RGB distance below which a flash would not show on the body.</summary>
        public const int MinFlashContrast = 150;
        /// <summary>The "no damage" glance.</summary>
        public static readonly Color BlockedColor = new Color(158, 176, 204);
        public const float HitCueSeconds = .12f, BlockedCueSeconds = .2f;

        public static int ColorDistance(Color a, Color b) => Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B);

        /// <summary>The flash color to draw on a body of <paramref name="fill"/>: its own flash unless that would not show.</summary>
        public static Color FlashFor(Color fill, Color flash) => ColorDistance(fill, flash) < MinFlashContrast ? ContrastFlash : flash;
    }
}
