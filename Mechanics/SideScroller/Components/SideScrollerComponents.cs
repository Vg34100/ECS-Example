using System;
using ECS_Base.Mechanics.PixelTerrain.Data;
using ECS_Base.Mechanics.SideScroller.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.SideScroller.Components
{
    /// <summary>What happened to a body during its last motion step (one frame).</summary>
    [Flags]
    public enum SideScrollerEvents
    {
        None = 0,
        Jumped = 1,
        AirJumped = 2,
        WallJumped = 4,
        Landed = 8,
        HitHead = 16,
        HitWall = 32,
        LeftGround = 64,
        DroppedThrough = 128,
    }

    /// <summary>
    /// A side-view body on a <see cref="TileCollisionMap"/>: whole-pixel position (hitbox top-left), sub-pixel remainder,
    /// velocity and the controller state (coyote, buffer, air jumps, walls). Moved by <see cref="Systems.SideScrollerMotion"/>.
    /// </summary>
    public struct SideScrollerBodyComponent
    {
        public Point Pixel;
        public Vector2 Remainder;
        public Vector2 Velocity;
        public PixelHitbox Box;

        public bool Grounded;
        public bool WasGrounded;
        public float CoyoteTimer;
        public float BufferTimer;
        public int AirJumpsUsed;
        /// <summary>True from a jump until it is cut or the body starts falling (variable jump height).</summary>
        public bool Rising;
        /// <summary>-1 left, +1 right. Follows input, kept when the stick is released.</summary>
        public int Facing;
        /// <summary>Side of a touched wall while airborne (-1 / +1, 0 none).</summary>
        public int WallSide;
        public bool WallSliding;
        public float WallJumpLock;
        public float DropTimer;
        /// <summary>Acceleration from the world this frame (wind, currents). Cleared after each step.</summary>
        public Vector2 ExternalAcceleration;
        /// <summary>Gravity multiplier (1 = normal). 0 for flyers that move themselves.</summary>
        public float GravityScale;
        public SideScrollerEvents Events;
        /// <summary>Downward speed at the moment of the last landing (for squash, dust, sounds).</summary>
        public float LandingSpeed;
        /// <summary>Seconds since the body last stood on the ground.</summary>
        public float AirTime;

        public SideScrollerBodyComponent(Point pixel, PixelHitbox box)
        {
            this = default;
            Pixel = pixel;
            Box = box;
            Facing = 1;
            GravityScale = 1f;
        }

        public readonly Rectangle Bounds => new Rectangle(Pixel.X, Pixel.Y, Box.Width, Box.Height);
        public readonly Vector2 Center => new Vector2(Pixel.X + Box.Width / 2f, Pixel.Y + Box.Height / 2f);
        public readonly int Bottom => Pixel.Y + Box.Height;
        public readonly bool Has(SideScrollerEvents e) => (Events & e) != 0;
    }

    /// <summary>What the body wants this frame (from a player's input or an AI). Pressed = this frame only.</summary>
    public struct SideScrollerIntentComponent
    {
        /// <summary>-1..1.</summary>
        public float MoveX;
        public bool JumpPressed;
        public bool JumpHeld;
        public bool DownHeld;
    }

    /// <summary>The tuning a body moves with (copy of <see cref="SideScrollerTuning"/>; games change it per body).</summary>
    public struct SideScrollerTuningComponent
    {
        public SideScrollerTuning Tuning;
        public SideScrollerTuningComponent(SideScrollerTuning tuning) { Tuning = tuning; }
    }

    /// <summary>World singleton: the collision map bodies move on.</summary>
    public struct SideScrollerLevelComponent
    {
        public TileCollisionMap Map;
        public SideScrollerLevelComponent(TileCollisionMap map) { Map = map; }
    }

    /// <summary>
    /// A solid that moves back and forth between <see cref="From"/> and <see cref="To"/> (top-left positions) with eased
    /// ends, and carries bodies standing on it. <see cref="Phase"/> (0..1) offsets it in the cycle.
    /// </summary>
    public struct MovingSolidComponent
    {
        public Vector2 From;
        public Vector2 To;
        public Point Size;
        /// <summary>Seconds for one full there-and-back cycle.</summary>
        public float Period;
        public float Phase;
        public bool OneWay;
        public float Time;
        /// <summary>Current top-left, whole pixels.</summary>
        public Point Pixel;
        /// <summary>Movement of the last step, whole pixels.</summary>
        public Point LastDelta;
        /// <summary>False = parked (switch-controlled platforms).</summary>
        public bool Active;

        public MovingSolidComponent(Vector2 from, Vector2 to, Point size, float period, float phase = 0f, bool oneWay = false)
        {
            From = from;
            To = to;
            Size = size;
            Period = period <= 0f ? 1f : period;
            Phase = phase;
            OneWay = oneWay;
            Time = 0f;
            Pixel = new Point((int)MathF.Round(from.X), (int)MathF.Round(from.Y));
            LastDelta = Point.Zero;
            Active = true;
        }

        public readonly Rectangle Bounds => new Rectangle(Pixel.X, Pixel.Y, Size.X, Size.Y);

        /// <summary>Position along the path at time <paramref name="t"/> (smooth turnarounds).</summary>
        public readonly Vector2 PositionAt(float t)
        {
            float cycle = (t / Period + Phase) % 1f;
            if (cycle < 0f) cycle += 1f;
            float s = 0.5f - 0.5f * MathF.Cos(cycle * MathF.PI * 2f);
            return Vector2.Lerp(From, To, s);
        }
    }

    /// <summary>
    /// A rectangle that pushes bodies inside it (wind, updrafts, currents). Optional gusts: on for
    /// <see cref="OnFraction"/> of every <see cref="Period"/> seconds (Period 0 = always on).
    /// </summary>
    public struct ForceZoneComponent
    {
        public Rectangle Area;
        public Vector2 Acceleration;
        public float Period;
        public float OnFraction;
        public float Phase;
        public float Time;
        /// <summary>Seconds of warning before a gust (games draw a tell while <see cref="IsWarning"/>).</summary>
        public float Warning;

        public ForceZoneComponent(Rectangle area, Vector2 acceleration, float period = 0f, float onFraction = 1f, float phase = 0f, float warning = 0.6f)
        {
            Area = area;
            Acceleration = acceleration;
            Period = period;
            OnFraction = onFraction;
            Phase = phase;
            Time = 0f;
            Warning = warning;
        }

        private readonly float Cycle => Period <= 0f ? 0f : ((Time / Period + Phase) % 1f + 1f) % 1f;
        public readonly bool IsOn => Period <= 0f || Cycle < OnFraction;
        public readonly bool IsWarning => Period > 0f && !IsOn && (1f - Cycle) * Period <= Warning;
    }
}
