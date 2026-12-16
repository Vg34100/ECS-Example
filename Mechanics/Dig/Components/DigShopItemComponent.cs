namespace ECS_Base.Mechanics.Dig.Components
{
    public enum DigShopItemType
    {
        DrillMod,
        BombPack,
        ReinforcedSuit,
        PatchKit,
        LanternOil,
        SatchelStrap,
        /// <summary>Shift only: drill fuel.</summary>
        FuelCanister
    }

    /// <summary>One ware for sale. Since 2026-12-16 wares are stock on a counter (<see cref="CounterId"/>), not stands of
    /// their own: the player walks up to the counter and the one shop panel lists everything on it.</summary>
    public struct DigShopItemComponent
    {
        public DigShopItemType Type;
        public int Cost;
        public bool Purchased;
        /// <summary>Entity id of the <see cref="DigShopCounterComponent"/> it is sold at (0 = none).</summary>
        public int CounterId;

        public DigShopItemComponent(DigShopItemType type, int cost, int counterId = 0)
        {
            Type = type;
            Cost = cost;
            Purchased = false;
            CounterId = counterId;
        }
    }

    public enum DigCounterKind { Shop, Rack }

    /// <summary>A shop counter in a level (shop nook, station, DIVE nook, CONTRACT supply rack): one stand per shop. Its
    /// PositionComponent + ColliderComponent are the counter top's box; interacting near it opens the shop panel with
    /// every ware whose <see cref="DigShopItemComponent.CounterId"/> is this entity.</summary>
    public struct DigShopCounterComponent
    {
        public DigCounterKind Kind;
        public int Wares;
    }
}
