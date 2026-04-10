namespace ECS_Base.Mechanics.Dig.Components
{
    public enum DigResourceBarType
    {
        Gold,
        Iron
    }

    public struct DigResourceBarComponent
    {
        public DigResourceBarType Type;
        public int HitPoints;
        public int GoldReward;
        public int IronReward;

        public DigResourceBarComponent(DigResourceBarType type, int hitPoints, int goldReward, int ironReward)
        {
            Type = type;
            HitPoints = hitPoints;
            GoldReward = goldReward;
            IronReward = ironReward;
        }
    }
}
