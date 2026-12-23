using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Data;
using ECS_Base.Mechanics.SideScroller.Systems;

namespace ECS_Base.Mechanics.PipMote.Data
{
    /// <summary>PIP &amp; MOTE's numbers (feel, combat, pickups). Untuned beyond playtests by the footage bot.</summary>
    public static class PipTuning
    {
        public static SideScrollerTuning Hero => SideScrollerTuning.Default;
        // Pip's moves on the shared SideScroller move add-ons (owning the component = owning the move).
        /// <summary>AIR DIVE = the shared dash in its lunge shape: air only, once per air time, a wall jump gives it back.</summary>
        public static SideDashComponent Dive => SideDashComponent.DefaultLunge;
        /// <summary>BELLY SLIDE + SLIDE HOP (dive button on the ground, or a dive that lands).</summary>
        public static SideSlideComponent Slide => SideSlideComponent.Default;
        /// <summary>GROUND POUND + POUND JUMP = the shared slam with a landing window. Windup .14 = the round-2 hang of
        /// .12 s plus its standing frame (the drop starts on frame 9 either way).</summary>
        public static SideSlamComponent Pound => new SideSlamComponent
        {
            Windup = .14f, Speed = 470f, Acceleration = 900f, MinAirTime = .06f, FromDash = true,
            Recover = .14f, JumpWindow = .2f, JumpSpeed = 445f, JumpBuffer = .12f,
        };
        public static SideMoveSet MoveSet => new SideMoveSet { Dash = Dive, Slide = Slide, Slam = Pound };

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
