using System;
using ECS_Base.Mechanics.Input.Rumble;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// Every number of the round-1 juice pass (feel timings, not balance): burst sizes, sparks, slow motion, impact frames,
    /// the boss death sequence, the player's death beat, spawn warnings, the clutter limit and the rumble table.
    /// </summary>
    public static class ArenaJuiceTuning
    {
        // ---- Kill bursts sized to the enemy ----
        /// <summary>Burst scale of a kill: a Chaser (24 px, 2 HP) is about 0.9, a Tank (33 px, 15 HP) about 1.7. Size counts
        /// more than health so a tough small thing still pops small.</summary>
        public static float BurstScale(float sizePixels, float maxHealth)
        {
            float bySize = Math.Max(0f, sizePixels) / 24f;
            float byHealth = Math.Min(2f, MathF.Sqrt(Math.Max(0f, maxHealth) / 3f));
            return Math.Clamp(bySize * (.75f + .25f * byHealth), BurstMin, BurstMax);
        }
        public const float BurstMin = .6f, BurstMax = 2.2f;
        /// <summary>Kills at or above this scale count as big (impact frame, kill rumble).</summary>
        public const float BigKillScale = 1.5f;

        // ---- Sparks (thin lines with drag, drawn under shots and ships) ----
        /// <summary>Sparks per kill: grows with the square of the burst scale (small pop ~5, Tank ~16).</summary>
        public static int SparkCount(float scale) => Math.Clamp((int)MathF.Round(SparksAtScaleOne * scale * scale), 3, MaxSparksPerKill);
        public const float SparksAtScaleOne = 8f;
        public const int MaxSparksPerKill = 28;
        public const float SparkSpeedMin = 150f, SparkSpeedMax = 330f, SparkDrag = 3.6f, SparkLife = .6f, SparkLifeJitter = .2f;
        /// <summary>A spark's line is its speed x this (seconds of travel), clamped.</summary>
        public const float SparkStretch = .035f, SparkMinLength = 3f, SparkMaxLength = 14f, SparkWidth = 1.6f;
        /// <summary>Hard cap of live sparks in the world (oldest are retired first).</summary>
        public const int MaxLiveSparks = 420;

        // ---- Clutter around the ship ----
        /// <summary>The clutter meter looks at this circle around the ship.</summary>
        public const float ClutterRadius = 90f;
        /// <summary>Share of that circle effects may cover (the tests and the governor keep it under this).</summary>
        public const float ClutterLimit = .12f;
        /// <summary>Sparks inside this distance of the ship fade (a clear bubble around the hull).</summary>
        public const float ClearBubble = 44f;
        /// <summary>The governor starts thinning new sparks near the ship once clutter passes this share of the limit.</summary>
        public const float GovernorStart = .55f;
        /// <summary>New sparks within this distance of the ship are subject to the governor.</summary>
        public const float GovernorRadius = 150f;
        /// <summary>Kills right next to the ship keep this share of their sparks (rising to all of them at GovernorRadius).</summary>
        public const float NearShipSparkShare = .35f;

        // ---- Slow motion (game time scale for real seconds) ----
        public const float BossKillSlowSeconds = 1.1f, BossKillSlowScale = .3f;
        public const float WaveClearSlowSeconds = .45f, WaveClearSlowScale = .35f;
        /// <summary>Wave-clear slow motion skips waves cleared sooner than this after the last one (keeps it special).</summary>
        public const float WaveClearMinGap = 18f;
        public const float DeathSlowSeconds = 1.0f, DeathSlowScale = .25f;

        // ---- Impact frames (rendered frames, not seconds) ----
        public const int ImpactFramesBig = 2, ImpactFramesHuge = 3;
        public const float ImpactMinGap = .25f;
        /// <summary>Impact disc radius = target half-size x this, clamped.</summary>
        public const float ImpactRadiusScale = 2.4f, ImpactRadiusMin = 34f, ImpactRadiusMax = 150f;

        // ---- Boss death sequence (real seconds; the player never loses control) ----
        public const float BossWreckSeconds = 1.5f, BossWreckPopInterval = .11f;
        public const int BossWreckPiecesPerPop = 2, BossFinalSparks = 60, BossFinalFragments = 12;

        // ---- Player death beat: the Arcade game over card waits this long (real seconds) ----
        public const float DeathBeatSeconds = 1.05f;
        public const int DeathSparks = 40;

        // ---- Spawn warnings ----
        /// <summary>Lead time of an Arcade spawn marker (was 0.62 s; VOLTAGE SHORT FUSE still scales it).</summary>
        public const float SpawnWarningSeconds = .8f;
        /// <summary>The converging ring starts at this multiple of the marker radius and closes to 1.</summary>
        public const float SpawnRingStart = 2.4f;
        /// <summary>The marker radius is at least this many px (small enemies still get a readable marker).</summary>
        public const float SpawnMinRadius = 16f;

        // ---- Rumble (low = heavy motor, high = buzz; HIGH setting = these values) ----
        public static RumbleRequest HitTaken => new RumbleRequest(.75f, .55f, .24f, 4);
        public static RumbleRequest Dash => new RumbleRequest(.0f, .32f, .08f, 1);
        public static RumbleRequest Ability => new RumbleRequest(.45f, .3f, .18f, 2);
        public static RumbleRequest SlowShot => new RumbleRequest(.0f, .18f, .05f, 0);
        /// <summary>Kill rumble by burst scale: small kills are a faint tick, big ones a real knock.</summary>
        public static RumbleRequest Kill(float scale) => scale >= BigKillScale
            ? new RumbleRequest(.35f + .15f * (scale - BigKillScale), .3f, .14f, 2)
            : new RumbleRequest(.0f, .1f + .06f * scale, .045f, 0);
        public static RumbleRequest BossPhase => new RumbleRequest(.7f, .6f, .38f, 5);
        public static RumbleRequest BossWreckRoll => new RumbleRequest(.35f, .25f, BossWreckSeconds, 5, RumbleShape.Flat, "boss-wreck");
        public static RumbleRequest BossWreckPop => new RumbleRequest(.25f, .45f, .08f, 5);
        public static RumbleRequest BossFinal => new RumbleRequest(1f, .8f, .6f, 6);
        /// <summary>REWRITE channel: a gentle pulse while channeling (re-sent each frame with the same key).</summary>
        public static RumbleRequest Channel(float progress, float clock)
        {
            float pulse = .5f + .5f * MathF.Sin(clock * MathF.Tau * (2.5f + 2.5f * progress));
            return new RumbleRequest(.04f + .08f * progress * pulse, .08f + .12f * pulse, .07f, 1, RumbleShape.Flat, "rewrite-channel");
        }
        public static RumbleRequest RewriteLanded => new RumbleRequest(.6f, .35f, .2f, 3);
        public static RumbleRequest PlayerDeath => new RumbleRequest(1f, .85f, .65f, 7);
        /// <summary>Played when the RUMBLE setting changes, so the player feels the new strength.</summary>
        public static RumbleRequest Preview => new RumbleRequest(.5f, .4f, .25f, 1);
        /// <summary>Primary shots rumble only for slow weapons (seconds between shots at least this).</summary>
        public const float SlowShotInterval = .3f;
    }
}
