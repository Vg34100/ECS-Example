using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Interactive.Components
{
    public struct WaterOrbComponent
    {
        public float Radius;
        public float LaunchSpeed;

        public WaterOrbComponent(float radius = 75f, float launchSpeed = 750f)
        {
            Radius = radius;
            LaunchSpeed = launchSpeed;
        }
    }
}
