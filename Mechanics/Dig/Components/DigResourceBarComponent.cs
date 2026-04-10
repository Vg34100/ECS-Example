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
        public int MaxHitPoints;
        public int GoldReward;
        public int IronReward;
        public float RemainderY;
        public float HitFlashTimer;

        public DigResourceBarComponent(DigResourceBarType type, int hitPoints, int goldReward, int ironReward)
        {
            Type = type;
            HitPoints = hitPoints;
            MaxHitPoints = hitPoints;
            GoldReward = goldReward;
            IronReward = ironReward;
            RemainderY = 0f;
            HitFlashTimer = 0f;
        }
    }
}
