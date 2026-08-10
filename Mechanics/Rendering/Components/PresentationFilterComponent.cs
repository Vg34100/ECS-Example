using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Rendering.Components
{
    public struct PresentationFilterComponent
    {
        public float VignetteStrength;
        public float ChromaticOffset;
        public float Curvature;

        public PresentationFilterComponent(float vignetteStrength = 0.18f, float chromaticOffset = 0.75f, float curvature = 0.012f)
        {
            VignetteStrength = MathHelper.Clamp(vignetteStrength, 0f, 0.4f);
            ChromaticOffset = MathHelper.Clamp(chromaticOffset, 0f, 2f);
            Curvature = MathHelper.Clamp(curvature, 0f, 0.03f);
        }
    }
}
