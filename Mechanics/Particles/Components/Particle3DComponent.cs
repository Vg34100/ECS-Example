using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Particles.Components
{
    /// <summary>A small cube that flies, falls, shrinks and fades (3D bursts: dust, sparks, juice).</summary>
    public struct Particle3DComponent
    {
        public Vector3 Position;
        public Vector3 Velocity;
        public Color Color;
        public float Size;
        public float Life;
        public float MaxLife;
        public float Gravity;
        public float Drag;
        public float Emissive;
    }
}
