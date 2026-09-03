namespace ECS_Base.Mechanics.Interactive.Components
{
    public struct PhasePlatformComponent
    {
        public float PhaseInterval;
        public float Timer;
        public bool IsSolid;
        public int Width;
        public int Height;

        public PhasePlatformComponent(float phaseInterval = 2.0f, int width = 180, int height = 24)
        {
            PhaseInterval = phaseInterval;
            Timer = 0f;
            IsSolid = true;
            Width = width;
            Height = height;
        }
    }
}
