namespace ECS_Base.Mechanics.Dig.Components
{
    /// <summary>Tag: a plain decoration rectangle (outpost, terminal trim, ware pedestal). Styled renderers hide it and draw sprites instead.</summary>
    public struct DigDecorComponent
    {
    }

    /// <summary>Tag: the shopkeeper standing in a shop room (drawn as a sprite by the styled renderers).</summary>
    public struct DigShopkeeperComponent
    {
    }

    /// <summary>The surface outpost / prison dropship pad (PositionComponent = left end of the pad, at the surface line).</summary>
    public struct DigOutpostComponent
    {
        public float Width;
    }
}
