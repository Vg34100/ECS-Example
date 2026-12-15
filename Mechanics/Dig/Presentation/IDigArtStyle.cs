using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Dig.Components;

namespace ECS_Base.Mechanics.Dig.Presentation
{
    /// <summary>
    /// One Dig art style: how a terrain cell is coloured (given the distance-to-border field) and the palette
    /// for the miner, bats, ore bars, deposits and bombs. Styles are stateless.
    /// </summary>
    public interface IDigArtStyle
    {
        DigArtStyleKind Kind { get; }
        string Name { get; }

        /// <summary>False = the original DigTerrainRenderSystem code path and the plain ShapeComponent rectangles.</summary>
        bool UsesStyledRenderer { get; }

        /// <summary>Colour of terrain cell (x, y). Transparent shows the black clear colour.</summary>
        Color ShadeCell(in DigShadeContext context, int x, int y);

        DigActorPalette Actors { get; }

        /// <summary>Particle colours (debris, sparks, dust, rings). Default: derived from the actor palette.</summary>
        DigFxPalette Fx => DigFxPalette.Derive(Actors);
    }

    /// <summary>Colours of Dig's feel particles in one style (DigFeedbackUtils reads the active style's palette).</summary>
    public struct DigFxPalette
    {
        public Color Dirt, Rock, Gold, Iron, BarGold, BarIron, Crystal, Magma;
        public Color Spark, SparkStone, SparkEnd, Glint, GlintGold, GlintCrystal;
        public Color Dust, Collapse, Smoke, Ember, Hurt, Death, ImpactRing;

        public Color Material(Systems.DigImpactMaterial material) => material switch
        {
            Systems.DigImpactMaterial.Dirt => Dirt,
            Systems.DigImpactMaterial.Rock => Rock,
            Systems.DigImpactMaterial.Gold => Gold,
            Systems.DigImpactMaterial.Iron => Iron,
            Systems.DigImpactMaterial.BarGold => BarGold,
            Systems.DigImpactMaterial.BarIron => BarIron,
            Systems.DigImpactMaterial.Crystal => Crystal,
            Systems.DigImpactMaterial.Gem => new Color(255, 110, 190),
            Systems.DigImpactMaterial.Magma => Magma,
            _ => Color.White,
        };

        /// <summary>The original fixed colours (CLASSIC keeps them).</summary>
        public static DigFxPalette Legacy => new DigFxPalette
        {
            Dirt = new Color(150, 98, 60), Rock = new Color(120, 124, 136), Gold = new Color(255, 210, 90), Iron = new Color(176, 128, 100),
            BarGold = new Color(255, 214, 96), BarIron = new Color(168, 120, 94), Crystal = new Color(140, 240, 245), Magma = new Color(255, 120, 50),
            Spark = new Color(255, 200, 120), SparkStone = new Color(255, 230, 170), SparkEnd = new Color(255, 120, 40, 0),
            Glint = new Color(230, 215, 205), GlintGold = new Color(255, 244, 150), GlintCrystal = new Color(200, 255, 255),
            Dust = new Color(98, 88, 82), Collapse = new Color(130, 100, 76), Smoke = new Color(110, 98, 90), Ember = new Color(255, 176, 92),
            Hurt = new Color(255, 90, 90), Death = new Color(208, 226, 245), ImpactRing = Color.White,
        };

        /// <summary>Legacy colours with ore, sparks and the miner's death burst taken from the style's actor palette.</summary>
        public static DigFxPalette Derive(DigActorPalette a)
        {
            var p = Legacy;
            p.Gold = a.Gold; p.BarGold = a.GoldLight; p.Iron = a.Iron; p.BarIron = a.IronLight;
            p.GlintGold = a.GoldLight; p.Death = a.Suit; p.Spark = a.Lamp;
            return p;
        }
    }

    /// <summary>Colours the actor painter uses for the sprites (see DigActorSprites for the masks).</summary>
    public struct DigActorPalette
    {
        public Color Helmet;
        public Color Lamp;
        public Color Visor;
        public Color Suit;
        public Color SuitShade;
        public Color Pack;
        public Color Boots;
        public Color Outline;        // drawn around the miner (Transparent = none)
        public Color BatBody;
        public Color BatWing;
        public Color BatEye;
        public Color GoldLight;
        public Color Gold;
        public Color GoldDark;
        public Color IronLight;
        public Color Iron;
        public Color IronDark;
        public Color DepositBase;
        public Color DepositGlow;
        public Color DepositCore;
        public Color BombBody;
        public Color BombFuse;
    }

