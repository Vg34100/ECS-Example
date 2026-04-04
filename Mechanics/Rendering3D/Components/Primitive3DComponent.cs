using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Rendering3D.Components
{
    public struct Primitive3DComponent
    {
        public Primitive3DType Type;
        public Color Color;
        public Vector3 Size;
        public bool IsSolid;

        public Primitive3DComponent(Primitive3DType type, Color color, Vector3 size, bool isSolid = true)
        {
            Type = type;
            Color = color;
            Size = size;
            IsSolid = isSolid;
        }
    }

    public enum Primitive3DType
    {
        Cube
    }
}
