using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Pikmin3D.Components
{
    public enum MinionType
    {
        Red,    // Brawler: 2x attack damage
        Blue,   // Speedster: 1.5x movement and carrying speed
        Yellow  // Acrobat: High throw arc trajectory
    }

    public enum MinionState
    {
        Following,
        Thrown,
        Attacking,
        Carrying,
        Idle
    }

    /// <summary>
    /// Component attached to individual squad minion entities.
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
        }

        public static Color GetColor(MinionType type) => type switch
        {
            MinionType.Red => new Color(240, 60, 60),
            MinionType.Blue => new Color(60, 140, 240),
            MinionType.Yellow => new Color(240, 220, 50),
            _ => Color.White
        };
    }

    /// <summary>
    /// Component attached to the player (Squad Leader).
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

        public SquadLeaderComponent(int maxSquadSize = 50)
        {
            MaxSquadSize = maxSquadSize;
            ThrowCooldown = 0.25f;
            ThrowTimer = 0f;
            ThrowSpeed = 12f;
            AimTargetPosition = Vector3.Zero;
            AimDistance = 6f;
            SelectedType = MinionType.Red;
        }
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

        public SquadWhistleComponent(float maxRadius = 5.5f, float expansionSpeed = 14f)
        {
            IsBlowing = false;
            CurrentRadius = 0.5f;
            MaxRadius = maxRadius;
            ExpansionSpeed = expansionSpeed;
            TargetPosition = Vector3.Zero;
        }
    }

    /// <summary>
    /// Component for carryable items (pellets, corpses, treasures).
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
    /// Component for Nest / Base structure that absorbs carryables and spawns new minions.
    /// </summary>
    public struct MinionNestComponent
    {
        public int StoredMinions;
        public int IncubatingMinions;
        public float SpawnCooldown;
        public float SpawnTimer;
        public Vector3 LandingZoneOffset;

        public MinionNestComponent(int initialStored = 5)
        {
            StoredMinions = initialStored;
            IncubatingMinions = 0;
            SpawnCooldown = 0.6f;
            SpawnTimer = 0f;
            LandingZoneOffset = new Vector3(0f, 0.5f, 2.5f);
        }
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

        public HostileCreatureComponent(string name, float health, float damage, int pelletYield)
        {
            Name = name;
            MaxHealth = health;
            CurrentHealth = health;
            DetectionRadius = 8f;
            AttackRadius = 1.8f;
            AttackCooldown = 1.5f;
            AttackTimer = 0f;
            Damage = 1f;
            MoveSpeed = 2.2f;
            PelletYieldValue = pelletYield;
            WanderCenter = Vector3.Zero;
            WanderTimer = 0f;
            WanderTarget = Vector3.Zero;
        }

        public readonly bool IsDead => CurrentHealth <= 0f;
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
