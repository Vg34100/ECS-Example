using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.UI.Components
{
    /// <summary>
    /// Radio / dialogue box: a speaker label above a wrapped line. <see cref="Text"/> is the whole line and
    /// <see cref="Revealed"/> how many characters are shown (typewriter), so words never jump between lines while
    /// typing. Lines that do not fit the box are cut at the last line that does.
    /// </summary>
    public struct UIDialogueBoxComponent
    {
        public Rectangle Bounds;
        public string Speaker;
        /// <summary>Drawn after the speaker, smaller and dimmer ("RELAY CONTROL").</summary>
        public string SpeakerRole;
        public string Text;
        /// <summary>Characters of <see cref="Text"/> shown; negative = all.</summary>
        public int Revealed;
        /// <summary>Speaker colour: the left bar, the label and the portrait.</summary>
        public Color Accent;
        /// <summary>Optional second portrait on the right (e.g. the boss listening in).</summary>
        public bool ShowRightPortrait;
        public Color RightPortraitColor;
        public bool Visible;

        public UIDialogueBoxComponent(Rectangle bounds)
        {
            Bounds = bounds; Speaker = string.Empty; SpeakerRole = string.Empty; Text = string.Empty; Revealed = -1; Accent = Color.White;
            ShowRightPortrait = false; RightPortraitColor = Color.White; Visible = false;
        }
    }

    /// <summary>One progress line of an objective panel: a dim label, a value on the right, and an optional bar.</summary>
    public struct UIObjectiveItem
    {
        public string Label;
        public string Value;
        /// <summary>0..1 draws a bar under the line; negative = no bar.</summary>
        public float Fraction;
        public Color Color;
        /// <summary>Done items draw a tick and use the done colour.</summary>
        public bool Done;
        /// <summary>Label and value drawn in <see cref="Color"/> too (bonus lines, a loss in red), not just the bar.</summary>
        public bool TintText;

        public UIObjectiveItem(string label, string value, float fraction = -1f, Color? color = null, bool done = false, bool tintText = false)
        { Label = label ?? string.Empty; Value = value ?? string.Empty; Fraction = fraction; Color = color ?? new Color(126, 225, 246); Done = done; TintText = tintText; }
    }

    /// <summary>
    /// Objective panel: small header label, the objective in white, up to <see cref="MaxItems"/> progress lines and a
    /// row of life icons. Height grows with the items (see <see cref="Systems.UIMenuGeometry.ObjectivePanelHeight"/>).
    /// </summary>
    public struct UIObjectivePanelComponent
    {
        /// <summary>Lines drawn at most (a mission's own three plus two for an optional objective).</summary>
        public const int MaxItems = 5;
        /// <summary>Top-left corner and width; the height is computed from the content.</summary>
        public Rectangle Bounds;
        public string Header;
        public string Title;
        public UIObjectiveItem[] Items;
        /// <summary>Lives drawn as ship icons in the header row (MaxLives &lt;= 0: none).</summary>
        public int Lives;
        public int MaxLives;
        public Color Accent;
        public bool Visible;

        public UIObjectivePanelComponent(Rectangle bounds)
        {
            Bounds = bounds; Header = "OBJECTIVE"; Title = string.Empty; Items = System.Array.Empty<UIObjectiveItem>();
            Lives = 0; MaxLives = 0; Accent = new Color(126, 225, 246); Visible = false;
        }
    }

    /// <summary>
    /// Title card: kicker (small, dim), title (big), subtitle, and a row of icons under a divider. Fades with <see cref="Alpha"/>.
    /// </summary>
    public struct UITitleCardComponent
    {
        public Rectangle Bounds;
        public string Kicker;
        public string Title;
        public string Subtitle;
        public Color Accent;
        public float Alpha;
        public UIPreviewShape[] Icons;
        public Color[] IconColors;
        public bool Visible;

        public UITitleCardComponent(Rectangle bounds)
        {
            Bounds = bounds; Kicker = string.Empty; Title = string.Empty; Subtitle = string.Empty; Accent = new Color(255, 214, 114);
            Alpha = 1f; Icons = System.Array.Empty<UIPreviewShape>(); IconColors = System.Array.Empty<Color>(); Visible = false;
        }
    }

    /// <summary>A short warning tag (e.g. HULL CRITICAL) that pulses, or glows steadily when <see cref="Calm"/>.</summary>
    public struct UIAlertTagComponent
    {
        public Vector2 Position;
        public string Text;
        public Color Color;
        /// <summary>0..1 pulse phase supplied by the game (alpha).</summary>
        public float Intensity;
        public bool Calm;
        public bool Visible;

        public UIAlertTagComponent(Vector2 position, string text, Color color)
        { Position = position; Text = text; Color = color; Intensity = 1f; Calm = false; Visible = false; }
    }

    /// <summary>
    /// A row of small steady status chips (e.g. SANDBOX, INVINCIBLE, AI FROZEN) from <see cref="Position"/> to the right.
    /// The game fills <see cref="Tags"/> every frame with only what is currently true; an optional
    /// <see cref="Note"/> is drawn as a dimmer chip after them (the last tool result).
    /// </summary>
    public struct UIStatusTagRowComponent
    {
        public Vector2 Position;
        public string[] Tags;
        public Color[] Colors;
        public string Note;
        /// <summary>Optional key hints drawn under the chips (e.g. what places / stops a tool).</summary>
        public UIKeyHint[] Hints;
        /// <summary>Chips wrap to a new line past this width (keep the row clear of HUD pieces to its right).</summary>
        public float MaxWidth;
        public bool Visible;

        public UIStatusTagRowComponent(Vector2 position)
        { Position = position; Tags = System.Array.Empty<string>(); Colors = System.Array.Empty<Color>(); Note = null; Hints = System.Array.Empty<UIKeyHint>(); MaxWidth = 290f; Visible = false; }
    }
}
