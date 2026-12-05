using ECS_Base.Mechanics.Rendering;
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.UI.Systems
{
    /// <summary>
    /// Player UI scale for a fixed 1280x720 screen layout.
    /// HUD elements scale about the screen edge or corner they sit near (thirds of the screen), so they grow
    /// inward and never leave the screen. Full-screen menus are laid out edge to edge, so they only shrink:
    /// they scale about the screen centre by <see cref="MenuScale"/> (= min(Scale, 1)); pointer hit-tests for
    /// menus go through <see cref="MenuPointer(Point)"/>. At Scale 1 nothing changes.
    /// </summary>
    /// <summary>A float rectangle (HUD layout checks at fractional UI scales).</summary>
    public readonly struct RectangleF
    {
        public float X { get; }
        public float Y { get; }
        public float Width { get; }
        public float Height { get; }
        public float Right => X + Width;
        public float Bottom => Y + Height;
        public RectangleF(float x, float y, float width, float height) { X = x; Y = y; Width = width; Height = height; }
        public bool Intersects(RectangleF other) => X < other.Right && other.X < Right && Y < other.Bottom && other.Y < Bottom;
        public override string ToString() => $"({X:0.#}, {Y:0.#}, {Width:0.#} x {Height:0.#})";
    }

    public static class UIScaling
    {
        public const float Min = .8f, Max = 1.3f, Step = .1f;
        public static readonly Vector2 ScreenSize = new Vector2(1280f, 720f);

        private static float _scale = 1f;
        public static float Scale
        {
            get => _scale;
            set => _scale = Clamp(value);
        }

        public static float MenuScale => MenuScaleFor(_scale);
        public static bool IsActive => MathF.Abs(_scale - 1f) > .001f;

        public static float Clamp(float scale) => float.IsNaN(scale) || scale <= 0f ? 1f : MathF.Round(Math.Clamp(scale, Min, Max) * 10f) / 10f;
        public static float MenuScaleFor(float scale) => Math.Min(Clamp(scale), 1f);

        /// <summary>Next value for a cycling setting (wraps from Max to Min).</summary>
        public static float Next(float scale) => Clamp(scale) >= Max - .001f ? Min : Clamp(scale + Step);
        public static float Previous(float scale) => Clamp(scale) <= Min + .001f ? Max : Clamp(scale - Step);

        /// <summary>The edge/corner point a HUD element at <paramref name="point"/> is pinned to.</summary>
        public static Vector2 HudAnchor(Vector2 point)
        {
            float x = point.X < ScreenSize.X / 3f ? 0f : point.X > ScreenSize.X * 2f / 3f ? ScreenSize.X : ScreenSize.X / 2f;
            float y = point.Y < ScreenSize.Y / 3f ? 0f : point.Y > ScreenSize.Y * 2f / 3f ? ScreenSize.Y : ScreenSize.Y / 2f;
            return new Vector2(x, y);
        }

        public static Vector2 ScaleAbout(Vector2 point, Vector2 anchor, float scale) => anchor + (point - anchor) * scale;
        public static Matrix AboutMatrix(Vector2 anchor, float scale) =>
            Matrix.CreateTranslation(-anchor.X, -anchor.Y, 0f) * Matrix.CreateScale(scale, scale, 1f) * Matrix.CreateTranslation(anchor.X, anchor.Y, 0f);

        /// <summary>Where a HUD point ends up at <paramref name="scale"/>.</summary>
        public static Vector2 HudPoint(Vector2 point, float scale) => ScaleAbout(point, HudAnchor(point), Clamp(scale));
        /// <summary>Where a HUD rectangle drawn with <see cref="HudMatrix(Vector2, float)"/> about its own centre ends up at <paramref name="scale"/>.</summary>
        public static RectangleF HudRect(Rectangle bounds, float scale)
        {
            Vector2 anchor = HudAnchor(bounds.Center.ToVector2());
            Vector2 min = ScaleAbout(new Vector2(bounds.Left, bounds.Top), anchor, Clamp(scale));
            Vector2 max = ScaleAbout(new Vector2(bounds.Right, bounds.Bottom), anchor, Clamp(scale));
            return new RectangleF(min.X, min.Y, max.X - min.X, max.Y - min.Y);
        }

        public static Matrix HudMatrix(Vector2 referencePoint, float scale) => AboutMatrix(HudAnchor(referencePoint), Clamp(scale));
        public static Matrix HudMatrix(Vector2 referencePoint) => HudMatrix(referencePoint, _scale);

        public static Vector2 MenuToScreen(Vector2 menuPoint, float scale) => ScaleAbout(menuPoint, ScreenSize / 2f, MenuScaleFor(scale));
        public static Vector2 MenuToScreen(Vector2 menuPoint) => MenuToScreen(menuPoint, _scale);
        public static Matrix MenuMatrix(float scale) => AboutMatrix(ScreenSize / 2f, MenuScaleFor(scale));
        public static Matrix MenuMatrix() => MenuMatrix(_scale);

        /// <summary>Screen (game) pixel to menu layout pixel: the inverse of the menu scale.</summary>
        public static Vector2 MenuPointer(Vector2 screenPoint, float scale) => ScaleAbout(screenPoint, ScreenSize / 2f, 1f / MenuScaleFor(scale));
        public static Point MenuPointer(Point screenPoint, float scale)
        {
            var mapped = MenuPointer(new Vector2(screenPoint.X, screenPoint.Y), scale);
            return new Point((int)MathF.Floor(mapped.X), (int)MathF.Floor(mapped.Y));
        }
        public static Point MenuPointer(Point screenPoint) => MenuPointer(screenPoint, _scale);

        /// <summary>
        /// Restarts a screen-space batch (begun by <see cref="UISystem"/> with point sampling) under a transform.
        /// Only called while <see cref="IsActive"/>, so unscaled UI keeps a single batch.
        /// </summary>
        public static void Restart(SpriteBatch spriteBatch, Matrix transform)
        {
            spriteBatch.End();
            spriteBatch.Begin(samplerState: RenderResolution.UiSampler, transformMatrix: transform * RenderResolution.Matrix);
        }
    }
}
