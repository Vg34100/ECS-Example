using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Components
{
    public struct DigFeedbackStateComponent
    {
        public float HitStopTimer;
        public float CameraKickTimer;
        public float CameraKickDuration;
        public float CameraKickStrength;
        public Vector2 CameraKickDirection;
        public Vector2 PreviousCameraOffset;

        public DigFeedbackStateComponent(float hitStopTimer = 0f)
        {
            HitStopTimer = hitStopTimer;
            CameraKickTimer = 0f;
            CameraKickDuration = 0f;
            CameraKickStrength = 0f;
            CameraKickDirection = Vector2.Zero;
            PreviousCameraOffset = Vector2.Zero;
        }
    }
}
