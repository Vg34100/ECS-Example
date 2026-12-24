using System.Collections.Generic;
using ECS_Base.Mechanics.GameShell.Data;
using ECS_Base.Mechanics.UI.Pixel;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.GameShell.Presentation
{
    /// <summary>Panel body drawn in code by <see cref="ShellMenuRenderer"/>.</summary>
    public enum ShellPanelShape { Plain, Wood, Bubble, Storybook, Framed }

    /// <summary>How the menu title sits on the panel.</summary>
    public enum ShellHeader { Text, HangingSign, Badge, Ribbon, Plaque }

    /// <summary>Little pointer drawn left of the selected row (pixel masks in <see cref="ShellMenuRenderer"/>).</summary>
    public enum ShellCursor { None, Leaf, Flower, Star, Sword }

    public enum ShellSliderStyle { Pips, Bar, Dots }

    /// <summary>
    /// A game's look for the shared settings / pause / shell menus, as data: panel shape and colors, title header, cursor,
    /// slider style, text face and sizes. Each game keeps its own skin in its folder (e.g. HikeShellSkin) and draws its
    /// menus through <see cref="ShellMenuRenderer"/>.
    /// </summary>
    public sealed class ShellSkin
    {
        public string Name = "plain";
        public ShellPanelShape Shape = ShellPanelShape.Plain;
        public ShellHeader Header = ShellHeader.Text;
        public ShellCursor Cursor = ShellCursor.None;
        public ShellSliderStyle Slider = ShellSliderStyle.Pips;

        /// <summary>Full-screen dim behind the panel (over gameplay) and over the title screen.</summary>
        public Color Backdrop = new Color(0, 0, 0, 130), BackdropTitle = new Color(10, 14, 22, 200);
        public Color PanelFill = new Color(24, 28, 40), PanelFill2 = new Color(32, 36, 52);
        public Color Edge = new Color(230, 230, 230), EdgeLight = new Color(255, 255, 255), EdgeDark = new Color(10, 10, 14);
        public Color Shadow = new Color(0, 0, 0, 110);
        /// <summary>Detail color of the shape (wood grain, scallop dots, frame ornaments, paper lines).</summary>
        public Color Detail = new Color(255, 255, 255, 40);
        public Color Title = new Color(255, 200, 90), TitleBack = new Color(60, 40, 30), TitleEdge = new Color(20, 12, 8);
        public Color Text = new Color(240, 236, 226), TextDim = new Color(150, 150, 160), Value = new Color(240, 236, 226);
        public Color SelectFill = new Color(255, 196, 90, 60), SelectEdge = new Color(255, 196, 90), SelectText = new Color(255, 214, 120);
        public Color Accent = new Color(255, 196, 90), SliderOff = new Color(70, 70, 80);
        public Color Hint = new Color(200, 200, 210);
        public Color CursorColor = new Color(255, 196, 90), CursorShade = new Color(150, 100, 40);

        /// <summary>Bitmap face for menu text when the pixel-UI layer is not on (null = the game's SpriteFont via UIFonts).</summary>
        public PixelFace Face;
        /// <summary>Virtual pixels per font pixel for <see cref="Face"/> outside the pixel-UI layer (x2 for the title).</summary>
        public int FacePixel = 2;
        /// <summary>UIFonts scales for rows, title, hints (SpriteFont path).</summary>
        public float TextScale = 1.3f, TitleScale = 2f, HintScale = 1f;
        /// <summary>Text shadow (one skin pixel down-right) for rows and title.</summary>
        public Color TextShadow = new Color(0, 0, 0, 120);
        /// <summary>Upper-case every label (most skins) or keep the game's casing.</summary>
        public bool UpperCase = true;

        /// <summary>Skin pixel: every shape snaps to this many virtual pixels.</summary>
        public int Unit = 2;
        public int Width = 520, RowHeight = 48, Padding = 28, HeaderHeight = 84, FooterHeight = 24;

        public ShellSkin Clone() => (ShellSkin)MemberwiseClone();

        /// <summary>The look the shell menus had before skins (a dark panel with a thin light edge).</summary>
        public static ShellSkin Plain => new ShellSkin();
    }

    /// <summary>One row of a <see cref="ShellMenuView"/>.</summary>
    public sealed class ShellViewRow
    {
        public string Label = string.Empty;
        public ShellRowKind Kind = ShellRowKind.Button;
        /// <summary>Right-hand text (button detail, choice option, key name).</summary>
        public string Value = string.Empty;
        /// <summary>0..1 for sliders, on/off for toggles.</summary>
        public float Amount;
        public bool Enabled = true;
        /// <summary>Centered label (title/pause lists) instead of label left + value right.</summary>
        public bool Centered;

        public static ShellViewRow Button(string label, string value = "") => new ShellViewRow { Label = label, Value = value ?? string.Empty };
        public static ShellViewRow Slider(string label, float amount) => new ShellViewRow { Label = label, Kind = ShellRowKind.Slider, Amount = amount };
        public static ShellViewRow Toggle(string label, bool on) => new ShellViewRow { Label = label, Kind = ShellRowKind.Toggle, Amount = on ? 1f : 0f };
        public static ShellViewRow Choice(string label, string option) => new ShellViewRow { Label = label, Kind = ShellRowKind.Choice, Value = option ?? string.Empty };
        public static ShellViewRow Header(string label) => new ShellViewRow { Label = label, Kind = ShellRowKind.Label, Enabled = false };
    }

    /// <summary>What to draw: title, rows, the selected row, optional detail/hint lines and panel placement.</summary>
    public sealed class ShellMenuView
    {
        public string Title = string.Empty;
        public readonly List<ShellViewRow> Rows = new List<ShellViewRow>();
        public int Selected = -1;
        /// <summary>A line under the rows (what the selected row does), and the key hints under the panel.</summary>
        public string Detail, Hint;
        /// <summary>Panel width (0 = the skin's) and vertical center in virtual pixels.</summary>
        public int Width;
        public float CenterY = 360f;
        /// <summary>Over the title screen (stronger backdrop) rather than over gameplay.</summary>
        public bool OverTitle;
        /// <summary>Draw the full-screen backdrop.</summary>
        public bool Backdrop = true;
        /// <summary>Center every row's label (pause / title style lists).</summary>
        public bool CenteredRows;

        public ShellMenuView(string title = "") { Title = title ?? string.Empty; }

        public ShellMenuView Add(ShellViewRow row) { Rows.Add(row); return this; }

        /// <summary>A view of a <see cref="ShellMenu"/> (the shared menu model).</summary>
        public static ShellMenuView From(ShellMenu menu)
        {
            var view = new ShellMenuView(menu?.Title);
            if (menu == null) return view;
            foreach (var r in menu.Rows)
                view.Rows.Add(new ShellViewRow
                {
                    Label = r.Label, Kind = r.Kind, Enabled = r.Enabled, Amount = r.Value,
                    Value = r.Kind == ShellRowKind.Button ? r.Detail : r.ValueText,
                });
            view.Selected = menu.Index;
            return view;
        }
    }
}
