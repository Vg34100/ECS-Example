using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Systems;
using ECS_Base.Mechanics.PixelTerrain.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.Dig.Presentation
{
    /// <summary>
    /// Props and falling rubble, over the terrain and under the darkness. A falling body is shaded by the active art
    /// style as if it were a lone piece of rock (its own distance field: CARVED gives it the lit rim of the material
    /// it came from), baked once into a texture (again only when it loses cells) and drawn at whole pixels. Props are
    /// steel struts with hazard bands and head/foot plates.
    /// </summary>
    public sealed class DigCollapseRenderSystem : System.IDisposable
    {
        /// <summary>World restarts (every Dig screen change) drop this: free the GPU objects it made (the white pixel is shared).</summary>
        public void Dispose()
        {
            _batch?.Dispose();
            foreach (var body in _bodies.Values) body.Texture?.Dispose();
            _bodies.Clear();
        }

        private const int Pad = 6;
        private static readonly Color Steel = new Color(118, 128, 148), SteelDark = new Color(58, 64, 80), SteelLight = new Color(176, 186, 206), Hazard = new Color(242, 192, 44), HazardDark = new Color(34, 28, 22);

        private readonly SpriteBatch _batch;
        private readonly CameraSystem _camera;
        private readonly Texture2D _pixel;
        private readonly Dictionary<int, (int Version, DigArtStyleKind Style, Texture2D Texture)> _bodies = new Dictionary<int, (int, DigArtStyleKind, Texture2D)>();
        private readonly HashSet<int> _alive = new HashSet<int>();
        private readonly DigTerrainField _field = new DigTerrainField();

        public DigCollapseRenderSystem(GraphicsDevice device, CameraSystem camera)
        {
            _batch = new SpriteBatch(device);
            _camera = camera;
            _pixel = ECS_Base.Mechanics.Rendering.WhitePixel.For(device);
        }

        public void Draw(World world)
        {
            if (!DigWorldUtils.TryGetWorld(world, out _, out var map)) return;
            var style = DigArtStyles.GetActive(world);
            bool begun = false;
            void Begin()
            {
                if (begun) return;
                begun = true;
                _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, transformMatrix: _camera.GetViewMatrix(world));
            }

            foreach (var e in world.Query<DigSupportComponent>())
            {
                Begin();
                DrawProp(world.GetComponent<DigSupportComponent>(e));
            }

            _alive.Clear();
            foreach (var e in world.Query<DetachedPixelBodyComponent>())
            {
                var body = world.GetComponent<DetachedPixelBodyComponent>(e);
                if (body.IsEmpty) continue;
                _alive.Add(e.Id);
                if (!_bodies.TryGetValue(e.Id, out var cached) || cached.Version != body.Version || cached.Style != style.Kind)
                {
                    cached.Texture?.Dispose();
                    cached = (body.Version, style.Kind, Bake(body, map, style));
                    _bodies[e.Id] = cached;
                }
                Begin();
                _batch.Draw(cached.Texture, new Vector2(body.TopLeft.X - Pad, body.TopLeft.Y - Pad), Color.White);
            }
            if (begun) _batch.End();

            if (_bodies.Count > _alive.Count)
            {
                var gone = new List<int>();
                foreach (var id in _bodies.Keys) if (!_alive.Contains(id)) gone.Add(id);
                foreach (var id in gone) { _bodies[id].Texture?.Dispose(); _bodies.Remove(id); }
            }
        }

        private Texture2D Bake(in DetachedPixelBodyComponent body, in DigWorldComponent map, IDigArtStyle style)
        {
            int w = body.Width + Pad * 2, h = body.Height + Pad * 2;
            var cells = new byte[w * h];
            for (int y = 0; y < body.Height; y++)
                for (int x = 0; x < body.Width; x++)
                    cells[(y + Pad) * w + x + Pad] = body.Cells[y * body.Width + x];
            _field.RebuildAll(cells, w, h);
            int originY = body.TopLeft.Y - Pad;
            var context = new DigShadeContext(cells, null, _field.Values, w, h, map.SurfaceY - originY, map.Seed);
            var pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (cells[y * w + x] != 0) pixels[y * w + x] = style.ShadeCell(context, x, y);
            var texture = new Texture2D(_batch.GraphicsDevice, w, h);
            texture.SetData(pixels);
            return texture;
        }

        private void DrawProp(in DigSupportComponent prop)
        {
            int height = prop.Bottom - prop.Top + 1;
            if (height <= 0) return;
            // Post: 3 px, lit left edge, dark right edge, yellow and black hazard bands.
            _batch.Draw(_pixel, new Rectangle(prop.X - 1, prop.Top, 1, height), SteelLight);
            _batch.Draw(_pixel, new Rectangle(prop.X, prop.Top, 1, height), Steel);
            _batch.Draw(_pixel, new Rectangle(prop.X + 1, prop.Top, 1, height), SteelDark);
            for (int y = prop.Top + 2, band = 0; y < prop.Bottom - 1; y += 3, band++)
                _batch.Draw(_pixel, new Rectangle(prop.X - 1, y, 3, 2), band % 2 == 0 ? Hazard : HazardDark);
            // Head and foot plates (the head settles a pixel right after it goes up).
            int settle = prop.Age < 0.12f ? 1 : 0;
            _batch.Draw(_pixel, new Rectangle(prop.X - 2, prop.Top + settle, 5, 1), SteelLight);
            _batch.Draw(_pixel, new Rectangle(prop.X - 2, prop.Bottom, 5, 1), SteelDark);
            // Stressed: a red pip on the post as it wears.
            if (prop.Health < Data.DigStressTable.SupportHealth)
                _batch.Draw(_pixel, new Rectangle(prop.X, prop.Top + height / 2, 1, 1), new Color(255, 80, 70));
        }
    }
}
