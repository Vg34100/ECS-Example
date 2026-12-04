using System;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Rendering
{
    /// <summary>
    /// Fits a fixed-size virtual frame (e.g. 1280x720) into an output of any size, keeping its aspect ratio
    /// (black bars on the long axis). Used to draw the frame and to map window pixels back to game pixels.
    /// </summary>
    public readonly struct Letterbox
    {
        public Rectangle Destination { get; }
        public int VirtualWidth { get; }
        public int VirtualHeight { get; }
        public float Scale { get; }

        private Letterbox(Rectangle destination, int virtualWidth, int virtualHeight, float scale)
        {
            Destination = destination; VirtualWidth = virtualWidth; VirtualHeight = virtualHeight; Scale = scale;
        }

        public static Letterbox Fit(int outputWidth, int outputHeight, int virtualWidth, int virtualHeight)
        {
            if (outputWidth <= 0 || outputHeight <= 0 || virtualWidth <= 0 || virtualHeight <= 0)
                return new Letterbox(new Rectangle(0, 0, virtualWidth, virtualHeight), virtualWidth, virtualHeight, 1f);
            float scale = Math.Min(outputWidth / (float)virtualWidth, outputHeight / (float)virtualHeight);
            int width = (int)MathF.Round(virtualWidth * scale);
            int height = (int)MathF.Round(virtualHeight * scale);
            var destination = new Rectangle((outputWidth - width) / 2, (outputHeight - height) / 2, width, height);
            return new Letterbox(destination, virtualWidth, virtualHeight, scale);
        }

        /// <summary>Output pixel to virtual pixel. Points in the bars map outside 0..Virtual (not clamped).</summary>
        public Vector2 ToVirtual(Vector2 output) => new Vector2(
            (output.X - Destination.X) * VirtualWidth / Math.Max(1f, Destination.Width),
            (output.Y - Destination.Y) * VirtualHeight / Math.Max(1f, Destination.Height));

        public Point ToVirtual(Point output)
        {
            var mapped = ToVirtual(new Vector2(output.X, output.Y));
            return new Point((int)MathF.Floor(mapped.X), (int)MathF.Floor(mapped.Y));
        }

        public Vector2 ToOutput(Vector2 virtualPoint) => new Vector2(
            Destination.X + virtualPoint.X * Destination.Width / VirtualWidth,
            Destination.Y + virtualPoint.Y * Destination.Height / VirtualHeight);
    }
}
