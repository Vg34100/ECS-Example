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

        public readonly bool Happened(SideMoveEvents e) => (Events & e) != 0;
        public readonly bool Is(SideMove move) => Move == move;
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

    /// <summary>DASH: a short fixed-speed burst, one per airtime. Reports the wall it ran into (break cracked walls).</summary>
    public struct SideDashComponent
    {
        public float Speed;
        public float Time;
        public float Cooldown;

        public static SideDashComponent Default => new SideDashComponent { Speed = 310f, Time = .17f, Cooldown = .3f };
    }

    /// <summary>SLAM: in the air, stop, then drop straight down fast. Reports where it landed (break cracked floors).</summary>
    public struct SideSlamComponent
    {
        public float Windup;
        public float Speed;

        public static SideSlamComponent Default => new SideSlamComponent { Windup = .09f, Speed = 430f };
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
