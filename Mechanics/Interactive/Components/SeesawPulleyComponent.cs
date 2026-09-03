using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;

namespace ECS_Base.Mechanics.Interactive.Components
{
    public struct SeesawPulleyComponent
    {
        public Entity ConnectedPartner;
        public float TargetY;
        public float BaseY;
        public float MaxOffset;

        public SeesawPulleyComponent(float baseY, float maxOffset = 120f)
        {
            ConnectedPartner = null;
            BaseY = baseY;
            TargetY = baseY;
            MaxOffset = maxOffset;
        }

        public SeesawPulleyComponent(Entity partner, float baseY, float maxOffset = 120f)
        {
            ConnectedPartner = partner;
            BaseY = baseY;
            TargetY = baseY;
            MaxOffset = maxOffset;
        }
    }
}
