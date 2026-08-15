using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.UI.Components
{
    public enum UIPreviewShape { None, RoundedSquare, Triangle, Diamond, Octagon, Circle, Pentagon, Hexagon, Plus }
    public struct UISelectionMenuComponent
    {
        public Rectangle Bounds;
        public string Title;
        public string[] Entries;
        public string[] Details;
        public int[] EntryEntityIds;
        public UIIconType[] EntryIcons;
        public UIPreviewShape[] EntryPreviewShapes;
        public Color[] EntryPreviewColors;
        public int SelectedIndex;
        public bool Visible;
        public bool ShowControls;
        public bool HorizontalLayout;
        public bool UseLoadoutLayout;
        public int GridColumns;

        public UISelectionMenuComponent(Rectangle bounds, string title)
        {
            Bounds = bounds;
            Title = title;
            Entries = System.Array.Empty<string>();
            Details = System.Array.Empty<string>();
            EntryEntityIds = System.Array.Empty<int>();
            EntryIcons = System.Array.Empty<UIIconType>();
            EntryPreviewShapes = System.Array.Empty<UIPreviewShape>();
            EntryPreviewColors = System.Array.Empty<Color>();
            SelectedIndex = 0;
            Visible = false;
            ShowControls = true;
            HorizontalLayout = false;
            UseLoadoutLayout = false;
            GridColumns = 0;
        }
    }
}
