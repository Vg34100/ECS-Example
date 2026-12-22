using System;
using ECS_Base.Mechanics.Rendering;
using ECS_Base.Mechanics.UI.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.PipMote.Presentation
{
    /// <summary>Flat-shape drawing helpers for PIP &amp; MOTE's programmer art (rects, outlines, triangles, soft dots, text).</summary>
    public sealed class PipDraw
    {
        public readonly SpriteBatch Batch;
        public readonly Texture2D Pixel;
        public readonly Texture2D Soft;
        public readonly SpriteFont Font;

        public PipDraw(SpriteBatch batch, GraphicsDevice device, SpriteFont font)
        {
            Batch = batch;
            Pixel = WhitePixel.For(device);
            Font = font;
            Soft = DeviceTextureCache.Get(device, "pip-soft-dot", d =>
            {
                const int n = 32;
                var t = new Texture2D(d, n, n);
                var data = new Color[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                        float r = MathF.Sqrt(dx * dx + dy * dy);
                        float a = Math.Clamp(1f - r, 0f, 1f);
                        a = a * a;
                        data[y * n + x] = Color.White * a;
                    }
                t.SetData(data);
                return t;
            });
        }

        public void Rect(float x, float y, float w, float h, Color c) => Batch.Draw(Pixel, new Vector2(x, y), null, c, 0f, Vector2.Zero, new Vector2(w, h), SpriteEffects.None, 0f);
        public void Rect(Rectangle r, Color c) => Batch.Draw(Pixel, r, c);

        public void Outline(float x, float y, float w, float h, Color c, float t = 1f)
        {
            Rect(x, y, w, t, c); Rect(x, y + h - t, w, t, c); Rect(x, y, t, h, c); Rect(x + w - t, y, t, h, c);
        }

        /// <summary>A little upward triangle made of stacked rows (spikes, arrows), w wide, h tall.</summary>
        public void Triangle(float x, float y, float w, float h, Color c, bool down = false)
        {
            int rows = Math.Max(1, (int)h);
            for (int i = 0; i < rows; i++)
            {
                float t = (i + 1f) / rows;
                float rw = w * t;
                float ry = down ? y + (rows - 1 - i) : y + i;
                Rect(x + (w - rw) / 2f, ry, rw, 1f, c);
            }
        }

        public void Dot(Vector2 center, float radius, Color c) =>
            Batch.Draw(Soft, center, null, c, 0f, new Vector2(16, 16), radius / 16f, SpriteEffects.None, 0f);

        public void Diamond(Vector2 center, float size, Color c) =>
            Batch.Draw(Pixel, center, null, c, MathF.PI / 4f, new Vector2(0.5f, 0.5f), size, SpriteEffects.None, 0f);

        public void Line(Vector2 a, Vector2 b, Color c, float thickness = 1f)
        {
            var d = b - a;
            float len = d.Length();
            if (len < 0.01f) return;
            Batch.Draw(Pixel, a, null, c, MathF.Atan2(d.Y, d.X), new Vector2(0f, 0.5f), new Vector2(len, thickness), SpriteEffects.None, 0f);
        }

        public Vector2 Measure(string text, float scale) => UIFonts.Measure(Font, text ?? "", scale);

        public void Text(string text, Vector2 at, Color c, float scale = 1f, bool shadow = true)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (shadow) UIFonts.DrawString(Batch, Font, text, at + new Vector2(2f * scale, 2f * scale), new Color(0, 0, 0, 160), scale);
            UIFonts.DrawString(Batch, Font, text, at, c, scale);
        }

        public void TextCentered(string text, Vector2 center, Color c, float scale = 1f, bool shadow = true)
        {
            var size = Measure(text, scale);
            Text(text, new Vector2(MathF.Round(center.X - size.X / 2f), MathF.Round(center.Y - size.Y / 2f)), c, scale, shadow);
        }

        /// <summary>A rounded-looking panel: fill, 2 px border, corner pixels cut.</summary>
        public void Panel(Rectangle r, Color fill, Color border)
        {
            Rect(r.X + 2, r.Y, r.Width - 4, r.Height, fill);
            Rect(r.X, r.Y + 2, r.Width, r.Height - 4, fill);
            Rect(r.X + 2, r.Y, r.Width - 4, 2, border);
            Rect(r.X + 2, r.Bottom - 2, r.Width - 4, 2, border);
            Rect(r.X, r.Y + 2, 2, r.Height - 4, border);
            Rect(r.Right - 2, r.Y + 2, 2, r.Height - 4, border);
        }

        /// <summary>Word-wraps <paramref name="text"/> to <paramref name="width"/> pixels.</summary>
        public System.Collections.Generic.List<string> Wrap(string text, float width, float scale)
        {
            var lines = new System.Collections.Generic.List<string>();
            foreach (var para in (text ?? "").Split('\n'))
            {
                var line = "";
                foreach (var word in para.Split(' '))
                {
                    var test = line.Length == 0 ? word : line + " " + word;
                    if (Measure(test, scale).X > width && line.Length > 0) { lines.Add(line); line = word; }
                    else line = test;
                }
                lines.Add(line);
            }
            return lines;
        }
    }
}
