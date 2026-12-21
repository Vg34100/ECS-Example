using ECS_Base.Mechanics.SideScroller.Data;

namespace ECS_Base.Mechanics.PipMote.Data
{
    /// <summary>PIP &amp; MOTE's numbers (feel, combat, pickups). Untuned beyond playtests by the footage bot.</summary>
    public static class PipTuning
    {
        public static SideScrollerTuning Hero => SideScrollerTuning.Default;

        public const int HeroWidth = 12, HeroHeight = 14;
        public const int BaseHealth = 3;
        public const float HurtInvulnerability = 1.2f;
        public const float HurtKnockbackX = 160f, HurtKnockbackY = 200f;
        public const float StompBounce = 260f, StompBounceHeld = 360f;
        public const float RespawnDelay = 0.9f;
        /// <summary>Fall this far below the map and you lose a heart and go back to the last flag.</summary>
        public const int PitMargin = 24;

        // Mote
        public const float MoteRange = 150f, MoteThrowSpeed = 420f, MoteReturnSpeed = 380f;
        public const float MoteLight = 70f, MoteLightThrown = 95f, HeroLight = 40f, LanternLight = 110f;
        public const float FlipTime = 4f;

        // Pickups
        public const int PrizeSeeds = 5;
        public const float MagnetRadius = 0f;
        public const float HitStopStomp = 0.05f, HitStopHurt = 0.08f;

        // Boss
        public const int BossHealth = 6;
    }
}
