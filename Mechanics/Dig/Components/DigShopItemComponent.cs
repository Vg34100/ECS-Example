namespace ECS_Base.Mechanics.Dig.Components
{
    public enum DigShopItemType
    {
        Medkit,
        DrillMod,
        BombPack
    }

    public struct DigShopItemComponent
    {
        public DigShopItemType Type;
        public int Cost;
        public bool Purchased;

        public DigShopItemComponent(DigShopItemType type, int cost)
        {
            Type = type;
            Cost = cost;
            Purchased = false;
        }
    }
}
