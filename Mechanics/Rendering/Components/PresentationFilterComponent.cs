using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Rendering.Components
{
    /// <summary>Requests a subtle post-process for a game configuration.</summary>
    public struct PresentationFilterComponent
    {
        public float PixelSize;

        public PresentationFilterComponent(float pixelSize = 2f)
        {
            PixelSize = MathHelper.Clamp(pixelSize, 1f, 4f);
        }
    }
}
