namespace ECS_Base.Mechanics.Binding.Components
{
    /// <summary>How hard something is to move when a vine pulls it. Anchored things never move.</summary>
    public enum BindMass : byte { Light = 1, Medium = 2, Heavy = 3, Anchored = 255 }

    /// <summary>Something a vine can be tied to.</summary>
    public struct BindableComponent
    {
        public BindMass Mass;
        public BindableComponent(BindMass mass) { Mass = mass; }
    }
}
