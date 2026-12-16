using System;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>
    /// Cracks on cells that took dig damage but have not broken (DigWorldComponent.CellDamage): the more broken, the
    /// more pixels go dark, in a fixed per-cell pattern so cracks grow instead of flickering. Walks only the damaged
    /// cell list (never the map) and only draws what is on screen. Under the darkness overlay.
    /// </summary>
    public class DigCrackOverlaySystem : System.IDisposable
    {
        /// <summary>World restarts (every Dig screen change) drop this: free the GPU objects it made (the white pixel is shared).</summary>
        public void Dispose()
        {
            _batch?.Dispose();
        }

        private readonly SpriteBatch _batch;
        private readonly CameraSystem _camera;
        private readonly Texture2D _pixel;

        public DigCrackOverlaySystem(GraphicsDevice device, CameraSystem camera)
        {
            _batch = new SpriteBatch(device);
            _camera = camera;
            _pixel = ECS_Base.Mechanics.Rendering.WhitePixel.For(device);
        }

        public void Draw(World world)
        {
            if (!DigWorldUtils.TryGetWorld(world, out _, out var map))
                return;
            DigCollapse.TryGetState(world, out var collapse);
            bool stress = collapse != null && collapse.LoadBearing && collapse.Pending.Count > 0;
            bool hasDamage = map.DamagedCells != null && map.DamagedCells.Count > 0 && map.CellDamage != null;
            if (!stress && !hasDamage)
                return;

            // Visible world rectangle (generous: shake and kick).
            var view = new Rectangle(0, 0, map.Width, map.Height);
            foreach (var e in world.Query<CameraComponent>())
            {
                var cam = world.GetComponent<CameraComponent>(e);
                float zoom = Math.Max(0.05f, cam.Zoom);
                view = new Rectangle((int)cam.Position.X - 8, (int)cam.Position.Y - 8, (int)(Game1.VirtualWidth / zoom) + 16, (int)(Game1.VirtualHeight / zoom) + 16);
                break;
            }

            bool begun = false;
            if (stress)
                DrawStress(world, map, collapse, view, ref begun);
            if (hasDamage)
            foreach (int index in map.DamagedCells)
            {
                int damage = map.CellDamage[index];
                if (damage == 0) continue;
                int x = index % map.Width, y = index / map.Width;
                if (!view.Contains(x, y)) continue;
                var cell = (DigCellType)map.Cells[index];
                int toughness = DigMaterials.Toughness(cell);
                if (toughness <= 0) continue;
                float broken = MathHelper.Clamp(damage / (float)toughness, 0f, 1f);
                if (!begun)
                {
                    _batch.Begin(SpriteSortMode.Deferred, BlendState.NonPremultiplied, SamplerState.PointClamp, transformMatrix: _camera.GetViewMatrix(world));
                    begun = true;
                }
                // Every damaged cell dims a little; a growing share of them turn into dark crack pixels, light chips beside.
                float pattern = Hash(x, y);
                Color color = pattern < broken * 0.75f ? new Color(10, 8, 12, 210)
                    : pattern > 1f - broken * 0.2f ? new Color(255, 245, 230, 70)
                    : new Color(0, 0, 0, (int)(40 + 70 * broken));
                _batch.Draw(_pixel, new Rectangle(x, y, 1, 1), color);
            }
            if (begun) _batch.End();
        }

        /// <summary>
        /// LOAD-BEARING telegraph: rock that is going to fall cracks first. The cracks spread from the group's underside
        /// upward and thicken as its warning runs out; light chips flake off near the end.
        /// </summary>
        private void DrawStress(World world, in DigWorldComponent map, DigCollapseState collapse, Rectangle view, ref bool begun)
        {
            int W = map.Width;
            foreach (var group in collapse.Pending)
            {
                if (group.Loose || group.Cells.Count == 0) continue;
                float p = group.Progress(collapse.Time);
                int bottom = 0, top = int.MaxValue;
                foreach (int i in group.Cells) { int y = i / W; if (y > bottom) bottom = y; if (y < top) top = y; }
                float span = Math.Max(1, bottom - top + 1);
                foreach (int index in group.Cells)
                {
                    int x = index % W, y = index / W;
                    if (!view.Contains(x, y) || map.Cells[index] == 0) continue;
                    float fromBottom = (bottom - y) / span; // 0 underside .. 1 top
                    float reach = 0.15f + p * 1.1f;         // the crack front climbs as the warning runs out
                    if (fromBottom > reach) continue;
                    float pattern = Hash(x * 3 + 1, y * 5 + 7);
                    Color color;
                    if (pattern < 0.12f + 0.45f * p) color = new Color(8, 6, 10, 225);
                    else if (p > 0.6f && pattern > 0.93f) color = new Color(255, 236, 210, 110);
                    else if (pattern < 0.3f + 0.3f * p) color = new Color(0, 0, 0, (int)(50 + 80 * p));
                    else continue;
                    if (!begun)
                    {
                        _batch.Begin(SpriteSortMode.Deferred, BlendState.NonPremultiplied, SamplerState.PointClamp, transformMatrix: _camera.GetViewMatrix(world));
                        begun = true;
                    }
                    _batch.Draw(_pixel, new Rectangle(x, y, 1, 1), color);
                }
            }
        }

        private static float Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 73856093) ^ (uint)(y * 19349663);
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                return (h & 0xFFFF) / 65535f;
            }
        }
    }
}
