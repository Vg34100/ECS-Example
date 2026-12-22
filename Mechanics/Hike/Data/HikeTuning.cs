using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Data;
using ECS_Base.Mechanics.PixelTerrain.Data;

namespace ECS_Base.Mechanics.Hike.Data
{
    /// <summary>Highpine's numbers in one place (pixels, seconds, coins).</summary>
    public static class HikeTuning
    {
        public const float Zoom = 2f;
        public const int StartSegments = 2;
        /// <summary>Segments the summit chimney needs (12 tiles of wall; the world generator checks 4 is not enough).</summary>
        public const int SummitSegments = 5;
        public const float StaminaPerSegment = 1f;
        public const float StaminaRecharge = 2.2f;
        /// <summary>A climb-jump costs this much stamina (so bouncing between two walls is not free height).</summary>
        public const float ClimbJumpCost = .35f;

        public static readonly PixelHitbox HeroBox = new PixelHitbox(12, 20, 2, 2);

        /// <summary>Moss on the shared side-scroller controller (numbers kept from round 1's motor; no wall jump without claws).</summary>
        public static SideScrollerTuning Hero => new SideScrollerTuning
        {
            RunSpeed = 128f, GroundAcceleration = 1200f, TurnAcceleration = 2000f, GroundDeceleration = 1600f,
            AirAcceleration = 900f, AirDeceleration = 450f, ForceToSpeed = 0f,
            JumpSpeed = 338f, Gravity = 950f, FallGravityMultiplier = 1.3f, MaxFallSpeed = 340f, JumpCutMultiplier = .45f,
            ApexThreshold = 45f, ApexGravityMultiplier = .6f, CoyoteTime = .1f, JumpBufferTime = .12f,
            AirJumps = 0, WallSlide = false, WallJump = false, WallContactPixels = 4, DropThroughTime = .22f,
        };

        public static SideClimbComponent Claws { get { var c = SideClimbComponent.Default; c.JumpY = 200f; c.JumpStaminaCost = ClimbJumpCost; return c; } }
        public static SideGlideComponent Cape => SideGlideComponent.Default;
        public static SideDashComponent Charm => SideDashComponent.Default;
        public static SideSlamComponent Boots => SideSlamComponent.Default;
        public static SideSwimComponent Goggles => SideSwimComponent.Default;

        // Bonk (light combat).
        public const float BonkReach = 20f;
        public const float BonkHeight = 18f;
        public const float BonkTime = .18f;
        public const float BonkCooldown = .28f;
        public const float StompBounce = 260f;
        public const float HurtKnockbackX = 170f, HurtKnockbackY = 190f, HurtInvulnerable = 1f;
        public const int CritterCoinDrop = 2;
        public const float CritterRespawn = 40f;

        // Interaction.
        public const float TalkRange = 34f;
        /// <summary>NPC name tags fade in within this distance (px), so NPCs read from a distance.</summary>
        public const float NameTagRange = 260f;
        public const float PickupRange = 14f;
        public const float CampfireRange = 26f;

        // Shop.
        public const int ClawsPrice = 25, SeedPrice = 40, CompassPrice = 30;

        // Minigames.
        public const float RaceLimit = 20f, RaceCountdown = 3f, RaceKipSeconds = 15.5f;
        public const int FishNeeded = 3, FishCoins = 5;
        public const int LetterCoins = 20;

        // Camera.
        public const float CameraFollow = 7f, CameraLookAhead = 40f, CameraLookUp = 30f;
    }
}
