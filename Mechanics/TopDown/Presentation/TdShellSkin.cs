using ECS_Base.Mechanics.GameShell.Presentation;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.TopDown.Presentation
{
    /// <summary>THORNVALE's menu look: a dark adventure panel with a double gold frame and corner studs, a plaque title, a sword cursor.</summary>
    public static class TdShellSkin
    {
        public static readonly ShellSkin Skin = new ShellSkin
        {
            Name = "thornvale",
            Shape = ShellPanelShape.Framed,
            Header = ShellHeader.Plaque,
            Cursor = ShellCursor.Sword,
            Slider = ShellSliderStyle.Pips,
            Backdrop = new Color(0, 0, 0, 160), BackdropTitle = new Color(0, 0, 0, 170),
            Edge = new Color(214, 170, 80), EdgeLight = new Color(255, 236, 160), EdgeDark = new Color(14, 10, 18),
            Shadow = new Color(0, 0, 0, 120),
            PanelFill = new Color(36, 30, 52, 245), PanelFill2 = new Color(28, 22, 40, 245),
            Detail = new Color(214, 170, 80, 60),
            Title = new Color(255, 214, 120), TitleBack = new Color(70, 34, 30), TitleEdge = new Color(214, 170, 80),
            Text = new Color(226, 218, 236), TextDim = new Color(150, 140, 170), Value = new Color(240, 230, 210),
            SelectFill = new Color(255, 196, 90, 46), SelectEdge = new Color(214, 170, 80, 200), SelectText = new Color(255, 214, 120),
            Accent = new Color(255, 196, 90), SliderOff = new Color(60, 56, 70),
            Hint = new Color(226, 218, 236),
            CursorColor = new Color(220, 226, 240), CursorShade = new Color(214, 170, 80),
            TextShadow = new Color(0, 0, 0, 150),
            TextScale = 1.2f, TitleScale = 1.6f, HintScale = .9f,
            Unit = 2, Width = 560, RowHeight = 50, Padding = 32, HeaderHeight = 44,
        };
    }
}
