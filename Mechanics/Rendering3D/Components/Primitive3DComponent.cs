using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Rendering3D.Components
{
    public struct Primitive3DComponent
    {
        public Primitive3DType Type;
        public Color Color;
        public Vector3 Size;
        public bool IsSolid;
        /// <summary>0 = opaque (the default), 1 = invisible.</summary>
        public float Transparency;
        /// <summary>Self-lit share of the color (flashes, glowing things).</summary>
        public float Emissive;

        public Primitive3DComponent(Primitive3DType type, Color color, Vector3 size, bool isSolid = true)
        {
            Type = type;
            Color = color;
            Size = size;
            IsSolid = isSolid;
            Transparency = 0f;
            Emissive = 0f;
        }
    }

    public enum Primitive3DType
    {
        Cube,
        Sphere,
        Cylinder,
    }
}
