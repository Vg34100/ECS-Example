using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.Rendering3D.Utilities
{
    /// <summary>A rectangle of a texture atlas in UV space (0..1).</summary>
    public readonly struct AtlasRect
    {
        public readonly float U0, V0, U1, V1;
        public AtlasRect(float u0, float v0, float u1, float v1) { U0 = u0; V0 = v0; U1 = u1; V1 = v1; }

        /// <summary>Tile <paramref name="index"/> of a square grid atlas, inset by <paramref name="insetPx"/> so filtering doesn't bleed.</summary>
        public static AtlasRect Grid(int index, int tilePx, int atlasPx, float insetPx = 1f)
        {
            int per = atlasPx / tilePx;
            float x = index % per * tilePx, y = index / per * tilePx;
            return new AtlasRect((x + insetPx) / atlasPx, (y + insetPx) / atlasPx, (x + tilePx - insetPx) / atlasPx, (y + tilePx - insetPx) / atlasPx);
        }

        public Vector2 At(float u, float v) => new Vector2(U0 + (U1 - U0) * MathHelper.Clamp(u, 0f, 1f), V0 + (V1 - V0) * MathHelper.Clamp(v, 0f, 1f));
        public static readonly AtlasRect Full = new AtlasRect(0f, 0f, 1f, 1f);
    }

    /// <summary>
    /// Builds faceted low-poly props (ellipsoid rocks, prisms, boxes, leaves and blades, discs) into one triangle list
    /// textured from an atlas: the N64-style scenery look. Call <see cref="ToBuffer"/> once and draw it every frame.
    /// </summary>
    public sealed class LowPolyBuilder
    {
        public readonly List<VertexPositionNormalColorTexture> Vertices = new List<VertexPositionNormalColorTexture>();
        public int Triangles => Vertices.Count / 3;

        public VertexBuffer ToBuffer(GraphicsDevice device)
        {
            if (Vertices.Count == 0) return null;
            var vb = new VertexBuffer(device, VertexPositionNormalColorTexture.Declaration, Vertices.Count, BufferUsage.WriteOnly);
            vb.SetData(Vertices.ToArray());
            return vb;
        }

        /// <summary>The vertices as an array (for model parts built in code).</summary>
        public VertexPositionNormalColorTexture[] ToArray() => Vertices.ToArray();

        /// <summary>Moves / turns every vertex added since <paramref name="from"/> (normals turn with it).</summary>
        public void Transform(Matrix m, int from = 0)
        {
            for (int i = Math.Max(0, from); i < Vertices.Count; i++)
            {
                var v = Vertices[i];
                v.Position = Vector3.Transform(v.Position, m);
                var n = Vector3.TransformNormal(v.Normal, m);
                v.Normal = n.LengthSquared() > 1e-12f ? Vector3.Normalize(n) : Vector3.Up;
                Vertices[i] = v;
            }
        }

        /// <summary>
        /// Rewrites vertex colors (baked shading): <paramref name="shade"/> gets each vertex's position, normal and color
        /// and returns the new color. Applies to vertices added since <paramref name="from"/>.
        /// </summary>
        public void Shade(Func<Vector3, Vector3, Color, Color> shade, int from = 0)
        {
            if (shade == null) return;
            for (int i = Math.Max(0, from); i < Vertices.Count; i++)
            {
                var v = Vertices[i];
                v.Color = shade(v.Position, v.Normal, v.Color);
                Vertices[i] = v;
            }
        }

        /// <summary>One flat-shaded triangle.</summary>
        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc, Color color)
        {
            var n = Vector3.Cross(b - a, c - a);
            n = n.LengthSquared() > 1e-12f ? Vector3.Normalize(n) : Vector3.Up;
            Vertices.Add(new VertexPositionNormalColorTexture(a, n, color, ua));
            Vertices.Add(new VertexPositionNormalColorTexture(b, n, color, ub));
            Vertices.Add(new VertexPositionNormalColorTexture(c, n, color, uc));
        }

        /// <summary>A quad a-b-c-d (the whole tile mapped over it).</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, AtlasRect tile, Color color)
        {
            Triangle(a, b, c, tile.At(0, 1), tile.At(1, 1), tile.At(1, 0), color);
            Triangle(a, c, d, tile.At(0, 1), tile.At(1, 0), tile.At(0, 0), color);
        }

        /// <summary>A faceted ellipsoid (rocks, berries, crowns, clouds). <paramref name="jitter"/> roughens it.</summary>
        public void Ellipsoid(Vector3 center, Vector3 radii, int segments, int rings, AtlasRect tile, Color color, Random rng = null,
            float jitter = 0f, float yaw = 0f, float flatBottom = -1f)
        {
            segments = Math.Max(3, segments);
            rings = Math.Max(2, rings);
            var pts = new Vector3[rings + 1, segments];
            for (int i = 0; i <= rings; i++)
                for (int s = 0; s < segments; s++)
                {
                    float phi = MathF.PI * i / rings, th = MathHelper.TwoPi * s / segments;
                    float j = i == 0 || i == rings ? 1f : 1f + (rng == null ? 0f : ((float)rng.NextDouble() - .5f) * 2f * jitter);
                    var p = new Vector3(MathF.Sin(phi) * MathF.Cos(th) * j, MathF.Cos(phi) * j, MathF.Sin(phi) * MathF.Sin(th) * j);
                    if (flatBottom > -1f && p.Y < flatBottom) p.Y = flatBottom;
                    p = Vector3.Transform(p * radii, Matrix.CreateRotationY(yaw)) + center;
                    pts[i, s] = p;
                }
            for (int i = 0; i < rings; i++)
                for (int s = 0; s < segments; s++)
                {
                    int s1 = (s + 1) % segments;
                    float u0 = s / (float)segments, u1 = (s + 1f) / segments, v0 = i / (float)rings, v1 = (i + 1f) / rings;
                    if (i > 0) Triangle(pts[i, s], pts[i, s1], pts[i + 1, s1], tile.At(u0, v0), tile.At(u1, v0), tile.At(u1, v1), color);
                    if (i < rings - 1) Triangle(pts[i, s], pts[i + 1, s1], pts[i + 1, s], tile.At(u0, v0), tile.At(u1, v1), tile.At(u0, v1), color);
                }
        }

        /// <summary>A tapered prism from <paramref name="a"/> (radius <paramref name="ra"/>) to <paramref name="b"/> (<paramref name="rb"/>): stems, trunks, pots, posts.</summary>
        public void Prism(Vector3 a, Vector3 b, float ra, float rb, int sides, AtlasRect tile, Color color, bool caps = true, AtlasRect? capTile = null)
        {
            sides = Math.Max(3, sides);
            Vector3 axis = b - a;
            if (axis.LengthSquared() < 1e-8f) return;
            Vector3 dir = Vector3.Normalize(axis);
            Vector3 side = MathF.Abs(dir.Y) > .9f ? Vector3.Cross(dir, Vector3.UnitX) : Vector3.Cross(dir, Vector3.UnitY);
            side.Normalize();
            Vector3 up = Vector3.Cross(side, dir);
            var ringA = new Vector3[sides];
            var ringB = new Vector3[sides];
            for (int s = 0; s < sides; s++)
            {
                float t = MathHelper.TwoPi * s / sides;
                Vector3 o = side * MathF.Cos(t) + up * MathF.Sin(t);
                ringA[s] = a + o * ra;
                ringB[s] = b + o * rb;
            }
            for (int s = 0; s < sides; s++)
            {
                int s1 = (s + 1) % sides;
                float u0 = s / (float)sides, u1 = (s + 1f) / sides;
                Triangle(ringA[s], ringA[s1], ringB[s1], tile.At(u0, 1), tile.At(u1, 1), tile.At(u1, 0), color);
                Triangle(ringA[s], ringB[s1], ringB[s], tile.At(u0, 1), tile.At(u1, 0), tile.At(u0, 0), color);
            }
            if (!caps) return;
            var ct = capTile ?? tile;
            for (int s = 0; s < sides; s++)
            {
                int s1 = (s + 1) % sides;
                float t0 = MathHelper.TwoPi * s / sides, t1 = MathHelper.TwoPi * s1 / sides;
                Vector2 c = ct.At(.5f, .5f), e0 = ct.At(.5f + .5f * MathF.Cos(t0), .5f + .5f * MathF.Sin(t0)), e1 = ct.At(.5f + .5f * MathF.Cos(t1), .5f + .5f * MathF.Sin(t1));
                if (rb > 0f) Triangle(b, ringB[s1], ringB[s], c, e1, e0, color);
                if (ra > 0f) Triangle(a, ringA[s], ringA[s1], c, e0, e1, color);
            }
        }

        /// <summary>An axis box (with yaw): <paramref name="top"/> tile on top, <paramref name="sideTile"/> on the sides and bottom.</summary>
        public void Box(Vector3 center, Vector3 size, float yaw, AtlasRect sideTile, AtlasRect top, Color color, float uvScale = 0f)
        {
            var h = size * .5f;
            var rot = Matrix.CreateRotationY(yaw);
            Vector3 P(float x, float y, float z) => Vector3.Transform(new Vector3(x * h.X, y * h.Y, z * h.Z), rot) + center;
            var c = new[] { P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1), P(-1, 1, -1), P(1, 1, -1), P(1, 1, 1), P(-1, 1, 1) };
            Quad(c[4], c[7], c[6], c[5], top, color);       // top
            Quad(c[3], c[2], c[6], c[7], sideTile, color);  // +Z
            Quad(c[1], c[0], c[4], c[5], sideTile, color);  // -Z
            Quad(c[2], c[1], c[5], c[6], sideTile, color);  // +X
            Quad(c[0], c[3], c[7], c[4], sideTile, color);  // -X
            Quad(c[0], c[1], c[2], c[3], sideTile, color);  // bottom
        }

        /// <summary>
        /// A curved leaf / grass blade from <paramref name="root"/>: rises at <paramref name="pitch"/> (radians above the
        /// ground) toward <paramref name="yaw"/>, bends down by <paramref name="droop"/> over its length, tapers to a tip.
        /// </summary>
        public void Leaf(Vector3 root, float yaw, float length, float width, AtlasRect tile, Color color, float pitch, float droop, int segments = 3, float fold = .25f)
        {
            segments = Math.Max(1, segments);
            Vector3 fwdFlat = new Vector3(MathF.Sin(yaw), 0f, MathF.Cos(yaw));
            Vector3 side = new Vector3(fwdFlat.Z, 0f, -fwdFlat.X);
            Vector3 prevC = root;
            float prevW = width * .5f;
            Vector3 p = root;
            for (int k = 1; k <= segments; k++)
            {
                float t = k / (float)segments;
                float ang = pitch - droop * t;
                Vector3 step = (fwdFlat * MathF.Cos(ang) + Vector3.Up * MathF.Sin(ang)) * (length / segments);
                p += step;
                float w = width * .5f * MathF.Sin(MathF.PI * MathF.Min(1f, t * .85f + .15f)) * (1f - t * .6f);
                if (k == segments) w = 0f;
                Vector3 lift = Vector3.Up * (w * fold);
                float v0 = 1f - (k - 1f) / segments, v1 = 1f - t;
                Vector3 a0 = prevC - side * prevW, a1 = prevC + side * prevW, b0 = p - side * w + lift, b1 = p + side * w + lift;
                Triangle(prevC + Vector3.Up * (prevW * fold), a0, b0, tile.At(.5f, v0), tile.At(0f, v0), tile.At(0f, v1), color);
                Triangle(prevC + Vector3.Up * (prevW * fold), b0, p + lift, tile.At(.5f, v0), tile.At(0f, v1), tile.At(.5f, v1), color);
                Triangle(prevC + Vector3.Up * (prevW * fold), b1, a1, tile.At(.5f, v0), tile.At(1f, v1), tile.At(1f, v0), color);
                Triangle(prevC + Vector3.Up * (prevW * fold), p + lift, b1, tile.At(.5f, v0), tile.At(.5f, v1), tile.At(1f, v1), color);
                prevC = p;
                prevW = w;
            }
        }

        /// <summary>A flat disc facing up (puddles, pads, plates).</summary>
        public void Disc(Vector3 center, float radius, int sides, AtlasRect tile, Color color)
        {
            for (int s = 0; s < sides; s++)
            {
                float t0 = MathHelper.TwoPi * s / sides, t1 = MathHelper.TwoPi * (s + 1) / sides;
                var e0 = center + new Vector3(MathF.Cos(t0), 0f, MathF.Sin(t0)) * radius;
                var e1 = center + new Vector3(MathF.Cos(t1), 0f, MathF.Sin(t1)) * radius;
                Triangle(center, e1, e0, tile.At(.5f, .5f), tile.At(.5f + .5f * MathF.Cos(t1), .5f + .5f * MathF.Sin(t1)), tile.At(.5f + .5f * MathF.Cos(t0), .5f + .5f * MathF.Sin(t0)), color);
            }
        }
    }
}
