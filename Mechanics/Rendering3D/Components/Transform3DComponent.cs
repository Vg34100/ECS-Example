using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Rendering3D.Components
{
    public struct Transform3DComponent
    {
        public Vector3 Position;
        public Vector3 Rotation;
        public Vector3 Scale;

        public Transform3DComponent(Vector3 position)
        {
            Position = position;
            Rotation = Vector3.Zero;
            Scale = Vector3.One;
        }

        public Matrix WorldMatrix =>
            Matrix.CreateScale(Scale) *
            Matrix.CreateFromYawPitchRoll(Rotation.Y, Rotation.X, Rotation.Z) *
            Matrix.CreateTranslation(Position);
    }
}
