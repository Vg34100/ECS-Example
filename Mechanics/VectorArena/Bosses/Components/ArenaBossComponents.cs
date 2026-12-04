using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Components
{
    /// <summary>Content identity and shared runtime state for an arena boss.</summary>
    public struct ArenaBossComponent
    {
        public ArenaBossKind Kind;
        public int Spawned;
        public Vector2 DashDirection;
        public ArenaBossComponent(ArenaBossKind kind) { Kind = kind; Spawned = 0; DashDirection = Vector2.Zero; }
    }

    /// <summary>Marks an equal Divider segment; followers become independent heads when separated.</summary>
    public struct ArenaWormSegmentComponent
    {
        public float HeadSpeed;
        public ArenaWormSegmentComponent(float headSpeed = 58f) { HeadSpeed = headSpeed; }
    }

    /// <summary>Hard Mode Divider summon: a small worm that is not part of the boss's health pool.</summary>
    public struct ArenaWormBroodComponent { }

    /// <summary>Invisible health/progression owner for a Divider made entirely from equal body segments.</summary>
    public struct ArenaWormControllerComponent { }

    /// <summary>Temporary untargetable but harmful duplicate used by the False Mind boss.</summary>
    public struct ArenaBrainGhostComponent
    {
        public int BrainId;
        public Vector2 Offset;
        public float Remaining;
        public float ContactCooldown;
        public float DashRemaining;
        public Vector2 DashDirection;
        public ArenaBrainGhostComponent(int brainId, Vector2 offset, float remaining = 2.3f)
        { BrainId = brainId; Offset = offset; Remaining = remaining; ContactCooldown = 0f; DashRemaining = 0f; DashDirection = Vector2.Zero; }
    }

    public struct ArenaBrainStateComponent
    {
        public bool PhaseTwo;
        public float TeleportTimer;
        public float TeleportTellRemaining;
        public Vector2 PendingDestination;
        public ArenaBrainStateComponent(bool phaseTwo = false) { PhaseTwo = phaseTwo; TeleportTimer = 2.4f; TeleportTellRemaining = 0f; PendingDestination = Vector2.Zero; }
    }

    public struct ArenaBrainCreeperComponent
    {
        public int BrainId;
        public float Angle;
        public float AttackTimer;
        public float ChargeRemaining;
        public float ContactCooldown;
        public ArenaBrainCreeperComponent(int brainId, float angle)
        { BrainId = brainId; Angle = angle; AttackTimer = .8f + (float)System.Random.Shared.NextDouble() * .9f; ChargeRemaining = 0f; ContactCooldown = 0f; }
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
