using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Movement3D.Components
{
    public struct CharacterController3DComponent
    {
        public float MoveSpeed;
        public float JumpSpeed;
        public float Gravity;
        public float VerticalVelocity;
        public bool IsGrounded;
        public Vector3 HalfExtents;
        /// <summary>Ground velocity (m/s). With <see cref="Acceleration"/> 0 it snaps to the input each frame.</summary>
        public Vector3 Velocity;
        /// <summary>m/s² toward the desired velocity (0 = instant).</summary>
        public float Acceleration;
        /// <summary>Radians/s the facing turns toward the move direction (0 = instant).</summary>
        public float TurnSpeed;
        /// <summary>Temporary speed scale (0 is read as 1, so a default struct walks normally).</summary>
        public float SpeedMultiplier;

        public readonly float SpeedMultiplierOrOne => SpeedMultiplier <= 0f ? 1f : SpeedMultiplier;

        public CharacterController3DComponent(float moveSpeed = 6f, float jumpSpeed = 8f, float gravity = 22f)
        {
            MoveSpeed = moveSpeed;
            JumpSpeed = jumpSpeed;
            Gravity = gravity;
            VerticalVelocity = 0f;
            IsGrounded = false;
            HalfExtents = new Vector3(0.45f, 0.5f, 0.45f);
            Velocity = Vector3.Zero;
            Acceleration = 0f;
            TurnSpeed = 0f;
            SpeedMultiplier = 1f;
        }
    }
}
