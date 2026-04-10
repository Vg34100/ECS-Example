using ECS_Base.Mechanics.Core;

namespace ECS_Base.Mechanics.Dig.Components
{
    public struct DigBombComponent
    {
        public float Fuse;
        public int Radius;
        public Entity Owner;

        public DigBombComponent(float fuse, int radius, Entity owner)
        {
            Fuse = fuse;
            Radius = radius;
            Owner = owner;
        }
    }
}
