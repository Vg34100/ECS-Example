using System;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Components
{
    public enum ArenaEnemyRole
    {
        Chaser, Shooter, Tank, Seeker, Hunter, Splitter, Gunner, Turret, Charger, Bomber, Spikes, Shielder, Sweeper, Orbiter
    }

    public enum ArenaEnergyType
    {
        Chaser, Shooter, Tank, Seeker, Hunter, Splitter
    }

    public enum ArenaGlyphType
    {
        Square,
        Triangle,
        Diamond,
        Octagon,
        Pickup
    }

    public enum ArenaBossKind { Eye, Worm, Brain }
    public enum ArenaUpgradeKind { RapidFire, PowerShot, SpreadShot, RayCapacitor, BombCapacitor, ReinforcedHull }
    public enum ArenaLoadoutWeapon { Pulse, Scatter, PrismRay }
    public enum ArenaLoadoutAbility { MassBomb, PhaseDash, RepairPulse }
    public enum ArenaMetaUpgrade { FireCircuit, HullPlating, BombCell, RayCapacitor, DashCore }

    public struct ArenaExperienceComponent
    {
        public int Current;
        public int Required;
        public int Level;
        public bool Choosing;
        public ArenaUpgradeKind First;
        public ArenaUpgradeKind Second;
        public ArenaUpgradeKind Third;
        public float InputLockout;
        public int SelectedIndex;

        public ArenaExperienceComponent()
        {
            Current = 0; Required = 6; Level = 0; Choosing = false;
            First = ArenaUpgradeKind.RapidFire; Second = ArenaUpgradeKind.PowerShot; Third = ArenaUpgradeKind.ReinforcedHull;
            InputLockout = 0f; SelectedIndex = 0;
        }
    }
    public struct ArenaBossComponent
    {
        public ArenaBossKind Kind;
        public float PhaseTimer;
        public int Spawned;
        public Vector2 DashDirection;
        public ArenaBossComponent(ArenaBossKind kind) { Kind = kind; PhaseTimer = 1.4f; Spawned = 0; DashDirection = Vector2.Zero; }
    }

    public struct ArenaWormSegmentComponent
    {
        public int LeaderId;
        public int Index;
        public ArenaWormSegmentComponent(int leaderId, int index) { LeaderId = leaderId; Index = index; }
    }

    public struct ArenaBossGhostComponent
    {
        public int CoreId;
        public float OrbitAngle;
        public ArenaBossGhostComponent(int coreId, float orbitAngle) { CoreId = coreId; OrbitAngle = orbitAngle; }
    }

    /// <summary>Temporary protection supplied by a nearby shielder. It is deliberately separate
    /// from base defense so it cannot leak onto an entity after its guardian dies.</summary>
    public struct ArenaShieldedComponent
    {
        public float Lifetime;
        public float DamageMultiplier;

        public ArenaShieldedComponent(float lifetime = .28f, float damageMultiplier = .45f)
        {
            Lifetime = lifetime;
            DamageMultiplier = damageMultiplier;
        }
    }

    /// <summary>A charged enemy laser. The charge window is the dodge telegraph; only the
    /// active window damages, and normal player invulnerability still applies.</summary>
    public struct ArenaSweepBeamComponent
    {
        public Vector2 Direction;
        public float ChargeTime;
        public float ActiveTime;
        public float Range;
        public bool HasDamaged;

        public ArenaSweepBeamComponent(Vector2 direction, float chargeTime = .7f, float activeTime = .22f, float range = 420f)
        {
            Direction = direction;
            ChargeTime = chargeTime;
            ActiveTime = activeTime;
            Range = range;
            HasDamaged = false;
        }

        public bool IsActive => ChargeTime <= 0f;
    }

    public struct ArenaAimComponent
    {
        public Vector2 Direction;
        public bool HasAim;

        public ArenaAimComponent(Vector2 direction)
        {
            Direction = direction;
            HasAim = direction.LengthSquared() > 0.001f;
        }
    }

    public struct ArenaWeaponComponent
    {
        public float FireCooldown;
        public float SecondaryCooldown;
        public float AbilityCooldown;
        public float FireInterval;
        public float ProjectileSpeed;
        public float ProjectileDamage;
        public float SecondaryInterval;
        public float AbilityInterval;
        public int FireRateLevel;
        public int SpreadLevel;
        public int PierceLevel;

        public ArenaWeaponComponent()
        {
            FireCooldown = 0f;
            SecondaryCooldown = 0f;
            AbilityCooldown = 0f;
            FireInterval = 0.22f;
            ProjectileSpeed = 330f;
            ProjectileDamage = 2f;
            SecondaryInterval = 1.2f;
            AbilityInterval = 8f;
            FireRateLevel = 0;
            SpreadLevel = 0;
            PierceLevel = 0;
        }
    }

    public struct ArenaEnemyComponent
    {
        public ArenaEnemyRole Role;
        public float Speed;
        public float ContactCooldown;
        public float ShotCooldown;
        public float PreferredRange;
        public bool IsResolved;

        public ArenaEnemyComponent(ArenaEnemyRole role, float speed, float preferredRange = 0f)
        {
            Role = role;
            Speed = speed;
            ContactCooldown = 0f;
            ShotCooldown = role == ArenaEnemyRole.Shooter ? 1.15f : 0f;
            PreferredRange = preferredRange;
            IsResolved = false;
        }
    }

    public struct ArenaProjectileComponent
    {
        public bool IsPlayerOwned;
        public float Damage;
        public float Lifetime;
        public int RemainingPierces;
        public Vector2 Direction;
        public Vector2 PreviousPosition;
        public float StationaryTime;

        public ArenaProjectileComponent(bool isPlayerOwned, float damage, float lifetime, int remainingPierces, Vector2 direction)
        {
            IsPlayerOwned = isPlayerOwned;
            Damage = damage;
            Lifetime = lifetime;
            RemainingPierces = remainingPierces;
            Direction = direction;
            PreviousPosition = Vector2.Zero;
            StationaryTime = 0f;
        }
    }

    public struct ArenaRayComponent
    {
        public Vector2 Direction;
        public float Lifetime;
        public float Range;
        public float Damage;
        public bool HasHit;
        public ArenaRayComponent(Vector2 direction, float range = 280f, float damage = 6f, float lifetime = 0.16f)
        { Direction = direction; Range = range; Damage = damage; Lifetime = lifetime; HasHit = false; }
    }

    public struct ArenaBombComponent
    {
        public float Lifetime;
        public ArenaBombComponent(float lifetime = 0.2f) { Lifetime = lifetime; }
    }

    public struct ArenaPickupComponent
    {
        public ArenaEnergyType Type;
        public float MagnetRange;
        public float MagnetSpeed;

        public ArenaPickupComponent(ArenaEnergyType type)
        {
            Type = type;
            MagnetRange = 88f;
            MagnetSpeed = 180f;
        }
    }

    public struct ArenaEvolutionComponent
    {
        public int ChaserEnergy;
        public int ShooterEnergy;
        public int TankEnergy;
        public int ChaserLevel;
        public int ShooterLevel;
        public int TankLevel;

        public ArenaEvolutionComponent()
        {
            ChaserEnergy = 0;
            ShooterEnergy = 0;
            TankEnergy = 0;
            ChaserLevel = 0;
            ShooterLevel = 0;
            TankLevel = 0;
        }
    }

    public struct ArenaDashComponent
    {
        public float Cooldown;
        public float CooldownDuration;
        public float ActiveTime;
        public float TrailTimer;
        public Vector2 Direction;

        public ArenaDashComponent()
        {
            Cooldown = 0f;
            CooldownDuration = .65f;
            ActiveTime = 0f;
            TrailTimer = 0f;
            Direction = Vector2.UnitX;
        }

        public bool IsDashing => ActiveTime > 0f;
    }

    public struct ArenaTrailPoint
    {
        public Vector2 Position;
        public float Age;

        public ArenaTrailPoint(Vector2 position)
        {
            Position = position;
            Age = 0f;
        }
    }

    public struct ArenaTrailComponent
    {
        public ArenaTrailPoint[] Points;
        public int Head;
        public int Count;
        public float FlowTime;
        public Vector2 LastEmission;
        public bool HasLastEmission;

        public ArenaTrailComponent(int capacity)
        {
            Points = new ArenaTrailPoint[Math.Max(12, capacity)];
            Head = 0;
            Count = 0;
            FlowTime = 0f;
            LastEmission = Vector2.Zero;
            HasLastEmission = false;
        }

        public void Add(Vector2 position)
        {
            Points[Head] = new ArenaTrailPoint(position);
            Head = (Head + 1) % Points.Length;
            Count = Math.Min(Count + 1, Points.Length);
            LastEmission = position;
            HasLastEmission = true;
        }

        public ArenaTrailPoint GetOldest(int index)
        {
            int oldest = (Head - Count + Points.Length) % Points.Length;
            return Points[(oldest + index) % Points.Length];
        }

        public void SetOldest(int index, ArenaTrailPoint point)
        {
            int oldest = (Head - Count + Points.Length) % Points.Length;
            Points[(oldest + index) % Points.Length] = point;
        }
    }

    public struct ArenaMuzzleFlashComponent
    {
        public Vector2 Direction;
        public float Lifetime;
        public float InitialLifetime;

        public ArenaMuzzleFlashComponent(Vector2 direction, float lifetime = 0.055f)
        {
            Direction = direction;
            Lifetime = lifetime;
            InitialLifetime = lifetime;
        }
    }

    public struct ArenaSpawnTelegraphComponent
    {
        public float Lifetime;
        public float InitialLifetime;
        public float Radius;

        public ArenaSpawnTelegraphComponent(float lifetime = 0.32f, float radius = 22f)
        {
            Lifetime = lifetime;
            InitialLifetime = lifetime;
            Radius = radius;
        }
    }

    public struct ArenaShardComponent
    {
        public Vector2 Direction;
        public float Speed;
        public float Length;
        public float Lifetime;
        public float InitialLifetime;
        public Color Color;

        public ArenaShardComponent(Vector2 direction, float speed, float length, Color color, float lifetime = 0.16f)
        {
            Direction = direction;
            Speed = speed;
            Length = length;
            Lifetime = lifetime;
            InitialLifetime = lifetime;
            Color = color;
        }
    }

    public struct ArenaHurtFeedbackComponent
    {
        public Vector2 NudgeDirection;
        public float Lifetime;
        public float InitialLifetime;

        public ArenaHurtFeedbackComponent(Vector2 nudgeDirection, float lifetime = 0.12f)
        {
            NudgeDirection = nudgeDirection.LengthSquared() > 0.001f ? Vector2.Normalize(nudgeDirection) : Vector2.UnitY;
            Lifetime = lifetime;
            InitialLifetime = lifetime;
        }
    }

    public struct ArenaRunComponent
    {
        public float ElapsedTime;
        public float SpawnTimer;
        public float Intermission;
        public int Wave;
        public int SpawnRemaining;
        public int Kills;
        public int Score;
        public int BossSpawnedWave;
        public bool IsGameOver;

        public ArenaRunComponent()
        {
            ElapsedTime = 0f;
            SpawnTimer = 0f;
            Intermission = 1.4f;
            Wave = 0;
            SpawnRemaining = 0;
            Kills = 0;
            Score = 0;
            BossSpawnedWave = 0;
            IsGameOver = false;
        }
    }

    public struct ArenaDebugComponent
    {
        public bool Enabled;
        public ArenaDebugComponent(bool enabled = false) { Enabled = enabled; }
    }

    public struct ArenaDebugTextComponent { }
    public struct ArenaUpgradeTextComponent { }
    public struct ArenaHomeTextComponent { }
    public struct ArenaEndRunTextComponent { }
    public struct ArenaHomeMenuComponent { }
    public struct ArenaMainMenuComponent { }
    public struct ArenaInventoryMenuComponent { }
    public struct ArenaUpgradeMenuComponent { }
    public struct ArenaEndRunMenuComponent { }
    public struct ArenaHudTextComponent { }
    public struct ArenaXpBarComponent { }
    public struct ArenaBossBarComponent { }
    public struct ArenaBossNameTextComponent { }

    public struct ArenaMetaProgressionComponent
    {
        public int Currency;
        public int FireLevel;
        public int HullLevel;
        public int BombLevel;
        public bool HomeOpen;
        public bool Applied;
        public bool RunRewarded;
        public int LastRunReward;
        public int FrontEndScreen;
        public int MenuSelection;
        public ArenaLoadoutWeapon PrimaryWeapon;
        public ArenaLoadoutWeapon SecondaryWeapon;
        public ArenaLoadoutAbility Ability;
        public int UnlockedMetaMask;
        public int EquippedMetaMask;
        public int InventorySlot;

        public ArenaMetaProgressionComponent()
        {
            Currency = 0; FireLevel = 0; HullLevel = 0; BombLevel = 0;
            HomeOpen = true; Applied = false; RunRewarded = false; LastRunReward = 0; FrontEndScreen = 0; MenuSelection = 0;
            PrimaryWeapon = ArenaLoadoutWeapon.Pulse; SecondaryWeapon = ArenaLoadoutWeapon.PrismRay; Ability = ArenaLoadoutAbility.MassBomb;
            UnlockedMetaMask = 1; EquippedMetaMask = 1;
            InventorySlot = 0;
        }
    }

    public struct ArenaLoadoutComponent
    {
        public ArenaLoadoutWeapon Primary;
        public ArenaLoadoutWeapon Secondary;
        public ArenaLoadoutAbility Ability;
        public ArenaLoadoutComponent(ArenaLoadoutWeapon primary, ArenaLoadoutWeapon secondary, ArenaLoadoutAbility ability)
        { Primary = primary; Secondary = secondary; Ability = ability; }
    }

    public struct ArenaVisualComponent
    {
        public Vector2 BaseSize;
        public Vector2 DisplaySize;
        public Color FillColor;
        public Color OutlineColor;
        public float OutlineThickness;
        public float RecoilTimer;
        public float Rotation;
        public ArenaGlyphType Glyph;

        public ArenaVisualComponent(Vector2 baseSize, Color fillColor, Color outlineColor, float outlineThickness = 2f, ArenaGlyphType glyph = ArenaGlyphType.Square)
        {
            BaseSize = baseSize;
            DisplaySize = baseSize;
            FillColor = fillColor;
            OutlineColor = outlineColor;
            OutlineThickness = outlineThickness;
            RecoilTimer = 0f;
            Rotation = 0f;
            Glyph = glyph;
        }
    }
}
