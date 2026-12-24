namespace ECS_Base.Mechanics.PipMote.Data
{
    /// <summary>Feel numbers (squash, shake, hit stop, sparkles, the seed chain, the level-clear moment). Footage-tuned.</summary>
    public static class PipJuice
    {
        // Squash and stretch (+ = wider and flatter, - = taller)
        public const float JumpStretch = -0.28f, LandSquashPerSpeed = 1f / 800f, LandSquashMax = 0.38f, PoundSquash = 0.45f;
        public const float SquashRecover = 14f;

        // Stomps and pounds
        public const float StompShake = 0.18f, StompHitStop = 0.06f;
        public const float PoundShake = 0.3f, PoundHitStop = 0.05f;
        public const float EnemyPopRing = 12f, EnemyPopSpeed = 150f;

        // Seeds picked up in a row ring higher: +ChainPitchStep per seed up to ChainPitchMax, chain ends after the window.
        public const float SeedChainWindow = 0.6f, ChainPitchStep = 0.08f, ChainPitchMax = 0.9f;

        // Thrown Mote leaves sparkles this often (seconds).
        public const float MoteTrailEvery = 0.03f;

        // Level clear: slow motion for a moment, then the card.
        public const float ClearSlowMo = 0.5f, ClearSlowScale = 0.35f;
        public const int ClearConfetti = 46;
        public static readonly Microsoft.Xna.Framework.Color[] ConfettiColors =
        {
            new(255, 220, 110), new(250, 120, 150), new(120, 200, 255), new(150, 230, 120), new(255, 255, 255),
        };

        // Power-up pickup
        public const float PowerFlash = 0.6f, PowerShake = 0.15f;
    }
}
