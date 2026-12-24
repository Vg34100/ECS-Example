namespace ECS_Base.Mechanics.PipMote.Data
{
    /// <summary>
    /// THORNBACK's numbers (round 4 rework: every attack is TELL -> ATTACK -> OPENING). A run of 8 health = 4 pounds or
    /// 8 stomps in his openings. Every tell lasts at least 0.9 s (red flash and a "!"), every opening long enough to walk
    /// 6 tiles and jump (about 1.3 s). His spikes fold flat and he glows gold while open.
    /// </summary>
    public static class PipBossTuning
    {
        public const int Health = 8;
        public const int StompDamage = 1, PoundDamage = 2;
        /// <summary>Phase 2 from this health down, phase 3 from <see cref="Phase3At"/>.</summary>
        public const int Phase2At = 5, Phase3At = 2;
        /// <summary>The shortest tell any attack has.</summary>
        public const float MinTell = 0.9f;

        // CHARGE: wind-up, charge into the wall, horn stuck = opening. Mote during the wind-up opens him at once.
        public const float WindUp = 1.1f, WindUpStep = 0.1f, WindUpMin = MinTell;
        public const float ChargeSpeed = 170f, ChargeSpeedStep = 30f;
        public const float WallDaze = 2.2f, WallDazeStep = 0.2f, MoteDaze = 1.8f;

        // LEAP (phase 2+): crouch, leap at Pip; landing sends two quake ridges each way and leaves the horn stuck.
        // Mote hitting him mid-leap flips him over: a longer opening.
        public const float LeapTell = MinTell, LeapSpeedY = 400f, LeapMaxX = 220f, LeapTime = 0.95f;
        public const float RidgeSpeed = 175f, RidgeHeight = 22f, RidgeGap = 0.32f, RidgeLife = 2.4f;
        public const float StuckDaze = 1.6f, FlipDaze = 2.6f;

        // FURY (phase 3): charges bounce off the walls before the last one sticks; seed volleys end out of breath.
        public const int Phase3Charges = 2;
        public const int Volleys = 3;
        public const float SpitTell = MinTell, VolleyGap = 0.6f, VolleySpread = 45f, SpitDaze = 1.6f;

        public const float HurtTime = 0.7f;
    }
}
