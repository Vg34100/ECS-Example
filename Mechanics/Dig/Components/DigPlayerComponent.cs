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

        public DigPlayerComponent(Vector2 spawn)
        {
            MoveSpeed = 28f;
            JumpSpeed = 76f;
            Gravity = 220f;
            MaxFallSpeed = 120f;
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
            GrappleRange = 84f;
            DrillRadius = 3;
            BombRadius = 11;
            PreviousVelocityY = 0f;
            FallDamageThreshold = 84f;
            GrapplePullSpeed = 155f;
            StepHeight = 3;
            HasDrillMod = false;
            HasBombPack = false;
            HasReinforcedSuit = false;
            InventoryOpen = false;
        }
    }
}
