using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.Rendering
{
    /// <summary>
    /// One shared 1x1 white texture per GraphicsDevice, for filled rectangles and lines. Draw systems used to make
    /// their own in every constructor, so every world restart left ~20 of them for the GC. Never dispose it.
    /// </summary>
    public static class WhitePixel
    {
        private static readonly ConditionalWeakTable<GraphicsDevice, Texture2D> Pixels = new ConditionalWeakTable<GraphicsDevice, Texture2D>();
        private static readonly object Gate = new object();

        public static Texture2D For(GraphicsDevice device)
        {
            lock (Gate)
            {
                if (Pixels.TryGetValue(device, out var pixel) && !pixel.IsDisposed) return pixel;
                Pixels.Remove(device);
                pixel = new Texture2D(device, 1, 1);
                pixel.SetData(new[] { Color.White });
                Pixels.Add(device, pixel);
                return pixel;
            }
        }
    }
}
