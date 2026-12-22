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
        /// <summary>Optional second entity to frame (lock-on, a boss): the look point leans toward it by <see cref="FocusBlend"/>. -1 = none.</summary>
        public int FocusEntityId;
        public float FocusBlend;
        /// <summary>Screen shake: seconds left and strength in world units (see <see cref="Systems.Camera3DSystem.Shake"/>).</summary>
        public float ShakeTime;
        public float ShakeStrength;
        /// <summary>Pull the camera in when its spot is inside a static collider (old crude check).</summary>
        public bool PullInNearWalls;
        /// <summary>Pitch limits (radians, negative = looking down).</summary>
        public float MinPitch, MaxPitch;
        /// <summary>How fast the look point follows the target (per second).</summary>
        public float FollowSharpness;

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
            FocusEntityId = -1;
            FocusBlend = 0f;
            ShakeTime = 0f;
            ShakeStrength = 0f;
            PullInNearWalls = true;
            MinPitch = -1.1f;
            MaxPitch = -0.15f;
            FollowSharpness = 6f;
        }

        public readonly Matrix ViewMatrix => Matrix.CreateLookAt(Position, Target, Vector3.Up);

        public readonly Matrix ProjectionMatrix(float aspectRatio) =>
            Matrix.CreatePerspectiveFieldOfView(FieldOfView, aspectRatio, NearPlane, FarPlane);
    }
}
