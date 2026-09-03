using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Pikmin3D.Components
{
    public enum MinionType
    {
        Red,    // Brawler: 2x damage, immune to fire
        Blue,   // Swimmer: 1.5x carry speed, immune to water
        Yellow, // Acrobat: High throw arc trajectory, conducts electricity
        Winged  // Flyer: Flies over chasms/water/walls, carries overhead
    }

    public enum MinionGrowth
    {
        Leaf,
        Bud,
        Flower
    }

    public enum MinionState
    {
        Following,
        Thrown,
        Attacking,
        Carrying,
        Panicking,
        Idle,
        Pushing,
        BuildingBridge,
        Digging,
        WaitingAtObstacle,
        NoticeReaction
    }

    public enum HazardType
    {
        Fire,
        Water
    }

    public enum CreatureState
    {
        Wandering,
        Chasing,
        TelegraphingShake,
        ShakingOff,
        TelegraphingBite,
        Biting,
        Jumping,
        Stomping,
        Burrowed,
        Erupting
    }

    /// <summary>
    /// Component attached to individual minion entities.
    /// </summary>
    public struct MinionComponent
    {
        public MinionType Type;
        public MinionGrowth Growth;
        public MinionState State;
        public int LeaderEntityId;
        public int TargetEntityId;
        public Vector3 Velocity;
        public float AttackTimer;
        public float AttackDamage;
        public Vector3 FormationOffset;
        public Vector3 DisbandTargetPos;
        public float PanicTimer;
        public HazardType PanicHazard;
        public float ReactionTimer; // Whistle anticipation reaction
        public float WhistleRescueTimer; // Temporary grace window to escape hazards when whistled

        public MinionComponent(int leaderId, Vector3 formationOffset, MinionType type = MinionType.Red)
        {
            Type = type;
            Growth = MinionGrowth.Leaf;
            State = MinionState.Following;
            LeaderEntityId = leaderId;
            TargetEntityId = -1;
            Velocity = Vector3.Zero;
            AttackTimer = 0f;
            AttackDamage = type == MinionType.Red ? 3.0f : 1.5f;
            FormationOffset = formationOffset;
            DisbandTargetPos = Vector3.Zero;
            PanicTimer = 0f;
            PanicHazard = HazardType.Fire;
            ReactionTimer = 0f;
            WhistleRescueTimer = 0f;
        }

        public readonly float SpeedMultiplier => Growth switch
        {
            MinionGrowth.Flower => 1.5f,
            MinionGrowth.Bud => 1.25f,
            _ => 1.0f
        };

        public static Color GetColor(MinionType type) => type switch
        {
            MinionType.Red => new Color(240, 60, 60),
            MinionType.Blue => new Color(60, 140, 240),
            MinionType.Yellow => new Color(240, 220, 50),
            MinionType.Winged => new Color(255, 130, 200),
            _ => Color.White
        };
    }

    /// <summary>
    /// Component attached to Squad Leader (Player).
    /// Features Coyote Time, Jump Buffering, Variable Jump, and Lock-On cycling.
    /// </summary>
    public struct SquadLeaderComponent
    {
        public int MaxSquadSize;
        public float ThrowCooldown;
        public float ThrowTimer;
        public float ThrowSpeed;
        public Vector3 AimTargetPosition;
        public float AimDistance;
        public MinionType SelectedType;
        public bool IsSwarming;
        public int LockedTargetEntityId;

        // Mobility Refinement Timers
        public float CoyoteTimer;
        public float JumpBufferTimer;
        public float VariableJumpTimer;
        public bool IsJumping;
        public Vector3 PreviousPosition;
        public Vector3 Velocity;

        public SquadLeaderComponent(int maxSquadSize = 50)
        {
            MaxSquadSize = maxSquadSize;
            ThrowCooldown = 0.22f;
            ThrowTimer = 0f;
            ThrowSpeed = 12f;
            AimTargetPosition = Vector3.Zero;
            AimDistance = 6f;
            SelectedType = MinionType.Red;
            IsSwarming = false;
            LockedTargetEntityId = -1;

            CoyoteTimer = 0f;
            JumpBufferTimer = 0f;
            VariableJumpTimer = 0f;
            IsJumping = false;
            PreviousPosition = Vector3.Zero;
            Velocity = Vector3.Zero;
        }
    }

    /// <summary>
    /// Player Health & Heart system.
    /// </summary>
    public struct PlayerHealthComponent
    {
        public float MaxHealth;
        public float CurrentHealth;
        public float InvulnerabilityTimer;

        public PlayerHealthComponent(float maxHp = 5f)
        {
            MaxHealth = maxHp;
            CurrentHealth = maxHp;
            InvulnerabilityTimer = 0f;
        }

        public readonly bool IsDead => CurrentHealth <= 0f;
    }

    /// <summary>
    /// Whistle component for gathering minions.
    /// Expands outward from player center smoothly independent of minion type.
    /// </summary>
    public struct SquadWhistleComponent
    {
        public bool IsBlowing;
        public float CurrentRadius;
        public float MaxRadius;
        public float ExpansionSpeed;
        public Vector3 CurrentPosition;
        public float HoldTimer;

        public SquadWhistleComponent(float maxRadius = 7.5f, float expansionSpeed = 12f)
        {
            IsBlowing = false;
            CurrentRadius = 1.0f;
            MaxRadius = maxRadius;
            ExpansionSpeed = expansionSpeed;
            CurrentPosition = Vector3.Zero;
            HoldTimer = 0f;
        }
    }

    /// <summary>
    /// Component for carryable payloads (pellets, corpses, treasures, bridge planks).
    /// Features Smart Water Avoidance, Obstacle Waiting, and Primary Type Destination Routing.
    /// </summary>
    public struct CarryableComponent
    {
        public string Name;
        public int RequiredMinions;
        public int MaxMinions;
        public List<int> AttachedMinionIds;
        public float CarrySpeed;
        public int MinionValue;
        public Vector3 Size;
        public Color Color;
        public bool IsTreasure;
        public int CapacityReward;
        public bool IsBridgePlank;
        public int TargetBridgeEntityId;
        public MinionType PrimaryType; // Preferred Onion Pod destination
        public bool IsWaitingForPath;
        public Vector3 WaitPosition;

        public CarryableComponent(string name, int requiredMinions, int maxMinions, int minionValue, Vector3 size, Color color, bool isTreasure = false, int capacityReward = 0, bool isBridgePlank = false, int targetBridgeEntityId = -1, MinionType primaryType = MinionType.Red)
        {
            Name = name;
            RequiredMinions = requiredMinions;
            MaxMinions = maxMinions;
            AttachedMinionIds = new List<int>();
            CarrySpeed = 2.5f;
            MinionValue = minionValue;
            Size = size;
            Color = color;
            IsTreasure = isTreasure;
            CapacityReward = capacityReward;
            IsBridgePlank = isBridgePlank;
            TargetBridgeEntityId = targetBridgeEntityId;
            PrimaryType = primaryType;
            IsWaitingForPath = false;
            WaitPosition = Vector3.Zero;
        }

        public readonly bool IsLifted => AttachedMinionIds != null && AttachedMinionIds.Count >= RequiredMinions;
    }

    /// <summary>
    /// Individual Onion Pod for specific Pikmin types (Red, Blue, Yellow, Winged) or Main Ship.
    /// </summary>
    public struct IndividualOnionPodComponent
    {
        public MinionType Type;
        public bool IsMainShip;
        public int StoredCount;
        public int IncubatingMinions;
        public float SpawnTimer;
        public float SpawnCooldown;
        public Vector3 LandingZoneOffset;

        public IndividualOnionPodComponent(MinionType type, bool isMainShip = false, int initialStored = 8)
        {
            Type = type;
            IsMainShip = isMainShip;
            StoredCount = initialStored;
            IncubatingMinions = 0;
            SpawnTimer = 0f;
            SpawnCooldown = 0.35f;
            LandingZoneOffset = new Vector3(0f, 0.5f, 2.2f);
        }
    }

    /// <summary>
    /// Component for Nest / Base structure that stores and incubates minions.
    /// </summary>
    public struct MinionNestComponent
    {
        public int RedStored;
        public int BlueStored;
        public int YellowStored;
        public int WingedStored;
        public int IncubatingMinions;
        public float SpawnCooldown;
        public float SpawnTimer;
        public Vector3 LandingZoneOffset;
        public bool MenuOpen;
        public int MaxSquadCapacity;

        public MinionNestComponent(int initialStored = 5, int maxCapacity = 50)
        {
            RedStored = initialStored;
            BlueStored = initialStored;
            YellowStored = initialStored;
            WingedStored = initialStored;
            IncubatingMinions = 0;
            SpawnCooldown = 0.6f;
            SpawnTimer = 0f;
            LandingZoneOffset = new Vector3(0f, 0.5f, 2.5f);
            MenuOpen = false;
            MaxSquadCapacity = maxCapacity;
        }

        public readonly int TotalStored => RedStored + BlueStored + YellowStored + WingedStored;
    }

    /// <summary>
    /// Component for hostile creatures (enemies).
    /// </summary>
    public struct HostileCreatureComponent
    {
        public string Name;
        public float MaxHealth;
        public float CurrentHealth;
        public float DetectionRadius;
        public float AttackRadius;
        public float AttackCooldown;
        public float AttackTimer;
        public float Damage;
        public float MoveSpeed;
        public int PelletYieldValue;
        public Vector3 WanderCenter;
        public float WanderTimer;
        public Vector3 WanderTarget;

        public CreatureState State;
        public float StateTimer;

        // Wollywog / Snagret special abilities
        public bool IsStomper;
        public bool IsBurrower;
        public Vector3 StompTargetPos;
        public Vector3 JumpStartPos;
        public float HitFlashTimer;

        public HostileCreatureComponent(string name, float health, float damage, int pelletYield, bool isStomper = false, bool isBurrower = false)
        {
            Name = name;
            MaxHealth = health;
            CurrentHealth = health;
            DetectionRadius = 9f;
            AttackRadius = 2.0f;
            AttackCooldown = 1.5f;
            AttackTimer = 0f;
            Damage = damage;
            MoveSpeed = 2.2f;
            PelletYieldValue = pelletYield;
            WanderCenter = Vector3.Zero;
            WanderTimer = 0f;
            WanderTarget = Vector3.Zero;
            State = CreatureState.Wandering;
            StateTimer = 0f;
            IsStomper = isStomper;
            IsBurrower = isBurrower;
            StompTargetPos = Vector3.Zero;
            JumpStartPos = Vector3.Zero;
            HitFlashTimer = 0f;
        }

        public readonly bool IsDead => CurrentHealth <= 0f;
    }

    /// <summary>
    /// Counterweight Seesaw Scale Balance Puzzle.
    /// </summary>
    public struct CounterweightSeesawComponent
    {
        public int LeftMinionCount;
        public int RightMinionCount;
        public float LeftHeight;
        public float RightHeight;

        public CounterweightSeesawComponent(float defaultLeftHeight = 0.5f, float defaultRightHeight = 4.5f)
        {
            LeftMinionCount = 0;
            RightMinionCount = 0;
            LeftHeight = defaultLeftHeight;
            RightHeight = defaultRightHeight;
        }
    }

    /// <summary>
    /// Steam Geyser & Updraft Vent (launches leader & all Pikmin types up!).
    /// </summary>
    public struct AirUpdraftVentComponent
    {
        public Vector3 TargetLandingPos;
        public float LaunchForce;

        public AirUpdraftVentComponent(Vector3 landingPos, float force = 15f)
        {
            TargetLandingPos = landingPos;
            LaunchForce = force;
        }
    }

    /// <summary>
    /// Electric Circuit Wire Puzzle (Requires Yellow Pikmin to conduct power).
    /// </summary>
    public struct ElectricCircuitComponent
    {
        public int RequiredYellowPikmin;
        public int ConnectedYellowPikmin;
        public bool IsPowered;
        public int TargetGateEntityId;

        public ElectricCircuitComponent(int requiredPikmin = 4, int gateId = -1)
        {
            RequiredYellowPikmin = requiredPikmin;
            ConnectedYellowPikmin = 0;
            IsPowered = false;
            TargetGateEntityId = gateId;
        }
    }

    /// <summary>
    /// Buried Dirt Mound (Pikmin dig unearthing treasures/pellets).
    /// </summary>
    public struct BuriedMoundComponent
    {
        public float MaxDigProgress;
        public float CurrentDigProgress;
        public int AttachedDiggers;
        public string UnburiedItemName;
        public bool IsFullyDug;

        public BuriedMoundComponent(string item = "Golden Key Treasure", float maxProgress = 10f)
        {
            MaxDigProgress = maxProgress;
            CurrentDigProgress = 0f;
            AttachedDiggers = 0;
            UnburiedItemName = item;
            IsFullyDug = false;
        }
    }

    /// <summary>
    /// Pellet Posy Flower (Growing plant with 1, 5, 10 pellet yield).
    /// </summary>
    public struct PelletPosyComponent
    {
        public int PelletValue;
        public MinionType Type;
        public float Health;
        public bool IsKnockedDown;

        public PelletPosyComponent(int pelletValue = 5, MinionType type = MinionType.Red)
        {
            PelletValue = pelletValue;
            Type = type;
            Health = 6f;
            IsKnockedDown = false;
        }
    }

    /// <summary>
    /// Candypop Transmutation Flower (Converts Pikmin thrown into it into flower's color).
    /// </summary>
    public struct CandypopFlowerComponent
    {
        public MinionType TargetType;
        public int RemainingTransmutations;

        public CandypopFlowerComponent(MinionType targetType, int capacity = 5)
        {
            TargetType = targetType;
            RemainingTransmutations = capacity;
        }
    }

    /// <summary>
    /// Delivery Summary Banner Effect for UI popups.
    /// </summary>
    public struct DeliveryBannerEffectComponent
    {
        public string Title;
        public string Subtitle;
        public Color TextColor;
        public float Lifetime;

        public DeliveryBannerEffectComponent(string title, string subtitle, Color color, float lifetime = 3.5f)
        {
            Title = title;
            Subtitle = subtitle;
            TextColor = color;
            Lifetime = lifetime;
        }
    }

    /// <summary>
    /// Breakable Dirt/Stone Wall obstacle.
    /// </summary>
    public struct BreakableWallComponent
    {
        public string Name;
        public float MaxHealth;
        public float CurrentHealth;

        public BreakableWallComponent(string name = "Dirt Wall", float health = 25f)
        {
            Name = name;
            MaxHealth = health;
            CurrentHealth = health;
        }

        public readonly bool IsDestroyed => CurrentHealth <= 0f;
    }

    /// <summary>
    /// Environmental Hazard Zone (Fire Geyser, Water Pool).
    /// </summary>
    public struct HazardZoneComponent
    {
        public HazardType Type;
        public float Radius;
        public Vector3 Center;

        public HazardZoneComponent(HazardType type, float radius, Vector3 center)
        {
            Type = type;
            Radius = radius;
            Center = center;
        }
    }

    /// <summary>
    /// Nectar Pool dropped on ground for leveling minions to Flower stage.
    /// </summary>
    public struct NectarPoolComponent
    {
        public int RemainingUses;
        public float Radius;

        public NectarPoolComponent(int uses = 8, float radius = 2.0f)
        {
            RemainingUses = uses;
            Radius = radius;
        }

        public readonly bool IsEmpty => RemainingUses <= 0;
    }

    /// <summary>
    /// Pushable Boulder Obstacle.
    /// </summary>
    public struct PushableBoulderComponent
    {
        public int RequiredPushers;
        public List<int> AttachedPusherIds;
        public Vector3 PushDirection;
        public float TargetDistance;
        public float MovedDistance;

        public PushableBoulderComponent(int requiredPushers, Vector3 direction, float distance)
        {
            RequiredPushers = requiredPushers;
            AttachedPusherIds = new List<int>();
            PushDirection = Vector3.Normalize(direction);
            TargetDistance = distance;
            MovedDistance = 0f;
        }

        public readonly bool IsComplete => MovedDistance >= TargetDistance;
    }

    /// <summary>
    /// Unfinished Bridge Obstacle.
    /// </summary>
    public struct BridgeConstructionComponent
    {
        public int RequiredPlanks;
        public int DeliveredPlanks;
        public Vector3 StartPos;
        public Vector3 EndPos;

        public BridgeConstructionComponent(int requiredPlanks, Vector3 startPos, Vector3 endPos)
        {
            RequiredPlanks = requiredPlanks;
            DeliveredPlanks = 0;
            StartPos = startPos;
            EndPos = endPos;
        }

        public readonly bool IsComplete => DeliveredPlanks >= RequiredPlanks;
    }

    /// <summary>
    /// Mushroom Spring Launch Pad.
    /// </summary>
    public struct MushroomBouncePadComponent
    {
        public Vector3 TargetLandingPos;
        public float LaunchForce;

        public MushroomBouncePadComponent(Vector3 landingPos, float force = 14f)
        {
            TargetLandingPos = landingPos;
            LaunchForce = force;
        }
    }

    /// <summary>
    /// Guide Signpost with floating label text in testing sectors.
    /// </summary>
    public struct TestGuideSignComponent
    {
        public string Title;
        public string Instructions;
        public Color TextColor;

        public TestGuideSignComponent(string title, string instructions, Color color)
        {
            Title = title;
            Instructions = instructions;
            TextColor = color;
        }
    }

    /// <summary>
    /// Wild Sprout in dirt for plucking.
    /// </summary>
    public struct WildSproutComponent
    {
        public MinionType Type;
        public bool IsPlucked;

        public WildSproutComponent(MinionType type)
        {
            Type = type;
            IsPlucked = false;
        }
    }

    /// <summary>
    /// Fainting Minion Soul visual effect.
    /// </summary>
    public struct MinionSoulEffectComponent
    {
        public float Lifetime;
        public Vector3 Velocity;
        public Color Color;

        public MinionSoulEffectComponent(Color color)
        {
            Lifetime = 1.2f;
            Velocity = new Vector3(0f, 1.8f, 0f);
            Color = color;
        }
    }

    /// <summary>
    /// Reticle / cursor marker component.
    /// </summary>
    public struct AimReticle3DComponent
    {
        public Vector3 Position;
        public bool IsActive;

        public AimReticle3DComponent(Vector3 position)
        {
            Position = position;
            IsActive = true;
        }
    }
}
