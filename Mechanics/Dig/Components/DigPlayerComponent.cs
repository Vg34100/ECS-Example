using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Components
{
    public enum DigToolType
    {
        Pickaxe,
        Drill,
        Grapple,
        Bomb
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
        public int DebtPaid;
        public int DebtTarget;
        public Vector2 AimDirection;
        public DigToolType SelectedTool;
        public float DrillTimer;
        public float BombCooldown;
        public float InvulnerabilityTimer;
        public bool GrappleAttached;
        public Vector2 GrappleAnchor;
        public float GrappleRange;
        public int DrillRadius;
        public int BombRadius;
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
        public float RelayRate;
        public bool SecondWind;
        public bool CarryingRelic;
        public float HazardTimer;
        /// <summary>Drill fuel (shift only; <see cref="FuelMax"/> 0 = no tank, the drill is free: DIVE, CONTRACT).</summary>
        public float Fuel;
        public float FuelMax;

        public DigPlayerComponent(Vector2 spawn)
        {
            MoveSpeed = 28f;
            JumpSpeed = 76f;
            Gravity = 220f;
            MaxFallSpeed = 160f;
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
            DrillTimer = 0f;
            BombCooldown = 0f;
            InvulnerabilityTimer = 0f;
            GrappleAttached = false;
            GrappleAnchor = Vector2.Zero;
            GrappleRange = 110f;
            DrillRadius = 3;
            BombRadius = 11;
            PreviousVelocityY = 0f;
            FallDamageThreshold = 135f; // a drop of ~5 m (41 px) or more costs 1 HP; never more than 1 per fall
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
            Bombs = 2;
            RelayRate = 0.75f;
            SecondWind = false;
            CarryingRelic = false;
            HazardTimer = 0f;
            Fuel = 0f;
            FuelMax = 0f;
        }
    }
}
