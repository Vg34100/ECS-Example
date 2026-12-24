using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.Rendering.PostProcess
{
    /// <summary>
    /// A small post-process stack without shaders: the scene is drawn into a (possibly low resolution) render target,
    /// light glows are added into it, then it is scaled up to the output with nearest filtering and graded (tint, lift,
    /// gradient) with a soft vignette on top. UI drawn after <see cref="EndScene"/> stays sharp.
    /// Usage per frame: <c>var m = stack.BeginScene(profile, clear)</c>, draw the scene with <c>m</c> instead of
    /// <see cref="RenderResolution.Matrix"/>, queue glows with <see cref="Glow"/>, then <see cref="EndScene"/>.
    /// </summary>
    public sealed class PostProcessStack : IDisposable
    {
        private readonly GraphicsDevice _device;
        private readonly SpriteBatch _batch;
        private RenderTarget2D _scene;
        private bool _sceneDepth;
        private Texture2D _graded;
        private Color[] _pixels;
        private Texture2D _glow, _gradient, _vignette;
        private float _vignetteStart = -1f;
        private RenderTargetBinding[] _savedTargets;
        private Viewport _savedViewport;
        private Point _virtual;
        private readonly List<(Vector2 at, float radius, Color color)> _glows = new List<(Vector2, float, Color)>();

        /// <summary>
        /// GPU color pass (Content/PostProcessColor.fx, Windows builds), set by Game1 when it loads. Null = the CPU pass,
        /// which reads the whole scene back from the GPU every frame (a sync stall; tests and Linux builds).
        /// </summary>
        public static Effect ColorEffect { get; set; }
        /// <summary>--cpu-color: use the CPU color pass even when the shader is there (before/after comparisons).</summary>
        public static bool ForceCpuColor { get; set; }

        /// <summary>Dev counters read (and reset) by the display diagnostics: CPU readbacks and their cost, target rebuilds.</summary>
        public static int StatReadbacks, StatGpuColorPasses, StatTargetRebuilds, StatUnbalanced;
        public static double StatReadbackMs, StatReadbackMaxMs;

        public static void ResetStats()
        {
            StatReadbacks = StatGpuColorPasses = StatTargetRebuilds = StatUnbalanced = 0;
            StatReadbackMs = StatReadbackMaxMs = 0;
        }

        public PostProcessProfile Profile { get; private set; } = PostProcessProfile.Off;
        public bool InScene { get; private set; }

        /// <summary>Scene pixels per virtual pixel for the current scene (use it to snap cameras to scene pixels).</summary>
        public float SceneScale { get; private set; } = 1f;

        private PixelUiLayer _uiLayer;

        public PostProcessStack(GraphicsDevice device)
        {
            _device = device;
            _batch = new SpriteBatch(device);
        }

        /// <summary>
        /// Scene pixels per virtual pixel for a profile at an output scale (virtual to real pixels): whole output pixels per
        /// scene pixel, from <see cref="PostProcessProfile.SceneLines"/> when set, else <see cref="PostProcessProfile.PixelScale"/>.
        /// </summary>
        public static float SceneScaleFor(PostProcessProfile profile, float outputScale, int virtualHeight)
        {
            profile ??= PostProcessProfile.Off;
            float output = outputScale <= 0f ? 1f : outputScale;
            if (profile.SceneLines > 0)
            {
                int k = Math.Max(1, (int)MathF.Round(virtualHeight * output / profile.SceneLines));
                return output / k;
            }
            int scale = Math.Max(1, profile.PixelScale);
            return scale == 1 ? output : output / Math.Max(1, (int)MathF.Round(scale * output));
        }

        /// <summary>
        /// Starts drawing the scene into the stack's target; returns the matrix to use for scene batches.
        /// <paramref name="depth"/> gives the target a depth buffer (3D scenes; cleared with the color).
        /// </summary>
        public Matrix BeginScene(PostProcessProfile profile, Color clear, bool depth = false)
        {
            if (InScene)
            {
                // The last frame never reached EndScene (a draw system threw): its target is still bound and saved.
                StatUnbalanced++;
                DisplayDiagnostics.Note("post-process: BeginScene without EndScene (a draw system failed mid-scene); restoring targets");
                RestoreTargets();
                InScene = false;
            }
            Profile = profile ?? PostProcessProfile.Off;
            _virtual = RenderResolution.VirtualViewport(_device);
            // Whole output pixels per scene pixel (so every chunky pixel is the same size).
            SceneScale = SceneScaleFor(Profile, RenderResolution.Scale, _virtual.Y);
            int w = Math.Max(1, (int)MathF.Ceiling(_virtual.X * SceneScale)), h = Math.Max(1, (int)MathF.Ceiling(_virtual.Y * SceneScale));
            if (_scene == null || _scene.Width != w || _scene.Height != h || _sceneDepth != depth)
            {
                DisplayDiagnostics.Note($"post-process: scene target {(_scene == null ? "created" : "rebuilt")} {w}x{h}{(depth ? " +depth" : "")} (was {(_scene == null ? "none" : $"{_scene.Width}x{_scene.Height}")})");
                if (_scene != null) StatTargetRebuilds++;
                _scene?.Dispose();
                _scene = new RenderTarget2D(_device, w, h, false, SurfaceFormat.Color, depth ? DepthFormat.Depth24 : DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
                _sceneDepth = depth;
            }
            _savedTargets = _device.GetRenderTargets();
            _savedViewport = _device.Viewport;
            _device.SetRenderTarget(_scene);
            if (depth) _device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, clear, 1f, 0);
            else _device.Clear(clear);
            _glows.Clear();
            InScene = true;
            return Matrix.CreateScale(SceneScale, SceneScale, 1f);
        }

        /// <summary>Size of the current scene target in pixels (0 before the first scene).</summary>
        public Point SceneSize => _scene == null ? Point.Zero : new Point(_scene.Width, _scene.Height);

        /// <summary>Queues a soft additive glow at a virtual-screen position (drawn into the scene, so it gets the scene's pixels).</summary>
        public void Glow(Vector2 at, float radius, Color color)
        {
            if (!InScene || Profile.GlowStrength <= 0f || radius <= 0f) return;
            _glows.Add((at, radius, color * Math.Clamp(Profile.GlowStrength, 0f, 2f)));
        }

        /// <summary>Adds the glows, puts the previous target back and draws the graded scene to it.</summary>
        public void EndScene()
        {
            if (!InScene) return;
            InScene = false;
            var p = Profile;
            var scene = Matrix.CreateScale(SceneScale, SceneScale, 1f);
            if (_glows.Count > 0)
            {
                _glow ??= DeviceTextureCache.Get(_device, "postprocess-glow", d => Radial(d, 64));
                _batch.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.LinearClamp, null, null, null, scene);
                foreach (var (at, radius, color) in _glows)
                    _batch.Draw(_glow, new Rectangle((int)(at.X - radius), (int)(at.Y - radius), (int)(radius * 2), (int)(radius * 2)), color);
                _batch.End();
            }

            // Color pass (dither, color levels, contrast, saturation) on the small frame: on the GPU when the shader is
            // loaded (applied while scaling up), else on the CPU (reads the frame back: a GPU sync every frame).
            Texture2D source = _scene;
            var colorEffect = p.NeedsColorPass && !ForceCpuColor && ColorEffect != null && !ColorEffect.IsDisposed ? ColorEffect : null;
            if (p.NeedsColorPass && colorEffect == null)
            {
                long started = System.Diagnostics.Stopwatch.GetTimestamp();
                int n = _scene.Width * _scene.Height;
                if (_pixels == null || _pixels.Length != n) _pixels = new Color[n];
                _scene.GetData(_pixels);
                PostProcessColor.Apply(_pixels, _scene.Width, _scene.Height, p);
                if (_graded == null || _graded.Width != _scene.Width || _graded.Height != _scene.Height)
                {
                    _graded?.Dispose();
                    _graded = new Texture2D(_device, _scene.Width, _scene.Height, false, SurfaceFormat.Color);
                }
                _graded.SetData(_pixels);
                source = _graded;
                double ms = System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds;
                StatReadbacks++;
                StatReadbackMs += ms;
                if (ms > StatReadbackMaxMs) StatReadbackMaxMs = ms;
            }

            RestoreTargets();

            var full = new Rectangle(0, 0, _virtual.X, _virtual.Y);
            var white = WhitePixel.For(_device);
            if (colorEffect != null)
            {
                int levels = p.ColorLevels > 1 ? Math.Min(p.ColorLevels, 256) : 0;
                colorEffect.Parameters["SceneSize"]?.SetValue(new Vector2(_scene.Width, _scene.Height));
                colorEffect.Parameters["Saturation"]?.SetValue(p.Saturation);
                colorEffect.Parameters["Contrast"]?.SetValue(p.Contrast);
                colorEffect.Parameters["LevelSteps"]?.SetValue(levels > 0 ? levels - 1f : 0f);
                colorEffect.Parameters["Dither"]?.SetValue(levels > 0 ? p.Dither : 0f);
                StatGpuColorPasses++;
            }
            _batch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.PointClamp, null, null, colorEffect, RenderResolution.Matrix);
            // The scene covers whole virtual pixels: draw it at its own size / scale so a ceil-rounded target is not squeezed.
            _batch.Draw(source, Vector2.Zero, null, p.Tint, 0f, Vector2.Zero, 1f / SceneScale, SpriteEffects.None, 0f);
            _batch.End();

            if (p.Lift.R + p.Lift.G + p.Lift.B > 0)
            {
                _batch.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.PointClamp, null, null, null, RenderResolution.Matrix);
                _batch.Draw(white, full, new Color(p.Lift.R, p.Lift.G, p.Lift.B, (byte)255));
                _batch.End();
            }

            _batch.Begin(SpriteSortMode.Deferred, BlendState.NonPremultiplied, SamplerState.LinearClamp, null, null, null, RenderResolution.Matrix);
            if (p.GradientTop.A > 0 || p.GradientBottom.A > 0)
            {
                _gradient ??= DeviceTextureCache.Get(_device, "postprocess-gradient", Gradient);
                if (p.GradientTop.A > 0) _batch.Draw(_gradient, full, null, p.GradientTop, 0f, Vector2.Zero, SpriteEffects.None, 0f);
                if (p.GradientBottom.A > 0) _batch.Draw(_gradient, full, null, p.GradientBottom, 0f, Vector2.Zero, SpriteEffects.FlipVertically, 0f);
            }
            if (p.VignetteStrength > 0f)
            {
                if (_vignette == null || MathF.Abs(_vignetteStart - p.VignetteStart) > .02f)
                {
                    _vignette?.Dispose();
                    _vignetteStart = p.VignetteStart;
                    _vignette = Vignette(_device, p.VignetteStart);
                }
                var vc = p.VignetteColor;
                _batch.Draw(_vignette, full, new Color(vc.R, vc.G, vc.B, (byte)(255 * Math.Clamp(p.VignetteStrength, 0f, 1f))));
            }
            _batch.End();

            // Pixel UI: the rest of the frame (HUD, menus...) is drawn on the same chunky grid as the scene.
            if (PixelUiLayer.Wants(p, SceneScale, RenderResolution.Scale))
            {
                _uiLayer ??= new PixelUiLayer(_device);
                _uiLayer.Begin();
            }
        }

        private void RestoreTargets()
        {
            if (_savedTargets == null || _savedTargets.Length == 0) _device.SetRenderTarget(null);
            else _device.SetRenderTargets(_savedTargets);
            _device.Viewport = _savedViewport;
        }

        // ------------------------------------------------------------------ generated textures

        /// <summary>A white disc whose alpha falls off smoothly to the edge (premultiplied for additive drawing).</summary>
        private static Texture2D Radial(GraphicsDevice device, int size)
        {
            var data = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + .5f) / size * 2f - 1f, dy = (y + .5f) / size * 2f - 1f;
                    float d = MathF.Sqrt(dx * dx + dy * dy);
                    float a = Math.Clamp(1f - d, 0f, 1f);
                    a = a * a * (3f - 2f * a);
                    byte v = (byte)(255 * a);
                    data[y * size + x] = new Color(v, v, v, v);
                }
            var t = new Texture2D(device, size, size);
            t.SetData(data);
            return t;
        }

        /// <summary>1 x 64, white, alpha 1 at the top fading to 0 at the bottom (non-premultiplied).</summary>
        private static Texture2D Gradient(GraphicsDevice device)
        {
            var data = new Color[64];
            for (int i = 0; i < 64; i++)
            {
                float k = 1f - i / 63f;
                data[i] = new Color((byte)255, (byte)255, (byte)255, (byte)(255 * k * k));
            }
            var t = new Texture2D(device, 1, 64);
            t.SetData(data);
            return t;
        }

        /// <summary>A 160 x 90 vignette mask: alpha 0 inside <paramref name="start"/>, rising smoothly to 1 in the corners.</summary>
        private static Texture2D Vignette(GraphicsDevice device, float start)
        {
            const int w = 160, h = 90;
            var data = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = (x + .5f) / w * 2f - 1f, dy = (y + .5f) / h * 2f - 1f;
                    float d = MathF.Sqrt(dx * dx + dy * dy) / MathF.Sqrt(2f);
                    float a = Math.Clamp((d - start) / Math.Max(.01f, 1f - start), 0f, 1f);
                    a = a * a * (3f - 2f * a);
                    data[y * w + x] = new Color((byte)255, (byte)255, (byte)255, (byte)(255 * a));
                }
            var t = new Texture2D(device, w, h);
            t.SetData(data);
            return t;
        }

        public void Dispose()
        {
            _scene?.Dispose();
            _graded?.Dispose();
            _vignette?.Dispose();
            _uiLayer?.Dispose();
            _batch.Dispose();
        }
    }
}
