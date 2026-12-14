using System;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;

namespace ECS_Base.Mechanics.Dig.Presentation
{
    /// <summary>
    /// CARVED's living details over the baked terrain, computed from the cells on screen and the clock (no state):
    /// water drips falling from cavern stalactites, glints on exposed ore and deep crystal shards, spores drifting
    /// off glowing mushrooms, embers rising in MAGMA DEEP. One or two pixels each, never on solid cells.
    /// </summary>
    public sealed class DigPropAnimator
    {
        public void Draw(DigActorPainter painter, in DigShadeContext c, Rectangle visible, float time)
        {
            int x0 = Math.Max(1, visible.Left), x1 = Math.Min(c.Width - 1, visible.Right);
            int y0 = Math.Max(1, visible.Top), y1 = Math.Min(c.Height - 1, visible.Bottom);
            if (x1 <= x0 || y1 <= y0) return;

            for (int y = y0; y < y1; y++)
            {
                int row = y * c.Width;
                var biome = c.BiomeAt(y);
                for (int x = x0; x < x1; x++)
                {
                    byte cell = c.Cells[row + x];
                    if (cell == 0) continue;
                    var type = (DigCellType)cell;
                    bool airBelow = c.Cells[row + c.Width + x] == 0 && y + 1 < c.Height;
                    bool airAbove = c.Cells[row - c.Width + x] == 0;

                    // Ore that touches a tunnel glints now and then.
                    if (DigOres.IsValuable(type) && (airAbove || airBelow || c.IsAir(x - 1, y) || c.IsAir(x + 1, y)))
                    {
                        int h = DigArtMath.Hash(x, y, c.Seed + 503);
                        if (DigArtAssets.Glint != null)
                        {
                            Twinkle(painter, c, type, x, y, h, time);
                            continue;
                        }
                        float period = 2.2f + (h % 100) / 40f;
                        float phase = (time + (h % 997) * 0.013f) % period;
                        if (phase < 0.16f && (h % 3) == 0)
                        {
                            painter.Fill(x, y, 1, 1, Color.White);
                            if (phase < 0.08f)
                            {
                                if (c.IsAir(x - 1, y)) painter.Fill(x - 1, y, 1, 1, Color.White * 0.6f);
                                if (c.IsAir(x + 1, y)) painter.Fill(x + 1, y, 1, 1, Color.White * 0.6f);
                                if (airAbove) painter.Fill(x, y - 1, 1, 1, Color.White * 0.6f);
                            }
                        }
                        continue;
                    }

                    if (biome == DigBiomes.Caverns && airBelow)
                        Drip(painter, c, x, y, time);
                    else if (biome == DigBiomes.Caverns && airAbove)
                        Spores(painter, c, x, y, time);
                    else if (biome == DigBiomes.Deep && airAbove)
                        Embers(painter, c, x, y, time);
                }
            }
        }

        /// <summary>
        /// The hand-drawn twinkle (glint.png: dot, plus, star, plus, fading dot) on an exposed ore pixel, tinted with the
        /// ore's highlight. Only on the ore's own pixels (not its host rock), each with its own slow rhythm.
        /// </summary>
        private static void Twinkle(DigActorPainter painter, in DigShadeContext c, DigCellType type, int x, int y, int h, float time)
        {
            if ((h % 7) != 0) return;
            var ore = DigOres.Of(type);
            if (ore != null && DigArtAssets.Ores != null)
            {
                int flip = DigArtMath.Hash(x >> 4, y >> 4, c.Seed + 313) & 3;
                if (DigArtAssets.OreAt(ore.Atlas, x, y, flip).A == 0) return;
            }
            float period = 1.8f + (h % 113) / 30f;
            float phase = (time + (h % 997) * 0.017f) % period;
            const float FrameSeconds = 0.07f;
            int frame = (int)(phase / FrameSeconds);
            if (frame >= DigArtAssets.GlintFrames) return;
            Color tint = ore != null ? Color.Lerp(ore.Light, Color.White, 0.5f)
                : type == DigCellType.Crystal ? new Color(210, 255, 255) : new Color(255, 190, 230);
            int half = DigArtAssets.GlintSize / 2;
            for (int ly = 0; ly < DigArtAssets.GlintSize; ly++)
                for (int lx = 0; lx < DigArtAssets.GlintSize; lx++)
                {
                    var g = DigArtAssets.GlintAt(frame, lx, ly);
                    if (g.A == 0) continue;
                    float k = g.R / 255f;
                    painter.Fill(x + lx - half, y + ly - half, 1, 1, new Color((byte)(tint.R * k), (byte)(tint.G * k), (byte)(tint.B * k), g.A));
                }
        }

