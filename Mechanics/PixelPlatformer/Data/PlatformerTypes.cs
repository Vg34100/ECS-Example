using System;
using ECS_Base.Mechanics.PixelTerrain.Data;

namespace ECS_Base.Mechanics.PixelPlatformer.Data
{
    /// <summary>Movement gear a character owns. The motor only allows a move when its flag is set.</summary>
    [Flags]
    public enum MoveAbility
    {
        None = 0,
        Climb = 1,
        Glide = 2,
        Dash = 4,
        Pound = 8,
        Swim = 16,
        All = Climb | Glide | Dash | Pound | Swim,
    }

    /// <summary>What the motor is doing.</summary>
    public enum PlatformerState : byte
    {
        Normal,
        Gliding,
        Climbing,
        Vaulting,
        Dashing,
        Pounding,
        Swimming,
    }

    /// <summary>One-frame events from <see cref="Systems.PixelPlatformerMotor.Step{TTerrain}"/>, for sound/particles/game rules.</summary>
    [Flags]
    public enum PlatformerEvent
    {
        None = 0,
        Jumped = 1 << 0,
        Landed = 1 << 1,
        ClimbStart = 1 << 2,
        ClimbJump = 1 << 3,
        Vaulted = 1 << 4,
        GlideStart = 1 << 5,
        DashStart = 1 << 6,
        DashHitWall = 1 << 7,
        PoundStart = 1 << 8,
        PoundLand = 1 << 9,
        SwimEnter = 1 << 10,
        SwimExit = 1 << 11,
        /// <summary>The body is in water it cannot swim in (every frame it stays there).</summary>
        ColdWater = 1 << 12,
        /// <summary>The body touches hazard pixels (every frame).</summary>
        Hazard = 1 << 13,
        HeadBump = 1 << 14,
        StaminaEmpty = 1 << 15,
        DroppedThrough = 1 << 16,
        Updraft = 1 << 17,
    }

    /// <summary>
    /// A side-view world for the motor: the 1 px solid grid plus the extra layers a platformer needs. Implement it on
    /// a struct over your own storage (generic calls, no boxing).
    /// </summary>
    public interface IPlatformerTerrain : IPixelSolidGrid
    {
        /// <summary>Solid only from above (jump up through it, stand on it, drop through with down + jump).</summary>
        bool IsOneWay(int x, int y);
        bool IsWater(int x, int y);
        /// <summary>Rising air: lifts a gliding body.</summary>
        bool IsUpdraft(int x, int y);
        /// <summary>Touching it sends the body back (thorns, spikes). Not solid.</summary>
        bool IsHazard(int x, int y);
        /// <summary>Ground that must not become a respawn point (breakable floors, moving things).</summary>
        bool IsUnsafeGround(int x, int y);
    }

    /// <summary>
    /// Adapts a terrain to <see cref="IPixelSolidGrid"/> for <see cref="Systems.PixelMover"/>: one-way pixels count as
    /// solid only below the body's feet at the start of the move (and not while dropping through).
    /// </summary>
    public readonly struct OneWayGrid<TTerrain> : IPixelSolidGrid where TTerrain : struct, IPlatformerTerrain
    {
        private readonly TTerrain _terrain;
        private readonly int _feetRow;
        private readonly bool _ignoreOneWay;

        public OneWayGrid(in TTerrain terrain, int feetRow, bool ignoreOneWay)
        {
            _terrain = terrain;
            _feetRow = feetRow;
            _ignoreOneWay = ignoreOneWay;
        }

        public bool IsSolid(int x, int y) =>
            _terrain.IsSolid(x, y) || (!_ignoreOneWay && y > _feetRow && _terrain.IsOneWay(x, y));
    }

    /// <summary>Numbers for one character's movement (pixels and seconds). Defaults suit a ~12x20 px hero.</summary>
    public struct PlatformerTuning
    {
        public float RunSpeed, GroundAccel, GroundDecel, AirAccel, AirDecel;
        public float Gravity, FallGravityMultiplier, MaxFallSpeed;
        public float JumpSpeed, JumpCutMultiplier, CoyoteTime, JumpBufferTime;
        /// <summary>Near the top of a held jump (|vy| below this) gravity is scaled by <see cref="ApexGravityMultiplier"/>.</summary>
        public float ApexThreshold, ApexGravityMultiplier;
        public float GlideFallSpeed, GlideSpeed, UpdraftAccel, UpdraftMaxRise;
        public float ClimbSpeed, ClimbDownSpeed, ClimbSlideSpeed, ClimbStaminaPerSecond, ClimbHangStaminaScale;
        public float ClimbJumpX, ClimbJumpY, ClimbRegrabDelay, VaultSpeed;
        public float DashSpeed, DashTime, DashCooldown;
        public float PoundWindup, PoundSpeed;
        public float SwimSpeed, SwimAccel, SwimBuoyancy, SwimJumpMultiplier;
        public float StaminaRechargeDelay;
        public PixelMoveSettings Move;

        public static PlatformerTuning Default => new PlatformerTuning
        {
            RunSpeed = 128f, GroundAccel = 1200f, GroundDecel = 1600f, AirAccel = 900f, AirDecel = 450f,
            Gravity = 950f, FallGravityMultiplier = 1.3f, MaxFallSpeed = 340f,
            JumpSpeed = 338f, JumpCutMultiplier = .45f, CoyoteTime = .1f, JumpBufferTime = .12f,
            ApexThreshold = 45f, ApexGravityMultiplier = .6f,
            GlideFallSpeed = 42f, GlideSpeed = 120f, UpdraftAccel = 1000f, UpdraftMaxRise = 170f,
            ClimbSpeed = 72f, ClimbDownSpeed = 120f, ClimbSlideSpeed = 70f, ClimbStaminaPerSecond = 1f, ClimbHangStaminaScale = .3f,
            ClimbJumpX = 120f, ClimbJumpY = 250f, ClimbRegrabDelay = .22f, VaultSpeed = 110f,
            DashSpeed = 310f, DashTime = .17f, DashCooldown = .3f,
            PoundWindup = .09f, PoundSpeed = 430f,
            SwimSpeed = 95f, SwimAccel = 520f, SwimBuoyancy = 22f, SwimJumpMultiplier = .9f,
            StaminaRechargeDelay = .2f,
            Move = new PixelMoveSettings { StepUp = 1, AirStepUp = 2, AirStepMaxFallSpeed = 60f, SnapDown = 3, CornerCorrection = 4 },
        };
    }
}
