using ECS_Base.Mechanics.PixelPlatformer.Data;
using ECS_Base.Mechanics.PixelTerrain.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.PixelPlatformer.Components
{
    /// <summary>A body moved on a pixel grid: top-left pixel position, sub-pixel remainder, velocity (px/s), hitbox.</summary>
    public struct PixelBodyComponent
    {
        public Point Position;
        public Vector2 Remainder;
        public Vector2 Velocity;
        public PixelHitbox Box;
        public bool Grounded;
        /// <summary>Seconds since the body last stood on something.</summary>
        public float AirTime;

        public PixelBodyComponent(Point position, PixelHitbox box)
        {
            Position = position; Box = box;
            Remainder = Vector2.Zero; Velocity = Vector2.Zero; Grounded = false; AirTime = 0f;
        }

        public readonly Vector2 Center => new Vector2(Position.X + Box.Width * .5f, Position.Y + Box.Height * .5f);
        public readonly Vector2 Feet => new Vector2(Position.X + Box.Width * .5f, Position.Y + Box.Height);
        public readonly Rectangle Bounds => new Rectangle(Position.X, Position.Y, Box.Width, Box.Height);
    }

    /// <summary>
    /// What the controller wants this frame. Written by the game's input layer (keys, pad, bot) or an AI; the motor
    /// reads no devices. Presses are one-frame flags.
    /// </summary>
    public struct PlatformerIntentComponent
    {
        public float MoveX;
        /// <summary>-1 up, +1 down.</summary>
        public float MoveY;
        public bool JumpPressed;
        public bool JumpHeld;
        public bool DashPressed;
        public bool PoundPressed;

        public void ClearPresses() { JumpPressed = false; DashPressed = false; PoundPressed = false; }
    }

    /// <summary>Motor state, abilities and tuning for <see cref="Systems.PixelPlatformerMotor"/>.</summary>
    public struct PixelPlatformerComponent
    {
        public PlatformerTuning Tuning;
        public MoveAbility Abilities;
        public PlatformerState State;
        public int Facing;
        public float StateTime;
        public float CoyoteTimer, BufferTimer, DropTimer, RegrabTimer, DashCooldownTimer;
        public bool JumpCutReady;
        public bool AirDashUsed;
        public int ClimbDirection;
        public int DashDirection;
        public int VaultPhase;
        public bool StaminaEmptyNoted;
        /// <summary>This frame's events.</summary>
        public PlatformerEvent Events;
        /// <summary>Fall speed at the last <see cref="PlatformerEvent.Landed"/>.</summary>
        public float LandSpeed;
        /// <summary>Pixel just past the wall at the last <see cref="PlatformerEvent.DashHitWall"/>.</summary>
        public Point DashWallPoint;
        /// <summary>Pixel under the feet at the last <see cref="PlatformerEvent.PoundLand"/>.</summary>
        public Point PoundPoint;

        public PixelPlatformerComponent(PlatformerTuning tuning, MoveAbility abilities)
        {
            this = default;
            Tuning = tuning;
            Abilities = abilities;
            Facing = 1;
        }

        public readonly bool Has(MoveAbility ability) => (Abilities & ability) == ability;
        public readonly bool Happened(PlatformerEvent e) => (Events & e) != 0;
    }

    /// <summary>The last place a body stood safely (for "fall in, come back here" games).</summary>
    public struct SafeGroundComponent
    {
        public Point Position;
        public bool Valid;
        public float StableTime;
    }

    /// <summary>A ground critter: walks and turns at walls/ledges, or sits and hops (toward a target in range).</summary>
    public struct PixelWalkerComponent
    {
        public float Speed;
        public int Direction;
        public float Gravity;
        public float MaxFall;
        public bool TurnAtLedges;
        /// <summary>0 = walker; above 0 = hopper (jump speed up).</summary>
        public float HopSpeedY;
        public float HopSpeedX;
        public float HopEvery;
        public float HopTimer;
        /// <summary>Hoppers aim at a target closer than this (0 = never).</summary>
        public float AggroRange;
    }

    /// <summary>A flying critter: drifts around a home point on a figure-eight, swoops at a target in range.</summary>
    public struct PixelFlyerComponent
    {
        public Vector2 Home;
        public float RadiusX, RadiusY;
        public float Speed;
        public float Phase;
        public float ChaseRange;
        public float ChaseSpeed;
    }
}
