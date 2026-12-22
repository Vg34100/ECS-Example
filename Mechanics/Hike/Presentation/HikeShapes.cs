using System;
using ECS_Base.Mechanics.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.Hike.Presentation
{
    /// <summary>Flat programmer-art shapes on a SpriteBatch: rectangles, circles, ellipses, triangles, lines.</summary>
    public sealed class HikeShapes : IDisposable
    {
        public Texture2D Pixel { get; }
        public Texture2D Circle { get; }
        public Texture2D Triangle { get; }
        public SpriteBatch Batch;
        private const int Size = 64;

        public HikeShapes(GraphicsDevice device)
        {
            Pixel = WhitePixel.For(device);
            Circle = new Texture2D(device, Size, Size);
            var data = new Color[Size * Size];
            float r = Size / 2f;
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float d = MathF.Sqrt((x + .5f - r) * (x + .5f - r) + (y + .5f - r) * (y + .5f - r));
                    float a = Math.Clamp(r - d, 0f, 1f);
                    data[y * Size + x] = Color.White * a;
                }
            Circle.SetData(data);
            Triangle = new Texture2D(device, Size, Size);
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float half = (y + 1f) / Size * (Size / 2f);
                    float d = half - Math.Abs(x + .5f - Size / 2f);
                    data[y * Size + x] = Color.White * Math.Clamp(d, 0f, 1f);
                }
            Triangle.SetData(data);
        }

        public void Rect(float x, float y, float w, float h, Color c) => Batch.Draw(Pixel, new Vector2(x, y), null, c, 0f, Vector2.Zero, new Vector2(w, h), SpriteEffects.None, 0f);
        public void Rect(Rectangle r, Color c) => Batch.Draw(Pixel, r, c);

        public void Frame(float x, float y, float w, float h, float t, Color c)
        {
            Rect(x, y, w, t, c); Rect(x, y + h - t, w, t, c); Rect(x, y, t, h, c); Rect(x + w - t, y, t, h, c);
        }

        public void Circ(Vector2 center, float radius, Color c) => Ellipse(center, radius, radius, c);

        public void Ellipse(Vector2 center, float rx, float ry, Color c, float rotation = 0f) =>
            Batch.Draw(Circle, center, null, c, rotation, new Vector2(Size / 2f), new Vector2(rx * 2f / Size, ry * 2f / Size), SpriteEffects.None, 0f);

        /// <summary>Isosceles triangle standing on <paramref name="baseCenter"/>, apex <paramref name="height"/> above (rotated around the base).</summary>
        public void Tri(Vector2 baseCenter, float width, float height, Color c, float rotation = 0f) =>
            Batch.Draw(Triangle, baseCenter, null, c, rotation, new Vector2(Size / 2f, Size), new Vector2(width / Size, height / Size), SpriteEffects.None, 0f);

        public void Line(Vector2 a, Vector2 b, float thickness, Color c)
        {
            var d = b - a;
            float len = d.Length();
            if (len < .01f) return;
            Batch.Draw(Pixel, a, null, c, MathF.Atan2(d.Y, d.X), new Vector2(0f, .5f), new Vector2(len, thickness), SpriteEffects.None, 0f);
        }

        public static Color Darken(Color c, float amount) => new Color((int)(c.R * (1f - amount)), (int)(c.G * (1f - amount)), (int)(c.B * (1f - amount)), c.A);
        public static Color Lighten(Color c, float amount) => new Color((int)(c.R + (255 - c.R) * amount), (int)(c.G + (255 - c.G) * amount), (int)(c.B + (255 - c.B) * amount), c.A);

        public void Dispose()
        {
            Circle.Dispose();
            Triangle.Dispose();
        }
    }
}
