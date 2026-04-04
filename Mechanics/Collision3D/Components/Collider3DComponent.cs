using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Collision3D.Components
{
    public struct Collider3DComponent
    {
        public Vector3 HalfExtents;
        public bool IsStatic;

        public Collider3DComponent(Vector3 halfExtents, bool isStatic = false)
        {
            HalfExtents = halfExtents;
            IsStatic = isStatic;
        }
    }
}
