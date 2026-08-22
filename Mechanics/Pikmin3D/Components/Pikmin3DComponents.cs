using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Pikmin3D.Components
{
    public enum MinionType
    {
        Red,    // Brawler: 2x damage, immune to fire
        Blue,   // Swimmer: 1.5x carry speed, immune to water
        Yellow, // Acrobat: High throw arc trajectory
        Winged  // Flyer: Flies over chasms/water/walls, carries overhead
    }

    public enum MinionState
    {
        Following,
        Thrown,
        Attacking,
        Carrying,
        Panicking,
        Idle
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
        Biting
    }

    /// <summary>
    /// Component attached to individual minion entities.
    /// </summary>
    public struct MinionComponent
    {
        public MinionType Type;
        public MinionState State;
        public int LeaderEntityId;
        public int TargetEntityId;
        public Vector3 Velocity;
        public float AttackTimer;
        public float AttackDamage;
        public Vector3 FormationOffset;
        public float PanicTimer;
        public HazardType PanicHazard;

        public MinionComponent(int leaderId, Vector3 formationOffset, MinionType type = MinionType.Red)
        {
            Type = type;
            State = MinionState.Following;
            LeaderEntityId = leaderId;
            TargetEntityId = -1;
            Velocity = Vector3.Zero;
            AttackTimer = 0f;
            AttackDamage = type == MinionType.Red ? 3.0f : 1.5f;
            FormationOffset = formationOffset;
            PanicTimer = 0f;
            PanicHazard = HazardType.Fire;
        }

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
    /// </summary>
    public struct SquadWhistleComponent
    {
        public bool IsBlowing;
        public float CurrentRadius;
        public float MaxRadius;
        public float ExpansionSpeed;
        public Vector3 TargetPosition;

        public SquadWhistleComponent(float maxRadius = 6f, float expansionSpeed = 15f)
        {
            IsBlowing = false;
            CurrentRadius = 0.5f;
            MaxRadius = maxRadius;
            ExpansionSpeed = expansionSpeed;
            TargetPosition = Vector3.Zero;
        }
    }

    /// <summary>
    /// Component for carryable payloads (pellets, corpses, treasures).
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

        public CarryableComponent(string name, int requiredMinions, int maxMinions, int minionValue, Vector3 size, Color color)
        {
            Name = name;
            RequiredMinions = requiredMinions;
            MaxMinions = maxMinions;
            AttachedMinionIds = new List<int>();
            CarrySpeed = 2.5f;
            MinionValue = minionValue;
            Size = size;
            Color = color;
        }

        public readonly bool IsLifted => AttachedMinionIds != null && AttachedMinionIds.Count >= RequiredMinions;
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

        public MinionNestComponent(int initialStored = 5)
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

        public HostileCreatureComponent(string name, float health, float damage, int pelletYield)
        {
            Name = name;
            MaxHealth = health;
            CurrentHealth = health;
            DetectionRadius = 8f;
            AttackRadius = 1.8f;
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
        }

        public readonly bool IsDead => CurrentHealth <= 0f;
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
    /// Unfinished Bridge Obstacle.
    /// </summary>
    public struct BridgeConstructionComponent
    {
        public int RequiredTiles;
        public int PlacedTiles;
        public Vector3 StartPos;
        public Vector3 EndPos;

        public BridgeConstructionComponent(int requiredTiles, Vector3 startPos, Vector3 endPos)
        {
            RequiredTiles = requiredTiles;
            PlacedTiles = 0;
            StartPos = startPos;
            EndPos = endPos;
        }

        public readonly bool IsComplete => PlacedTiles >= RequiredTiles;
    }

    /// <summary>
    /// Pushable Boulder Obstacle.
    /// </summary>
    public struct PushableBoulderComponent
    {
        public int RequiredPushers;
        public Vector3 PushDirection;
        public float TargetDistance;
        public float MovedDistance;

        public PushableBoulderComponent(int requiredPushers, Vector3 direction, float distance)
        {
            RequiredPushers = requiredPushers;
            PushDirection = direction;
            TargetDistance = distance;
            MovedDistance = 0f;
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
