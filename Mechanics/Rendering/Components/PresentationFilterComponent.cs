using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Rendering.Components
{
    public struct PresentationFilterComponent
    {
        public float PixelSize;

        public PresentationFilterComponent(float pixelSize = 2f)
        {
            PixelSize = MathHelper.Clamp(pixelSize, 1f, 4f);
        }
    }
}
