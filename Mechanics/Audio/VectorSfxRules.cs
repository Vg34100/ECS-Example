namespace ECS_Base.Mechanics.Audio
{
    /// <summary>
    /// Volumes and stacking rules of VECTOR's repeated combat sounds (vr2-upgrades, 2026-12-27: "the bounce off a wall
    /// sound is way too high, and with so many bullets it sounds like too much"). Each sound shares one voice per short
    /// window, caps how many voices ring at once and ducks while many do. The player-hurt sound is never limited.
    /// </summary>
    public static class VectorSfxRules
    {
        /// <summary>Player shot (unchanged since 2026-12-04): 45 ms grouping, 0.75 duck when shots come within 120 ms.</summary>
        public const float LaserVolume = .30f, LaserDuck = .75f;
        public const double LaserDuckGap = .12;
        public static readonly SoundThrottle Laser = new SoundThrottle(.045);

        /// <summary>Wall bounce: was the hit chirp at 0.75 for every bounce. Now a soft tick at 0.14, one per 45 ms,
        /// at most 3 within 120 ms, ducked 20% per ringing voice (floor 40%).</summary>
        public const float BounceVolume = .14f;
        public static readonly SoundThrottle Bounce = new SoundThrottle(.045, maxVoices: 3, voiceLength: .12, duckPerVoice: .2f, duckFloor: .4f);

        /// <summary>Enemy deaths and blasts: one per 30 ms, at most 4 within 300 ms, ducked 15% per voice (floor 40%).</summary>
        public const float ExplosionVolume = .85f;
        public static readonly SoundThrottle Explosion = new SoundThrottle(.03, maxVoices: 4, voiceLength: .3, duckPerVoice: .15f, duckFloor: .4f);

        /// <summary>Crit ping: one per 50 ms, at most 2 within 110 ms.</summary>
        public const float CritVolume = .5f;
        public static readonly SoundThrottle Crit = new SoundThrottle(.05, maxVoices: 2, voiceLength: .11, duckPerVoice: .2f, duckFloor: .5f);

        /// <summary>Beam hits on enemies: was the full hit chirp per target. Now 0.35, one per 40 ms, at most 3 within 100 ms.</summary>
        public const float EnemyHitVolume = .35f;
        public static readonly SoundThrottle EnemyHit = new SoundThrottle(.04, maxVoices: 3, voiceLength: .1, duckPerVoice: .2f, duckFloor: .4f);

        /// <summary>vr3-bossfeel: a shot that damages a boss: a quiet hit chirp, one per 70 ms, at most 2 within 140 ms
        /// (a stream of shots into a boss is a steady tick, not a buzz).</summary>
        public const float BossHitVolume = .22f;
        public static readonly SoundThrottle BossHit = new SoundThrottle(.07, maxVoices: 2, voiceLength: .14, duckPerVoice: .25f, duckFloor: .5f);

        /// <summary>vr3-bossfeel: a shot that did no damage (shield, invulnerable phase, a decoy): a dull low tick, one per
        /// 90 ms, at most 2 within 180 ms.</summary>
        public const float BlockedVolume = .3f;
        public static readonly SoundThrottle Blocked = new SoundThrottle(.09, maxVoices: 2, voiceLength: .18, duckPerVoice: .25f, duckFloor: .5f);
    }
}
