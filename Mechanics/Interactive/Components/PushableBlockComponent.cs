using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Interactive.Components
{
    public struct PushableBlockComponent
    {
        public int Width;
        public int Height;
        public Color Color;

        public PushableBlockComponent(int width = 48, int height = 48, Color? color = null)
        {
            Width = width;
            Height = height;
            Color = color ?? new Color(180, 130, 90);
        }
    }

    public struct WeightSwitchComponent
    {
        public bool IsActivated;
        public int Width;
        public int Height;

        public WeightSwitchComponent(int width = 64, int height = 16)
        {
            IsActivated = false;
            Width = width;
            Height = height;
        }
    }
}
