using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Data
{
    /// <summary>One depth band of the map: what it is made of, what its ore is worth, how dark it is, what lives there.</summary>
    public sealed class DigBiome
    {
        public string Name { get; init; }
        /// <summary>Gold per mined gold cell (crystal pays <see cref="CrystalGold"/>).</summary>
        public int GoldPerCell { get; init; }
        public int CrystalGold { get; init; }
        /// <summary>Gold per mined GEM cell (pockets off the route, DigReasonsRules).</summary>
        public int GemGold { get; init; }
        public int IronPerCell { get; init; }
        /// <summary>Darkness overlay opacity away from light (kept well below 1: far things stay faint outlines).</summary>
        public float Darkness { get; init; }
        public Color Accent { get; init; }
    }

    /// <summary>
    /// Depth biomes. Bands are fractions of the dig depth (surface to bedrock), so the variant maps of other sizes
    /// still get all three. TOPSOIL: dirt, cheap gold, bats. CAVERNS: stone, iron-rich, crawlers, drill needs a
    /// hardened bit. MAGMA DEEP: granite, magma pockets (burn), crystal (7 gold), burrowers, the nest.
    /// </summary>
    public static class DigBiomes
    {
        public const float CavernsStart = 0.30f;
        public const float DeepStart = 0.64f;
        /// <summary>World pixels per displayed metre.</summary>
        public const float PixelsPerMetre = 8f;

        public static readonly DigBiome Topsoil = new DigBiome { Name = "TOPSOIL", GoldPerCell = 1, CrystalGold = 2, GemGold = 2, IronPerCell = 1, Darkness = 0.50f, Accent = new Color(214, 160, 92) };
        public static readonly DigBiome Caverns = new DigBiome { Name = "STONE CAVERNS", GoldPerCell = 3, CrystalGold = 5, GemGold = 8, IronPerCell = 2, Darkness = 0.66f, Accent = new Color(140, 178, 205) };
        public static readonly DigBiome Deep = new DigBiome { Name = "MAGMA DEEP", GoldPerCell = 5, CrystalGold = 7, GemGold = 14, IronPerCell = 2, Darkness = 0.76f, Accent = new Color(255, 120, 64) };

        /// <summary>0 at the surface, 1 at the bottom of the diggable area.</summary>
        public static float DepthFraction(float y, int surfaceY, int height) =>
            MathHelper.Clamp((y - surfaceY) / System.Math.Max(1f, height - 4 - surfaceY), 0f, 1f);

        public static DigBiome At(float y, int surfaceY, int height)
        {
            float f = DepthFraction(y, surfaceY, height);
            return f >= DeepStart ? Deep : f >= CavernsStart ? Caverns : Topsoil;
        }

        /// <summary>The biome at row <paramref name="y"/> of this map: a shift level's own biome, else the depth band.</summary>
        public static DigBiome At(in ECS_Base.Mechanics.Dig.Components.DigWorldComponent map, float y) =>
            map.FixedBiome ?? At(y, map.SurfaceY, map.Height);

        /// <summary>First world row of a band (for generation).</summary>
        public static int BandStartY(float fraction, int surfaceY, int height) => surfaceY + (int)((height - 4 - surfaceY) * fraction);

        public static int Metres(float depthPixels) => System.Math.Max(0, (int)(depthPixels / PixelsPerMetre));
    }
}
