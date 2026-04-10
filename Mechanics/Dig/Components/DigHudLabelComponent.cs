namespace ECS_Base.Mechanics.Dig.Components
{
    public enum DigHudLabelKind
    {
        Gold,
        Iron,
        Depth,
        Tool,
        Debt,
        Context,
        Inventory,
        Help
    }

    public struct DigHudLabelComponent
    {
        public DigHudLabelKind Kind;

        public DigHudLabelComponent(DigHudLabelKind kind)
        {
            Kind = kind;
        }
    }
}
