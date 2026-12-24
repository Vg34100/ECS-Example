using System;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Squad.Components
{
    /// <summary>What a squad member is doing.</summary>
    public enum SquadState { Idle, Following, Thrown, Working, Knocked }

    /// <summary>The job of a <see cref="SquadState.Working"/> member.</summary>
    public enum SquadJob { None, Carry, Site, Attack }

    /// <summary>What a member type can do (from the game's recipe).</summary>
    [Flags]
    public enum SquadAbility
    {
        None = 0,
        Carry = 1,
        Attack = 2,
        Break = 4,
        Press = 8,
        Light = 16,
        Fly = 32,
        /// <summary>Hits hard enough to hurt armored targets fully.</summary>
        Heavy = 64,
        /// <summary>Can strike targets in the air (a ranger's shot), not only fliers.</summary>
        Reach = 128,
        /// <summary>Soaks up water (puddle work sites).</summary>
        Soak = 256,
        /// <summary>Digs up buried things (dig work sites).</summary>
        Dig = 512,
    }

    /// <summary>
    /// The leader of a swarm. The game writes the command fields every frame (from its own input); the squad systems
    /// read and clear them. Kinds are plain ints owned by the game.
    /// </summary>
    public struct SquadLeaderComponent
    {
        public int MaxFollowers;
        public float ThrowRange;
        public float ThrowCooldown;
        public float ThrowTimer;
        public float WhistleMaxRadius;
        public float WhistleGrowth;
        public float WhistleRadius;
        /// <summary>Idle members this close to the leader join the squad.</summary>
        public float JoinRadius;
        /// <summary>Members within this distance of the leader can be thrown.</summary>
        public float ThrowReach;
        public Vector3 Cursor;
        public int SelectedKind;
        /// <summary>
        /// Aimed throw: when <see cref="HasThrowTarget"/>, throws land on this entity (lock-on / aim assist) and the thrown
        /// member takes that job when it lands. The game writes it every frame with the cursor.
        /// </summary>
        public bool HasThrowTarget;
        public int ThrowTargetId;

        // Commands (set by the game each frame).
        public bool ThrowRequested;
        public bool WhistleHeld;
        public bool DismissRequested;
        /// <summary>+1 / -1 cycles <see cref="SelectedKind"/> among the kinds in the squad.</summary>
        public int SwapDirection;

        // Readouts.
        public bool Whistling;
        public int FollowerCount;

        public static SquadLeaderComponent Create(int maxFollowers = 60, float throwRange = 9f) => new SquadLeaderComponent
        {
            MaxFollowers = maxFollowers,
            ThrowRange = throwRange,
            ThrowCooldown = .12f,
            WhistleMaxRadius = 6f,
            WhistleGrowth = 14f,
            JoinRadius = 1.1f,
            ThrowReach = 4.5f,
            SelectedKind = -1,
        };
    }

    /// <summary>One swarm member.</summary>
    public struct SquadMemberComponent
    {
        public int LeaderId;
        public int Kind;
        public SquadState State;
        public SquadJob Job;
        /// <summary>Entity of the job (carryable, work site or target), -1 for none.</summary>
        public int TargetId;
        /// <summary>True once the member reached its job spot (latched, gripping, standing at the site).</summary>
        public bool Arrived;
        public float StateTime;
        /// <summary>Index around the job (carry ring position, latch angle).</summary>
        public int Slot;
        /// <summary>Flight velocity while thrown or knocked.</summary>
        public Vector3 Velocity;
        /// <summary>Latch offset from the target's centre while attacking.</summary>
        public Vector3 Anchor;
        /// <summary>Cached route point and when to plan again.</summary>
        public Vector3 Waypoint;
        public float ReplanTimer;
        public int NavVersion;
        /// <summary>Last target it was attacking (shaken-off members go back to it), -1 for none.</summary>
        public int RetargetId;
        /// <summary>Where a dismissed / idle member stands.</summary>
        public Vector3 IdleSpot;
        /// <summary>The target a throw was aimed at (-1 = none): the member takes that job when it lands.</summary>
        public int IntendedTargetId;

        public SquadMemberComponent(int leaderId, int kind, SquadState state)
        {
            LeaderId = leaderId;
            Kind = kind;
            State = state;
            Job = SquadJob.None;
            TargetId = -1;
            Arrived = false;
            StateTime = 0f;
            Slot = 0;
            Velocity = Vector3.Zero;
            Anchor = Vector3.Zero;
            Waypoint = Vector3.Zero;
            ReplanTimer = 0f;
            NavVersion = -1;
            RetargetId = -1;
            IdleSpot = Vector3.Zero;
            IntendedTargetId = -1;
        }
    }

    /// <summary>What a member type is like (copied from the game's recipe when it spawns).</summary>
    public struct SquadAbilitiesComponent
    {
        public SquadAbility Abilities;
        public float MoveSpeed;
        public float CarryStrength;
        /// <summary>How much it counts on a pressure plate.</summary>
        public float PressWeight;
        public float AttackDamagePerSecond;
        /// <summary>Work per second on Break / Light sites.</summary>
        public float WorkRate;
        public float Radius;
        /// <summary>Throw range scale (heavy types fly shorter).</summary>
        public float ThrowRangeScale;
        /// <summary>Flight time scale (fliers float longer and higher).</summary>
        public float ThrowAirTime;
        /// <summary>Only grips loot whose <see cref="CarryableComponent.Requires"/> it meets (fliers that carry only airy things).</summary>
        public bool CarryOnlyMatching;

        public readonly bool Can(SquadAbility ability) => (Abilities & ability) == ability;
    }

    /// <summary>Loot the swarm can lift and bring to <see cref="DestinationId"/>.</summary>
    public struct CarryableComponent
    {
        /// <summary>Carry strength needed to lift it.</summary>
        public float Weight;
        public int MaxCarriers;
        public int DestinationId;
        /// <summary>Speed (m/s) at the minimum carrier count; more strength speeds it up to 2x.</summary>
        public float BaseSpeed;
        public float Radius;
        /// <summary>Height of the object's centre while carried.</summary>
        public float CarryHeight;
        /// <summary>Height when resting.</summary>
        public float RestHeight;
        /// <summary>The game can freeze carrying (darkness, a closed gate...).</summary>
        public bool Stalled;
        /// <summary>Ability a member needs to grip it (None = anyone who can carry).</summary>
        public SquadAbility Requires;

        // Readouts (written by the carry system).
        public float Strength;
        public int Carriers;
        public bool Moving;
        public bool Delivered;
        /// <summary>Kind with the most strength among the current carriers (-1 = none).</summary>
        public int MajorityKind;
        public Vector3 Waypoint;
        public float ReplanTimer;
        public int NavVersion;

        public CarryableComponent(float weight, int maxCarriers, int destinationId, float radius, float baseSpeed = 1.6f)
        {
            Weight = weight;
            MaxCarriers = maxCarriers;
            DestinationId = destinationId;
            BaseSpeed = baseSpeed;
            Radius = radius;
            CarryHeight = .55f;
            RestHeight = radius * .6f;
            Stalled = false;
            Requires = SquadAbility.None;
            Strength = 0f;
            Carriers = 0;
            Moving = false;
            Delivered = false;
            MajorityKind = -1;
            Waypoint = Vector3.Zero;
            ReplanTimer = 0f;
            NavVersion = -1;
        }
    }

    /// <summary>Somewhere loot is brought to (a nest, a building site).</summary>
    public struct SquadDestinationComponent
    {
        public float Radius;
        public SquadDestinationComponent(float radius) { Radius = radius; }
    }

    public enum WorkSiteType
    {
        /// <summary>Accumulates work from members until done (walls, rubble).</summary>
        Break,
        /// <summary>Held while the members on it weigh enough (pressure plates); never "done".</summary>
        Press,
        /// <summary>Like Break, for light-type members (lanterns).</summary>
        Light,
        /// <summary>Done after enough carryables were delivered to it (bridges).</summary>
        Build,
    }

    /// <summary>A job spot for members with the right ability.</summary>
    public struct WorkSiteComponent
    {
        public WorkSiteType Type;
        public SquadAbility Required;
        public float Radius;
        public int MaxWorkers;
        /// <summary>Break / Light: work units; Build: deliveries.</summary>
        public float WorkNeeded;
        public float Work;
        /// <summary>Press: weight needed to hold it down.</summary>
        public float PressNeeded;

        // Readouts.
        public float Pressing;
        public int Workers;
        public bool Done;
        public bool Held;

        public readonly float Progress => Type == WorkSiteType.Press
            ? (PressNeeded > 0f ? MathHelper.Clamp(Pressing / PressNeeded, 0f, 1f) : 1f)
            : (WorkNeeded > 0f ? MathHelper.Clamp(Work / WorkNeeded, 0f, 1f) : 1f);

        public static WorkSiteComponent Create(WorkSiteType type, SquadAbility required, float radius, float amount, int maxWorkers = 12) => new WorkSiteComponent
        {
            Type = type,
            Required = required,
            Radius = radius,
            MaxWorkers = maxWorkers,
            WorkNeeded = type == WorkSiteType.Press ? 0f : amount,
            PressNeeded = type == WorkSiteType.Press ? amount : 0f,
        };
    }

    /// <summary>Something members latch onto and hurt (creatures). Its <c>StatsComponent</c> takes the damage.</summary>
    public struct SwarmTargetComponent
    {
        public float Radius;
        /// <summary>Damage share from members without <see cref="SquadAbility.Heavy"/> (armor). 0 is read as 1.</summary>
        public float LightHitMultiplier;
        /// <summary>Seconds between shake-offs while members are latched (0 = never).</summary>
        public float ShakeInterval;
        public float ShakeTimer;
        /// <summary>Wind-up before a shake (a visible tell).</summary>
        public float ShakeWindup;
        /// <summary>Above this height only <see cref="SquadAbility.Fly"/> members can latch (and <see cref="SquadAbility.Reach"/> members hit).</summary>
        public float AirborneHeight;

        // Readouts.
        public int Latched;
        public bool ShakeTelegraph;

        public SwarmTargetComponent(float radius, float shakeInterval = 0f)
        {
            Radius = radius;
            LightHitMultiplier = 1f;
            ShakeInterval = shakeInterval;
            ShakeTimer = shakeInterval;
            ShakeWindup = .5f;
            AirborneHeight = 1.6f;
            Latched = 0;
            ShakeTelegraph = false;
        }
    }

    /// <summary>Entities members will not pick as a job (unlit loot, a sleeping target...).</summary>
    public struct SquadIgnoredComponent { }

    /// <summary>Marks a member to be removed this frame (eaten, drowned). The squad cleanup removes it and raises an event.</summary>
    public struct SquadMemberLostComponent
    {
        public int ById;
        public SquadMemberLostComponent(int byId) { ById = byId; }
    }

    public enum SquadEventType { Thrown, Landed, Joined, Whistled, Dismissed, JobStarted, Lifted, Delivered, SiteDone, Latched, ShakenOff, Lost, Swapped, RangedHit }

    /// <summary>One-frame event entity (feedback, tutorial counters, tests). Cleared at the start of the next squad update.</summary>
    public struct SquadEventComponent
    {
        public SquadEventType Type;
        public Vector3 Position;
        public int Kind;
        public int SubjectId;
        public int OtherId;
        public int Count;
    }
}
