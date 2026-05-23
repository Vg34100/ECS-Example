using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.UI.Components
{
    public struct UISelectionMenuComponent
    {
        public Rectangle Bounds;
        public string Title;
        public string[] Entries;
        public string[] Details;
        public int[] EntryEntityIds;
        public int SelectedIndex;
        public bool Visible;
        public bool ShowControls;

        public UISelectionMenuComponent(Rectangle bounds, string title)
        {
            Bounds = bounds;
            Title = title;
            Entries = System.Array.Empty<string>();
            Details = System.Array.Empty<string>();
            EntryEntityIds = System.Array.Empty<int>();
            SelectedIndex = 0;
            Visible = false;
            ShowControls = true;
        }
    }
}
