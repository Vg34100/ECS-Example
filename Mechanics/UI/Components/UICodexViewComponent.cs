using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.UI.Components
{
    /// <summary>A label and a value (a stat row, a record).</summary>
    public readonly struct UICodexStat
    {
        public readonly string Label, Value;
        public UICodexStat(string label, string value) { Label = label; Value = value; }
    }

    /// <summary>One card of a codex grid (or a page tile on the hub).</summary>
    public struct UICodexCard
    {
        public string Name;
        public UIPreviewShape Shape;
        public Color Color;
        /// <summary>False: drawn as a dark silhouette with "???".</summary>
        public bool Discovered;
        /// <summary>Small pill (e.g. "NEW"); empty for none.</summary>
        public string Badge;
        /// <summary>Hub tiles: completion of that page.</summary>
        public int Percent;
        /// <summary>Hub tiles: "12 / 17".</summary>
        public string Caption;
    }

    /// <summary>The detail panel of the selected entry. Every field is optional.</summary>
    public sealed class UICodexDetail
    {
        public bool Discovered;
        public string Kicker = string.Empty;
        public string Name = string.Empty;
        public string Summary = string.Empty;
        public UIPreviewShape Shape;
        public Color Color = Color.White;
        /// <summary>Idle animation of the preview: spin (radians/s), pulse (scale amount) and pulse frequency (Hz).</summary>
        public float Spin, Pulse, PulseFrequency = 1.4f;
        /// <summary>Pills beside the name ("RARE", "HARD MODE").</summary>
        public string[] Badges = System.Array.Empty<string>();
        public UICodexStat[] Stats = System.Array.Empty<UICodexStat>();
        /// <summary>Heading of <see cref="Lines"/> ("PHASES", "PER RANK").</summary>
        public string LinesTitle = string.Empty;
        /// <summary>Each line: a short label and its text (label may be empty).</summary>
        public UICodexStat[] Lines = System.Array.Empty<UICodexStat>();
        /// <summary>Longer body copy (lore); drawn instead of stats when set.</summary>
        public string Body = string.Empty;
        public string TipLabel = "COUNTER";
        public string Tip = string.Empty;
        /// <summary>The player's own numbers (kills, best time, uses), drawn as a bottom strip.</summary>
        public UICodexStat[] Records = System.Array.Empty<UICodexStat>();
    }

    /// <summary>
    /// A codex screen: a hub of page tiles, or a page with tabs, a scrolling card grid and a detail panel.
    /// Drawn by UIOverlayPanelSystem; rectangles in <see cref="Systems.UICodexGeometry"/> (shared with hit-tests).
    /// </summary>
    public struct UICodexViewComponent
    {
        public Rectangle Bounds;
        public bool Visible;
        /// <summary>True: the page tiles (Cards are pages). False: one page.</summary>
        public bool Hub;
        public string Kicker;
        public string Title;
        public string Subtitle;
        /// <summary>Completion of what this screen shows (the whole codex on the hub, the page otherwise).</summary>
        public int Percent;
        public int Found, Total;
        public string[] Tabs;
        public int[] TabPercents;
        public int ActiveTab;
        public UICodexCard[] Cards;
        public int Selected;
        /// <summary>Top visible grid row (the grid scrolls by rows).</summary>
        public int FirstRow;
        public UICodexDetail Detail;
        public bool BackSelected;
        public UIKeyHint[] Hints;
        public float AnimationTime;
        /// <summary>Reduced Flashing: previews hold still.</summary>
        public bool CalmMotion;

        public UICodexViewComponent(Rectangle bounds)
        {
            Bounds = bounds;
            Visible = false;
            Hub = true;
            Kicker = string.Empty;
            Title = string.Empty;
            Subtitle = string.Empty;
            Percent = 0; Found = 0; Total = 0;
            Tabs = System.Array.Empty<string>();
            TabPercents = System.Array.Empty<int>();
            ActiveTab = 0;
            Cards = System.Array.Empty<UICodexCard>();
            Selected = 0;
            FirstRow = 0;
            Detail = null;
            BackSelected = false;
            Hints = System.Array.Empty<UIKeyHint>();
            AnimationTime = 0f;
            CalmMotion = false;
        }
    }
}
