using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Terrain3D.Data
{
    /// <summary>
    /// Authors a <see cref="TerrainHeightField"/> from data: each call is one landscape feature applied in order
    /// (hills and basins add, plateaus/ramps/channels shape toward a level, paints set surfaces). Meters throughout.
    /// Games keep their feature list as data and replay it to build the same terrain every time.
    /// </summary>
    public sealed class TerrainBuilder
    {
        public readonly TerrainHeightField Field;

        public TerrainBuilder(Vector2 min, Vector2 max, float cellSize, float baseHeight = 0f)
        {
            int cols = Math.Max(1, (int)MathF.Ceiling((max.X - min.X) / cellSize));
            int rows = Math.Max(1, (int)MathF.Ceiling((max.Y - min.Y) / cellSize));
            Field = new TerrainHeightField(min, cellSize, cols, rows);
            if (baseHeight != 0f) Array.Fill(Field.Heights, baseHeight);
        }

        private void EachSample(Action<int, int, Vector2> action)
        {
            for (int j = 0; j <= Field.Rows; j++)
                for (int i = 0; i <= Field.Columns; i++)
                    action(i, j, Field.SamplePosition(i, j));
        }

        private float H(int i, int j) => Field.Heights[j * (Field.Columns + 1) + i];
        private void Set(int i, int j, float h) => Field.Heights[j * (Field.Columns + 1) + i] = h;

        /// <summary>Smooth bump (cosine falloff): <paramref name="height"/> at the center, 0 at <paramref name="radius"/>.
        /// Negative heights dig a bowl. <paramref name="flatTop"/> (0..1) keeps the inner part of the radius level.</summary>
        public TerrainBuilder Hill(Vector2 center, float radius, float height, float flatTop = 0f)
        {
            EachSample((i, j, p) =>
            {
                float d = Vector2.Distance(p, center) / radius;
                if (d >= 1f) return;
                float t = flatTop > 0f ? MathHelper.Clamp((d - flatTop) / (1f - flatTop), 0f, 1f) : d;
                Set(i, j, H(i, j) + height * (.5f + .5f * MathF.Cos(t * MathF.PI)));
            });
            return this;
        }

        /// <summary>Elliptical smooth bump/bowl (radii per axis, rotated by <paramref name="angle"/> radians).</summary>
        public TerrainBuilder Mound(Vector2 center, Vector2 radii, float height, float angle = 0f, float flatTop = 0f)
        {
            float c = MathF.Cos(angle), s = MathF.Sin(angle);
            EachSample((i, j, p) =>
            {
                Vector2 q = p - center;
                Vector2 l = new Vector2(q.X * c + q.Y * s, -q.X * s + q.Y * c);
                float d = MathF.Sqrt((l.X / radii.X) * (l.X / radii.X) + (l.Y / radii.Y) * (l.Y / radii.Y));
                if (d >= 1f) return;
                float t = flatTop > 0f ? MathHelper.Clamp((d - flatTop) / (1f - flatTop), 0f, 1f) : d;
                Set(i, j, H(i, j) + height * (.5f + .5f * MathF.Cos(t * MathF.PI)));
            });
            return this;
        }

        /// <summary>A basin dug down to <paramref name="bottom"/> (absolute height) inside an ellipse, with banks
        /// <paramref name="bank"/> meters wide (small = steep). Never raises the ground.</summary>
        public TerrainBuilder Basin(Vector2 center, Vector2 radii, float bottom, float bank)
        {
            EachSample((i, j, p) =>
            {
                Vector2 q = p - center;
                float d = MathF.Sqrt((q.X / radii.X) * (q.X / radii.X) + (q.Y / radii.Y) * (q.Y / radii.Y));
                float edgeDist = (d - 1f) * MathF.Min(radii.X, radii.Y); // meters outside the rim (negative inside)
                float t = MathHelper.Clamp((edgeDist + bank) / bank, 0f, 1f);
                t = t * t * (3f - 2f * t);
                float target = MathHelper.Lerp(bottom, H(i, j), t);
                if (target < H(i, j)) Set(i, j, target);
            });
            return this;
        }

        /// <summary>Raises (never lowers) a rectangle to <paramref name="height"/> (absolute) with an <paramref name="edge"/>
        /// meters wide shoulder outside it: small edges make cliffs (terraces, a raised slab), wide ones banks.</summary>
        public TerrainBuilder Plateau(Vector2 min, Vector2 max, float height, float edge)
        {
            EachSample((i, j, p) =>
            {
                float dx = MathF.Max(0f, MathF.Max(min.X - p.X, p.X - max.X));
                float dz = MathF.Max(0f, MathF.Max(min.Y - p.Y, p.Y - max.Y));
                float d = MathF.Sqrt(dx * dx + dz * dz);
                if (d >= edge) return;
                float t = edge <= 0f ? 1f : 1f - d / edge;
                t = t * t * (3f - 2f * t);
                float target = MathHelper.Lerp(H(i, j), height, t);
                if (target > H(i, j)) Set(i, j, target);
            });
            return this;
        }

        /// <summary>Sets a rectangle exactly to <paramref name="height"/> (no shoulder): floors, slabs.</summary>
        public TerrainBuilder Level(Vector2 min, Vector2 max, float height)
        {
            EachSample((i, j, p) =>
            {
                if (p.X >= min.X && p.X <= max.X && p.Y >= min.Y && p.Y <= max.Y) Set(i, j, height);
            });
            return this;
        }

        /// <summary>
        /// A straight ramp from <paramref name="from"/> (at <paramref name="fromHeight"/>) to <paramref name="to"/>
        /// (at <paramref name="toHeight"/>), <paramref name="width"/> wide: samples on it are set to the ramp's height
        /// (raising or cutting). Its sides stay as steep as the ground around makes them.
        /// </summary>
        public TerrainBuilder Ramp(Vector2 from, Vector2 to, float width, float fromHeight, float toHeight)
        {
            Vector2 axis = to - from;
            float len = axis.Length();
            if (len < 1e-4f) return this;
            axis /= len;
            EachSample((i, j, p) =>
            {
                Vector2 q = p - from;
                float along = Vector2.Dot(q, axis);
                float across = MathF.Abs(q.X * axis.Y - q.Y * axis.X);
                if (along < 0f || along > len || across > width * .5f) return;
                float t = along / len;
                Set(i, j, MathHelper.Lerp(fromHeight, toHeight, t * t * (3f - 2f * t) * .35f + t * .65f));
            });
            return this;
        }

        /// <summary>
        /// A channel (ditch, stream bed) along a polyline: carved down to <paramref name="bottom"/> (absolute) over
        /// <paramref name="width"/>, with banks <paramref name="bank"/> meters wide either side. Never raises the ground.
        /// </summary>
        public TerrainBuilder Channel(IReadOnlyList<Vector2> points, float width, float bottom, float bank)
        {
            EachSample((i, j, p) =>
            {
                float d = DistanceToPolyline(p, points);
                float out_ = d - width * .5f;
                float t = MathHelper.Clamp(out_ / MathF.Max(.01f, bank), 0f, 1f);
                t = t * t * (3f - 2f * t);
                float target = MathHelper.Lerp(bottom, H(i, j), t);
                if (target < H(i, j)) Set(i, j, target);
            });
            return this;
        }

        /// <summary>Gentle value noise (rolling ground), deterministic by <paramref name="seed"/>.</summary>
        public TerrainBuilder Noise(float amplitude, float wavelength, int seed)
        {
            EachSample((i, j, p) => Set(i, j, H(i, j) + amplitude * ValueNoise(p.X / wavelength, p.Y / wavelength, seed)));
            return this;
        }

        /// <summary>Blends toward <paramref name="height"/> inside a circle (flat pads for camps, nests, doors).</summary>
        public TerrainBuilder Flatten(Vector2 center, float radius, float height, float falloff)
        {
            EachSample((i, j, p) =>
            {
                float d = Vector2.Distance(p, center);
                if (d >= radius + falloff) return;
                float t = d <= radius ? 1f : 1f - (d - radius) / MathF.Max(.01f, falloff);
                t = t * t * (3f - 2f * t);
                Set(i, j, MathHelper.Lerp(H(i, j), height, t));
            });
            return this;
        }

        public TerrainBuilder Water(float level)
        {
            Field.WaterLevel = level;
            return this;
        }

        public TerrainBuilder Deck(string id, Vector2 min, Vector2 max, float height, bool enabled)
        {
            Field.Decks.Add(new TerrainDeck { Id = id, Min = min, Max = max, Height = height, Enabled = enabled });
            return this;
        }

        // ------------------------------------------------------------------ surfaces

        private void EachCell(Action<int, int, Vector2> action)
        {
            for (int j = 0; j < Field.Rows; j++)
                for (int i = 0; i < Field.Columns; i++)
                    action(i, j, Field.Origin + new Vector2((i + .5f) * Field.CellSize, (j + .5f) * Field.CellSize));
        }

        public TerrainBuilder PaintAll(byte surface)
        {
            Array.Fill(Field.Surface, surface);
            return this;
        }

        /// <summary>Paints cells by a rule (cell center, current surface) -> new surface.</summary>
        public TerrainBuilder Paint(Func<Vector2, byte, byte> rule)
        {
            EachCell((i, j, c) => Field.Surface[j * Field.Columns + i] = rule(c, Field.Surface[j * Field.Columns + i]));
            return this;
        }

        public TerrainBuilder PaintRect(Vector2 min, Vector2 max, byte surface) =>
            Paint((c, s) => c.X >= min.X && c.X <= max.X && c.Y >= min.Y && c.Y <= max.Y ? surface : s);

        public TerrainBuilder PaintCircle(Vector2 center, float radius, byte surface) =>
            Paint((c, s) => Vector2.Distance(c, center) <= radius ? surface : s);

        /// <summary>Paints a path along a polyline, with an optional edge surface either side (worn grass).</summary>
        public TerrainBuilder PaintPath(IReadOnlyList<Vector2> points, float width, byte surface, float edgeWidth = 0f, byte edgeSurface = 0)
        {
            return Paint((c, s) =>
            {
                float d = DistanceToPolyline(c, points);
                if (d <= width * .5f) return surface;
                if (edgeWidth > 0f && d <= width * .5f + edgeWidth && s != surface) return edgeSurface;
                return s;
            });
        }

        /// <summary>Paints every cell steeper than <paramref name="slopeRadians"/> (cliff faces).</summary>
        public TerrainBuilder PaintSteep(float slopeRadians, byte surface)
        {
            EachCell((i, j, c) => { if (Field.CellSlope(i, j) > slopeRadians) Field.Surface[j * Field.Columns + i] = surface; });
            return this;
        }

        /// <summary>Paints cells whose lowest corner is under the water level by at least <paramref name="depth"/>.</summary>
        public TerrainBuilder PaintUnderWater(float depth, byte surface)
        {
            if (float.IsNegativeInfinity(Field.WaterLevel)) return this;
            EachCell((i, j, c) => { if (Field.WaterLevel - Field.CellMinHeight(i, j) >= depth) Field.Surface[j * Field.Columns + i] = surface; });
            return this;
        }

        // ------------------------------------------------------------------ helpers

        public static float DistanceToPolyline(Vector2 p, IReadOnlyList<Vector2> points)
        {
            if (points.Count == 1) return Vector2.Distance(p, points[0]);
            float best = float.MaxValue;
            for (int k = 0; k + 1 < points.Count; k++)
            {
                Vector2 a = points[k], b = points[k + 1], ab = b - a;
                float t = ab.LengthSquared() < 1e-8f ? 0f : MathHelper.Clamp(Vector2.Dot(p - a, ab) / ab.LengthSquared(), 0f, 1f);
                best = MathF.Min(best, Vector2.Distance(p, a + ab * t));
            }
            return best;
        }

        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 982451653);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0xFFFFFF * 2f - 1f;
            }
        }

        public static float ValueNoise(float x, float z, int seed)
        {
            int x0 = (int)MathF.Floor(x), z0 = (int)MathF.Floor(z);
            float u = x - x0, v = z - z0;
            u = u * u * (3f - 2f * u);
            v = v * v * (3f - 2f * v);
            float a = Hash(x0, z0, seed), b = Hash(x0 + 1, z0, seed), c = Hash(x0, z0 + 1, seed), d = Hash(x0 + 1, z0 + 1, seed);
            return MathHelper.Lerp(MathHelper.Lerp(a, b, u), MathHelper.Lerp(c, d, u), v);
        }
    }
}
