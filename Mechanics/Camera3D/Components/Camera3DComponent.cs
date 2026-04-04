using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Camera3D.Components
{
    public struct Camera3DComponent
    {
        public int TargetEntityId;
        public float Yaw;
        public float Pitch;
        public float Distance;
        public Vector3 TargetOffset;
        public float FieldOfView;
        public float NearPlane;
        public float FarPlane;
        public bool IsActive;
        public Vector3 Position;
        public Vector3 Target;

        public Camera3DComponent(int targetEntityId, float distance = 12f)
        {
            TargetEntityId = targetEntityId;
            Yaw = 0.75f;
            Pitch = -0.35f;
            Distance = distance;
            TargetOffset = new Vector3(0f, 1.5f, 0f);
            FieldOfView = MathHelper.PiOver4;
            NearPlane = 0.1f;
            FarPlane = 200f;
            IsActive = true;
            Position = Vector3.Zero;
            Target = Vector3.Zero;
        }
    }
}
