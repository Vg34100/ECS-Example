using ECS_Base.Mechanics.PipMote.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.PipMote.Presentation
{
    /// <summary>Flat colors per level theme (one consistent palette, programmer art).</summary>
    public readonly struct PipPalette
    {
        public readonly Color SkyTop, SkyBottom, Far, Near, Dirt, Grass, Stone, StoneLine, Plank;
        public PipPalette(Color skyTop, Color skyBottom, Color far, Color near, Color dirt, Color grass, Color stone, Color stoneLine, Color plank)
        {
            SkyTop = skyTop; SkyBottom = skyBottom; Far = far; Near = near; Dirt = dirt; Grass = grass; Stone = stone; StoneLine = stoneLine; Plank = plank;
        }

        public static PipPalette For(PipTheme theme) => theme switch
        {
            PipTheme.Sky => new PipPalette(new Color(96, 150, 232), new Color(200, 225, 250), new Color(170, 200, 240), new Color(235, 242, 252),
                new Color(150, 104, 70), new Color(110, 190, 80), new Color(150, 150, 165), new Color(110, 110, 125), new Color(250, 250, 255)),
            PipTheme.Ridge => new PipPalette(new Color(236, 160, 110), new Color(252, 220, 170), new Color(200, 140, 120), new Color(170, 110, 95),
                new Color(140, 100, 80), new Color(170, 175, 90), new Color(150, 120, 100), new Color(110, 85, 70), new Color(200, 160, 110)),
            PipTheme.Grove => new PipPalette(new Color(90, 160, 140), new Color(180, 225, 190), new Color(70, 130, 100), new Color(50, 105, 80),
                new Color(95, 72, 52), new Color(70, 160, 80), new Color(120, 130, 120), new Color(85, 95, 85), new Color(170, 130, 90)),
            PipTheme.Hollow => new PipPalette(new Color(48, 32, 26), new Color(80, 54, 40), new Color(70, 46, 34), new Color(90, 60, 42),
                new Color(110, 76, 50), new Color(120, 150, 70), new Color(120, 82, 54), new Color(86, 58, 38), new Color(170, 130, 90)),
            PipTheme.Cave => new PipPalette(new Color(18, 16, 30), new Color(36, 30, 52), new Color(30, 26, 46), new Color(40, 34, 58),
                new Color(80, 66, 70), new Color(90, 120, 100), new Color(84, 78, 104), new Color(60, 56, 78), new Color(150, 120, 90)),
            PipTheme.Den => new PipPalette(new Color(50, 24, 22), new Color(96, 46, 36), new Color(80, 40, 32), new Color(100, 52, 40),
                new Color(110, 70, 50), new Color(140, 110, 60), new Color(116, 74, 62), new Color(84, 52, 44), new Color(170, 120, 80)),
            PipTheme.Dusk => new PipPalette(new Color(70, 60, 120), new Color(240, 150, 120), new Color(120, 90, 130), new Color(80, 70, 100),
                new Color(120, 80, 64), new Color(96, 150, 80), new Color(130, 120, 140), new Color(92, 84, 104), new Color(180, 130, 96)),
            PipTheme.Falls => new PipPalette(new Color(14, 26, 40), new Color(30, 60, 78), new Color(24, 48, 64), new Color(30, 64, 80),
                new Color(60, 70, 80), new Color(70, 140, 130), new Color(70, 96, 112), new Color(48, 66, 80), new Color(130, 120, 100)),
            _ => new PipPalette(new Color(120, 190, 240), new Color(214, 238, 250), new Color(150, 205, 170), new Color(110, 180, 120),
                new Color(150, 100, 62), new Color(92, 182, 72), new Color(140, 140, 150), new Color(105, 105, 118), new Color(190, 140, 90)),
        };

        public static readonly Color Ink = new Color(30, 24, 30);
        public static readonly Color Hero = new Color(214, 150, 92);
        public static readonly Color HeroBelly = new Color(246, 214, 170);
        public static readonly Color HeroEar = new Color(160, 96, 66);
        public static readonly Color Mote = new Color(230, 250, 140);
        public static readonly Color MoteGlow = new Color(220, 255, 140);
        public static readonly Color Seed = new Color(250, 210, 90);
        public static readonly Color Sunstone = new Color(255, 190, 60);
        public static readonly Color Heart = new Color(235, 80, 96);
        public static readonly Color Coat = new Color(110, 190, 80);
        public static readonly Color Red = new Color(220, 70, 70);
        public static readonly Color Blue = new Color(70, 120, 230);
        public static readonly Color PanelFill = new Color(36, 30, 44, 235);
        public static readonly Color PanelBorder = new Color(250, 230, 170);
        public static readonly Color TextMain = new Color(250, 244, 230);
        public static readonly Color TextDim = new Color(190, 180, 170);
        public static readonly Color Accent = new Color(255, 214, 100);
    }
}
