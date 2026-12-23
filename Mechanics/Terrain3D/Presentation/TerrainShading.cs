using System;
using ECS_Base.Mechanics.Terrain3D.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Terrain3D.Presentation
{
    /// <summary>How strong the baked terrain occlusion is (data; all 0 = flat light everywhere).</summary>
    public sealed class TerrainShadingSettings
    {
        /// <summary>How far (meters) and in how many steps / directions the horizon is searched.</summary>
        public float HorizonRadius = 6f;
        public int HorizonSteps = 6, Directions = 8;
        /// <summary>Darkening at a fully enclosed sample (0..1): slope bottoms, ditches, under terraces.</summary>
        public float HorizonStrength = .55f;
        /// <summary>Box radius (samples) of the cavity test, and how many meters below the surroundings is fully dark.</summary>
        public int CavityRadius = 2;
        public float CavityDepth = .8f, CavityStrength = .35f;
        /// <summary>Brightening of ridges and hill tops (sample above its surroundings).</summary>
        public float RidgeLight = .12f;
        /// <summary>Clamp of the result.</summary>
        public float Min = .35f, Max = 1.15f;
    }

    /// <summary>
    /// Baked ambient occlusion for a <see cref="TerrainHeightField"/>: one light factor per height sample from a horizon
    /// search (how much of the sky the hills around hide) and a cavity test (sample lower than its neighbors). Vertex
    /// colors multiply by it, so crevices, slope bottoms and banks read dark and tops light (the retro "baked" look).
    /// CPU only and deterministic.
    /// </summary>
    public static class TerrainShading
    {
        /// <summary>Light factor per sample, indexed j * (Columns + 1) + i (1 = unchanged).</summary>
        public static float[] Occlusion(TerrainHeightField field, TerrainShadingSettings s)
        {
            int cols = field.Columns + 1, rows = field.Rows + 1;
            var result = new float[cols * rows];
            s ??= new TerrainShadingSettings();
            int dirs = Math.Max(1, s.Directions), steps = Math.Max(1, s.HorizonSteps);
            var dx = new float[dirs]; var dz = new float[dirs];
            for (int d = 0; d < dirs; d++) { float a = MathHelper.TwoPi * d / dirs; dx[d] = MathF.Cos(a); dz[d] = MathF.Sin(a); }
            for (int j = 0; j < rows; j++)
                for (int i = 0; i < cols; i++)
                {
                    float h = field.Sample(i, j);
                    var p = field.SamplePosition(i, j);
                    float light = 1f;
                    if (s.HorizonStrength > 0f)
                    {
                        float sum = 0f;
                        for (int d = 0; d < dirs; d++)
                        {
                            float best = 0f;
                            for (int k = 1; k <= steps; k++)
                            {
                                float dist = s.HorizonRadius * k / steps;
                                float slope = (field.TerrainHeightAt(p.X + dx[d] * dist, p.Y + dz[d] * dist) - h) / dist;
                                if (slope > best) best = slope;
                            }
                            sum += MathF.Atan(best) / MathHelper.PiOver2;
                        }
                        light *= 1f - s.HorizonStrength * (sum / dirs);
                    }
                    if (s.CavityRadius > 0 && (s.CavityStrength > 0f || s.RidgeLight > 0f))
                    {
                        float total = 0f; int n = 0;
                        for (int b = -s.CavityRadius; b <= s.CavityRadius; b++)
                            for (int a = -s.CavityRadius; a <= s.CavityRadius; a++)
                            {
                                if (a == 0 && b == 0) continue;
                                total += field.Sample(i + a, j + b); n++;
                            }
                        float diff = total / Math.Max(1, n) - h; // > 0: lower than around
                        float depth = MathF.Max(.01f, s.CavityDepth);
                        if (diff > 0f) light *= 1f - s.CavityStrength * MathF.Min(1f, diff / depth);
                        else light *= 1f + s.RidgeLight * MathF.Min(1f, -diff / depth);
                    }
                    result[j * cols + i] = Math.Clamp(light, s.Min, s.Max);
                }
            return result;
        }

        /// <summary>Bilinear lookup of a baked factor at a world position (1 outside the field).</summary>
        public static float At(TerrainHeightField field, float[] occlusion, float x, float z)
        {
            if (occlusion == null || !field.Contains(x, z)) return 1f;
            int cols = field.Columns + 1;
            float fx = Math.Clamp((x - field.Origin.X) / field.CellSize, 0f, field.Columns - 1e-4f);
            float fz = Math.Clamp((z - field.Origin.Y) / field.CellSize, 0f, field.Rows - 1e-4f);
            int i = (int)fx, j = (int)fz;
            float u = fx - i, v = fz - j;
            float a = occlusion[j * cols + i], b = occlusion[j * cols + i + 1], c = occlusion[(j + 1) * cols + i], d = occlusion[(j + 1) * cols + i + 1];
            return MathHelper.Lerp(MathHelper.Lerp(a, b, u), MathHelper.Lerp(c, d, u), v);
        }
    }
}
