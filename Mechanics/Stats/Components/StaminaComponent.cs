using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Stats.Components
{
    public struct StaminaComponent
    {
        public int SegmentCount;
        public float StaminaPerSegment;
        public float CurrentStamina;
        public float RechargeRatePerSecond;

        public StaminaComponent(int segmentCount = 2, float staminaPerSegment = 1.5f, float rechargeRate = 3.0f)
        {
            SegmentCount = segmentCount;
            StaminaPerSegment = staminaPerSegment;
            CurrentStamina = segmentCount * staminaPerSegment;
            RechargeRatePerSecond = rechargeRate;
        }

        public float TotalMaxStamina => SegmentCount * StaminaPerSegment;
        public float NormalizedStamina => TotalMaxStamina > 0 ? MathHelper.Clamp(CurrentStamina / TotalMaxStamina, 0f, 1f) : 0f;

        public void RefillToFull()
        {
            CurrentStamina = TotalMaxStamina;
        }
    }
}
