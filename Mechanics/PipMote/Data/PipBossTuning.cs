namespace ECS_Base.Mechanics.PipMote.Data
{
    /// <summary>
    /// THORNBACK's numbers. Balance by reading: a run of 8 health = 4 pounds or 8 stomps on a dazed boss. Every daze
    /// lasts long enough to walk 6 tiles and jump (about 1.4 s), and every attack has a tell of at least 0.6 s.
    /// </summary>
    public static class PipBossTuning
    {
        public const int Health = 8;
        public const int StompDamage = 1, PoundDamage = 2;
        /// <summary>Phase 2 from this health down, phase 3 from <see cref="Phase3At"/>.</summary>
        public const int Phase2At = 5, Phase3At = 2;

        // Phase 1: wind-up, then a charge into the wall.
        public const float WindUp = 0.9f, WindUpStep = 0.1f, WindUpMin = 0.65f;
        public const float ChargeSpeed = 170f, ChargeSpeedStep = 30f;
        public const float WallDaze = 2.2f, WallDazeStep = 0.25f, MoteDaze = 1.8f;

        // Phase 2: leap at Pip; landing sends two quake ridges each way (a dive or a pound jump clears both).
        public const float LeapTell = 0.7f, LeapSpeedY = 400f, LeapMaxX = 220f, LeapTime = 0.95f;
        public const float RidgeSpeed = 175f, RidgeHeight = 22f, RidgeGap = 0.32f, RidgeLife = 2.4f;
        public const float StuckDaze = 1.5f, FlipDaze = 2.6f;

        // Phase 3: charges bounce off walls; spits between; ceiling stones.
        public const int Phase3Charges = 2;
        public const int Volleys = 3;
        public const float VolleyGap = 0.6f, VolleySpread = 45f;
        public const float StoneShake = 0.5f, StoneGravity = 900f, StoneRegrow = 5f, StoneDaze = 2.2f;
        /// <summary>A pound shakes the nearest stone within this horizontal distance of Pip.</summary>
        public const float StoneReach = 72f;

        public const float HurtTime = 0.7f;
    }
}
