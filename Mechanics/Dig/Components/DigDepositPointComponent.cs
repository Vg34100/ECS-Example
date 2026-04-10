namespace ECS_Base.Mechanics.Dig.Components
{
    public struct DigDepositPointComponent
    {
        public bool IsSurface;
        public float ConversionRate;

        public DigDepositPointComponent(bool isSurface, float conversionRate)
        {
            IsSurface = isSurface;
            ConversionRate = conversionRate;
        }
    }
}
