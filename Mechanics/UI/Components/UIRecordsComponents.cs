using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.UI.Components
{
    /// <summary>What a records screen shows under its header.</summary>
    public enum UIRecordsMode
    {
        /// <summary>A scrolling list (the menu's Entries / Details / kickers / badges / pips) with group bars on the left.</summary>
        List,
        /// <summary>A leaderboard: board tabs, an optional step strip, a top-3 podium, a list and a details panel.</summary>
        Board
    }

    /// <summary>One run on a leaderboard (all text is ready to draw; the game formats it).</summary>
    public struct UIBoardRow
    {
        public int Place;
        public string Score;
        /// <summary>Who or what set it (a ship name).</summary>
        public string Name;
        /// <summary>Closed outline in a [-1, 1] box (nose up), or null.</summary>
        public Vector2[] Outline;
        public Color Accent;
        /// <summary>One short line for the podium and the list ("WAVE 14  ·  6:52").</summary>
        public string Summary;
        /// <summary>Label / value facts for the details panel ("WAVE 14", "6:52", "27 DEC 2026").</summary>
        public string[] FactLabels;
        public string[] FactValues;
        /// <summary>Loadout icons with their names (details panel; the first ones also on the row).</summary>
        public UIPreviewShape[] Icons;
        public Color[] IconColors;
        public string[] IconNames;
        /// <summary>Gap to the board best ("-1,240"), "BEST", or "NEW BEST +3,100".</summary>
        public string Delta;
        /// <summary>Pill, e.g. "LATEST". Empty: none.</summary>
        public string Badge;
        /// <summary>The player's latest run: drawn with an accent edge.</summary>
        public bool Highlight;
        /// <summary>Optional line in the details panel (e.g. "Carried over from an older save").</summary>
        public string Note;
    }

    /// <summary>
    /// Data of the records layout (UISelectionMenuComponent.UseRecordsLayout): a header with page tabs (e.g. ACHIEVEMENTS /
    /// LEADERBOARDS, keys in <see cref="PagePrevKey"/> / <see cref="PageNextKey"/>), then a list or a board.
    /// Geometry in UIRecordsGeometry.
    /// </summary>
    public struct UIRecordsView
    {
        public string Title;
        public string[] PageTabs;
        public int PageTab;
        public string PagePrevKey, PageNextKey;
        public UIRecordsMode Mode;

        // ---- board ----
        public string[] BoardTabs;
        public Color[] BoardTabAccents;
        public int BoardTab;
        /// <summary>Optional strip under the tabs (e.g. "VOLTAGE" 0..5); <see cref="Step"/> -1 or no steps: hidden.</summary>
        public string StepLabel;
        public string[] Steps;
        public int Step;
        public UIBoardRow[] Rows;
        public string EmptyTitle, EmptyText;
        public string BoardTitle;
        public Color BoardAccent;
        public string Footnote;

        // ---- list ----
        public string[] GroupNames;
        public int[] GroupDone;
        public int[] GroupTotals;
        public Color[] GroupColors;
        /// <summary>The group of the focused row (lit), or -1.</summary>
        public int GroupFocus;
        public string TotalLabel;
        public int TotalDone, Total;

        /// <summary>Seconds since the screen or board opened (entry animation) and calm mode (fade only).</summary>
        public float Age;
        public bool Calm;
    }
}
