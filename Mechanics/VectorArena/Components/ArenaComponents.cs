using System;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Components
{
    public enum ArenaEnemyRole
    {
        Chaser, Shooter, Tank, Seeker, Hunter, Splitter, Sprayer, Turret, Charger, Bomber, Walls, Shielder, Rayer, Orbiter, Warder, Spikes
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
        Pickup,
        Circle,
        Pentagon,
        Hexagon,
        Plus
    }

    public enum ArenaBossKind { Eye, Worm, Brain }
    public enum ArenaDeathEffectStyle { ShapeShatter, ImpactStar, ShockCollapse, PixelBurst, GhostStamp, Hybrid }
    public enum ArenaUpgradeKind { RapidFire, PowerShot, SpreadShot, PiercingRounds, SwiftBolts, AbilityCapacitor, RayCapacitor, BlastRadius, DashDrive, ReinforcedHull }

    [Flags]
    public enum ArenaVisualMotionMode
    {
        None = 0,
        ConstantSpin = 1,
        MovementBank = 2,
        Pulse = 4,
        ChargeAnticipation = 8,
        KnockbackSpin = 16,
        Wave = 32,
        FaceTarget = 64
    }
    public enum ArenaLoadoutWeapon { SingleShot, SpreadShot, RayGun, Piercer, Pulse, Ricochet, MineLayer, ArcGun, Lance, Boomerang, OrbitShot }
    public enum ArenaLoadoutAbility { Bomb, Freeze, Shield, BlackHole, Blink, DashBurst, PhaseDash, Overdrive, Repulse, Decoy, TimeSlow, Drone, MissileBarrage }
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

    /// <summary>Persistent-in-run ranks for the shared upgrade catalog; presentation and application read the same data.</summary>
    public struct ArenaUpgradeRanksComponent
    {
        public int[] Ranks;
        public ArenaUpgradeRanksComponent() { Ranks = new int[Enum.GetValues(typeof(ArenaUpgradeKind)).Length]; }
    }
    public struct ArenaBossComponent
    {
        public ArenaBossKind Kind;
        public int Spawned;
        public Vector2 DashDirection;
        public ArenaBossComponent(ArenaBossKind kind) { Kind = kind; Spawned = 0; DashDirection = Vector2.Zero; }
    }

    /// <summary>Marks a Divider body part. A follower whose leader dies becomes the head of a new independent worm.</summary>
    public struct ArenaWormSegmentComponent
    {
        public float HeadSpeed;
        public ArenaWormSegmentComponent(float headSpeed = 58f) { HeadSpeed = headSpeed; }
    }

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
        public ArenaBrainGhostComponent(int brainId, Vector2 offset, float remaining = 2.3f) { BrainId = brainId; Offset = offset; Remaining = remaining; ContactCooldown = 0f; DashRemaining = 0f; DashDirection = Vector2.Zero; }
    }

    public struct ArenaBomberFuseComponent
    {
        public bool Armed;
        public float Remaining;
        public ArenaBomberFuseComponent() { Armed = false; Remaining = .8f; }
    }

    /// <summary>Committed directional leap: wind up, travel without retargeting, then recover.</summary>
    public struct ArenaLeapChargeComponent
    {
        public float Cooldown;
        public float WindupRemaining;
        public float LeapRemaining;
        public Vector2 Direction;
        public ArenaLeapChargeComponent(float cooldown = 1.8f) { Cooldown = cooldown; WindupRemaining = 0f; LeapRemaining = 0f; Direction = Vector2.UnitX; }
        public bool IsWindingUp => WindupRemaining > 0f;
        public bool IsLeaping => LeapRemaining > 0f;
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
        public ArenaBrainCreeperComponent(int brainId, float angle) { BrainId = brainId; Angle = angle; AttackTimer = .8f + (float)Random.Shared.NextDouble() * .9f; ChargeRemaining = 0f; ContactCooldown = 0f; }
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
        public float ProjectileSpeedBonus;
        public float AreaRadiusBonus;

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
            ProjectileSpeedBonus = 0f;
            AreaRadiusBonus = 0f;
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
        public System.Collections.Generic.HashSet<int> HitEntityIds;

        public ArenaProjectileComponent(bool isPlayerOwned, float damage, float lifetime, int remainingPierces, Vector2 direction)
        {
            IsPlayerOwned = isPlayerOwned;
            Damage = damage;
            Lifetime = lifetime;
            RemainingPierces = remainingPierces;
            Direction = direction;
            PreviousPosition = Vector2.Zero;
            StationaryTime = 0f;
            HitEntityIds = new System.Collections.Generic.HashSet<int>();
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
    public struct ArenaMineComponent { public float ArmTime, Remaining; public ArenaMineComponent(float armTime = .45f, float remaining = 4f) { ArmTime = armTime; Remaining = remaining; } }
    public struct ArenaDroneComponent { public int OwnerId; public float Remaining, FireCooldown; public ArenaDroneComponent(int ownerId) { OwnerId = ownerId; Remaining = 8f; FireCooldown = .2f; } }

    /// <summary>Reusable temporary world effects created by player abilities.</summary>
    public struct ArenaFreezeFieldComponent
    {
        public float Remaining;
        public float InitialRemaining;
        public float Radius;
        public int OwnerId;
        public ArenaFreezeFieldComponent(int ownerId = -1, float remaining = 2.8f, float radius = 170f) { Remaining = remaining; InitialRemaining = remaining; Radius = radius; OwnerId = ownerId; }
    }

    public struct ArenaBlackHoleComponent
    {
        public float Remaining;
        public float InitialRemaining;
        public float Radius;
        public float PullSpeed;
        public ArenaBlackHoleComponent(float remaining = 3.5f, float radius = 180f, float pullSpeed = 235f)
        { Remaining = remaining; InitialRemaining = remaining; Radius = radius; PullSpeed = pullSpeed; }
    }

    public struct ArenaFrozenComponent
    {
        public float Remaining;
        public ArenaFrozenComponent(float remaining) { Remaining = remaining; }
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
        public float BufferedTime;
        public int DistanceLevel;
        public Vector2 Direction;

        public ArenaDashComponent()
        {
            Cooldown = 0f;
            CooldownDuration = .65f;
            ActiveTime = 0f;
            TrailTimer = 0f;
            BufferedTime = 0f;
            DistanceLevel = 0;
            Direction = Vector2.UnitX;
        }

        public bool IsDashing => ActiveTime > 0f;
    }

    /// <summary>Marks a projectile that already rewarded one close dash phase.</summary>
    public struct ArenaPerfectPhaseComponent { }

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
        public float Strength;
        public Vector2 LastEmission;
        public bool HasLastEmission;
        public Vector2 HeadPosition;
        public bool HasHeadPosition;
        public float AfterimageTimer;

        public ArenaTrailComponent(int capacity)
        {
            Points = new ArenaTrailPoint[Math.Max(12, capacity)];
            Head = 0;
            Count = 0;
            FlowTime = 0f;
            Strength = 0f;
            LastEmission = Vector2.Zero;
            HasLastEmission = false;
            HeadPosition = Vector2.Zero;
            HasHeadPosition = false;
            AfterimageTimer = 0f;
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

    public struct ArenaDashTelegraphComponent
    {
        public Vector2 Direction;
        public float Lifetime;
        public float InitialLifetime;
        public ArenaDashTelegraphComponent(Vector2 direction, float lifetime = .28f)
        { Direction = direction; Lifetime = lifetime; InitialLifetime = lifetime; }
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

    /// <summary>Short-lived, semi-transparent impact stain rendered behind arena actors.</summary>
    public struct ArenaSplatterComponent
    {
        public float Lifetime;
        public float InitialLifetime;
        public float Radius;
        public Color Color;
        public ArenaSplatterComponent(float radius, Color color, float lifetime = 1.35f)
        {
            Radius = radius;
            Color = color;
            Lifetime = lifetime;
            InitialLifetime = lifetime;
        }
    }

    /// <summary>Reusable moving glyph fragment for an arena death presentation.</summary>
    public struct ArenaDeathFragmentComponent
    {
        public Vector2 Velocity;
        public float Lifetime;
        public float InitialLifetime;
        public Color Color;
        public ArenaDeathFragmentComponent(Vector2 velocity, Color color, float lifetime = .32f)
        { Velocity = velocity; Color = color; Lifetime = lifetime; InitialLifetime = lifetime; }
    }

    public struct ArenaDeathRingComponent
    {
        public float Radius;
        public float Growth;
        public float Lifetime;
        public float InitialLifetime;
        public Color Color;
        public ArenaDeathRingComponent(float radius, float growth, Color color, float lifetime = .26f)
        { Radius = radius; Growth = growth; Color = color; Lifetime = lifetime; InitialLifetime = lifetime; }
    }

    public struct ArenaHurtFeedbackComponent
    {
        public Vector2 NudgeDirection;
        public float Lifetime;
        public float InitialLifetime;

        public ArenaHurtFeedbackComponent(Vector2 nudgeDirection, float lifetime = 0.18f)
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

    /// <summary>
    /// Reusable arcade score-chain state. Combat reports kills/damage; this component
    /// owns decay and the score multiplier without changing weapon or enemy behavior.
    /// </summary>
    public struct ArenaStyleChainComponent
    {
        public int Count;
        public int Peak;
        public float Remaining;
        public float BonusScore;

        public ArenaStyleChainComponent()
        {
            Count = 0;
            Peak = 0;
            Remaining = 0f;
            BonusScore = 0f;
        }
    }

    public struct ArenaDebugComponent
    {
        public bool Enabled;
        public ArenaDebugComponent(bool enabled = false) { Enabled = enabled; }
    }

    /// <summary>Marks a no-wave arena session intended for direct combat testing.</summary>
    public struct ArenaDebugSandboxComponent
    {
        public bool Active;
        public bool MenuOpen;
        public int Page;
        public int Selection;
        public int EnemyPage;
    }
    public struct ArenaDebugMenuComponent { }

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
        public bool FiltersEnabled;
        public bool ReducedFlashing;
        public float UiScale;
        /// <summary>Navigation stack for VECTOR's nested front-end screens.</summary>
        public int[] MenuHistory;
        public int MenuHistoryCount;

        public ArenaMetaProgressionComponent()
        {
            Currency = 0; FireLevel = 0; HullLevel = 0; BombLevel = 0;
            HomeOpen = true; Applied = false; RunRewarded = false; LastRunReward = 0; FrontEndScreen = 0; MenuSelection = 0;
            PrimaryWeapon = ArenaLoadoutWeapon.SingleShot; SecondaryWeapon = ArenaLoadoutWeapon.RayGun; Ability = ArenaLoadoutAbility.Bomb;
            UnlockedMetaMask = 1; EquippedMetaMask = 1;
            InventorySlot = 0;
            FiltersEnabled = true; ReducedFlashing = false; UiScale = 1f;
            MenuHistory = new int[8]; MenuHistoryCount = 0;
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
        public Vector2 DeformationVelocity;
        public float LastMotionSpeed;
        public float AccelerationPulse;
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
            DeformationVelocity = Vector2.Zero;
            LastMotionSpeed = 0f;
            AccelerationPulse = 0f;
            Rotation = 0f;
            Glyph = glyph;
        }
    }

    /// <summary>Reusable presentation behavior layered over a glyph; it never changes gameplay collision or steering.</summary>
    public struct ArenaVisualMotionComponent
    {
        public ArenaVisualMotionMode Mode;
        public float SpinRate;
        public float BankAngle;
        public float PulseAmount;
        public float PulseFrequency;
        public float Phase;
        public float AppliedBank;
        public float AppliedWave;

        public ArenaVisualMotionComponent(ArenaVisualMotionMode mode, float spinRate = 0f, float bankAngle = 0f, float pulseAmount = 0f, float pulseFrequency = 1f, float phase = 0f)
        {
            Mode = mode; SpinRate = spinRate; BankAngle = bankAngle; PulseAmount = pulseAmount;
            PulseFrequency = pulseFrequency; Phase = phase; AppliedBank = 0f; AppliedWave = 0f;
        }
    }

    /// <summary>Keeps a short-lived arena hazard anchored to a source entity while it charges.</summary>
    public struct ArenaAttachedSourceComponent
    {
        public int SourceId;
        public ArenaAttachedSourceComponent(int sourceId) { SourceId = sourceId; }
    }

    /// <summary>Updates steering in short intervals so groups do not pivot in perfect lockstep.</summary>
    public struct ArenaSteeringCadenceComponent
    {
        public float Remaining;
        public float Interval;
        public Vector2 HeldDirection;
        public ArenaSteeringCadenceComponent(float interval, float initialOffset = 0f)
        { Remaining = initialOffset; Interval = interval; HeldDirection = Vector2.Zero; }
    }
}
