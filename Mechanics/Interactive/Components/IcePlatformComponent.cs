namespace ECS_Base.Mechanics.Interactive.Components
{
    public struct IcePlatformComponent
    {
        public float SlipperyFriction;

        public IcePlatformComponent(float friction = 0.988f)
        {
            SlipperyFriction = friction;
        }
    }
}
