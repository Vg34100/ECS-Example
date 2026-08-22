using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Movement.Components
{
    public struct AirDashComponent
    {
        public bool CanDash;
        public bool IsDashing;
        public float DashSpeed;
        public float DashDuration;
        public float DashTimer;
        public Vector2 DashDirection;

        public AirDashComponent(float dashSpeed = 520f, float dashDuration = 0.18f)
        {
            CanDash = true;
            IsDashing = false;
            DashSpeed = dashSpeed;
            DashDuration = dashDuration;
            DashTimer = 0f;
            DashDirection = Vector2.Zero;
        }
    }
}
