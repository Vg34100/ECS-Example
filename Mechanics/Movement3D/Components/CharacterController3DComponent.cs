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

        public CharacterController3DComponent(float moveSpeed = 6f, float jumpSpeed = 8f, float gravity = 22f)
        {
            MoveSpeed = moveSpeed;
            JumpSpeed = jumpSpeed;
            Gravity = gravity;
            VerticalVelocity = 0f;
            IsGrounded = false;
            HalfExtents = new Vector3(0.45f, 0.5f, 0.45f);
        }
    }
}
