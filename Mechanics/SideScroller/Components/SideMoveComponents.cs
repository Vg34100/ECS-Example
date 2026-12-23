using System;
using ECS_Base.Mechanics.SideScroller.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.SideScroller.Components
{
    /// <summary>
    /// Move add-ons for side-scroller bodies (run by <see cref="Systems.SideMovesSystem"/>). Each move is its own
    /// component: a body that has <see cref="SideClimbComponent"/> can climb, and so on. Owning gear = owning components.
    /// </summary>
    public enum SideMove : byte
    {
        /// <summary>Plain <see cref="Systems.SideScrollerMotion"/> running and jumping.</summary>
        None,
        Glide,
        Climb,
        Vault,
        Dash,
        Slam,
        Swim,
        /// <summary>Belly slide on the ground (<see cref="SideSlideComponent"/>).</summary>
        Slide,
        /// <summary>Just landed from a slam: a short recovery, and the window for a slam jump.</summary>
        SlamLand,
    }

    /// <summary>How a <see cref="SideDashComponent"/> moves the body.</summary>
    public enum SideDashShape : byte
    {
        /// <summary>A straight, gravity-free burst for <see cref="SideDashComponent.Time"/> seconds (HIGHPINE's gust charm).</summary>
        Burst,
        /// <summary>A forward lunge with a small hop and floaty gravity that lasts until it lands or hits a wall (PIP &amp; MOTE's air dive).</summary>
        Lunge,
    }

    /// <summary>One-frame events of the move add-ons (the plain motion events stay in <see cref="SideScrollerBodyComponent.Events"/>).</summary>
    [Flags]
    public enum SideMoveEvents
    {
        None = 0,
        ClimbStart = 1 << 0,
        ClimbJump = 1 << 1,
        Vaulted = 1 << 2,
        GlideStart = 1 << 3,
        DashStart = 1 << 4,
        DashHitWall = 1 << 5,
        SlamStart = 1 << 6,
        SlamLand = 1 << 7,
        SwimEnter = 1 << 8,
        SwimExit = 1 << 9,
        /// <summary>In water without <see cref="SideSwimComponent"/> (every frame it stays there).</summary>
        ColdWater = 1 << 10,
        /// <summary>Touching hazard pixels (every frame).</summary>
        Hazard = 1 << 11,
        StaminaEmpty = 1 << 12,
        /// <summary>A glider is being lifted by rising air this frame.</summary>
        Updraft = 1 << 13,
        SlideStart = 1 << 14,
        /// <summary>Jumped out of a slide (keeps and boosts the speed).</summary>
        SlideHop = 1 << 15,
        SlideEnd = 1 << 16,
        /// <summary>Jumped right after a slam landed (the high jump).</summary>
        SlamJump = 1 << 17,
        /// <summary><see cref="Systems.SideDash.Refresh"/> gave the air dash back (catching a thrown partner...).</summary>
        DashRefreshed = 1 << 18,
    }

    /// <summary>The extra intent the move add-ons read (the base intent has MoveX / jump / down).</summary>
    public struct SideMoveIntentComponent
    {
        /// <summary>-1 up .. +1 down (climbing, swimming).</summary>
        public float MoveY;
        public bool DashPressed;
        public bool SlamPressed;
    }

    /// <summary>Which move a body is doing, its timers and this frame's events. Added by the system when missing.</summary>
    public struct SideMoveStateComponent
    {
        public SideMove Move;
        public float MoveTime;
        public SideMoveEvents Events;
        /// <summary>Wall side while climbing / vaulting, dash direction while dashing.</summary>
        public int Direction;
        public int Phase;
        public float RegrabTimer;
        public float DashCooldown;
        public bool AirDashUsed;
        public bool StaminaEmptyNoted;
        /// <summary>Pixel just past the wall at the last <see cref="SideMoveEvents.DashHitWall"/>.</summary>
        public Point DashWallPoint;
        /// <summary>Pixel under the feet at the last <see cref="SideMoveEvents.SlamLand"/>.</summary>
        public Point SlamPoint;
        /// <summary>A jump pressed this recently is used by the next landing (slide hop, slam jump).</summary>
        public float HopBufferTimer;
        /// <summary>Time left to turn a slam landing into a slam jump.</summary>
        public float SlamJumpTimer;
        /// <summary><see cref="Systems.SideDash.Refresh"/> calls in this air time (reset on landing); games can cap them.</summary>
        public int AirRefreshes;

        public readonly bool Happened(SideMoveEvents e) => (Events & e) != 0;
        public readonly bool Is(SideMove move) => Move == move;
        /// <summary>Slam windup or fall (not the landing).</summary>
        public readonly bool IsSlamming => Move == SideMove.Slam;
        /// <summary>Dashing or sliding (body-first moves that can bump into things).</summary>
        public readonly bool IsLunging => Move == SideMove.Dash || Move == SideMove.Slide;
        /// <summary>Slam windup still running (needs the body's <see cref="SideSlamComponent"/>).</summary>
        public readonly bool InSlamWindup(in SideSlamComponent slam) => Move == SideMove.Slam && MoveTime < slam.Windup;
    }

    /// <summary>CLIMB: push into a wall in the air (or into it + up on the ground) to hold on; climbing costs stamina
    /// (a <see cref="Stats.Components.StaminaComponent"/> on the body; none = free). Over the top you vault onto it.</summary>
    public struct SideClimbComponent
    {
        public float ClimbSpeed;
        public float DownSpeed;
        /// <summary>Slide speed once stamina runs out.</summary>
        public float SlideSpeed;
        public float StaminaPerSecond;
        /// <summary>Hanging still costs this fraction of the climbing rate.</summary>
        public float HangStaminaScale;
        public float JumpX, JumpY;
        /// <summary>A climb-jump costs this much stamina; below it the jump is refused (no free height between two walls).</summary>
        public float JumpStaminaCost;
        public float RegrabDelay;
        public float VaultSpeed;
        public float StaminaRechargeDelay;

        public static SideClimbComponent Default => new SideClimbComponent
        {
            ClimbSpeed = 72f, DownSpeed = 120f, SlideSpeed = 70f, StaminaPerSecond = 1f, HangStaminaScale = .3f,
            JumpX = 120f, JumpY = 250f, JumpStaminaCost = 0f, RegrabDelay = .22f, VaultSpeed = 110f, StaminaRechargeDelay = .2f,
        };
    }

    /// <summary>GLIDE: hold jump while falling to fall slowly; rising air (<see cref="ISideScrollerEnvironment.IsUpdraft"/>) lifts a glider.</summary>
    public struct SideGlideComponent
    {
        public float FallSpeed;
        public float Speed;
        public float UpdraftAcceleration;
        public float UpdraftMaxRise;

        public static SideGlideComponent Default => new SideGlideComponent { FallSpeed = 42f, Speed = 120f, UpdraftAcceleration = 1000f, UpdraftMaxRise = 170f };
    }

    /// <summary>
    /// DASH: a sideways burst, one per air time. <see cref="Shape"/> picks a straight timed burst or a lunge that arcs
    /// until landing (an air dive). Reports the wall it ran into (break cracked walls). With a <see cref="SideSlideComponent"/>
    /// the dash button on the ground slides instead, and a lunge that lands turns into a slide.
    /// </summary>
    public struct SideDashComponent
    {
        public SideDashShape Shape;
        /// <summary>Horizontal speed (a lunge keeps a faster run speed).</summary>
        public float Speed;
        /// <summary>Burst length in seconds (Burst only).</summary>
        public float Time;
        public float Cooldown;
        /// <summary>No dash on the ground.</summary>
        public bool AirOnly;
        /// <summary>A wall jump gives the air dash back.</summary>
        public bool RefreshOnWallJump;

        // Lunge only.
        /// <summary>Vertical speed at the start (negative = a small hop up, so a lunge at the apex still travels).</summary>
        public float Lift;
        public float GravityScale;
        /// <summary>Horizontal slowdown, px/s^2.</summary>
        public float Drag;
        /// <summary>Acceleration while holding against the lunge, px/s^2.</summary>
        public float Brake;
        public float MaxFall;

        /// <summary>Upward speed of a <see cref="Systems.SideDash.Refresh"/> pop.</summary>
        public float RefreshPopSpeed;

        public static SideDashComponent Default => new SideDashComponent { Shape = SideDashShape.Burst, Speed = 310f, Time = .17f, Cooldown = .3f, RefreshPopSpeed = 250f };

        /// <summary>An air dive for a 16 px hero on <see cref="SideScrollerTuning.Default"/> (run 150, jump 350, gravity 1100).</summary>
        public static SideDashComponent DefaultLunge => new SideDashComponent
        {
            Shape = SideDashShape.Lunge, Speed = 265f, AirOnly = true, RefreshOnWallJump = true,
            Lift = -150f, GravityScale = .8f, Drag = 70f, Brake = 700f, MaxFall = 300f, RefreshPopSpeed = 250f,
        };
    }

    /// <summary>
    /// SLAM: in the air, stop for <see cref="Windup"/>, then drop straight down fast. Reports where it landed (break cracked
    /// floors). Optional: a recovery after landing and a SLAM JUMP (jump right after landing for a much higher jump).
    /// </summary>
    public struct SideSlamComponent
    {
        /// <summary>Seconds of hang before the drop (the drop starts on the first frame past it).</summary>
        public float Windup;
        /// <summary>Drop speed on the first frame (px/s).</summary>
        public float Speed;
        /// <summary>The drop speeds up by this much per second (0 = constant speed).</summary>
        public float Acceleration;
        /// <summary>Seconds in the air before a slam can start (no slam from a tiny hop).</summary>
        public float MinAirTime;
        /// <summary>A slam can cancel a running dash.</summary>
        public bool FromDash;
        /// <summary>Seconds stuck after landing (unless a slam jump starts).</summary>
        public float Recover;
        /// <summary>Seconds after landing in which jump gives a slam jump (0 = no slam jump).</summary>
        public float JumpWindow;
        public float JumpSpeed;
        /// <summary>A jump pressed this long before landing counts for the slam jump.</summary>
        public float JumpBuffer;

        public static SideSlamComponent Default => new SideSlamComponent { Windup = .09f, Speed = 430f };

        /// <summary>Peak height in pixels of a slam jump (ignoring apex hang), for level design checks.</summary>
        public readonly float JumpHeight(float gravity) => gravity > 0f ? JumpSpeed * JumpSpeed / (2f * gravity) : 0f;
    }

    /// <summary>
    /// SLIDE: a belly slide on the ground (dash button on the ground, or a lunge that lands), slowing by friction;
    /// jump out of it for a SLIDE HOP that keeps and boosts the speed.
    /// </summary>
    public struct SideSlideComponent
    {
        /// <summary>Speed of a slide started on the ground (kept if already faster).</summary>
        public float GroundSpeed;
        public float Friction;
        /// <summary>The slide ends below this speed.</summary>
        public float MinSpeed;
        public float HopSpeedY;
        public float HopBoost;
        public float HopMaxX;
        /// <summary>A jump pressed this long before a lunge lands becomes a slide hop on the landing frame.</summary>
        public float HopBuffer;

        public static SideSlideComponent Default => new SideSlideComponent
        {
            GroundSpeed = 230f, Friction = 330f, MinSpeed = 45f, HopSpeedY = 300f, HopBoost = 1.12f, HopMaxX = 300f, HopBuffer = .12f,
        };
    }

    /// <summary>SWIM: move freely in water, jump out at the surface. Without it water raises <see cref="SideMoveEvents.ColdWater"/>.</summary>
    public struct SideSwimComponent
    {
        public float Speed;
        public float Acceleration;
        /// <summary>Upward drift when there is no vertical input.</summary>
        public float Buoyancy;
        /// <summary>Jumping out of the water uses this fraction of the jump speed.</summary>
        public float JumpMultiplier;
        /// <summary>Speed kept when diving in.</summary>
        public float EntryDamping;

        public static SideSwimComponent Default => new SideSwimComponent { Speed = 95f, Acceleration = 520f, Buoyancy = 22f, JumpMultiplier = .9f, EntryDamping = .35f };
    }

    /// <summary>World singleton: water / updraft / hazard / unsafe layers for the move add-ons.</summary>
    public struct SideScrollerEnvironmentComponent
    {
        public ISideScrollerEnvironment Environment;
        public SideScrollerEnvironmentComponent(ISideScrollerEnvironment environment) { Environment = environment; }
    }

    /// <summary>The last spot the body stood still and safe for a moment ("fall in, come back here" games).</summary>
    public struct SideSafeGroundComponent
    {
        public Point Pixel;
        public bool Valid;
        public float StableTime;
    }
}