        private static void Drip(DigActorPainter painter, in DigShadeContext c, int x, int ceilingY, float time)
        {
            int tip = DigCarvedProps.StalactiteTip(c, x, ceilingY);
            if (tip < 0) return;
            int h = DigArtMath.Hash(x, ceilingY, c.Seed + 601);
            float period = 2.6f + (h % 100) / 35f;
            float t = (time + (h % 991) * 0.01f) % period;
            var water = new Color(150, 210, 240);
            float form = period * 0.55f;
            if (t < form)
            {
                if (t > form * 0.5f) painter.Fill(x, tip + 1, 1, 1, water * (0.4f + 0.6f * (t / form)));
                return;
            }
            float fall = t - form;
            int drop = tip + 1 + (int)(0.5f * 220f * fall * fall);
            // Find the floor (stop there and splash).
            int floor = tip + 1;
            while (floor < c.Height - 1 && floor - tip < 60 && c.IsAir(x, floor + 1)) floor++;
            if (drop < floor)
            {
                painter.Fill(x, drop, 1, fall > 0.12f ? 2 : 1, water);
            }
            else if (drop < floor + 6)
            {
                if (c.IsAir(x - 1, floor)) painter.Fill(x - 1, floor, 1, 1, water * 0.8f);
                if (c.IsAir(x + 1, floor)) painter.Fill(x + 1, floor, 1, 1, water * 0.8f);
            }
        }

        private static void Spores(DigActorPainter painter, in DigShadeContext c, int x, int floorY, float time)
        {
            if (!DigCarvedProps.IsPlainRock(c.Cell(x, floorY))) return;
            int h = DigArtMath.Hash(x, floorY, c.Seed + 307);
            if (h % 13 != 0 || !c.IsAir(x, floorY - 3)) return; // a mushroom stands here (see DigCarvedProps)
            for (int i = 0; i < 2; i++)
            {
                float period = 3.5f + i * 1.3f;
                float t = (time + i * 1.7f + (h % 97) * 0.05f) % period;
                int sy = floorY - 4 - (int)(t * 5f);
                int sx = x + (int)MathF.Round(MathF.Sin(t * 2.2f + i) * 2f);
                if (!c.IsAir(sx, sy)) continue;
                float a = 1f - t / period;
                painter.Fill(sx, sy, 1, 1, (((h >> 5) & 1) == 0 ? new Color(84, 226, 204) : new Color(230, 120, 206)) * a);
            }
        }

        private static void Embers(DigActorPainter painter, in DigShadeContext c, int x, int floorY, float time)
        {
            int h = DigArtMath.Hash(x, floorY, c.Seed + 709);
            if (h % 23 != 0) return;
            float period = 2.4f + (h % 50) / 20f;
            float t = (time + (h % 89) * 0.07f) % period;
            int ey = floorY - 1 - (int)(t * 9f);
            int ex = x + (int)MathF.Round(MathF.Sin(t * 3f + h) * 1.5f);
            if (!c.IsAir(ex, ey)) return;
            float a = 1f - t / period;
            painter.Fill(ex, ey, 1, 1, Color.Lerp(new Color(255, 220, 120), new Color(255, 80, 40), t / period) * a);
        }
    }
}
