using System;
using ECS_Base.Mechanics.UI.Pixel;
using ECS_Base.Mechanics.UI.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.Rendering.PostProcess
{
    /// <summary>
    /// Pixel UI for pixel-art scenes: after a <see cref="PostProcessStack"/> scene whose profile asks for it, everything
    /// else drawn this frame (HUD, menus, dialogue, map, any new screen) goes into a low-resolution target, one target
    /// pixel per <see cref="UiPixel"/> virtual pixels, with text in a bitmap face (<see cref="UIFonts.PixelFace"/>); Game1
    /// ends the layer after the last draw system and scales it up with nearest filtering. Draw code needs no change: it
    /// keeps using RenderResolution.Matrix and UIFonts.
    /// </summary>
    public sealed class PixelUiLayer : IDisposable
    {
        /// <summary>Virtual pixels per UI pixel (2: a 640x360 UI grid, 3 output pixels per UI pixel at 1080p).</summary>
        public static int UiPixel { get; set; } = 2;
        /// <summary>Face for UI text while the layer is on.</summary>
        public static PixelFace Face { get; set; } = PixelFaces.Rounded;
        /// <summary>--hd-ui turns the layer off everywhere (before/after comparisons).</summary>
        public static bool Enabled { get; set; } = true;

        /// <summary>The layer drawing right now, or null.</summary>
        public static PixelUiLayer Active { get; private set; }

        private readonly GraphicsDevice _device;
        private readonly SpriteBatch _batch;
        private RenderTarget2D _target;
        private RenderTargetBinding[] _saved;
        private Viewport _savedViewport;
        private SamplerState _savedSampler;
        private int _outputPerUiPixel;

        public PixelUiLayer(GraphicsDevice device)
        {
            _device = device;
            _batch = new SpriteBatch(device);
        }

        /// <summary>Does a scene drawn with <paramref name="profile"/> at this scale want pixel UI?</summary>
        public static bool Wants(PostProcessProfile profile, float sceneScale, float outputScale)
        {
            if (!Enabled || profile == null || profile.PixelUi == PixelUiMode.Off) return false;
            if (profile.PixelUi == PixelUiMode.On) return true;
            return sceneScale > 0f && outputScale / sceneScale >= 1.9f;
        }

        /// <summary>Whole output pixels per UI pixel at an output scale (virtual -> output).</summary>
        public static int OutputPixelsPerUiPixel(float outputScale) => Math.Max(1, (int)MathF.Round(UiPixel * (outputScale > 0f ? outputScale : 1f)));

        /// <summary>Starts capturing (the current target is the output). No-op if a layer is already on.</summary>
        public void Begin()
        {
            if (Active != null) return;
            var viewport = _device.Viewport;
            float outputScale = RenderResolution.Scale;
            _outputPerUiPixel = OutputPixelsPerUiPixel(outputScale);
            int w = Math.Max(1, (viewport.Width + _outputPerUiPixel - 1) / _outputPerUiPixel);
            int h = Math.Max(1, (viewport.Height + _outputPerUiPixel - 1) / _outputPerUiPixel);
            if (_target == null || _target.Width != w || _target.Height != h)
            {
                DisplayDiagnostics.Note($"pixel UI: target {(_target == null ? "created" : "rebuilt")} {w}x{h} ({_outputPerUiPixel} output px per UI px)");
                _target?.Dispose();
                _target = new RenderTarget2D(_device, w, h, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
            }
            _saved = _device.GetRenderTargets();
            _savedViewport = viewport;
            _device.SetRenderTarget(_target);
            _device.Clear(Color.Transparent);
            RenderResolution.PushScale(outputScale / _outputPerUiPixel);
            _savedSampler = RenderResolution.UiSampler;
            RenderResolution.UiSampler = SamplerState.PointClamp;
            UIFonts.SetPixelMode(Face, UiPixel);
            Active = this;
        }

        /// <summary>Ends the active layer (if any) and draws it onto the output. Game1 calls this after the draw systems.</summary>
        public static void EndActive() => Active?.End();

        private void End()
        {
            Active = null;
            UIFonts.ClearPixelMode();
            RenderResolution.UiSampler = _savedSampler ?? RenderResolution.UiSampler;
            RenderResolution.PopScale();
            if (_saved == null || _saved.Length == 0) _device.SetRenderTarget(null);
            else _device.SetRenderTargets(_saved);
            _device.Viewport = _savedViewport;
            _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone);
            _batch.Draw(_target, new Rectangle(0, 0, _target.Width * _outputPerUiPixel, _target.Height * _outputPerUiPixel), Color.White);
            _batch.End();
        }

        public void Dispose()
        {
            if (Active == this) Active = null;
            _target?.Dispose();
            _batch.Dispose();
        }
    }
}
