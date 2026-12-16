using Microsoft.Xna.Framework;

using ECS_Base.Mechanics.Dig.Data;

namespace ECS_Base.Mechanics.Dig.Components
{
    public enum DigToolType
    {
        Pickaxe,
        Drill,
        Grapple,
        Bomb,
        /// <summary>Not held: a ping on its own key (needs the SCANNER license).</summary>
        Scanner
    }

    /// <summary>What the player is doing, for animation (DigPlayerMotion sets it every frame).</summary>
    public enum DigPlayerAnim
    {
        Idle,
        Run,
        Jump,
        Fall,
        Land,
        WallSlide,
        Dig,
        Drill,
        Grapple,
    }

    public struct DigPlayerComponent
    {
        public float MoveSpeed;
        public float JumpSpeed;
        public float Gravity;
        public float MaxFallSpeed;
        public float MiningReach;
        public int MiningRadius;
        public float SwingCooldown;
        public Vector2 Remainder;
        public int Facing;
        public bool IsGrounded;
        public Vector2 Spawn;
        public int Gold;
        public int Iron;
        /// <summary>Carried gems (gems:resource: banked at clock-out, lost on death; see DigEconomy).</summary>
        public int Gems;
        /// <summary>gems:resource is on for this player (a shift sets it from the save; DIVE/CONTRACT keep gems as gold).</summary>
        public bool GemsAsResource;
        public int DebtPaid;
        public int DebtTarget;
        public Vector2 AimDirection;
        /// <summary>The tool in hand for the art (set every frame by what the player is doing: drilling = Drill, on
        /// the rope = Grapple, else Pickaxe). Tools are not switched any more: each has its own key (DigControls).</summary>
        public DigToolType SelectedTool;
        /// <summary>Tools this player may use (a shift narrows it to the save's licenses; DIVE/CONTRACT keep All).</summary>
        public DigLicense Licenses;
        public float DrillTimer;
        public float BombCooldown;
        public float InvulnerabilityTimer;
        public bool GrappleAttached;
        public Vector2 GrappleAnchor;
        public float GrappleRange;
        public int DrillRadius;
        public int BombRadius;
        /// <summary>Damage a bomb deals to every creature in its blast (CHARGE RACK rank, DigToolTuning.Bombs).</summary>
        public float BombDamage;
        /// <summary>BOMB is held: the throw arc shows; letting go throws (a tap throws at once).</summary>
        public bool BombAiming;
        public float PreviousVelocityY;
        public float FallDamageThreshold;
        public float GrapplePullSpeed;
        public int StepHeight;
        public bool HasDrillMod;
        public bool HasBombPack;
        public bool HasReinforcedSuit;
        public bool InventoryOpen;
        // Run loadout (DigLoadout, from hub upgrades) and run state.
        public float SwingInterval;
        public float DrillInterval;
        public bool DrillCutsStone;
        public float LanternRadius;
        public int CarryCap;
        public int Bombs;
        /// <summary>Props (steel struts) carried: R / pad Y puts one up (DigSupportSystem).</summary>
        public int Supports;
        public float RelayRate;
        public bool SecondWind;
        public bool CarryingRelic;
        public float HazardTimer;
        /// <summary>Drill fuel (shift only; <see cref="FuelMax"/> 0 = no tank, the drill is free: DIVE, CONTRACT).</summary>
        public float Fuel;
        public float FuelMax;
        /// <summary>Heavy pockets (hook 3): share of walk speed lost to the load (0 = none; DigHeavyPocketsSystem sets it each frame).</summary>
        public float LoadSlow;
        /// <summary>Heavy pockets: share of jump take-off speed lost to the load (0 = none).</summary>
        public float LoadJumpLoss;

