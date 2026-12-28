using System;
using System.Linq;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.DefendAlerts.Components;
using ECS_Base.Mechanics.Rendering;
using ECS_Base.Mechanics.UI.Systems;
using ECS_Base.Mechanics.VectorArena.Story;
using ECS_Base.Mechanics.VectorArena.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.VectorArena.Presentation.Systems
{
    /// <summary>
    /// vr3: what a defended Story objective looks like while it is being hit (StoryDefense). A segmented ring round it
    /// that blinks (orange while falling, red once low; steady with Reduced Flashing), and while it is off screen an arrow
    /// on the screen edge pointing at it with its name and integrity. Nothing is drawn while it is safe. Outlines only,
    /// outside the object's own ring, so shots and ships stay readable.
    /// </summary>
    public class StoryDefensePresentationSystem : IDisposable
    {
        public void Dispose() { _spriteBatch?.Dispose(); }

        public const int RingSegments = 10;
        public const float RingRadius = 56f;
        /// <summary>Screen-edge marker: distance from the edges (screen pixels; the bottom keeps clear of the loadout cards), arrow size.</summary>
        public const float EdgeMargin = 38f, BottomMargin = 132f, ArrowSize = 20f;
        /// <summary>The objective panel's corner (top-left, screen pixels): markers slide out of it.</summary>
        public static readonly Rectangle PanelCorner = new Rectangle(0, 0, 320, 230);

        private readonly SpriteBatch _spriteBatch;
        private readonly Texture2D _pixel;
        private readonly GraphicsDevice _graphicsDevice;
        private readonly CameraSystem _cameraSystem;
        private readonly Microsoft.Xna.Framework.Content.ContentManager _content;
        private SpriteFont _font;
        private bool _fontTried;

        public StoryDefensePresentationSystem(GraphicsDevice graphicsDevice, CameraSystem cameraSystem, Microsoft.Xna.Framework.Content.ContentManager content = null)
        {
            _graphicsDevice = graphicsDevice;
            _cameraSystem = cameraSystem;
            _content = content;
            if (graphicsDevice == null) return;
            _spriteBatch = new SpriteBatch(graphicsDevice);
            _pixel = WhitePixel.For(graphicsDevice);
        }

        /// <summary>Is <paramref name="point"/> outside the camera's view?</summary>
        public static bool OffScreen(Vector2 point, Vector2 cameraTopLeft, Vector2 visibleSize) =>
            point.X < cameraTopLeft.X || point.X > cameraTopLeft.X + visibleSize.X || point.Y < cameraTopLeft.Y || point.Y > cameraTopLeft.Y + visibleSize.Y;

        /// <summary>
        /// Where the edge marker for <paramref name="point"/> sits (world units): clamped inside the view by the margins,
        /// clear of the loadout cards at the bottom and of the objective panel in the top-left corner.
        /// </summary>
        public static Vector2 EdgePoint(Vector2 point, Vector2 cameraTopLeft, Vector2 visibleSize, float pixel)
        {
            float left = cameraTopLeft.X + EdgeMargin * pixel, top = cameraTopLeft.Y + EdgeMargin * pixel;
            float right = cameraTopLeft.X + visibleSize.X - EdgeMargin * pixel, bottom = cameraTopLeft.Y + visibleSize.Y - BottomMargin * pixel;
            var edge = new Vector2(MathHelper.Clamp(point.X, left, right), MathHelper.Clamp(point.Y, top, bottom));
            Vector2 local = (edge - cameraTopLeft) / pixel;
            if (PanelCorner.Contains(local.ToPoint()))
            {
                // Slide out along the edge it is on.
                if (local.X <= EdgeMargin + 1f) edge.Y = cameraTopLeft.Y + (PanelCorner.Bottom + 10f) * pixel;
                else edge.X = cameraTopLeft.X + (PanelCorner.Right + 10f) * pixel;
            }
            return edge;
        }

        public void Draw(World world)
        {
            if (_spriteBatch == null || ArenaMetaSystem.IsHomeOpen(world)) return;
            var defended = world.Query<DefendedObjectComponent>().Where(e =>
            {
                var d = world.GetComponent<DefendedObjectComponent>(e);
                return d.Active && (d.IsUnderAttack || d.Low);
            }).ToList();
            if (defended.Count == 0) return;
            CameraComponent camera = default;
            bool hasCamera = false;
            foreach (var entity in world.Query<CameraComponent>()) { camera = world.GetComponent<CameraComponent>(entity); hasCamera = true; break; }
            if (!hasCamera || camera.Zoom <= 0f) return;
            var view = RenderResolution.VirtualViewport(_graphicsDevice);
            Vector2 visible = new Vector2(view.X, view.Y) / camera.Zoom;
            float px = 1f / camera.Zoom; // one screen pixel in world units
            bool steady = ArenaImpactFeedback.ReducedFlashing(world);
            ArenaStorySystem.TryGetStory(world, out _, out var story);
            bool blinkOn = steady || MathF.Sin(story.Elapsed * MathF.Tau * 2.5f) > -.2f;

            _spriteBatch.Begin(transformMatrix: _cameraSystem.GetViewMatrix(world), samplerState: SamplerState.LinearClamp);
            foreach (var entity in defended)
            {
                var d = world.GetComponent<DefendedObjectComponent>(entity);
                Vector2 center = StoryDefense.Center(world, entity);
                Color color = d.Low ? StoryDefense.LowColor : StoryDefense.AttackColor;
                float alpha = blinkOn ? 1f : .35f;
                // Segmented ring round the object (lit segments = integrity left, the rest dim).
                int lit = (int)MathF.Ceiling(MathHelper.Clamp(d.Fraction, 0f, 1f) * RingSegments);
                for (int i = 0; i < RingSegments; i++)
                    DrawSegment(center, RingRadius, i, RingSegments, color * (i < lit ? alpha : .18f), i < lit ? 3f : 2f);

                if (!OffScreen(center, camera.Position, visible)) continue;
                Vector2 edge = EdgePoint(center, camera.Position, visible, px);
                Vector2 dir = center - edge;
                if (dir.LengthSquared() < .01f) continue;
                dir.Normalize();
                Vector2 side = new Vector2(-dir.Y, dir.X);
                float s = ArrowSize * px;
                Vector2 tip = edge + dir * s, backL = edge - dir * s * .6f + side * s * .8f, backR = edge - dir * s * .6f - side * s * .8f;
                Color arrow = color * (blinkOn ? 1f : .55f);
                DrawLine(tip, backL, arrow, 5f * px);
                DrawLine(tip, backR, arrow, 5f * px);
                DrawLine(backL, backR, arrow * .6f, 2f * px);
                DrawLabel(edge - dir * s * 1.4f, dir, $"{d.Name} {MathF.Round(d.Fraction * 100f):0}%", color, px);
            }
            _spriteBatch.End();
        }

        /// <summary>Name and integrity beside the arrow, on the screen side of it.</summary>
        private void DrawLabel(Vector2 anchor, Vector2 dir, string text, Color color, float px)
        {
            var font = Font();
            if (font == null) return;
            float scale = .8f * px;
            Vector2 size = UIFonts.Measure(font, text, scale);
            // Push the text away from the edge the arrow points to.
            Vector2 at = anchor - size * .5f - new Vector2(dir.X * size.X * .5f, dir.Y * size.Y * .9f);
            var plate = new Rectangle((int)(at.X - 4f * px), (int)(at.Y - 2f * px), (int)(size.X + 8f * px), (int)(size.Y + 4f * px));
            _spriteBatch.Draw(_pixel, plate, new Color(8, 12, 20) * .78f);
            UIFonts.DrawString(_spriteBatch, font, text, at, color, scale);
        }

        private SpriteFont Font()
        {
            if (_font != null || _fontTried || _content == null) return _font;
            _fontTried = true;
            try { _font = _content.Load<SpriteFont>("Default"); }
            catch (Microsoft.Xna.Framework.Content.ContentLoadException) { _font = null; }
            return _font;
        }

        private void DrawSegment(Vector2 center, float radius, int index, int count, Color color, float thickness, float gapShare = .3f)
        {
            float step = MathF.Tau / count;
            float a0 = -MathF.PI / 2f + index * step + step * gapShare * .5f;
            float a1 = a0 + step * (1f - gapShare);
            const int pieces = 3;
            for (int i = 0; i < pieces; i++)
            {
                float s0 = MathHelper.Lerp(a0, a1, i / (float)pieces), s1 = MathHelper.Lerp(a0, a1, (i + 1) / (float)pieces);
                DrawLine(center + new Vector2(MathF.Cos(s0), MathF.Sin(s0)) * radius, center + new Vector2(MathF.Cos(s1), MathF.Sin(s1)) * radius, color, thickness);
            }
        }

        private void DrawLine(Vector2 start, Vector2 end, Color color, float thickness)
        {
            Vector2 delta = end - start;
            if (delta.LengthSquared() < .0001f) return;
            _spriteBatch.Draw(_pixel, start, null, color, MathF.Atan2(delta.Y, delta.X), new Vector2(0f, .5f), new Vector2(delta.Length(), thickness), SpriteEffects.None, 0f);
        }
    }
}
