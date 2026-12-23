namespace ECS_Base.Mechanics.Imprint.Components
{
    /// <summary>Something whose trait can be copied (a creature, an object). The trait is a name the game gives meaning to.</summary>
    public struct ImprintSourceComponent
    {
        public string Trait;
        public ImprintSourceComponent(string trait) { Trait = trait; }
    }

    /// <summary>A body carrying one copied trait (null = none). Uses &lt; 0 = unlimited.</summary>
    public struct ImprintCarrierComponent
    {
        public string Trait;
        public int UsesLeft;
        public float Cooldown;
        public bool Has => !string.IsNullOrEmpty(Trait);
    }
}
