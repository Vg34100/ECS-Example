using ECS_Base.Mechanics.TrailLoop.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// PROTOTYPE gameplay hooks (2026-12-05): CLOSE THE SHAPE and ECHOES. Both are off unless switched on in the
    /// sandbox (HOOKS page), on the Arcade loadout (H / Y cycles), or by an autoplay scenario (hook:shape / hook:echo).
    /// Every number the hooks use lives here.
    /// </summary>
    public static class ArenaHookTuning
    {
        // ---------------- CLOSE THE SHAPE ----------------
        /// <summary>
        /// The ship moves at ~155 px/s, so a 5 s trail is ~775 px: a loop of radius up to ~120 px. 2.5 s made loops so
        /// small (r ~60) that only one or two enemies ever fit; at 4 s a lap round a group (r ~105) lost its tail before
        /// it closed.
        /// </summary>
        public const float TrailSeconds = 5f;
        public const float TrailMaxLength = 1000f;
        public const float TrailSampleSpacing = 9f;
        /// <summary>Smaller loops are ignored (a circle of radius ~40 px).</summary>
        public const float MinArea = 5000f;
        /// <summary>Touching your own trail closes it (half the ship's width): exact crossings are fiddly on a stick.</summary>
        public const float CloseRadius = 14f;
        public const float Cooldown = .6f;
        public const int MinLoopPoints = 8;

        /// <summary>Bosses inside a loop lose this share of their max health (at least <see cref="BossDamageMin"/>).</summary>
        public const float BossDamageFraction = .08f;
        public const float BossDamageMin = 12f;

        /// <summary>Score multiplier: 1 + one per two enemies inside + one per <see cref="AreaPerMultiplier"/> enclosed, capped.</summary>
        public const float AreaPerMultiplier = 30000f;
        public const int MaxMultiplier = 8;
        /// <summary>A loop kill is worth this much extra per step of multiplier above 1 (a normal kill is 100).</summary>
        public const int ScorePerEnemyStep = 100;
        public const int ScorePerBoss = 250;

        public const float FlashSeconds = .55f;
        public const float PopupSeconds = 1.1f;
        public static readonly Color TrailColor = new Color(170, 236, 255);
        public static readonly Color ShapeColor = new Color(126, 229, 246);

        public static TrailLoopSettings Settings => new TrailLoopSettings
        {
            MaxAge = TrailSeconds,
            MaxLength = TrailMaxLength,
            SampleSpacing = TrailSampleSpacing,
            MinArea = MinArea,
            CloseRadius = CloseRadius,
            Cooldown = Cooldown,
            MinLoopPoints = MinLoopPoints
        };

        /// <summary>Multiplier for a loop that killed <paramref name="enemies"/> enemies over <paramref name="area"/>.</summary>
        public static int Multiplier(int enemies, float area)
        {
            if (enemies <= 0) return 1;
            return System.Math.Clamp(1 + (enemies + 1) / 2 + (int)(area / AreaPerMultiplier), 2, MaxMultiplier);
        }

        // ---------------- ECHOES ----------------
        /// <summary>An echo of the last N seconds every N seconds (sandbox choices; the first is the default).</summary>
        public static readonly float[] EchoIntervals = { 20f, 10f, 5f };
        public const float DefaultEchoInterval = 20f;
        /// <summary>
        /// Echoes replay their recording this many times, so up to <see cref="MaxEchoes"/> fly at once (a single replay
        /// would mean one echo at a time, never a stack).
        /// </summary>
        public const int EchoLoops = 3;
        public const int MaxEchoes = 3;
        /// <summary>Echo shots deal this share of the same shot's damage.</summary>
        public const float EchoDamage = .5f;
        public const float EchoSampleInterval = 1f / 60f;
        /// <summary>ECHO amber (StorySpeaker.Echo).</summary>
        public static readonly Color EchoColor = new Color(255, 186, 96);
        public const float EchoFadeSeconds = .5f;

        /// <summary>Fire slots recorded for echoes.</summary>
        public const int PrimarySlot = 0, SecondarySlot = 1;
    }
}