    /// <summary>Read-only view of the terrain and its distance field, handed to <see cref="IDigArtStyle.ShadeCell"/>.</summary>
    public readonly struct DigShadeContext
    {
        public readonly byte[] Cells;
        public readonly byte[] Walls;
        public readonly byte[] Field;
        public readonly int Width;
        public readonly int Height;
        public readonly int SurfaceY;
        public readonly int Seed;
        /// <summary>A shift level's own biome (null = depth bands): use <see cref="BiomeAt"/>, never the bands directly.</summary>
        public readonly ECS_Base.Mechanics.Dig.Data.DigBiome FixedBiome;
        /// <summary>Back-wall tile variant behind air cells (<see cref="DigBackWalls"/>; CARVED only).</summary>
        public readonly DigBackWallVariant BackWall;

        public DigShadeContext(byte[] cells, byte[] walls, byte[] field, int width, int height, int surfaceY, int seed, ECS_Base.Mechanics.Dig.Data.DigBiome fixedBiome = null, DigBackWallVariant backWall = DigPresentation.DefaultBackWall)
        {
            FixedBiome = fixedBiome;
            BackWall = backWall;
            Cells = cells;
            Walls = walls;
            Field = field;
            Width = width;
            Height = height;
            SurfaceY = surfaceY;
            Seed = seed;
        }

        public ECS_Base.Mechanics.Dig.Data.DigBiome BiomeAt(float y) =>
            FixedBiome ?? ECS_Base.Mechanics.Dig.Data.DigBiomes.At(y, SurfaceY, Height);

        /// <summary>Outside the map counts as stone, like DigWorldUtils.GetCell.</summary>
        public DigCellType Cell(int x, int y)
        {
            if (x < 0 || y < 0 || x >= Width || y >= Height)
                return DigCellType.Stone;
            return (DigCellType)Cells[(y * Width) + x];
        }

        public DigWallType Wall(int x, int y)
        {
            if (Walls == null || x < 0 || y < 0 || x >= Width || y >= Height)
                return DigWallType.Empty;
            return (DigWallType)Walls[(y * Width) + x];
        }

        public bool IsAir(int x, int y) => Cell(x, y) == DigCellType.Empty;

        /// <summary>
        /// Chamfer distance (orthogonal step 2, diagonal 3) from this cell to the nearest cell of the other kind:
        /// for solid cells the nearest air, for air the nearest solid. 2 = orthogonal neighbour, 3 = diagonal only,
        /// capped at <see cref="DigTerrainField.Cap"/>.
        /// </summary>
        public int Distance(int x, int y)
        {
            if (Field == null || x < 0 || y < 0 || x >= Width || y >= Height)
                return DigTerrainField.Cap;
            return Field[(y * Width) + x];
        }

        /// <summary>Largest air-side distance within <paramref name="radius"/> cells: small values mean the air next to
        /// (x, y) is only a tiny pocket (radius about value / 2), which styles draw quietly instead of as a full rim.</summary>
        public int MaxAirDistanceNear(int x, int y, int radius)
        {
            int best = 0;
            for (int oy = -radius; oy <= radius; oy++)
                for (int ox = -radius; ox <= radius; ox++)
                {
                    int px = x + ox, py = y + oy;
                    if (px < 0 || py < 0 || px >= Width || py >= Height || Cells[(py * Width) + px] != 0)
                        continue;
                    int d = Field == null ? DigTerrainField.Cap : Field[(py * Width) + px];
                    if (d > best) best = d;
                }
            return best;
        }

        public float Depth01(int y)
        {
            float t = (float)(y - SurfaceY) / System.Math.Max(1, Height - SurfaceY);
            return MathHelper.Clamp(t, 0f, 1f);
        }

        public int Hash(int x, int y, int salt) => DigArtMath.Hash(x, y, Seed + salt);
    }

    public static class DigArtMath
    {
        public static int Hash(int x, int y, int seed)
        {
            unchecked
            {
                int h = seed;
                h = (h * 397) ^ x;
                h = (h * 397) ^ y;
                h ^= h >> 13;
                h *= 1274126177;
                h ^= h >> 16;
                return h & 0x7fffffff;
            }
        }

        /// <summary>Smooth 1D value noise in [0,1] (for wavy strata lines).</summary>
        public static float Noise1(float x, int seed)
        {
            int i = (int)System.MathF.Floor(x);
            float f = x - i;
            float a = (Hash(i, 0, seed) & 1023) / 1023f;
            float b = (Hash(i + 1, 0, seed) & 1023) / 1023f;
            float t = f * f * (3f - 2f * f);
            return a + (b - a) * t;
        }

        public static Color Mix(Color a, Color b, float t)
        {
            t = MathHelper.Clamp(t, 0f, 1f);
            return new Color(
                (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t),
                (int)(a.B + (b.B - a.B) * t),
                (int)(a.A + (b.A - a.A) * t));
        }

        public static Color Shift(Color c, int amount)
        {
            return new Color(
                System.Math.Clamp(c.R + amount, 0, 255),
                System.Math.Clamp(c.G + amount, 0, 255),
                System.Math.Clamp(c.B + amount, 0, 255),
                (int)c.A);
        }
    }
}
