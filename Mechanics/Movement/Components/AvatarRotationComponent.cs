namespace ECS_Base.Mechanics.Movement.Components
{
    public struct AvatarRotationComponent
    {
        public float CurrentRotation;
        public float TargetRotation;
        public float RotationSpeed;

        public AvatarRotationComponent(float rotationSpeed = 12f)
        {
            CurrentRotation = 0f;
            TargetRotation = 0f;
            RotationSpeed = rotationSpeed;
        }
    }
}
