using System;
using ECS_Base.Mechanics.UI.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Components
{
    public enum ArenaEnemyRole
    {
        Chaser, Shooter, Tank, Seeker, Hunter, Splitter, Sprayer, Turret, Charger, Bomber, Walls, Shielder, Rayer, Orbiter, Warder, Spikes, Sweeper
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

    /// <summary>Boss kinds. Append only; not saved as numbers (Codex and challenge ids use names). Architect, Firewall and
    /// PrismQueen are the Arcade final bosses (vr2-finale, ArenaFinaleRules), picked per run for the final wave.</summary>
    public enum ArenaBossKind { Eye, Worm, Brain, King, Insect, Chorus, Echo, Architect, Firewall, PrismQueen } // append only (vr2: Echo = the Arcade ECHO)
    public enum ArenaDeathEffectStyle { ShapeShatter, ImpactStar, ShockCollapse, PixelBurst, GhostStamp, Hybrid }
    public enum ArenaUpgradeKind { RapidFire, PowerShot, SpreadShot, PiercingRounds, SwiftBolts, AbilityCapacitor, RayCapacitor, BlastRadius, DashDrive, ReinforcedHull,
        BouncingShots, LargerShots, LongerRange, CriticalShot, ExplosiveShots, SplittingShots, HomingShots, Knockback, Execution,
        Momentum, LastShot, CloseQuarters, Crossfire, Aftershock, DashShot, PerfectReload,
        // vr2-upgrades (2026-12-27). Append only: banned-card bits and rank arrays index by this.
        Deflector, ReflectDash, Uplink, Loyalty, Sidearm, Surge, GlassCannon, HeavyRounds, Redline, Salvage,
        // Repeatable cards (no rank cap; see ArenaRoundUpgrades.Flags).
        Repair, Bounty, Dividend,
        // OVERCLOCK cards (repeatable, offered once the capped pool is used up; see ArenaRoundUpgrades.Flags).
        OverclockDamage, OverclockCycle, OverclockThrust, OverclockPlating }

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
    public enum ArenaLoadoutWeapon { SingleShot, SpreadShot, RayGun, Piercer, Pulse, Ricochet, MineLayer, ArcGun, Lance, Boomerang, OrbitShot, BurstShot, Splitter }
    public enum ArenaLoadoutAbility { Bomb, Freeze, Shield, BlackHole, Blink, DashBurst, PhaseDash, Overdrive, Repulse, Decoy, TimeSlow, Drone, MissileBarrage }
    /// <summary>Arcade meta modules. Value i is bit i of the saved masks and index i of vector_arcade.json's ranks: only append.</summary>
    public enum ArenaMetaUpgrade { FireCircuit, HullPlating, BombCell, RayCapacitor, DashCore, KineticDrive, MagnetLens, ScoreRelay,
        // 2026-12-16 meta upgrades (temp-explain "meta upgrades").
        SecondCharge, LongDash, DashCharge, DashCancel, EmergencyDash, AbilityOverflow, QuickStart, Reroll, Banish }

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
        /// <summary>This level-up also offers an EVOLVED card (always the first card, see ArenaEvolutionRules).</summary>
        public bool EvolutionOffered;
        public Data.ArenaEvolutionKind Evolution;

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

    /// <summary>The evolutions taken this run, as bits of <see cref="Data.ArenaEvolutionKind"/> (in-run only, never saved).</summary>
    public struct ArenaEvolutionsComponent
    {
        public int Mask;
        public readonly bool Has(Data.ArenaEvolutionKind kind) => (Mask & (1 << (int)kind)) != 0;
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

    public struct ArenaBoundaryWallComponent { }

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

        /// <summary>Default SecondaryInterval: upgrades lower it, and Ray Gun cooldowns scale by Interval / Base.</summary>
        public const float BaseSecondaryInterval = 1.2f;
        /// <summary>Default AbilityInterval: upgrades lower it, and ability cooldowns scale by Interval / Base.</summary>
        public const float BaseAbilityInterval = 8f;

        /// <summary>Multiplier for ability cooldowns from capacitor upgrades (1 when unupgraded).</summary>
        public float AbilityCooldownScale => AbilityInterval > 0f ? Math.Clamp(AbilityInterval / BaseAbilityInterval, .25f, 1.5f) : 1f;
        /// <summary>Multiplier for Ray Gun cooldowns from Ray Capacitor upgrades (1 when unupgraded).</summary>
        public float RayCooldownScale => SecondaryInterval > 0f ? Math.Clamp(SecondaryInterval / BaseSecondaryInterval, .25f, 1.5f) : 1f;

        public ArenaWeaponComponent()
        {
            FireCooldown = 0f;
            SecondaryCooldown = 0f;
            AbilityCooldown = 0f;
            FireInterval = 0.22f;
            ProjectileSpeed = 330f;
            ProjectileDamage = 2f;
            SecondaryInterval = BaseSecondaryInterval;
            AbilityInterval = BaseAbilityInterval;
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
        public float PreferredRange;
        public bool IsResolved;

        public ArenaEnemyComponent(ArenaEnemyRole role, float speed, float preferredRange = 0f)
        {
            Role = role;
            Speed = speed;
            ContactCooldown = 0f;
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

    /// <summary>Reusable temporary world effects created by player abilities.</summary>
    public struct ArenaFreezeFieldComponent
    {
        public float Remaining;
        public float InitialRemaining;
        public float Radius;
        public int OwnerId;
        public ArenaFreezeFieldComponent(int ownerId = -1, float remaining = 2.8f, float radius = 170f) { Remaining = remaining; InitialRemaining = remaining; Radius = radius; OwnerId = ownerId; }
    }

    /// <summary>Presentation/lifetime carrier for the arena-wide temporal slow effect.</summary>
    public struct ArenaTimeSlowFieldComponent
    {
        public float Remaining;
        public float InitialRemaining;
        public float Radius;
        public ArenaTimeSlowFieldComponent(float remaining = 2.8f, float radius = 330f)
        { Remaining = remaining; InitialRemaining = remaining; Radius = radius; }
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

    public struct ArenaDashComponent
    {
        public float Cooldown;
        public float CooldownDuration;
        public float ActiveTime;
        public float TrailTimer;
        public float BufferedTime;
        public int DistanceLevel;
        public Vector2 Direction;
        /// <summary>Seconds into the current dash (DASH CANCEL waits a moment before a trigger pull can end it).</summary>
        public float Elapsed;

        public ArenaDashComponent()
        {
            Cooldown = 0f;
            CooldownDuration = .65f;
            ActiveTime = 0f;
            TrailTimer = 0f;
            BufferedTime = 0f;
            DistanceLevel = 0;
            Direction = Vector2.UnitX;
            Elapsed = 0f;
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
        /// <summary>The arriving enemy's color (transparent = the neutral marker color).</summary>
        public Color Color;

        public ArenaSpawnTelegraphComponent(float lifetime = 0.32f, float radius = 22f, Color color = default)
        {
            Lifetime = lifetime;
            InitialLifetime = lifetime;
            Radius = radius;
            Color = color;
        }
    }

    /// <summary>Deferred normal-enemy materialization; the telegraph is visible before any collider or AI exists.</summary>
    public struct ArenaPendingSpawnComponent
    {
        public ArenaEnemyRole Role;
        public Vector2 Position;
        public float Remaining;
        public ArenaPendingSpawnComponent(ArenaEnemyRole role, Vector2 position, float remaining = .62f)
        { Role = role; Position = position; Remaining = remaining; }
    }

    /// <summary>Label bound to the XP progress bar rather than the generic HUD text block.</summary>
    public struct ArenaXpLabelComponent { }

    /// <summary>Identifies primary, secondary, or ability presentation cards.</summary>
    public struct ArenaLoadoutHudSlotComponent
    {
        public int Slot;
        public ArenaLoadoutHudSlotComponent(int slot) { Slot = slot; }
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

    /// <summary>Short four-point spark drawn where a critical hit landed (see ArenaCritFeedbackSystem).</summary>
    public struct ArenaCritSparkComponent
    {
        public Vector2 Direction;
        public float Lifetime;
        public float InitialLifetime;
        public ArenaCritSparkComponent(Vector2 direction, float lifetime = .18f)
        { Direction = direction; Lifetime = lifetime; InitialLifetime = lifetime; }
    }

    /// <summary>
    /// vr3-bossfeel: a small mark where a player shot landed on a boss (Blocked false: a short burst back along the shot)
    /// or did no damage at all (Blocked true: a steel-gray glance star). Aged by ArenaCritFeedbackSystem.
    /// </summary>
    public struct ArenaHitCueComponent
    {
        public Vector2 Direction;
        public Color Color;
        public float Lifetime;
        public float InitialLifetime;
        public bool Blocked;
        public ArenaHitCueComponent(Vector2 direction, Color color, float lifetime, bool blocked)
        { Direction = direction; Color = color; Lifetime = lifetime; InitialLifetime = lifetime; Blocked = blocked; }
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
        public bool IsNewHighScore;
        /// <summary>The sandbox was used during this run: it pays no CORE, sets no best score and unlocks no VOLTAGE tier.</summary>
        public bool Unranked;
        /// <summary>Hard Mode: the first loop's last boss (wave 25) is down; bosses return as their HARD MODE versions.</summary>
        public bool HardLoopReached;
        /// <summary>Seconds left on the "HARD MODE · THE BOSSES RETURN" banner.</summary>
        public float HardLoopBannerRemaining;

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
            IsNewHighScore = false;
            Unranked = false;
            HardLoopReached = false;
            HardLoopBannerRemaining = 0f;
        }
    }

    /// <summary>VOLTAGE elite: spawned with extra health; drawn with a ring (ArenaBossPresentationSystem).</summary>
    public struct ArenaEliteComponent { }

    /// <summary>Last meaningful hostile to damage the player, presented on the run summary.</summary>
    public struct ArenaDefeatRecordComponent
    {
        public string Name;
        public UIPreviewShape Shape;
        public Color Color;
        public ArenaDefeatRecordComponent(string name, UIPreviewShape shape, Color color)
        { Name = name; Shape = shape; Color = color; }
    }

    /// <summary>Marks spawned combat actors that should not produce an experience pickup.</summary>
    public struct ArenaNoExperienceDropComponent { }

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

    /// <summary>Marks a no-wave arena session intended for direct combat testing. The tool toggles live here and are
    /// cleared when the sandbox ends (<see cref="Systems.ArenaSandboxTools.ResetTools"/>).</summary>
    public struct ArenaDebugSandboxComponent
    {
        public bool Active;
        public bool MenuOpen;
        public int Page;
        public int Selection;
        public int EnemyPage;
        // PLAYER / ARENA toggles.
        public bool Invincible;
        public bool NoCooldowns;
        public bool FreezeEnemies;
        // SPAWN options: count index into ArenaSandboxTools.SpawnCounts, at the cursor (else away from the player),
        // Hard Mode for bosses spawned from now on.
        public int SpawnCountIndex;
        public bool SpawnAtCursor;
        public bool HardMode;
        /// <summary>Placing <see cref="PlacingIndex"/> (a spawn grid entry) at the cursor: each click / ENTER / A drops one batch.</summary>
        public bool Placing;
        public int PlacingIndex;
        /// <summary>Last tool result shown under the menu ("CLEARED 12 HOSTILES"), and how long it stays.</summary>
        public string Status;
        public float StatusTime;
    }

    /// <summary>Sandbox: an enemy's velocity when FREEZE ENEMIES went on, given back when it goes off.</summary>
    public struct ArenaSandboxFrozenComponent
    {
        public Vector2 Velocity;
        public ArenaSandboxFrozenComponent(Vector2 velocity) { Velocity = velocity; }
    }

    /// <summary>Sandbox: the marker drawn where SPAWN AT CURSOR will place enemies (position = its centre).</summary>
    public struct ArenaSandboxCursorComponent
    {
        public bool Visible;
        public float Radius;
        public Color Color;
    }
    public struct ArenaDebugMenuComponent { }
    /// <summary>Marks the sandbox's UIStatusTagRowComponent (filled by ArenaDebugSystem).</summary>
    public struct ArenaSandboxTagsComponent { }

    public struct ArenaDebugTextComponent { }
    public struct ArenaUpgradeTextComponent { }
    public struct ArenaHomeTextComponent { }
    public struct ArenaEndRunTextComponent { }
    public struct ArenaHomeMenuComponent { }
    public struct ArenaMainMenuComponent { }
    public struct ArenaInventoryMenuComponent { }
    public struct ArenaUpgradeMenuComponent { }
    public struct ArenaEndRunMenuComponent { }
    public struct ArenaPauseMenuComponent { }
    public struct ArenaHudTextComponent { }
    /// <summary>Separate high-priority score readout for an arena run.</summary>
    public struct ArenaScoreTextComponent { }
    /// <summary>Separate animated combo readout for an arena run.</summary>
    public struct ArenaStyleTextComponent { }
    public struct ArenaXpBarComponent { }
    public struct ArenaBossBarComponent { }
    public struct ArenaBossNameTextComponent { }
    /// <summary>Small line under the boss bar: the phase and SHIELDED while the boss is invulnerable.</summary>
    public struct ArenaBossTagTextComponent { }
    /// <summary>Run clock, drawn beside the wave number (ArenaHudTextComponent).</summary>
    public struct ArenaHudTimeTextComponent { }
    /// <summary>BLITZ: "+10s" beside the clock for a moment after a cleared wave puts time back.</summary>
    public struct ArenaHudTimeBonusTextComponent { }
    /// <summary>HARD MODE (second boss loop) / VOLTAGE tag under the wave number.</summary>
    public struct ArenaHudModeTextComponent { }
    /// <summary>The Hard Mode banner (a title card) shown when the first boss loop ends.</summary>
    public struct ArenaHardLoopBannerComponent { }
    /// <summary>XP count at the right end of the XP bar (ArenaXpLabelComponent holds the level on the left).</summary>
    public struct ArenaXpValueTextComponent { }
    /// <summary>HULL CRITICAL tag beside the hearts.</summary>
    public struct ArenaLowHealthAlertComponent { }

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
        public int BestScore;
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
        /// <summary>Saved Story-pilot resume point. It is intentionally separate from Arcade run state.</summary>
        public int StoryCheckpoint;
        public int StoryHighestMission;
        public bool StoryPilotComplete;
        public int CampaignSkillPoints;
        public int CampaignHullRanks;
        public int CampaignCapacitorRanks;
        public int CampaignPhaseRanks;
        public int CampaignKineticRanks;
        public int CampaignMagnetRanks;
        public ArenaLoadoutWeapon CampaignPrimaryWeapon;
        public ArenaLoadoutWeapon CampaignSecondaryWeapon;
        public ArenaLoadoutAbility CampaignAbility;
        /// <summary>Navigation stack for VECTOR's nested front-end screens.</summary>
        public int[] MenuHistory;
        public int MenuHistoryCount;
        /// <summary>Old Arcade Hard Mode toggle. Kept (loaded and saved as-is) only for the save format: Hard Mode is now the
        /// second boss loop (ArenaHardMode) and nothing reads this.</summary>
        public bool HardMode;

        public ArenaMetaProgressionComponent()
        {
            Currency = 0; FireLevel = 0; HullLevel = 0; BombLevel = 0;
            HomeOpen = true; Applied = false; RunRewarded = false; LastRunReward = 0; BestScore = 0; FrontEndScreen = 0; MenuSelection = 0;
            PrimaryWeapon = ArenaLoadoutWeapon.SingleShot; SecondaryWeapon = ArenaLoadoutWeapon.RayGun; Ability = ArenaLoadoutAbility.Bomb;
            UnlockedMetaMask = 1; EquippedMetaMask = 1;
            InventorySlot = 0;
            FiltersEnabled = true; ReducedFlashing = false; UiScale = 1f;
            StoryCheckpoint = 0; StoryHighestMission = 0; StoryPilotComplete = false;
            CampaignSkillPoints = 0; CampaignHullRanks = 0; CampaignCapacitorRanks = 0; CampaignPhaseRanks = 0; CampaignKineticRanks = 0; CampaignMagnetRanks = 0;
            CampaignPrimaryWeapon = ArenaLoadoutWeapon.SingleShot; CampaignSecondaryWeapon = ArenaLoadoutWeapon.RayGun; CampaignAbility = ArenaLoadoutAbility.Shield;
            MenuHistory = new int[8]; MenuHistoryCount = 0;
            HardMode = false;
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
        /// <summary>
        /// Player hulls other than VECTOR: area-kept stretch along the motion (SquashStretch), its spring velocity and the
        /// axis angle (radians, world space). Presentation only (ArenaHullStretch).
        /// </summary>
        public float HullStretch;
        public float HullStretchVelocity;
        public float HullStretchAngle;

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
            HullStretch = 0f;
            HullStretchVelocity = 0f;
            HullStretchAngle = 0f;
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
}

namespace ECS_Base.Mechanics.VectorArena.Components
{
    /// <summary>The ship the player flies (ArenaShips): every ship rule reads this, never a static.</summary>
    public struct ArenaShipComponent
    {
        public Data.ArenaShip Ship;
        public ArenaShipComponent(Data.ArenaShip ship) { Ship = ship; }
    }
}
