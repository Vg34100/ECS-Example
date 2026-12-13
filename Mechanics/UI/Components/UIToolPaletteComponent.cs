using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.UI.Components
{
    public struct UIToolPaletteComponent
    {
        public Rectangle Bounds;
        public UIIconType[] Icons;
        public string[] Labels;
        public int SelectedIndex;
        public string LeftHint;
        public string RightHint;
        public bool Visible;
        /// <summary>Optional small text in each slot's corner (a count), same order as <see cref="Icons"/>; null or empty = none.</summary>
        public string[] Badges;

        public UIToolPaletteComponent(Rectangle bounds, UIIconType[] icons, string[] labels, int selectedIndex, string leftHint, string rightHint)
        {
            Bounds = bounds;
            Icons = icons;
            Labels = labels;
            SelectedIndex = selectedIndex;
            LeftHint = leftHint;
            RightHint = rightHint;
            Visible = true;
        }
    }
}
