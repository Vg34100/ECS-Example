using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.UI.Components
{
    public struct UIContextPromptComponent
    {
        public Rectangle Bounds;
        public string KeyText;
        public string ActionText;
        public string DetailText;
        public bool Visible;

        public UIContextPromptComponent(Rectangle bounds)
        {
            Bounds = bounds;
            KeyText = string.Empty;
            ActionText = string.Empty;
            DetailText = string.Empty;
            Visible = false;
        }
    }
}
