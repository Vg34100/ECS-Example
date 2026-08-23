using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.UI.Components
{
    /// <summary>Small reusable icon card for an equipped combat slot.</summary>
    public struct UILoadoutDisplayComponent
    {
        public Rectangle Bounds;
        public UIPreviewShape Shape;
        public Color Accent;
        public string Label;
        public string Hint;
        public bool Visible;
        public UILoadoutDisplayComponent(Rectangle bounds, string hint)
        { Bounds = bounds; Shape = UIPreviewShape.None; Accent = Color.White; Label = string.Empty; Hint = hint; Visible = true; }
    }
}
