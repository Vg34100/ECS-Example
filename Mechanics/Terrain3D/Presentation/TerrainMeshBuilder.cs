using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Rendering3D.Utilities;
using ECS_Base.Mechanics.Terrain3D.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Terrain3D.Presentation
{
    /// <summary>How one terrain cell looks: an atlas tile mapped over the whole cell and a color multiplied into it.</summary>
    public readonly struct TerrainCellLook
    {
        public readonly AtlasRect Tile;
        public readonly Color Color;
        /// <summary>Quarter turns of the tile (breaks up repeats).</summary>
        public readonly int Rotation;
        public TerrainCellLook(AtlasRect tile, Color color, int rotation = 0) { Tile = tile; Color = color; Rotation = rotation; }
    }

    /// <summary>
    /// Turns a <see cref="TerrainHeightField"/> into a lit, textured triangle list: one tile per cell (the N64 look),
    /// smooth normals per sample, the same diagonal split as <see cref="TerrainHeightField.HeightAt"/> so feet and
    /// mesh agree. Also builds a flat water sheet over every cell below the water level.
    /// </summary>
    public static class TerrainMeshBuilder
    {
        public static VertexPositionNormalColorTexture[] Build(TerrainHeightField field, Func<int, int, byte, TerrainCellLook> look)
        {
            var verts = new VertexPositionNormalColorTexture[field.Columns * field.Rows * 6];
            int n = 0;
            for (int j = 0; j < field.Rows; j++)
                for (int i = 0; i < field.Columns; i++)
                {
                    var l = look(i, j, field.Surface[j * field.Columns + i]);
                    Vector2 uv00 = l.Tile.At(0, 0), uv10 = l.Tile.At(1, 0), uv01 = l.Tile.At(0, 1), uv11 = l.Tile.At(1, 1);
                    for (int r = 0; r < (l.Rotation & 3); r++) (uv00, uv10, uv11, uv01) = (uv10, uv11, uv01, uv00);
                    var p00 = Corner(field, i, j); var p10 = Corner(field, i + 1, j);
                    var p01 = Corner(field, i, j + 1); var p11 = Corner(field, i + 1, j + 1);
                    var n00 = field.SampleNormal(i, j); var n10 = field.SampleNormal(i + 1, j);
                    var n01 = field.SampleNormal(i, j + 1); var n11 = field.SampleNormal(i + 1, j + 1);
                    // (00, 10, 11) and (00, 11, 01): matches TerrainHeightField.TerrainHeightAt.
                    verts[n++] = new VertexPositionNormalColorTexture(p00, n00, l.Color, uv00);
                    verts[n++] = new VertexPositionNormalColorTexture(p10, n10, l.Color, uv10);
                    verts[n++] = new VertexPositionNormalColorTexture(p11, n11, l.Color, uv11);
                    verts[n++] = new VertexPositionNormalColorTexture(p00, n00, l.Color, uv00);
                    verts[n++] = new VertexPositionNormalColorTexture(p11, n11, l.Color, uv11);
                    verts[n++] = new VertexPositionNormalColorTexture(p01, n01, l.Color, uv01);
                }
            return verts;
        }

        private static Vector3 Corner(TerrainHeightField f, int i, int j)
        {
            var p = f.SamplePosition(i, j);
            return new Vector3(p.X, f.Sample(i, j), p.Y);
        }

        /// <summary>Flat quads at the water level over every cell that dips under it (merged per row run).</summary>
        public static VertexPositionNormalColorTexture[] BuildWater(TerrainHeightField field, AtlasRect tile, Color color, float tileMeters = 2f)
        {
            var list = new List<VertexPositionNormalColorTexture>();
            if (float.IsNegativeInfinity(field.WaterLevel)) return list.ToArray();
            float y = field.WaterLevel;
            for (int j = 0; j < field.Rows; j++)
                for (int i = 0; i < field.Columns; i++)
                {
                    if (field.CellMinHeight(i, j) >= y) continue;
                    var a = field.SamplePosition(i, j);
                    var b = field.SamplePosition(i + 1, j + 1);
                    // Tile repeats every tileMeters; UVs wrap inside the tile through fractional coordinates.
                    float u0 = Frac(a.X / tileMeters), v0 = Frac(a.Y / tileMeters);
                    float du = field.CellSize / tileMeters;
                    var n = Vector3.Up;
                    Vector2 T(float u, float v) => tile.At(u, v);
                    var q00 = new VertexPositionNormalColorTexture(new Vector3(a.X, y, a.Y), n, color, T(u0, v0));
                    var q10 = new VertexPositionNormalColorTexture(new Vector3(b.X, y, a.Y), n, color, T(u0 + du, v0));
                    var q01 = new VertexPositionNormalColorTexture(new Vector3(a.X, y, b.Y), n, color, T(u0, v0 + du));
                    var q11 = new VertexPositionNormalColorTexture(new Vector3(b.X, y, b.Y), n, color, T(u0 + du, v0 + du));
                    list.Add(q00); list.Add(q10); list.Add(q11);
                    list.Add(q00); list.Add(q11); list.Add(q01);
                }
            return list.ToArray();
        }

        private static float Frac(float x) => x - MathF.Floor(x);
    }
}
