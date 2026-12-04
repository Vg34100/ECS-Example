using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Components
{
    /// <summary>Content identity of an arena boss.</summary>
    public struct ArenaBossComponent
    {
        public ArenaBossKind Kind;
        public ArenaBossComponent(ArenaBossKind kind) { Kind = kind; }
    }

    /// <summary>Marks an equal Divider segment; followers become independent heads when separated.</summary>
    public struct ArenaWormSegmentComponent
    {
        public float HeadSpeed;
        public ArenaWormSegmentComponent(float headSpeed = 58f) { HeadSpeed = headSpeed; }
    }

    /// <summary>Hard Mode Divider summon: a small worm that is not part of the boss's health pool.</summary>
    public struct ArenaWormBroodComponent { }

    /// <summary>
    /// Temporary untargetable but harmful duplicate used by the False Mind boss. It mirrors the real body (Offset) until
    /// shot; then it winds up (AttackWindupComponent + lane telegraph), lunges once along the locked direction, and fades
    /// where it stopped (it never snaps back to its mirror slot).
    /// </summary>
    public struct ArenaBrainGhostComponent
    {
        public int BrainId;
        public Vector2 Offset;
        public float Remaining;
        public float ContactCooldown;
        public float DashRemaining;
        public Vector2 DashDirection;
        /// <summary>Shot: winding up or lunging, then spent. A ghost lunges at most once.</summary>
        public bool Lunged;
        public ArenaBrainGhostComponent(int brainId, Vector2 offset, float remaining = 2.3f)
        { BrainId = brainId; Offset = offset; Remaining = remaining; ContactCooldown = 0f; DashRemaining = 0f; DashDirection = Vector2.Zero; Lunged = false; }
    }

    /// <summary>False Mind state the pattern runner does not own: the creeper shield and the telegraphed teleport spot.</summary>
    public struct ArenaBrainStateComponent
    {
        public bool Shielded;
        public Vector2 PendingDestination;
        /// <summary>Cells of a clone split, body included (0 = the usual 4; Story's false-route ambush uses more).</summary>
        public int GhostCells;
        /// <summary>Counts down to the next creeper lunge: one creeper at a time, on a steady cadence.</summary>
        public float LungeTimer;
        public ArenaBrainStateComponent(bool shielded, int ghostCells = 0) { Shielded = shielded; PendingDestination = Vector2.Zero; GhostCells = ghostCells; LungeTimer = 1.2f; }
    }

    /// <summary>THE CHORUS core state the pattern runner does not own: its fragment ring and the telegraphed blink spot.</summary>
    public struct ArenaChorusStateComponent
    {
        public float RingAngle;
        public float RingSpeed;
        public float RingRadius;
        public Vector2 PendingDestination;
        public bool Hard;
        public ArenaChorusStateComponent(bool hard) { RingAngle = 0f; RingSpeed = .45f; RingRadius = 150f; PendingDestination = Vector2.Zero; Hard = hard; }
    }

    public enum ArenaChorusFragmentMode { Orbit, Tell, Dash, Return, Chase }

    /// <summary>A Chorus fragment: holds up the core's shield (ShieldLinkComponent) and orbits it until sent out.</summary>
    public struct ArenaChorusFragmentComponent
    {
        public int CoreId;
        public int Slot, Slots;
        public ArenaChorusFragmentMode Mode;
        public float Timer;
        public int DashesLeft;
        public Vector2 Direction;
        public float Speed;
        /// <summary>SPLIT fragments break into two small chasers when destroyed.</summary>
        public bool Splits;
        public ArenaChorusFragmentComponent(int coreId, int slot, int slots, bool splits = false)
        { CoreId = coreId; Slot = slot; Slots = slots; Mode = ArenaChorusFragmentMode.Orbit; Timer = 0f; DashesLeft = 0; Direction = Vector2.UnitX; Speed = 0f; Splits = splits; }
    }

    /// <summary>
    /// A False Mind shield creeper. Kinematic: ArenaBrainSystem sets its position directly (orbit slot, wind-up, lunge,
    /// return at a capped speed), so it deliberately has no VelocityComponent: knockback and integration cannot move it.
    /// </summary>
    public struct ArenaBrainCreeperComponent
    {
        public int BrainId;
        public float Angle;
        public float ChargeRemaining;
        /// <summary>Locked when the wind-up starts; the lunge goes straight along it.</summary>
        public Vector2 ChargeDirection;
        public float ContactCooldown;
        /// <summary>False until the first update snaps it onto its orbit slot (the body may be moved after spawning).</summary>
        public bool Placed;
        public ArenaBrainCreeperComponent(int brainId, float angle)
        { BrainId = brainId; Angle = angle; ChargeRemaining = 0f; ChargeDirection = Vector2.Zero; ContactCooldown = 0f; Placed = false; }
    }
}

namespace ECS_Base.Mechanics.VectorArena.Components
{
    public enum ArenaBossTelegraphShape { Landing, Lane, Fan, Shockwave }

    /// <summary>Vector-only boss telegraph visual (landing spot, charge lane, volley fan, landing ring).</summary>
    public struct ArenaBossTelegraphComponent
    {
        public ArenaBossTelegraphShape Shape;
        public float Lifetime;
        public float InitialLifetime;
        public float Radius;
        public Vector2 Direction;
        public float Length;
        public int Count;
        public float Spread;
        public Color Color;
        public ArenaBossTelegraphComponent(ArenaBossTelegraphShape shape, float lifetime, float radius, Color color, Vector2 direction = default, float length = 0f, int count = 0, float spread = 0f)
        { Shape = shape; Lifetime = lifetime; InitialLifetime = lifetime; Radius = radius; Color = color; Direction = direction; Length = length; Count = count; Spread = spread; }
        public float Progress => InitialLifetime > 0f ? 1f - MathHelper.Clamp(Lifetime / InitialLifetime, 0f, 1f) : 1f;
    }
}
