using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Interactive.Components
{
    public struct BreakableWallComponent
    {
        public bool IsBroken;
        public int Width;
        public int Height;
        public Color Color;

        public BreakableWallComponent(int width = 36, int height = 180, Color? color = null)
        {
            IsBroken = false;
            Width = width;
            Height = height;
            Color = color ?? new Color(140, 100, 70);
        }
    }
}
