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
        // Three variants (ArenaEchoMode, same order as the names): EARNED (default), WAKE, CLASSIC. CLASSIC was 2.5x free firepower (3 echoes at
        // 50% copying every upgrade): the reworks make an echo something you steer (WAKE) or earn and keep (EARNED).
        public static readonly string[] EchoModeNames = { "EARNED", "WAKE", "CLASSIC" };

        // WAKE: no shots. The echo flies your last WakeReplaySeconds again; its hull hurts what it passes through.
        /// <summary>A new wake echo every N seconds...</summary>
        public const float WakeInterval = 8f;
        /// <summary>...replaying the last N seconds once (shorter than the interval: a beat of quiet between echoes).</summary>
        public const float WakeReplaySeconds = 7f;
        /// <summary>Two can overlap only while one fades out and the next fades in.</summary>
        public const int WakeMaxEchoes = 2;
        /// <summary>Hull radius round the echo's centre (the ship is 28 px: a little wider so the line reads).</summary>
        public const float WakeHullRadius = 18f;
        /// <summary>Per touch: a Chaser/Seeker (2 HP) dies on contact, a Charger (6) needs three ticks, a Tank (15) eight.</summary>
        public const float WakeDamage = 2f;
        /// <summary>The same enemy is hurt at most once per this many seconds.</summary>
        public const float WakeTickSeconds = .4f;
        /// <summary>Bosses take this share of the hull damage (0.5 per tick: a scratch, not a boss killer).</summary>
        public const float WakeBossDamageScale = .25f;
        /// <summary>The hull erases enemy shots it touches: laying your wake behind you is also cover.</summary>
        public const bool WakeErasesShots = true;
        /// <summary>The timed modes' (WAKE, CLASSIC) ring round the ship fills in this many steps, like EARNED's kill pips (a smooth fill read as a loading circle).</summary>
        public const int EchoTimerSegments = 8;
        public const float EchoHitFlashSeconds = .25f;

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

        // CLASSIC (the original):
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
        /// <summary>
        /// "You, in the past": a pale, faintly blue ghost of the white player ship. Was ECHO amber (255,186,96), which read as
        /// a Seeker (245,156,89). No enemy is this pale and unsaturated (the palette is saturated reds, pinks, purples,
        /// oranges, teals, blues and greens); the nearest are the Sweeper's grey rim (196,202,222, on a black, static body)
        /// and THE CHORUS (246,244,255, Story only, where hooks never run). Bluer and paler than the cyan shape trail.
        /// </summary>
        public static readonly Color EchoColor = new Color(208, 220, 255);
        public const float EchoFadeSeconds = .5f;
        /// <summary>A looping echo fades out over the end of its path and back in over the start (no jump at the seam).</summary>
        public const float EchoSeamFadeSeconds = .25f;

        /// <summary>Fire slots recorded for echoes.</summary>
        public const int PrimarySlot = 0, SecondarySlot = 1;
    }
}
