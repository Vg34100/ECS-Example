using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.UI.Components
{
    public struct UIResourceDisplayComponent
    {
        public Rectangle Bounds;
        public UIIconType Icon;
        public string Label;
        public string Value;
        public Color AccentColor;
        public bool Visible;

        public UIResourceDisplayComponent(Rectangle bounds, UIIconType icon, string label, string value, Color accentColor)
        {
            Bounds = bounds;
            Icon = icon;
            Label = label;
            Value = value;
            AccentColor = accentColor;
            Visible = true;
        }
    }
}
