namespace ECS_Base.Mechanics.Interactive.Components
{
    public struct CampfireComponent
    {
        public bool IsLit;
        public float Radius;

        public CampfireComponent(float radius = 70f)
        {
            IsLit = true;
            Radius = radius;
        }
    }
}
