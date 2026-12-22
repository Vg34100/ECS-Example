using System;
using ECS_Base.Mechanics.Terrain3D.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Terrain3D.Presentation
{
    /// <summary>
    /// A top-down picture of a height field for map screens: the game colors each point (surface, height, water, fog of
    /// unexplored places), this adds hill shading from a light in the north-west and darker contour steps so slopes,
    /// cliffs and hollows read. Pixels row by row, north (min Z) at the top. Pure data (no GPU), so tests can check it.
    /// </summary>
    public static class TerrainMapImage
    {
        /// <param name="color">Base color at a world point (x, z) given the ground height there.</param>
        /// <param name="contour">Meters between contour steps (0 = none).</param>
        public static Color[] Build(TerrainHeightField field, int width, int height, Func<float, float, float, Color> color, float contour = 1f, float shading = .55f)
        {
            var pixels = new Color[width * height];
            if (field == null || width <= 0 || height <= 0) return pixels;
            float w = field.Columns * field.CellSize, d = field.Rows * field.CellSize;
            var light = Vector3.Normalize(new Vector3(-1f, 1.4f, -1f));
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    float wx = field.Origin.X + (x + .5f) / width * w;
                    float wz = field.Origin.Y + (y + .5f) / height * d;
                    float h = field.TerrainHeightAt(wx, wz);
                    var n = field.NormalAt(wx, wz);
                    float lit = MathHelper.Clamp(Vector3.Dot(n, light), 0f, 1f);
                    float shade = 1f - shading + shading * (.35f + lit * .8f);
                    if (contour > 0f)
                    {
                        // A thin darker line where the height crosses a contour step.
                        float step = field.CellSize * w / width;
                        float hx = field.TerrainHeightAt(wx + step, wz), hz = field.TerrainHeightAt(wx, wz + step);
                        int band = (int)MathF.Floor(h / contour);
                        if ((int)MathF.Floor(hx / contour) != band || (int)MathF.Floor(hz / contour) != band) shade *= .78f;
                    }
                    var c = color(wx, wz, h).ToVector3() * shade;
                    pixels[y * width + x] = new Color(c);
                }
            return pixels;
        }

        /// <summary>World point (x, z) to a position inside a map rectangle drawn from <see cref="Build"/>.</summary>
        public static Vector2 ToMap(TerrainHeightField field, Vector2 world, Rectangle map)
        {
            float w = field.Columns * field.CellSize, d = field.Rows * field.CellSize;
            return new Vector2(map.X + (world.X - field.Origin.X) / w * map.Width, map.Y + (world.Y - field.Origin.Y) / d * map.Height);
        }
    }
}
