using ECS_Base.Mechanics.TopDown.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.TopDown.Components
{
    /// <summary>The adventure session: save, current area grid, flow state (one per world).</summary>
    public struct TdSessionComponent
    {
        public TdSession Session;
        public TdSessionComponent(TdSession session) { Session = session; }
    }

    public enum TdBodyKind : byte { Walker, Flyer, Player }

    /// <summary>A body that moves through the tile grid (position = hitbox top-left, see ColliderComponent for size).</summary>
    public struct TdBodyComponent
    {
        public TdBodyKind Kind;
        public Vector2 Remainder;
        /// <summary>Reverse velocity on wall hits (wisps).</summary>
        public bool BounceOnWalls;
        public bool HitWallThisFrame;
        /// <summary>Ignores tiles completely (hook pull, bosses in flight).</summary>
        public bool NoClip;
    }

    public enum TdPlayerAction : byte { Free, Sword, Dash, HookOut, HookPull, ItemGet, Falling, Talking, Dead, Hop }

    public struct TdPlayerComponent
    {
        public TdPlayerAction Action;
        public float ActionTime;
        public Vector2 Facing;
        public float SwordCooldown;
        public float DashCooldown;
        public Vector2 DashDirection;
        public float StepTime;
        /// <summary>Hook head position (world, center) and direction while out / pulling.</summary>
        public Vector2 HookHead;
        public Vector2 HookDirection;
        public float HookTravel;
        public Vector2 HookPullTarget;
        public int HookedEnemyId;
        public int HookedPickupId;
        public bool HookReturning;
        /// <summary>Item-get pose: what is held up.</summary>
        public string HeldItem;
        public float HurtFlash;
        /// <summary>Where a pit fall respawns the player (world, top-left).</summary>
        public Vector2 SafeSpot;
        public float BlinkTime;
        /// <summary>Ledge hop: top-left from / to.</summary>
        public Vector2 HopFrom;
        public Vector2 HopTo;
    }

    /// <summary>Data side of an enemy: what it is and how it hurts. Behaviour comes from the shared AI components its recipe adds.</summary>
    public struct TdEnemyComponent
    {
        public TdEnemyKind Kind;
        public int ContactDamage;
        public bool BombOnly;
        public bool Boss;
        public float Stun;
        public float AnimTime;
        public Vector2 Facing;
        /// <summary>Tile it spawned on (global), for room bookkeeping.</summary>
        public Point SpawnTile;
        public float DeathTimer;
        public bool Dying;
        /// <summary>White hurt flash, seconds left.</summary>
        public float Flash;
    }

    public enum TdBossState : byte { Intro, Roam, Windup, Charge, Stunned, Fly, Shoot, Summon, Grounded, Dead, DiveTell, Dive }

    public struct TdBossComponent
    {
        public TdBossState State;
        public float Timer;
        public Vector2 Direction;
        public float ShotTimer;
        public float SummonTimer;
        public float Angle;
        public int ChargesLeft;
        public float Height;
        /// <summary>Phase 2: the moth's dive spot and the time until its next dive.</summary>
        public Vector2 Target;
        public float DiveTimer;
    }

    /// <summary>A rock falling from the ceiling (boss phase 2): a growing shadow, then a hit where it lands.</summary>
    public struct TdRubbleComponent
    {
        public Vector2 At;
        public float Timer, Fall;
    }

    public enum TdPickupKind : byte { Glint, GlintFive, Heart, Seeds, SmallKey, HeartPiece, HeartContainer, Wardstone }

    public struct TdPickupComponent
    {
        public TdPickupKind Kind;
        public float Lifetime; // <= 0: permanent
        public float Age;
        /// <summary>Flag set when picked up (permanent pickups such as keys and heart pieces).</summary>
        public string Flag;
        public bool Hooked;
    }

    /// <summary>A projectile's look and size (data in the shared ProjectileComponent).</summary>
    public struct TdShotComponent
    {
        public float Radius;
        public Color Color;
    }

    /// <summary>Seed bomb visual state (the shared BombComponent runs the fuse).</summary>
    public struct TdSeedComponent
    {
        public float Fuse;
    }

    public enum TdFxKind : byte { Puff, Spark, Leaf, Ring, Dust, Text, Sparkle }

    /// <summary>A short-lived effect (particles, rings, floating text).</summary>
    public struct TdFxComponent
    {
        public TdFxKind Kind;
        public Vector2 Position;
        public Vector2 Velocity;
        public float Age;
        public float Life;
        public float Size;
        public Color Color;
        public string Text;
        public readonly float T => Life <= 0f ? 1f : MathHelper.Clamp(Age / Life, 0f, 1f);
    }

    /// <summary>Marks entities that belong to the current room (removed when it is left).</summary>
    public struct TdRoomEntityComponent
    {
        public Point Room;
    }
}
