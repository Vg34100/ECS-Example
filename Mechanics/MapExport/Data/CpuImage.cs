using System;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.MapExport.Data
{
    /// <summary>
    /// A plain RGBA image in memory for tools (map exports, debug pictures): no GPU, works in tests and headless runs.
    /// Pixels outside the image are ignored. Alpha blends "over".
    /// </summary>
    public sealed class CpuImage
    {
        public int Width { get; }
        public int Height { get; }
        public Color[] Pixels { get; }

        public CpuImage(int width, int height, Color fill)
        {
            Width = width;
            Height = height;
            Pixels = new Color[width * height];
            Array.Fill(Pixels, fill);
        }

        public Color Get(int x, int y) => x < 0 || y < 0 || x >= Width || y >= Height ? Color.Transparent : Pixels[y * Width + x];

        public void Set(int x, int y, Color c)
        {
            if (x < 0 || y < 0 || x >= Width || y >= Height) return;
            Pixels[y * Width + x] = c;
        }

        /// <summary>Blends <paramref name="c"/> over the pixel by its alpha.</summary>
        public void Blend(int x, int y, Color c)
        {
            if (x < 0 || y < 0 || x >= Width || y >= Height || c.A == 0) return;
            if (c.A == 255) { Pixels[y * Width + x] = c; return; }
            var d = Pixels[y * Width + x];
            float a = c.A / 255f;
            Pixels[y * Width + x] = new Color(
                (byte)(c.R * a + d.R * (1 - a)), (byte)(c.G * a + d.G * (1 - a)), (byte)(c.B * a + d.B * (1 - a)),
                (byte)Math.Min(255, c.A + d.A * (1 - a)));
        }

        public void FillRect(int x, int y, int w, int h, Color c)
        {
            int x0 = Math.Max(0, x), y0 = Math.Max(0, y), x1 = Math.Min(Width, x + w), y1 = Math.Min(Height, y + h);
            for (int yy = y0; yy < y1; yy++)
                for (int xx = x0; xx < x1; xx++) Blend(xx, yy, c);
        }

        public void Frame(int x, int y, int w, int h, int thickness, Color c)
        {
            FillRect(x, y, w, thickness, c);
            FillRect(x, y + h - thickness, w, thickness, c);
            FillRect(x, y + thickness, thickness, h - 2 * thickness, c);
            FillRect(x + w - thickness, y + thickness, thickness, h - 2 * thickness, c);
        }

        public void FillCircle(float cx, float cy, float r, Color c)
        {
            for (int y = (int)MathF.Floor(cy - r); y <= (int)MathF.Ceiling(cy + r); y++)
                for (int x = (int)MathF.Floor(cx - r); x <= (int)MathF.Ceiling(cx + r); x++)
                {
                    float dx = x + .5f - cx, dy = y + .5f - cy;
                    if (dx * dx + dy * dy <= r * r) Blend(x, y, c);
                }
        }

        /// <summary>A filled triangle pointing up (apex at the top), base centered on (cx, baseY).</summary>
        public void FillTriangleUp(float cx, float baseY, float width, float height, Color c)
        {
            for (int y = (int)(baseY - height); y < (int)baseY; y++)
            {
                float k = (y + .5f - (baseY - height)) / height;
                float half = width * .5f * k;
                for (int x = (int)MathF.Floor(cx - half); x <= (int)MathF.Ceiling(cx + half) - 1; x++) Blend(x, y, c);
            }
        }

        public void Line(float x0, float y0, float x1, float y1, Color c)
        {
            int steps = (int)Math.Max(1, MathF.Max(MathF.Abs(x1 - x0), MathF.Abs(y1 - y0)));
            for (int i = 0; i <= steps; i++)
            {
                float k = i / (float)steps;
                Blend((int)(x0 + (x1 - x0) * k), (int)(y0 + (y1 - y0) * k), c);
            }
        }

        /// <summary>Text in the built-in 5x7 font (upper case, digits, basic punctuation), scaled by whole pixels.</summary>
        public void Text(string text, int x, int y, int scale, Color c, Color? shadow = null)
        {
            if (shadow.HasValue) PixelFont5x7.Draw(this, text, x + scale, y + scale, scale, shadow.Value);
            PixelFont5x7.Draw(this, text, x, y, scale, c);
        }

        /// <summary>Text centered on <paramref name="cx"/>, with a soft dark plate behind it so it reads on any terrain.</summary>
        public void Label(string text, int cx, int y, int scale, Color c, Color plate)
        {
            int w = PixelFont5x7.Width(text, scale);
            int x = cx - w / 2;
            FillRect(x - 2 * scale, y - 2 * scale, w + 4 * scale, 7 * scale + 4 * scale, plate);
            Text(text, x, y, scale, c);
        }

        private readonly System.Collections.Generic.List<Rectangle> _labels = new System.Collections.Generic.List<Rectangle>();

        /// <summary>
        /// Like <see cref="Label"/>, but while it would overlap a label placed earlier with this method it tries other
        /// spots (up, down, then further up/down, then left/right), so neighbors' names don't print over each other.
        /// </summary>
        public void LabelAvoiding(string text, int cx, int y, int scale, Color c, Color plate)
        {
            int w = PixelFont5x7.Width(text, scale) + 4 * scale, h = 11 * scale;
            var start = new Rectangle(cx - w / 2, y - 2 * scale, w, h);
            var r = start;
            int step = h + scale;
            var offsets = new[]
            {
                new Point(0, -step), new Point(0, step), new Point(0, -2 * step), new Point(0, 2 * step),
                new Point(-w / 2 - 2 * scale, 0), new Point(w / 2 + 2 * scale, 0), new Point(0, -3 * step), new Point(0, 3 * step),
                new Point(-w / 2 - 2 * scale, -step), new Point(w / 2 + 2 * scale, -step),
            };
            for (int i = 0; i < offsets.Length && _labels.Exists(o => o.Intersects(r)); i++)
                r = new Rectangle(start.X + offsets[i].X, start.Y + offsets[i].Y, w, h);
            if (_labels.Exists(o => o.Intersects(r))) r = start;
            _labels.Add(r);
            cx = r.X + w / 2;
            Label(text, cx, r.Y + 2 * scale, scale, c, plate);
        }

        /// <summary>Copies <paramref name="src"/> scaled by a whole factor (nearest) to (x, y).</summary>
        public void Paste(CpuImage src, int x, int y, int scale = 1)
        {
            for (int sy = 0; sy < src.Height; sy++)
                for (int sx = 0; sx < src.Width; sx++)
                {
                    var c = src.Pixels[sy * src.Width + sx];
                    for (int k = 0; k < scale * scale; k++) Blend(x + sx * scale + k % scale, y + sy * scale + k / scale, c);
                }
        }
    }
}
