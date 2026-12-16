using System;
using System.Linq;
using ECS_Base.Mechanics.Camera3D.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Pikmin3D.Components;
using ECS_Base.Mechanics.Rendering3D.Components;
using ECS_Base.Mechanics.Rendering3D.Utilities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.Rendering3D.Systems
{
    public class CozyRenderSystem : System.IDisposable
    {
        /// <summary>World restarts drop this system: free the GPU objects it made (the white pixel is shared).</summary>
        public void Dispose()
        {
            _effect?.Dispose();
            _cubeMesh.Vertices?.Dispose();
            _cubeMesh.Indices?.Dispose();
            _sphereMesh.Vertices?.Dispose();
            _sphereMesh.Indices?.Dispose();
        }

        private readonly GraphicsDevice _graphicsDevice;
        private readonly BasicEffect _effect;

        private (VertexBuffer Vertices, IndexBuffer Indices, int TriangleCount) _cubeMesh;
        private (VertexBuffer Vertices, IndexBuffer Indices, int TriangleCount) _sphereMesh;

        public CozyRenderSystem(GraphicsDevice graphicsDevice)
        {
            _graphicsDevice = graphicsDevice;
            _effect = new BasicEffect(graphicsDevice)
            {
                LightingEnabled = true,
                PreferPerPixelLighting = true,
                VertexColorEnabled = false,
                TextureEnabled = false,
                SpecularColor = Vector3.Zero,
                SpecularPower = 1f
            };

            // Main Directional Sun Light (Pointing DOWN from Sky)
            _effect.DirectionalLight0.Enabled = true;
            _effect.DirectionalLight0.Direction = Vector3.Normalize(new Vector3(-0.5f, -1.0f, -0.5f));
            _effect.DirectionalLight0.DiffuseColor = new Vector3(1.0f, 0.96f, 0.88f);
            _effect.DirectionalLight0.SpecularColor = Vector3.Zero;

            // Fill Light (Pointing UP from Ground/Sky fill)
            _effect.DirectionalLight1.Enabled = true;
            _effect.DirectionalLight1.Direction = Vector3.Normalize(new Vector3(0.5f, 1.0f, 0.5f));
            _effect.DirectionalLight1.DiffuseColor = new Vector3(0.45f, 0.50f, 0.60f);
            _effect.DirectionalLight1.SpecularColor = Vector3.Zero;

            // Ambient Light (Bright Soft Ambient)
            _effect.AmbientLightColor = new Vector3(0.45f, 0.48f, 0.55f);

            // Build Procedural Meshes
            _cubeMesh = ProceduralMesh.CreateBeveledCube(graphicsDevice, Vector3.One);
            _sphereMesh = ProceduralMesh.CreateUVSphere(graphicsDevice, 0.5f, 18, 18);
        }

        public void Draw(World world)
        {
            var cameraEntity = world.Query<Camera3DComponent>().FirstOrDefault();
            if (cameraEntity == null) return;

            var camera = world.GetComponent<Camera3DComponent>(cameraEntity);
            if (!camera.IsActive) return;

            // Clear Screen to Fresh Sky Blue
            _graphicsDevice.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, new Color(135, 205, 250), 1.0f, 0);

            // CullNone ensures all geometry faces render solid from any angle
            _graphicsDevice.RasterizerState = RasterizerState.CullNone;
            _graphicsDevice.DepthStencilState = DepthStencilState.Default;

            Matrix view = Matrix.CreateLookAt(camera.Position, camera.Target, Vector3.Up);
            Matrix projection = Matrix.CreatePerspectiveFieldOfView(camera.FieldOfView, _graphicsDevice.Viewport.AspectRatio, camera.NearPlane, camera.FarPlane);

            _effect.View = view;
            _effect.Projection = projection;

            foreach (var entity in world.Query<Transform3DComponent, Primitive3DComponent>())
            {
                var transform = world.GetComponent<Transform3DComponent>(entity);
                var primitive = world.GetComponent<Primitive3DComponent>(entity);

                Matrix worldMatrix = Matrix.CreateScale(primitive.Size) *
                                     Matrix.CreateRotationX(transform.Rotation.X) *
                                     Matrix.CreateRotationY(transform.Rotation.Y) *
                                     Matrix.CreateRotationZ(transform.Rotation.Z) *
                                     Matrix.CreateTranslation(transform.Position);

                _effect.World = worldMatrix;
                _effect.DiffuseColor = primitive.Color.ToVector3();

                // Select Mesh: Sphere for Minions/Reticles, Cube for Terrain/Structures
                bool isSphere = world.HasComponent<MinionComponent>(entity) || world.HasComponent<AimReticle3DComponent>(entity);
                var mesh = isSphere ? _sphereMesh : _cubeMesh;

                _graphicsDevice.SetVertexBuffer(mesh.Vertices);
                _graphicsDevice.Indices = mesh.Indices;

                foreach (var pass in _effect.CurrentTechnique.Passes)
                {
                    pass.Apply();
                    _graphicsDevice.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, mesh.TriangleCount);
                }
            }
        }
    }
}
