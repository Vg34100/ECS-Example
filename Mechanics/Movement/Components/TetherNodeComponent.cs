using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Movement.Components
{
    public struct TetherNodeComponent
    {
        public float Radius;
        public float LaunchForce;

        public TetherNodeComponent(float radius = 90f, float launchForce = 620f)
        {
            Radius = radius;
            LaunchForce = launchForce;
        }
    }

    public struct TetherStateComponent
    {
        public bool IsLatched;
        public int TetherNodeEntityId;
        public float Angle;
        public float SwingSpeed;

        public TetherStateComponent(int nodeEntityId, float angle = 0f, float swingSpeed = 4.5f)
        {
            IsLatched = true;
            TetherNodeEntityId = nodeEntityId;
            Angle = angle;
            SwingSpeed = swingSpeed;
        }
    }
}
