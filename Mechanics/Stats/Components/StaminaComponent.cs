using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Stats.Components
{
    public struct StaminaComponent
    {
        public int SegmentCount;
        public float StaminaPerSegment;
        public float RechargeRatePerSecond;
        public float CurrentStamina;
        public float RechargeDelayTimer;

        public float TotalMaxStamina => SegmentCount * StaminaPerSegment;
        public float MaxStamina => TotalMaxStamina;

        public StaminaComponent(int segmentCount = 2, float staminaPerSegment = 1.5f, float rechargeRate = 4.0f)
        {
            SegmentCount = segmentCount;
            StaminaPerSegment = staminaPerSegment;
            RechargeRatePerSecond = rechargeRate;
            CurrentStamina = segmentCount * staminaPerSegment;
            RechargeDelayTimer = 0f;
        }

        public void RefillToFull()
        {
            CurrentStamina = TotalMaxStamina;
        }
    }
}
