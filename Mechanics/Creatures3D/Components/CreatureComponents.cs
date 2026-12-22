using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Creatures3D.Components
{
    public enum CreatureMode { Wander, Chase, Windup, Charge, Recover, Return }

    public enum CreatureAttack { None, Bite, Spit, Charge }

    /// <summary>
    /// A ground creature's brain: wanders round <see cref="Home"/>, chases prey that comes within
    /// <see cref="AggroRadius"/> (never past <see cref="LeashRadius"/> from home) and uses whichever attack components it has
    /// (<see cref="CreatureBiteComponent"/>, <see cref="CreatureSpitComponent"/>, <see cref="CreatureChargeComponent"/>).
    /// </summary>
    public struct CreatureComponent
    {
        public Vector3 Home;
        public float WanderRadius;
        public float AggroRadius;
        public float LeashRadius;
        public float Speed;
        /// <summary>Radians per second.</summary>
        public float TurnSpeed;
        public float Radius;
        /// <summary>Rooted creatures (plants) turn and strike but never walk.</summary>
        public bool Stationary;
        /// <summary>Sleeping creatures do nothing (the game wakes them).</summary>
        public bool Asleep;

        public CreatureMode Mode;
        public CreatureAttack PendingAttack;
        public float Timer;
        public int TargetId;
        public Vector3 MoveGoal;
        public Vector3 Waypoint;
        public float ReplanTimer;
        public int NavVersion;
        /// <summary>Charge direction (unit, ground plane).</summary>
        public Vector3 ChargeDirection;
        /// <summary>Seconds until the next attack may start.</summary>
        public float Cooldown;
        /// <summary>Hit by a wall at the end of a charge: a longer recover (the swarm's opening).</summary>
        public bool Stunned;

        public CreatureComponent(Vector3 home, float speed, float radius, float aggroRadius, float leashRadius, float wanderRadius = 3f)
        {
            Home = home;
            WanderRadius = wanderRadius;
            AggroRadius = aggroRadius;
            LeashRadius = leashRadius;
            Speed = speed;
            TurnSpeed = 5f;
            Radius = radius;
            Stationary = false;
            Asleep = false;
            Mode = CreatureMode.Wander;
            PendingAttack = CreatureAttack.None;
            Timer = 0f;
            TargetId = -1;
            MoveGoal = home;
            Waypoint = home;
            ReplanTimer = 0f;
            NavVersion = -1;
            ChargeDirection = Vector3.Zero;
            Cooldown = 0f;
            Stunned = false;
        }
    }

    /// <summary>Something creatures hunt. Swallowable prey is eaten whole (the game removes it); other prey is hurt.</summary>
    public struct CreaturePreyComponent
    {
        public bool Swallowable;
        public float Radius;
        /// <summary>Hidden prey is ignored (inside the camp, invulnerable leader...).</summary>
        public bool Hidden;
        public CreaturePreyComponent(bool swallowable, float radius) { Swallowable = swallowable; Radius = radius; Hidden = false; }
    }

    /// <summary>Wind-up, then a bite in front: swallows up to <see cref="MaxSwallow"/> small prey, hurts the rest.</summary>
    public struct CreatureBiteComponent
    {
        public float Range;
        /// <summary>Cosine of the half-angle of the bite cone (0.3 = wide, 0.8 = narrow).</summary>
        public float ConeCos;
        public float Windup;
        public float Recover;
        public int MaxSwallow;
        public float Damage;
        public float Knockback;
    }

    /// <summary>Keeps its distance and lobs a glob that splashes where it lands.</summary>
    public struct CreatureSpitComponent
    {
        public float Range;
        public float KeepAway;
        public float Windup;
        public float Recover;
        public float SplashRadius;
        public int MaxSwallow;
        public float Damage;
        public float FlightTime;
    }

    /// <summary>Lowers its head, then charges straight ahead, trampling prey; a wall stops it and stuns it.</summary>
    public struct CreatureChargeComponent
    {
        public float MinRange;
        public float MaxRange;
        public float Windup;
        public float Speed;
        public float Duration;
        public float Recover;
        public float StunTime;
        public float HitRadius;
        public int MaxSwallow;
        public float Damage;
        public float Knockback;
    }

    /// <summary>Flies at <see cref="CruiseHeight"/> and lands to rest every <see cref="RestEvery"/> s for <see cref="RestFor"/> s.</summary>
    public struct CreatureFlyerComponent
    {
        public float CruiseHeight;
        public float RestEvery;
        public float RestFor;
        public float Timer;
        public bool Resting;
    }

    /// <summary>A lobbed glob (from <see cref="CreatureSpitComponent"/>).</summary>
    public struct CreatureProjectileComponent
    {
        public Vector3 Velocity;
        public float SplashRadius;
        public int MaxSwallow;
        public float Damage;
        public int OwnerId;
    }

    public enum CreatureEventType { Windup, Bite, Spit, Splash, ChargeStart, ChargeHitWall, Swallowed, HurtPrey }

    /// <summary>One-frame creature event (feedback). Cleared at the start of the next creature update.</summary>
    public struct CreatureEventComponent
    {
        public CreatureEventType Type;
        public CreatureAttack Attack;
        public Vector3 Position;
        public int CreatureId;
        public int VictimId;
        public int Count;
    }
}
