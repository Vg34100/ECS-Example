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
        /// <summary>Draw as VECTOR's title-first home screen rather than a framed list.</summary>
        public bool UseHomeLayout;
        public bool UseLoadoutLayout;
        /// <summary>A vertically scrolling catalog with icon, name, description, and rank segments.</summary>
        public bool UseUpgradeTableLayout;
        /// <summary>Large full-screen three-choice card treatment for run-level upgrades.</summary>
        public bool UseLargeCardLayout;
        /// <summary>Full-screen post-run scorecard, deliberately distinct from level-up cards.</summary>
        public bool UseRunCompleteLayout;
        /// <summary>Full-screen authored mission briefing layout.</summary>
        public bool UseStoryLayout;
        /// <summary>Full-screen split shop with a scrolling purchase list and loadout recap.</summary>
        public bool UseShopLayout;
        public int GridColumns;
        public int[] EntryCurrentRanks;
        public int[] EntryMaxRanks;
        public int[] EntryCosts;
        public string SideTitle;
        public string SideDetails;
        public UIPreviewShape[] SidePreviewShapes;
        public Color[] SidePreviewColors;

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
            UseHomeLayout = false;
            UseLoadoutLayout = false;
            UseUpgradeTableLayout = false;
            UseLargeCardLayout = false;
            UseRunCompleteLayout = false;
            UseStoryLayout = false;
            UseShopLayout = false;
            GridColumns = 0;
            EntryCurrentRanks = System.Array.Empty<int>();
            EntryMaxRanks = System.Array.Empty<int>();
            EntryCosts = System.Array.Empty<int>();
            SideTitle = string.Empty;
            SideDetails = string.Empty;
            SidePreviewShapes = System.Array.Empty<UIPreviewShape>();
            SidePreviewColors = System.Array.Empty<Color>();
        }
    }
}
