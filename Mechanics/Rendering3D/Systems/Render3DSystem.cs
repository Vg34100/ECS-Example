using ECS_Base.Mechanics.Camera3D.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Rendering3D.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System.Linq;

namespace ECS_Base.Mechanics.Rendering3D.Systems
{
    public class Render3DSystem : System.IDisposable
    {
        /// <summary>World restarts drop this system: free the GPU objects it made (the white pixel is shared).</summary>
        public void Dispose()
        {
            _effect?.Dispose();
            _cubeVertexBuffer?.Dispose();
            _cubeIndexBuffer?.Dispose();
        }

        private readonly GraphicsDevice _graphicsDevice;
        private readonly BasicEffect _effect;
        private readonly VertexBuffer _cubeVertexBuffer;
        private readonly IndexBuffer _cubeIndexBuffer;

        public Render3DSystem(GraphicsDevice graphicsDevice)
        {
            _graphicsDevice = graphicsDevice;
            _effect = new BasicEffect(graphicsDevice)
            {
                VertexColorEnabled = true,
                LightingEnabled = false
            };

            (_cubeVertexBuffer, _cubeIndexBuffer) = CreateCubeBuffers(graphicsDevice);
        }

        public void Draw(World world)
        {
            var cameraEntity = world.Query<Camera3DComponent>().FirstOrDefault();
            if (cameraEntity == null)
                return;

            var camera = world.GetComponent<Camera3DComponent>(cameraEntity);
            if (!camera.IsActive)
                return;

            _graphicsDevice.DepthStencilState = DepthStencilState.Default;
            _graphicsDevice.BlendState = BlendState.Opaque;
            _graphicsDevice.RasterizerState = RasterizerState.CullCounterClockwise;

            _effect.View = Matrix.CreateLookAt(camera.Position, camera.Target, Vector3.Up);
            _effect.Projection = Matrix.CreatePerspectiveFieldOfView(camera.FieldOfView, _graphicsDevice.Viewport.AspectRatio, camera.NearPlane, camera.FarPlane);

            _graphicsDevice.SetVertexBuffer(_cubeVertexBuffer);
            _graphicsDevice.Indices = _cubeIndexBuffer;

            foreach (var entity in world.Query<Transform3DComponent, Primitive3DComponent>())
            {
                var transform = world.GetComponent<Transform3DComponent>(entity);
                var primitive = world.GetComponent<Primitive3DComponent>(entity);
                if (primitive.Type != Primitive3DType.Cube)
                    continue;

                _effect.World = Matrix.CreateScale(primitive.Size) * transform.WorldMatrix;
                _effect.DiffuseColor = primitive.Color.ToVector3();
                _effect.Alpha = primitive.Color.A / 255f;

                foreach (var pass in _effect.CurrentTechnique.Passes)
                {
                    pass.Apply();
                    _graphicsDevice.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, _cubeIndexBuffer.IndexCount / 3);
                }
            }
        }

        private static (VertexBuffer vertexBuffer, IndexBuffer indexBuffer) CreateCubeBuffers(GraphicsDevice graphicsDevice)
        {
            var vertices = new[]
            {
                new VertexPositionColor(new Vector3(-0.5f, -0.5f, -0.5f), Color.White),
                new VertexPositionColor(new Vector3( 0.5f, -0.5f, -0.5f), Color.White),
                new VertexPositionColor(new Vector3( 0.5f,  0.5f, -0.5f), Color.White),
                new VertexPositionColor(new Vector3(-0.5f,  0.5f, -0.5f), Color.White),
                new VertexPositionColor(new Vector3(-0.5f, -0.5f,  0.5f), Color.White),
                new VertexPositionColor(new Vector3( 0.5f, -0.5f,  0.5f), Color.White),
                new VertexPositionColor(new Vector3( 0.5f,  0.5f,  0.5f), Color.White),
                new VertexPositionColor(new Vector3(-0.5f,  0.5f,  0.5f), Color.White),
            };

            short[] indices =
            {
                0,1,2, 0,2,3,
                1,5,6, 1,6,2,
                5,4,7, 5,7,6,
                4,0,3, 4,3,7,
                3,2,6, 3,6,7,
                4,5,1, 4,1,0
            };

            var vb = new VertexBuffer(graphicsDevice, typeof(VertexPositionColor), vertices.Length, BufferUsage.WriteOnly);
            vb.SetData(vertices);
            var ib = new IndexBuffer(graphicsDevice, IndexElementSize.SixteenBits, indices.Length, BufferUsage.WriteOnly);
            ib.SetData(indices);
            return (vb, ib);
        }
    }
}
