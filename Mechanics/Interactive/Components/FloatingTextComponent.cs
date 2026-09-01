using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Interactive.Components
{
    public struct FloatingTextComponent
    {
        public string Text;
        public Color TextColor;
        public float Scale;

        public FloatingTextComponent(string text, Color textColor, float scale = 0.65f)
        {
            Text = text;
            TextColor = textColor;
            Scale = scale;
        }
    }
}
