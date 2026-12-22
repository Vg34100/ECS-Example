using ECS_Base.Mechanics.SideScroller.Data;

namespace ECS_Base.Mechanics.PipMote.Data
{
    /// <summary>PIP &amp; MOTE's numbers (feel, combat, pickups). Untuned beyond playtests by the footage bot.</summary>
    public static class PipTuning
    {
        public static SideScrollerTuning Hero => SideScrollerTuning.Default;
        /// <summary>Air dive, belly slide, slide hop, ground pound, pound jump (numbers in SideScrollerMoveTuning.Default).</summary>
        public static SideScrollerMoveTuning Moves => SideScrollerMoveTuning.Default;

        // Moves in PIP &amp; MOTE
        /// <summary>A diving Pip catches a thrown Mote within this distance (center to center) once Mote has flown this far.</summary>
        public const float CatchRadius = 15f, CatchMinTravel = 20f;
        /// <summary>Dive catches per air time: one catch = one extra dive (keeps catch routes readable).</summary>
        public const int CatchesPerAir = 1;
        /// <summary>A pound landing dazes ground enemies this close (px, horizontal / vertical).</summary>
        public const float PoundShockX = 44f, PoundShockY = 20f;
        public const float PoundStompBounce = 300f;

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
        public const int BossHealth = PipBossTuning.Health;
    }
}
