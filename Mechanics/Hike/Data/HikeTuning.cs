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

        // Round 4: stamina is the island's one resource (climb, glide, dash, swim). Numbers per stamina segment.
        /// <summary>Gliding drains this much per second (rising air is free): one segment = 4 s of glide.</summary>
        public const float GlideStaminaPerSecond = .25f;
        /// <summary>One gust-charm dash costs half a segment (refused below that).</summary>
        public const float DashStaminaCost = .5f;
        /// <summary>Head under water drains this much per second (one segment = about 3.3 s = about 10 tiles of diving).</summary>
        public const float UnderwaterStaminaPerSecond = .3f;
        /// <summary>Surface swimming is free but stamina does not come back until you are out of the water.</summary>
        public const float SurfaceStaminaPerSecond = 0f;
        /// <summary>Tiles of diving one segment buys (swim speed / 32 / underwater rate): the world generator uses the same figure.</summary>
        public static float DiveTilesPerSegment => SideSwimComponent.Default.Speed / 32f * (StaminaPerSegment / UnderwaterStaminaPerSecond);

        public static SideMoveStaminaComponent MoveStamina => new SideMoveStaminaComponent
        {
            GlidePerSecond = GlideStaminaPerSecond, FreeInUpdraft = true, DashCost = DashStaminaCost,
            UnderwaterPerSecond = UnderwaterStaminaPerSecond, SurfacePerSecond = SurfaceStaminaPerSecond, NoRechargeInWater = true,
            RechargeDelay = .25f,
        };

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
        public const int CritterCoinDrop = 1;
        public const float CritterRespawn = 40f;

        // Interaction.
        public const float TalkRange = 34f;
        /// <summary>NPC name tags fade in within this distance (px), so NPCs read from a distance.</summary>
        public const float NameTagRange = 260f;
        public const float PickupRange = 14f;
        public const float CampfireRange = 26f;

        // Shops (round 4, see HikeShops). Snacks are the repeatable sink.
        public const int SnackPrice = 4, Satchel = 3, BigSatchel = 5, SatchelPrice = 45, GateKeyPrice = 35;
        public const int LinePrice = 40, ReelPrice = 50, LurePrice = 60;
        public const int CompassPrice = 45, CacheMapPrice = 60, TrailMapPrice = 40, FishChartPrice = 25;
        /// <summary>A snack refills this many stamina segments (a whole bar if more).</summary>
        public const float SnackSegments = 2f;
        /// <summary>Critters drop a coin only this often (round 3 dropped 2 every time: infinite coins).</summary>
        public const float CritterCoinChance = .35f;

        // Minigames.
        public const float RaceLimit = 20f, RaceCountdown = 3f, RaceKipSeconds = 15.5f;
        public const int FishNeeded = 3, FishCoins = 5;
        public const int LetterCoins = 20;

        // Day clock.
        /// <summary>Real seconds for one whole day (dawn, day, dusk, night).</summary>
        public const float DayLengthSeconds = 960f;
        /// <summary>Where a new game and a night's sleep start (0 = midnight, .25 sunrise, .5 noon).</summary>
        public const float DayStart = .31f;
        /// <summary>The title screen always shows late morning.</summary>
        public const float TitleTimeOfDay = .42f;
        /// <summary>Resting at a campfire from this time of day (or before <see cref="SleepUntil"/>) sleeps till morning.</summary>
        public const float SleepFrom = .72f, SleepUntil = .22f;
        public static bool RestSleeps(float time01) => time01 >= SleepFrom || time01 < SleepUntil;
        /// <summary>Round 4: night (night-only NPCs, wisps, moonpetals, night fish) is from NightFrom to NightUntil.</summary>
        public const float NightFrom = .8f, NightUntil = .2f;
        public static bool IsNight(float time01) => time01 >= NightFrom || time01 < NightUntil;
        /// <summary>Campfire menu: sleeping wakes you at <see cref="DayStart"/>, waiting for night stops at this time.</summary>
        public const float NightStart = .84f;

        // Camera.
        public const float CameraFollow = 7f, CameraLookAhead = 40f, CameraLookUp = 30f;
        /// <summary>Sitting at a lookout: zoom and how far the camera pans out over the view (px).</summary>
        public const float LookoutZoom = 1f, LookoutPan = 300f, LookoutRise = 40f;
    }
}
