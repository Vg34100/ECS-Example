using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Lighting.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.Lighting.Systems
{
    /// <summary>
    /// Draws the darkness of a <see cref="DarknessComponent"/> over the world: a vertex-coloured grid laid over the visible
    /// part of the world, each vertex as dark as <see cref="LightField.DarknessAt"/> says (smooth light edges, no shader or
    /// render target). Place it in the draw order right after the world and before anything that must stay readable
    /// (telegraphs, HUD). Uses the camera's view matrix, which already includes RenderResolution.Matrix.
    /// </summary>
    public class DarknessOverlaySystem : IDisposable
    {
        private readonly GraphicsDevice _device;
        private readonly CameraSystem _camera;
        private readonly BasicEffect _effect;
        private readonly List<LightSample> _lights = new();
        private VertexPositionColor[] _vertices = Array.Empty<VertexPositionColor>();
        private short[] _indices = Array.Empty<short>();
        private int _builtColumns, _builtRows;
        private bool _loggedOn;

        public DarknessOverlaySystem(GraphicsDevice device, CameraSystem camera)
        {
            _device = device;
            _camera = camera;
            _effect = new BasicEffect(device) { VertexColorEnabled = true, TextureEnabled = false, LightingEnabled = false };
        }

        /// <summary>World restarts drop this system: free its effect.</summary>
        public void Dispose() => _effect?.Dispose();

        public void Draw(World world)
        {
            bool on = LightField.TryGetDarkness(world, out var darkness) && darkness.Darkness > 0f;
            if (on != _loggedOn && Rendering.DisplayDiagnostics.Enabled)
                Rendering.DisplayDiagnostics.Note(on ? $"darkness on ({darkness.Darkness:0.00}, viewport {_device.Viewport.Width}x{_device.Viewport.Height})" : "darkness off");
            _loggedOn = on;
            if (!on) return;
            LightField.Collect(world, _lights);

            Matrix view = _camera.GetViewMatrix(world);
            var viewport = _device.Viewport;
            Matrix inverse = Matrix.Invert(view);
            Vector2 a = Vector2.Transform(Vector2.Zero, inverse);
            Vector2 b = Vector2.Transform(new Vector2(viewport.Width, viewport.Height), inverse);
            float cell = Math.Max(2f, darkness.CellSize); // Dig uses small cells at its close zoom (Vector keeps its 24)
            float left = MathF.Floor(Math.Min(a.X, b.X) / cell) * cell - cell;
            float top = MathF.Floor(Math.Min(a.Y, b.Y) / cell) * cell - cell;
            int columns = Math.Clamp((int)MathF.Ceiling((Math.Abs(b.X - a.X) + cell * 2f) / cell) + 1, 2, 180);
            int rows = Math.Clamp((int)MathF.Ceiling((Math.Abs(b.Y - a.Y) + cell * 2f) / cell) + 1, 2, 180);
            if ((columns + 1) * (rows + 1) > short.MaxValue) return;
            EnsureGrid(columns, rows);

            Color tint = darkness.Tint;
            for (int y = 0; y <= rows; y++)
                for (int x = 0; x <= columns; x++)
                {
                    var point = new Vector2(left + x * cell, top + y * cell);
                    float alpha = LightField.DarknessAt(point, _lights, darkness);
                    // BlendState.AlphaBlend is premultiplied: scale the colour by alpha too.
                    _vertices[y * (columns + 1) + x] = new VertexPositionColor(new Vector3(point, 0f),
                        new Color((byte)(tint.R * alpha), (byte)(tint.G * alpha), (byte)(tint.B * alpha), (byte)(255 * alpha)));
                }

            _effect.World = Matrix.Identity;
            _effect.View = view;
            _effect.Projection = Matrix.CreateOrthographicOffCenter(0, viewport.Width, viewport.Height, 0, 0, -1);
            _device.BlendState = BlendState.AlphaBlend;
            _device.DepthStencilState = DepthStencilState.None;
            _device.RasterizerState = RasterizerState.CullNone;
            foreach (var pass in _effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                _device.DrawUserIndexedPrimitives(PrimitiveType.TriangleList, _vertices, 0, (columns + 1) * (rows + 1), _indices, 0, columns * rows * 2);
            }
        }

        private void EnsureGrid(int columns, int rows)
        {
            if (columns == _builtColumns && rows == _builtRows) return;
            _builtColumns = columns; _builtRows = rows;
            _vertices = new VertexPositionColor[(columns + 1) * (rows + 1)];
            _indices = new short[columns * rows * 6];
            int i = 0;
            for (int y = 0; y < rows; y++)
                for (int x = 0; x < columns; x++)
                {
                    short topLeft = (short)(y * (columns + 1) + x);
                    short topRight = (short)(topLeft + 1);
                    short bottomLeft = (short)(topLeft + columns + 1);
                    short bottomRight = (short)(bottomLeft + 1);
                    _indices[i++] = topLeft; _indices[i++] = topRight; _indices[i++] = bottomLeft;
                    _indices[i++] = topRight; _indices[i++] = bottomRight; _indices[i++] = bottomLeft;
                }
        }
    }
}
