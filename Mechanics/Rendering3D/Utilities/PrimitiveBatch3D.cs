using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Rendering3D.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.Rendering3D.Utilities
{
    public enum PrimitiveShape3D { Cube, Sphere, Cylinder }

    /// <summary>
    /// Draws flat-colored cubes, spheres and cylinders with one lit <see cref="BasicEffect"/> (sun + fill + ambient + fog).
    /// Opaque shapes draw at once; translucent ones are queued and drawn back-to-front in <see cref="End"/> without depth
    /// writes. Shared by every 3D renderer (programmer art: compose characters out of these shapes).
    /// </summary>
    public sealed class PrimitiveBatch3D : IDisposable
    {
        private readonly GraphicsDevice _device;
        private readonly BasicEffect _effect;
        private readonly (VertexBuffer Vertices, IndexBuffer Indices, int TriangleCount)[] _meshes;
        private readonly List<(PrimitiveShape3D Shape, Matrix World, Color Color, float Alpha, float Emissive, float Depth)> _translucent = new();
        private Vector3 _cameraPosition;
        private bool _begun;

        public int DrawCalls { get; private set; }

        /// <summary>Added to every draw's position (e.g. the ground height under an object drawn in local heights).</summary>
        public Vector3 Offset;

        public PrimitiveBatch3D(GraphicsDevice device)
        {
            _device = device;
            _effect = new BasicEffect(device)
            {
                LightingEnabled = true,
                PreferPerPixelLighting = true,
                VertexColorEnabled = false,
                TextureEnabled = false,
                SpecularColor = Vector3.Zero,
                SpecularPower = 1f,
            };
            _meshes = new[]
            {
                ProceduralMesh.CreateBeveledCube(device, Vector3.One),
                ProceduralMesh.CreateUVSphere(device, 0.5f, 16, 12),
                ProceduralMesh.CreateCylinder(device, 20),
            };
            ApplyEnvironment(Render3DEnvironmentComponent.Default);
        }

        public void Dispose()
        {
            _effect.Dispose();
            foreach (var mesh in _meshes)
            {
                mesh.Vertices?.Dispose();
                mesh.Indices?.Dispose();
            }
        }

        public void ApplyEnvironment(Render3DEnvironmentComponent env)
        {
            _effect.DirectionalLight0.Enabled = true;
            _effect.DirectionalLight0.Direction = Vector3.Normalize(env.SunDirection == Vector3.Zero ? new Vector3(-.5f, -1f, -.4f) : env.SunDirection);
            _effect.DirectionalLight0.DiffuseColor = env.SunColor.ToVector3();
            _effect.DirectionalLight0.SpecularColor = Vector3.Zero;
            _effect.DirectionalLight1.Enabled = true;
            _effect.DirectionalLight1.Direction = -_effect.DirectionalLight0.Direction;
            _effect.DirectionalLight1.DiffuseColor = env.FillColor.ToVector3();
            _effect.DirectionalLight1.SpecularColor = Vector3.Zero;
            _effect.DirectionalLight2.Enabled = false;
            _effect.AmbientLightColor = env.AmbientColor.ToVector3();
            _effect.FogEnabled = env.FogEnd > env.FogStart;
            _effect.FogColor = env.FogColor.ToVector3();
            _effect.FogStart = env.FogStart;
            _effect.FogEnd = env.FogEnd;
        }

        public void Begin(Matrix view, Matrix projection, Vector3 cameraPosition)
        {
            _effect.View = view;
            _effect.Projection = projection;
            _cameraPosition = cameraPosition;
            _device.RasterizerState = RasterizerState.CullNone;
            _device.DepthStencilState = DepthStencilState.Default;
            _device.BlendState = BlendState.Opaque;
            _translucent.Clear();
            DrawCalls = 0;
            _begun = true;
        }

        public void Cube(Vector3 center, Vector3 size, Color color, float yaw = 0f, float alpha = 1f, float emissive = 0f) =>
            Draw(PrimitiveShape3D.Cube, Matrix.CreateScale(size) * Matrix.CreateRotationY(yaw) * Matrix.CreateTranslation(center), color, alpha, emissive);

        public void Sphere(Vector3 center, Vector3 size, Color color, float yaw = 0f, float alpha = 1f, float emissive = 0f) =>
            Draw(PrimitiveShape3D.Sphere, Matrix.CreateScale(size) * Matrix.CreateRotationY(yaw) * Matrix.CreateTranslation(center), color, alpha, emissive);

        public void Cylinder(Vector3 center, Vector3 size, Color color, float yaw = 0f, float alpha = 1f, float emissive = 0f) =>
            Draw(PrimitiveShape3D.Cylinder, Matrix.CreateScale(size) * Matrix.CreateRotationY(yaw) * Matrix.CreateTranslation(center), color, alpha, emissive);

        /// <summary>A soft dark disc on the ground under an object (reads height and position in 3D).</summary>
        public void Shadow(Vector3 groundPoint, float radius, float alpha = .28f) =>
            Draw(PrimitiveShape3D.Cylinder, Matrix.CreateScale(radius * 2f, .01f, radius * 2f) * Matrix.CreateTranslation(groundPoint.X, groundPoint.Y + .015f, groundPoint.Z),
                Color.Black, alpha, 0f);

        /// <summary>A thin box from <paramref name="a"/> to <paramref name="b"/> (legs, antennae, beams).</summary>
        public void Segment(Vector3 a, Vector3 b, float thickness, Color color, float alpha = 1f, float emissive = 0f)
        {
            Vector3 d = b - a;
            float length = d.Length();
            if (length < 1e-4f) return;
            Vector3 dir = d / length;
            Vector3 up = MathF.Abs(dir.Y) > .95f ? Vector3.Forward : Vector3.Up;
            Matrix basis = Matrix.CreateWorld(Vector3.Zero, dir, up); // forward (-Z) along dir
            Matrix world = Matrix.CreateScale(thickness, thickness, length) * basis * Matrix.CreateTranslation((a + b) * .5f);
            Draw(PrimitiveShape3D.Cube, world, color, alpha, emissive);
        }

        public void Draw(PrimitiveShape3D shape, Matrix world, Color color, float alpha = 1f, float emissive = 0f)
        {
            if (!_begun) throw new InvalidOperationException("Begin first.");
            if (alpha <= 0f) return;
            if (Offset != Vector3.Zero) world.Translation += Offset;
            if (alpha < .999f)
            {
                float depth = Vector3.DistanceSquared(world.Translation, _cameraPosition);
                _translucent.Add((shape, world, color, alpha, emissive, depth));
                return;
            }
            DrawNow(shape, world, color, 1f, emissive);
        }

        public void End()
        {
            if (!_begun) return;
            if (_translucent.Count > 0)
            {
                _translucent.Sort((x, y) => y.Depth.CompareTo(x.Depth));
                _device.BlendState = BlendState.AlphaBlend;
                _device.DepthStencilState = DepthStencilState.DepthRead;
                foreach (var t in _translucent) DrawNow(t.Shape, t.World, t.Color, t.Alpha, t.Emissive);
                _translucent.Clear();
                _device.BlendState = BlendState.Opaque;
                _device.DepthStencilState = DepthStencilState.Default;
            }
            _begun = false;
        }

        private void DrawNow(PrimitiveShape3D shape, Matrix world, Color color, float alpha, float emissive)
        {
            var mesh = _meshes[(int)shape];
            _effect.World = world;
            var c = color.ToVector3();
            _effect.DiffuseColor = c;
            _effect.EmissiveColor = c * MathHelper.Clamp(emissive, 0f, 1f);
            _effect.Alpha = alpha;
            _device.SetVertexBuffer(mesh.Vertices);
            _device.Indices = mesh.Indices;
            foreach (var pass in _effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                _device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, mesh.TriangleCount);
            }
            DrawCalls++;
        }
    }
}
