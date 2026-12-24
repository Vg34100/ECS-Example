using ECS_Base.Mechanics.GameShell.Presentation;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.PipMote.Presentation
{
    /// <summary>PIP &amp; MOTE's menu look: a bright storybook page with scalloped edges and stitching, a ribbon title, a star cursor.</summary>
    public static class PipShellSkin
    {
        public static readonly ShellSkin Skin = new ShellSkin
        {
            Name = "pip",
            Shape = ShellPanelShape.Storybook,
            Header = ShellHeader.Ribbon,
            Cursor = ShellCursor.Star,
            Slider = ShellSliderStyle.Bar,
            Backdrop = new Color(30, 20, 40, 120), BackdropTitle = new Color(30, 20, 40, 120),
            Edge = new Color(120, 190, 90), EdgeLight = new Color(255, 255, 240), EdgeDark = new Color(46, 34, 40),
            Shadow = new Color(20, 10, 30, 90),
            PanelFill = new Color(255, 248, 226), PanelFill2 = new Color(248, 234, 196),
            Detail = new Color(230, 150, 120, 140),
            Title = new Color(255, 250, 236), TitleBack = new Color(226, 86, 96), TitleEdge = new Color(120, 36, 50),
            Text = new Color(70, 50, 60), TextDim = new Color(150, 128, 128), Value = new Color(70, 110, 190),
            SelectFill = new Color(255, 214, 100, 110), SelectEdge = new Color(240, 170, 60), SelectText = new Color(150, 60, 40),
            Accent = new Color(240, 150, 50), SliderOff = new Color(230, 214, 186),
            Hint = new Color(255, 250, 236),
            CursorColor = new Color(255, 206, 70), CursorShade = new Color(220, 130, 40),
            TextShadow = new Color(0, 0, 0, 0),
            TextScale = 1.3f, TitleScale = 1.7f, HintScale = 1f,
            Unit = 2, Width = 560, RowHeight = 46, Padding = 36, HeaderHeight = 48,
        };
    }
}
