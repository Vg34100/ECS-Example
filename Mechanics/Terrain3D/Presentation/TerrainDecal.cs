using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Rendering3D.Utilities;
using ECS_Base.Mechanics.Terrain3D.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Terrain3D.Presentation
{
    /// <summary>
    /// Ground-hugging decals: a soft disc whose vertices each sit on the terrain (decks included) plus a small lift, so a
    /// blob shadow lies on a slope instead of sinking into it like a flat disc. Colors carry the alpha (solid center,
    /// clear rim); draw the list translucent and unlit.
    /// </summary>
    public static class TerrainDecal
    {
        /// <summary>Appends a disc of triangles to <paramref name="into"/>; without terrain it lies flat at <paramref name="center"/>.Y.</summary>
        public static void Disc(List<VertexPositionNormalColorTexture> into, TerrainHeightField field, Vector3 center, float radius, Color color, float alpha,
            float lift = .04f, int segments = 12)
        {
            if (into == null || radius <= 0f || alpha <= 0f) return;
            segments = Math.Max(4, segments);
            float baseY = center.Y;
            Vector3 P(float x, float z) => new Vector3(x, (field != null && field.Contains(x, z) ? field.HeightAt(x, z) : baseY) + lift, z);
            Color C(float a) { float k = Math.Clamp(alpha * a, 0f, 1f); return new Color(color.R / 255f * k, color.G / 255f * k, color.B / 255f * k, k); }
            var mid = .55f;
            var c0 = new VertexPositionNormalColorTexture(P(center.X, center.Z), Vector3.Up, C(1f), Vector2.Zero);
            for (int s = 0; s < segments; s++)
            {
                float a0 = MathHelper.TwoPi * s / segments, a1 = MathHelper.TwoPi * (s + 1) / segments;
                float x0 = MathF.Cos(a0), z0 = MathF.Sin(a0), x1 = MathF.Cos(a1), z1 = MathF.Sin(a1);
                var m0 = new VertexPositionNormalColorTexture(P(center.X + x0 * radius * mid, center.Z + z0 * radius * mid), Vector3.Up, C(.85f), Vector2.Zero);
                var m1 = new VertexPositionNormalColorTexture(P(center.X + x1 * radius * mid, center.Z + z1 * radius * mid), Vector3.Up, C(.85f), Vector2.Zero);
                var o0 = new VertexPositionNormalColorTexture(P(center.X + x0 * radius, center.Z + z0 * radius), Vector3.Up, C(0f), Vector2.Zero);
                var o1 = new VertexPositionNormalColorTexture(P(center.X + x1 * radius, center.Z + z1 * radius), Vector3.Up, C(0f), Vector2.Zero);
                into.Add(c0); into.Add(m1); into.Add(m0);
                into.Add(m0); into.Add(m1); into.Add(o1);
                into.Add(m0); into.Add(o1); into.Add(o0);
            }
        }
    }
}
