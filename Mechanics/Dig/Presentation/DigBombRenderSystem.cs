using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Dig.Systems;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.Dig.Presentation
{
    /// <summary>
    /// Bomb readability, over the darkness (world space, whole pixels, segmented pips rather than lines):
    /// while BOMB is held, the throw arc as a pip every few frames and the blast radius as a ring of pips where it
    /// will blow; a live bomb shows its blast ring for the end of its fuse, blinking faster as it runs out; ore
    /// nuggets a blast knocked loose (with a twinkle); and rock a bomb brought down flickers its outline while it
    /// cracks, before it drops.
    /// </summary>
    public sealed class DigBombRenderSystem : System.IDisposable
    {
        /// <summary>World restarts (every Dig screen change) drop this: free the GPU objects it made (the white pixel is shared).</summary>
        public void Dispose()
        {
            _batch?.Dispose();
        }

        private static readonly Color Arc = new Color(255, 240, 190), Ring = new Color(255, 84, 64), Crack = new Color(255, 226, 180);
        private readonly SpriteBatch _batch;
        private readonly CameraSystem _camera;
        private readonly Texture2D _pixel;
        private readonly List<Vector2> _path = new List<Vector2>(128);
        private readonly HashSet<int> _cells = new HashSet<int>();
        private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();

        public DigBombRenderSystem(GraphicsDevice device, CameraSystem camera)
        {
            _batch = new SpriteBatch(device);
            _camera = camera;
            _pixel = ECS_Base.Mechanics.Rendering.WhitePixel.For(device);
        }

        public void Draw(World world)
        {
            if (DigFlowSystem.BlocksGameplay(world) || !DigWorldUtils.TryGetWorld(world, out _, out var map)) return;
            float time = (float)_clock.Elapsed.TotalSeconds;
            bool begun = false;
            void Begin()
            {
                if (begun) return;
                begun = true;
                _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, transformMatrix: _camera.GetViewMatrix(world));
            }

            // Rock a bomb brought down: the slab's outline flickers while it cracks.
            if (DigCollapse.TryGetState(world, out var state) && state.Pending.Count > 0)
                foreach (var group in state.Pending)
                {
                    if (!group.FromBlast || group.Cells.Count == 0) continue;
                    float p = group.Progress(state.Time);
                    if (((int)(time * (8f + 14f * p))) % 2 == 1) continue;
                    Begin();
                    _cells.Clear();
                    foreach (int i in group.Cells) _cells.Add(i);
                    int W = map.Width;
                    var color = Crack * (0.45f + 0.5f * p);
                    foreach (int i in group.Cells)
                    {
                        int x = i % W;
                        bool edge = !_cells.Contains(i + W) || !_cells.Contains(i - W) || x == 0 || x == W - 1 || !_cells.Contains(i - 1) || !_cells.Contains(i + 1);
                        if (edge) Pip(x, i / W, color);
                    }
                }

            // Aim preview while BOMB is held.
            foreach (var e in world.Query<DigPlayerComponent, PositionComponent, ColliderComponent>())
            {
                var player = world.GetComponent<DigPlayerComponent>(e);
                if (!player.BombAiming || player.Bombs <= 0) break;
                if (world.TryGetComponent<StatsComponent>(e, out var stats) && (stats.IsDead || stats.Health <= 0f)) break;
                _path.Clear();
                var end = DigPlayerSystem.PredictThrow(map, world.GetComponent<PositionComponent>(e), world.GetComponent<ColliderComponent>(e), player, _path);
                Begin();
                // A 2x2 pip every 4 frames, stopping where the bomb comes to rest (no pile of pips on one spot).
                Vector2 last = new Vector2(float.MinValue);
                for (int k = 4; k < _path.Count; k += 4)
                {
                    if (Vector2.DistanceSquared(_path[k], last) < 9f) continue;
                    last = _path[k];
                    _batch.Draw(_pixel, new Rectangle((int)_path[k].X, (int)_path[k].Y, 2, 2), Arc);
                }
                RingPips(end, player.BombRadius, Ring);
                _batch.Draw(_pixel, new Rectangle((int)end.X - 1, (int)end.Y - 1, 2, 2), Ring);
                break;
            }

            // Live bombs: the blast ring for the end of the fuse.
            foreach (var e in world.Query<DigBombComponent, PositionComponent>())
            {
                var bomb = world.GetComponent<DigBombComponent>(e);
                if (bomb.Fuse > DigToolTuning.BombRingFuse) continue;
                float p = 1f - bomb.Fuse / DigToolTuning.BombRingFuse;
                if (((int)(time * (6f + 18f * p))) % 2 == 1) continue;
                Begin();
                var center = world.GetComponent<PositionComponent>(e).Value + new Vector2(DigBlast.BombSize / 2f, DigBlast.BombSize / 2f);
                RingPips(center, bomb.Radius, Ring * (0.6f + 0.4f * p));
            }

            // Ore nuggets.
            foreach (var e in world.Query<DigOreNuggetComponent, PositionComponent>())
            {
                var n = world.GetComponent<DigOreNuggetComponent>(e);
                var pos = world.GetComponent<PositionComponent>(e).Value;
                int x = (int)MathF.Floor(pos.X), y = (int)MathF.Floor(pos.Y);
                var c = DigBlast.NuggetColor(n.Cell);
                Begin();
                _batch.Draw(_pixel, new Rectangle(x, y, 2, 2), c);
                if (MathF.Sin(time * 5f + x * 0.7f + y * 0.3f) > 0.6f) Pip(x, y, Color.White);
            }

            if (begun) _batch.End();
        }

        private void Pip(int x, int y, Color color) => _batch.Draw(_pixel, new Rectangle(x, y, 1, 1), color);

        /// <summary>The blast radius as separate pips (about one every 3 px of circumference: a dashed circle).</summary>
        private void RingPips(Vector2 center, int radius, Color color)
        {
            int count = Math.Max(12, (int)(MathF.PI * 2f * radius / 3f));
            for (int k = 0; k < count; k++)
            {
                float a = k * MathF.PI * 2f / count;
                Pip((int)MathF.Round(center.X + MathF.Cos(a) * radius), (int)MathF.Round(center.Y + MathF.Sin(a) * radius), color);
            }
        }
    }
}
