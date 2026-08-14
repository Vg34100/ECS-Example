namespace ECS_Base.Mechanics.Progression.Components
{
    /// <summary>Prototype-neutral earned experience state. Choice presentation and rewards remain content-owned.</summary>
    public struct ExperienceComponent
    {
        public int Current;
        public int Required;
        public int Level;

        public ExperienceComponent(int required = 1)
        { Current = 0; Required = required; Level = 0; }

        public bool IsReady => Current >= Required;
    }
}
