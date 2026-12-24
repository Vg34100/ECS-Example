using ECS_Base.Mechanics.GameShell.Presentation;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.GardenCrew.Presentation
{
    /// <summary>GARDEN CREW's menu look: a soft rounded late-90s console bubble with a glossy bevel, a badge title, a flower cursor.</summary>
    public static class GardenShellSkin
    {
        public static readonly ShellSkin Skin = new ShellSkin
        {
            Name = "garden",
            Shape = ShellPanelShape.Bubble,
            Header = ShellHeader.Badge,
            Cursor = ShellCursor.Flower,
            Slider = ShellSliderStyle.Dots,
            Backdrop = new Color(10, 20, 14, 130), BackdropTitle = new Color(10, 20, 14, 60),
            Edge = new Color(132, 196, 110), EdgeLight = new Color(240, 255, 220), EdgeDark = new Color(26, 52, 34),
            Shadow = new Color(0, 0, 0, 90),
            PanelFill = new Color(46, 92, 64, 236), PanelFill2 = new Color(36, 76, 54, 236),
            Detail = new Color(210, 240, 190, 50),
            Title = new Color(70, 44, 10), TitleBack = new Color(250, 214, 88), TitleEdge = new Color(120, 76, 20),
            Text = new Color(240, 246, 226), TextDim = new Color(170, 200, 160), Value = new Color(250, 236, 180),
            SelectFill = new Color(250, 214, 88, 70), SelectEdge = new Color(250, 214, 88), SelectText = new Color(255, 240, 170),
            Accent = new Color(250, 214, 88), SliderOff = new Color(28, 60, 40),
            Hint = new Color(240, 246, 226),
            CursorColor = new Color(255, 150, 170), CursorShade = new Color(255, 230, 120),
            TextShadow = new Color(10, 30, 16, 140),
            TextScale = .85f, TitleScale = 1.3f, HintScale = .7f,
            Unit = 2, Width = 640, RowHeight = 40, Padding = 28, HeaderHeight = 36,
        };
    }
}