        // ---- Feel (2026-12-12, DigPlayerMotion / PixelTerrain mover). Speeds in px/s, accelerations px/s^2, times s. ----
        public float Acceleration;
        public float Deceleration;
        public float TurnAcceleration;
        public float AirAcceleration;
        public float AirDeceleration;
        /// <summary>Gravity multiplier while falling (snappier descent than ascent).</summary>
        public float FallGravityMultiplier;
        /// <summary>Gravity multiplier near the top of a held jump (a little hang).</summary>
        public float ApexGravityMultiplier;
        public float ApexThreshold;
        /// <summary>Releasing jump while rising multiplies the upward speed by this (variable jump height).</summary>
        public float JumpCutMultiplier;
        public bool JumpCutAvailable;
        public float CoyoteTime;
        public float CoyoteTimer;
        public float JumpBufferTime;
        public float JumpBufferTimer;
        public float WallSlideSpeed;
        public float WallJumpSpeedX;
        public float WallJumpSpeedY;
        public float WallJumpLockTime;
        public float WallJumpLockTimer;
        /// <summary>Grace after leaving a wall during which a wall jump still works.</summary>
        public float WallContactTimer;
        /// <summary>Side of the wall last touched (-1 left, 1 right, 0 none).</summary>
        public int WallDirection;
        public bool IsWallSliding;
        public int AirStepUp;
        public int SnapDown;
        public int CornerCorrection;
        /// <summary>Highest point (smallest y) since the player last stood, slid a wall or hung on the grapple.</summary>
        public float FallStartY;
        /// <summary>A drop of this many pixels or more costs 1 HP (replaces the old FallDamageThreshold speed check);
        /// every further <see cref="FallDamageStep"/> pixels costs 1 more (DigRunRules.FallDamage).</summary>
        public float FallDamageHeight;
        /// <summary>Extra drop per extra HP of fall damage (one room height: a whole drop room costs 1 HP, not a life).</summary>
        public float FallDamageStep;
        /// <summary>0..1 landing hardness, set on touchdown and decaying over ~0.25 s (art: squash).</summary>
        public float LandImpact;
        public float LandTimer;
        /// <summary>A tool bit into something within the last moment (art: dig pose).</summary>
        public bool IsDigging;
        public float DigActiveTimer;
        /// <summary>Direction of the last bite.</summary>
        public Vector2 DigDirection;
        /// <summary>1 on a pickaxe hit, decays to 0 before the next (art: swing rhythm).</summary>
        public float DigPulse;
        public DigPlayerAnim AnimState;
        /// <summary>Velocity after the last move (art: lean, dust).</summary>
        public Vector2 LastVelocity;
        public float PickReach;
        public float DrillReach;
        public float DrillMoveMultiplier;
        public bool SwingQueued;
        public float GrappleLength;
        public float GrappleReelSpeed;
        public float GrappleSwingAcceleration;
        public float GrappleMinLength;
        public float GrappleMaxSpeed;
        /// <summary>Seconds until the hook can fire again, and the wait after letting go (DigToolTuning).</summary>
        public float GrappleCooldown;
        public float GrappleCooldownTime;
        /// <summary>Scanner (DigToolTuning.Scanner): ping radius, how long it shows, wait between pings, passive compass.</summary>
        public float ScanRange;
        public float ScanDuration;
        public float ScanCooldownTime;
        public bool ScanCompass;
        /// <summary>Seconds left on the current ping (0 = none) and until the next ping.</summary>
        public float ScanTimer;
        public float ScanCooldown;
        /// <summary>Keyboard digging (dig key + direction) set the aim recently: it wins over the mouse until the mouse moves.</summary>
        public float KeyboardAimTimer;
        public Vector2 KeyboardAim;

