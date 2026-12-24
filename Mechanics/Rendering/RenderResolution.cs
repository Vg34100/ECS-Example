using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.Rendering
{
    /// <summary>
    /// Opt-in native-resolution drawing. Game code is laid out in a fixed virtual frame (1280x720). Normally that frame
    /// is drawn at 1280x720 and stretched to the window, which blurs/pixelates text and icons on big screens.
    /// When <see cref="Enabled"/>, Game1 draws into a target the size of the letterboxed output instead and, only
    /// while drawing, sets <see cref="Matrix"/> to virtual->target. Every SpriteBatch.Begin in the render path must
    /// include it: world batches get it through CameraSystem.GetViewMatrix, screen-space batches pass
    /// <see cref="Matrix"/> (or multiply their own transform by it). Outside Draw it is the identity, so input
    /// mapping and Update code never see it.
    /// </summary>
    public static class RenderResolution
    {
        /// <summary>Set by a prototype's config. Off = classic fixed-resolution path.</summary>
        public static bool Enabled { get; set; }

        /// <summary>--classic-render: ignore <see cref="Enabled"/> (draw at 1280x720 and stretch), for comparisons.</summary>
        public static bool ForceOff { get; set; }

        /// <summary>Sampler for screen-space UI (fonts, icon masks). Prototypes with smooth vector UI use LinearClamp.</summary>
        public static SamplerState UiSampler { get; set; } = SamplerState.PointClamp;

        /// <summary>Target pixels per virtual pixel during the current Draw (1 outside Draw).</summary>
        public static float Scale { get; private set; } = 1f;
        public static Matrix Matrix { get; private set; } = Matrix.Identity;

        /// <summary>The scale of the last Draw (kept after it ends): lets Update code round a camera to whole output pixels.</summary>
        public static float LastFrameScale { get; private set; } = 1f;

        public static void BeginFrame(float scale)
        {
            Scale = scale > 0f ? scale : 1f;
            LastFrameScale = Scale;
            Matrix = Math.Abs(Scale - 1f) < .0001f ? Matrix.Identity : Matrix.CreateScale(Scale, Scale, 1f);
        }

        public static void EndFrame()
        {
            Scale = 1f;
            Matrix = Matrix.Identity;
            _pushed.Clear();
        }

        private static readonly System.Collections.Generic.Stack<float> _pushed = new System.Collections.Generic.Stack<float>();

        /// <summary>
        /// Draw into a smaller target for a while (the pixel-UI layer): virtual -> target becomes <paramref name="scale"/>
        /// until <see cref="PopScale"/>. Draw code keeps passing <see cref="Matrix"/> and needs no change.
        /// </summary>
        public static void PushScale(float scale)
        {
            _pushed.Push(Scale);
            Scale = scale > 0f ? scale : 1f;
            Matrix = Math.Abs(Scale - 1f) < .0001f ? Matrix.Identity : Matrix.CreateScale(Scale, Scale, 1f);
        }

        public static void PopScale()
        {
            if (_pushed.Count == 0) return;
            Scale = _pushed.Pop();
            Matrix = Math.Abs(Scale - 1f) < .0001f ? Matrix.Identity : Matrix.CreateScale(Scale, Scale, 1f);
        }

        /// <summary>The current viewport measured in virtual pixels (use instead of Viewport.Width/Height in draw code).</summary>
        public static Point VirtualViewport(GraphicsDevice device)
        {
            var viewport = device.Viewport;
            return new Point((int)MathF.Round(viewport.Width / Scale), (int)MathF.Round(viewport.Height / Scale));
        }

        /// <summary>Builds a full mip chain for a generated mask so it stays smooth when drawn smaller than its size.</summary>
        public static Texture2D CreateMipmappedTexture(GraphicsDevice device, int size, Color[] pixels)
        {
            var texture = new Texture2D(device, size, size, true, SurfaceFormat.Color);
            texture.SetData(0, null, pixels, 0, pixels.Length);
            var level = pixels;
            int levelSize = size;
            for (int mip = 1; mip < texture.LevelCount; mip++)
            {
                int next = Math.Max(1, levelSize / 2);
                var down = new Color[next * next];
                for (int y = 0; y < next; y++)
                    for (int x = 0; x < next; x++)
                    {
                        int r = 0, g = 0, b = 0, a = 0, n = 0;
                        for (int dy = 0; dy < 2; dy++)
                            for (int dx = 0; dx < 2; dx++)
                            {
                                int sx = Math.Min(levelSize - 1, x * 2 + dx), sy = Math.Min(levelSize - 1, y * 2 + dy);
                                var c = level[sy * levelSize + sx];
                                r += c.R; g += c.G; b += c.B; a += c.A; n++;
                            }
                        down[y * next + x] = new Color(r / n, g / n, b / n, a / n);
                    }
                texture.SetData(mip, null, down, 0, down.Length);
                level = down;
                levelSize = next;
            }
            return texture;
        }
    }
}
