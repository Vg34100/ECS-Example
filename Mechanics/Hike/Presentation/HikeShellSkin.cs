using ECS_Base.Mechanics.GameShell.Presentation;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Hike.Presentation
{
    /// <summary>HIGHPINE's menu look: a wooden trail board with a paper notice, a hanging sign for the title, a leaf cursor.</summary>
    public static class HikeShellSkin
    {
        public static readonly ShellSkin Skin = new ShellSkin
        {
            Name = "highpine",
            Shape = ShellPanelShape.Wood,
            Header = ShellHeader.HangingSign,
            Cursor = ShellCursor.Leaf,
            Slider = ShellSliderStyle.Pips,
            Backdrop = new Color(12, 10, 6, 120), BackdropTitle = new Color(16, 14, 10, 190),
            Edge = new Color(150, 98, 56), EdgeLight = new Color(206, 150, 96), EdgeDark = new Color(58, 34, 20),
            Shadow = new Color(0, 0, 0, 90),
            PanelFill = new Color(244, 230, 196), PanelFill2 = new Color(226, 206, 166),
            Detail = new Color(196, 170, 128, 120),
            Title = new Color(255, 236, 196), TitleBack = new Color(124, 78, 44), TitleEdge = new Color(58, 34, 20),
            Text = new Color(70, 48, 32), TextDim = new Color(140, 116, 90), Value = new Color(70, 48, 32),
            SelectFill = new Color(110, 160, 80, 70), SelectEdge = new Color(86, 130, 62), SelectText = new Color(40, 86, 36),
            Accent = new Color(96, 150, 66), SliderOff = new Color(206, 186, 150),
            Hint = new Color(250, 240, 214),
            CursorColor = new Color(110, 176, 72), CursorShade = new Color(52, 104, 40),
            TextShadow = new Color(0, 0, 0, 0),
            TextScale = 1.2f, TitleScale = 1.6f, HintScale = 1f,
            Unit = 2, Width = 540, RowHeight = 46, Padding = 32, HeaderHeight = 40,
        };
    }
}