        public DigPlayerComponent(Vector2 spawn)
        {
            MoveSpeed = 36f;
            JumpSpeed = 100f;
            Gravity = 330f;
            MaxFallSpeed = 190f;
            MiningReach = 8f;
            MiningRadius = 5;
            SwingCooldown = 0f;
            Remainder = Vector2.Zero;
            Facing = 1;
            IsGrounded = false;
            Spawn = spawn;
            Gold = 0;
            Iron = 0;
            DebtPaid = 0;
            DebtTarget = 300;
            AimDirection = new Vector2(0.55f, 0.83f);
            SelectedTool = DigToolType.Pickaxe;
            Licenses = DigLicense.All;
            DrillTimer = 0f;
            BombCooldown = 0f;
            InvulnerabilityTimer = 0f;
            GrappleAttached = false;
            GrappleAnchor = Vector2.Zero;
            GrappleRange = DigToolTuning.Grapple[0].Range;
            DrillRadius = 3;
            BombRadius = DigToolTuning.Bombs[0].Radius;
            BombDamage = DigToolTuning.Bombs[0].Damage;
            BombAiming = false;
            PreviousVelocityY = 0f;
            FallDamageThreshold = 135f; // legacy (speed-based, old gravity); falls now use FallDamageHeight
            GrapplePullSpeed = 155f;
            StepHeight = 3;
            HasDrillMod = false;
            HasBombPack = false;
            HasReinforcedSuit = false;
            InventoryOpen = false;
            SwingInterval = 0.18f;
            DrillInterval = 0.05f;
            DrillCutsStone = false;
            LanternRadius = 46f;
            CarryCap = 150;
            Bombs = DigToolTuning.Bombs[0].Charges;
            Supports = ECS_Base.Mechanics.Dig.Data.DigStressTable.StartingSupports;
            RelayRate = 0.75f;
            SecondWind = false;
            CarryingRelic = false;
            HazardTimer = 0f;

            Acceleration = 420f;
            Deceleration = 560f;
            TurnAcceleration = 900f;
            AirAcceleration = 320f;
            AirDeceleration = 140f;
            FallGravityMultiplier = 1.45f;
            ApexGravityMultiplier = 0.6f;
            ApexThreshold = 18f;
            JumpCutMultiplier = 0.45f;
            JumpCutAvailable = false;
            CoyoteTime = 0.1f;
            CoyoteTimer = 0f;
            JumpBufferTime = 0.1f;
            JumpBufferTimer = 0f;
            WallSlideSpeed = 38f;
            WallJumpSpeedX = 48f;
            WallJumpSpeedY = 96f;
            WallJumpLockTime = 0.08f;
            WallJumpLockTimer = 0f;
            WallContactTimer = 0f;
            WallDirection = 0;
            IsWallSliding = false;
            AirStepUp = 2;
            SnapDown = 4;
            CornerCorrection = 3;
            FallStartY = spawn.Y;
            FallDamageHeight = DigRunRules.FallSafeHeight;
            FallDamageStep = DigRunRules.FallHpStep;
            LandImpact = 0f;
            LandTimer = 0f;
            IsDigging = false;
            DigActiveTimer = 0f;
            DigDirection = Vector2.UnitY;
            DigPulse = 0f;
            AnimState = DigPlayerAnim.Idle;
            LastVelocity = Vector2.Zero;
            PickReach = 5f;
            DrillReach = 7f; // was 4: the drill bores a longer tunnel ahead
            DrillMoveMultiplier = 1f; // was 0.7: the drill digs at full walking speed
            SwingQueued = false;
            GrappleLength = 0f;
            GrappleReelSpeed = DigToolTuning.Grapple[0].ReelSpeed;
            GrappleSwingAcceleration = DigToolTuning.Grapple[0].SwingAcceleration;
            GrappleMinLength = 7f;
            GrappleMaxSpeed = DigToolTuning.Grapple[0].MaxSpeed;
            GrappleCooldown = 0f;
            GrappleCooldownTime = DigToolTuning.Grapple[0].Cooldown;
            ScanRange = DigToolTuning.Scanner[0].Range;
            ScanDuration = DigToolTuning.Scanner[0].Duration;
            ScanCooldownTime = DigToolTuning.Scanner[0].Cooldown;
            ScanCompass = false;
            ScanTimer = 0f;
            ScanCooldown = 0f;
            KeyboardAimTimer = 0f;
            KeyboardAim = Vector2.UnitX;
            Fuel = 0f;
            FuelMax = 0f;
        }
    }
}
