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
    public class CozyRenderSystem
    {
        private readonly GraphicsDevice _graphicsDevice;
        private readonly BasicEffect _toonEffect;
        private readonly SpriteBatch _spriteBatch;

        private (VertexBuffer Vertices, IndexBuffer Indices, int TriangleCount) _beveledCubeMesh;
        private (VertexBuffer Vertices, IndexBuffer Indices, int TriangleCount) _uvSphereMesh;

        private RenderTarget2D _sceneRenderTarget;
        private Texture2D _vignetteTexture;

        public CozyRenderSystem(GraphicsDevice graphicsDevice)
        {
            _graphicsDevice = graphicsDevice;
            _toonEffect = new BasicEffect(graphicsDevice)
            {
                LightingEnabled = true,
                PreferPerPixelLighting = true,
                VertexColorEnabled = false,
                TextureEnabled = false
            };

            // Configure Warm Cozy Toon Sunlight & Cool Ambient Lighting
            _toonEffect.DirectionalLight0.Enabled = true;
            _toonEffect.DirectionalLight0.Direction = Vector3.Normalize(new Vector3(-0.4f, -0.9f, -0.5f));
            _toonEffect.DirectionalLight0.DiffuseColor = new Vector3(1.0f, 0.93f, 0.78f); // Golden sunlight
            _toonEffect.DirectionalLight0.SpecularColor = new Vector3(0.4f, 0.35f, 0.25f);

            _toonEffect.AmbientLightColor = new Vector3(0.45f, 0.52f, 0.65f); // Soft cool ambient sky tint

            _spriteBatch = new SpriteBatch(graphicsDevice);

            // Build Procedural Primitives
            _beveledCubeMesh = ProceduralMesh.CreateBeveledCube(graphicsDevice, Vector3.One, 0.08f);
            _uvSphereMesh = ProceduralMesh.CreateUVSphere(graphicsDevice, 0.5f, 18, 18);

            RecreateRenderTarget();
            CreateVignetteTexture();
        }

        private void RecreateRenderTarget()
        {
            int width = Math.Max(1, _graphicsDevice.Viewport.Width);
            int height = Math.Max(1, _graphicsDevice.Viewport.Height);
            _sceneRenderTarget = new RenderTarget2D(_graphicsDevice, width, height, false, SurfaceFormat.Color, DepthFormat.Depth24);
        }

        private void CreateVignetteTexture()
        {
            int size = 128;
            _vignetteTexture = new Texture2D(_graphicsDevice, size, size);
            Color[] pixels = new Color[size * size];

            float halfSize = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - halfSize) / halfSize;
                    float dy = (y - halfSize) / halfSize;
                    float dist = MathF.Sqrt(dx * dx + dy * dy);
                    float alpha = MathHelper.Clamp((dist - 0.45f) * 1.8f, 0f, 0.85f);
                    pixels[y * size + x] = new Color(0f, 0f, 0f, alpha);
                }
            }
            _vignetteTexture.SetData(pixels);
        }

        public void Draw(World world)
        {
            var cameraEntity = world.Query<Camera3DComponent>().FirstOrDefault();
            if (cameraEntity == null) return;

            var camera = world.GetComponent<Camera3DComponent>(cameraEntity);
            if (!camera.IsActive) return;

            if (_sceneRenderTarget.Width != _graphicsDevice.Viewport.Width || _sceneRenderTarget.Height != _graphicsDevice.Viewport.Height)
            {
                RecreateRenderTarget();
            }

            // 1. RENDER 3D SCENE TO OFFSCREEN RENDERTARGET
            _graphicsDevice.SetRenderTarget(_sceneRenderTarget);
            _graphicsDevice.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, new Color(175, 215, 240), 1.0f, 0); // Pastel Sky Blue

            _graphicsDevice.RasterizerState = RasterizerState.CullCounterClockwise;
            _graphicsDevice.DepthStencilState = DepthStencilState.Default;

            Matrix view = Matrix.CreateLookAt(camera.Position, camera.Target, Vector3.Up);
            Matrix projection = Matrix.CreatePerspectiveFieldOfView(camera.FieldOfView, _graphicsDevice.Viewport.AspectRatio, camera.NearPlane, camera.FarPlane);

            _toonEffect.View = view;
            _toonEffect.Projection = projection;

            foreach (var entity in world.Query<Transform3DComponent, Primitive3DComponent>())
            {
                var transform = world.GetComponent<Transform3DComponent>(entity);
                var primitive = world.GetComponent<Primitive3DComponent>(entity);

                Matrix worldMatrix = Matrix.CreateScale(primitive.Size) *
                                     Matrix.CreateRotationX(transform.Rotation.X) *
                                     Matrix.CreateRotationY(transform.Rotation.Y) *
                                     Matrix.CreateRotationZ(transform.Rotation.Z) *
                                     Matrix.CreateTranslation(transform.Position);

                _toonEffect.World = worldMatrix;

                // Vertical Height Gradient Modulation
                float heightFactor = MathHelper.Clamp((transform.Position.Y + 2f) / 8f, 0.7f, 1.25f);
                Color gradientColor = new Color(
                    (byte)MathHelper.Clamp(primitive.Color.R * heightFactor, 0, 255),
                    (byte)MathHelper.Clamp(primitive.Color.G * heightFactor, 0, 255),
                    (byte)MathHelper.Clamp(primitive.Color.B * heightFactor, 0, 255),
                    primitive.Color.A);

                _toonEffect.DiffuseColor = gradientColor.ToVector3();

                // Select Mesh: Sphere for Minions/Reticles, Beveled Cube for Terrain/Structures
                bool isSphere = world.HasComponent<MinionComponent>(entity) || world.HasComponent<AimReticle3DComponent>(entity);
                var mesh = isSphere ? _uvSphereMesh : _beveledCubeMesh;

                _graphicsDevice.SetVertexBuffer(mesh.Vertices);
                _graphicsDevice.Indices = mesh.Indices;

                foreach (var pass in _toonEffect.CurrentTechnique.Passes)
                {
                    pass.Apply();
                    _graphicsDevice.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, mesh.TriangleCount);
                }
            }

            // 2. POST-PROCESSING PRESENTATION PASS (Tilt-Shift Diorama & Vignette)
            _graphicsDevice.SetRenderTarget(null);
            _graphicsDevice.Clear(Color.Black);

            _spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);

            // Draw RenderTarget Scene
            Rectangle screenRect = new Rectangle(0, 0, _graphicsDevice.Viewport.Width, _graphicsDevice.Viewport.Height);
            _spriteBatch.Draw(_sceneRenderTarget, screenRect, Color.White);

            // Tilt-Shift Miniature Diorama Blur Simulation (Top & Bottom subtle blur stripes)
            int blurStripHeight = (int)(_graphicsDevice.Viewport.Height * 0.18f);
            Rectangle topStrip = new Rectangle(0, 0, _graphicsDevice.Viewport.Width, blurStripHeight);
            Rectangle bottomStrip = new Rectangle(0, _graphicsDevice.Viewport.Height - blurStripHeight, _graphicsDevice.Viewport.Width, blurStripHeight);

            Color blurColor = new Color(255, 255, 255, 110);
            _spriteBatch.Draw(_sceneRenderTarget, topStrip, topStrip, blurColor);
            _spriteBatch.Draw(_sceneRenderTarget, bottomStrip, bottomStrip, blurColor);

            // Vignette Frame Overlay
            if (_vignetteTexture != null)
            {
                _spriteBatch.Draw(_vignetteTexture, screenRect, Color.White * 0.65f);
            }

            _spriteBatch.End();
        }
    }
}
