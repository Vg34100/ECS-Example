using System.Linq;
using ECS_Base.Mechanics.Camera3D.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Rendering3D.Components;
using ECS_Base.Mechanics.Rendering3D.Utilities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.Rendering3D.Systems
{
    /// <summary>
    /// Draws every <see cref="Transform3DComponent"/> + <see cref="Primitive3DComponent"/> entity with the shared
    /// <see cref="PrimitiveBatch3D"/> (shape from <see cref="Primitive3DComponent.Type"/>), lit and fogged by the world's
    /// <see cref="Render3DEnvironmentComponent"/>. Games with their own look draw through the batch themselves.
    /// </summary>
    public class CozyRenderSystem : System.IDisposable
    {
        private readonly GraphicsDevice _graphicsDevice;
        private readonly PrimitiveBatch3D _batch;

        public CozyRenderSystem(GraphicsDevice graphicsDevice)
        {
            _graphicsDevice = graphicsDevice;
            _batch = new PrimitiveBatch3D(graphicsDevice);
        }

        public void Dispose() => _batch.Dispose();

        public void Draw(World world)
        {
            var cameraEntity = world.Query<Camera3DComponent>().FirstOrDefault();
            if (cameraEntity == null) return;
            var camera = world.GetComponent<Camera3DComponent>(cameraEntity);
            if (!camera.IsActive) return;

            var env = Render3DEnvironmentComponent.Find(world);
            _graphicsDevice.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, env.SkyColor, 1.0f, 0);
            _batch.ApplyEnvironment(env);
            _batch.Begin(camera.ViewMatrix, camera.ProjectionMatrix(_graphicsDevice.Viewport.AspectRatio), camera.Position);

            foreach (var entity in world.Query<Primitive3DComponent>())
            {
                if (!world.TryGetComponent<Transform3DComponent>(entity, out var transform)) continue;
                var primitive = world.GetComponent<Primitive3DComponent>(entity);
                Matrix worldMatrix = Matrix.CreateScale(primitive.Size) *
                                     Matrix.CreateRotationX(transform.Rotation.X) *
                                     Matrix.CreateRotationY(transform.Rotation.Y) *
                                     Matrix.CreateRotationZ(transform.Rotation.Z) *
                                     Matrix.CreateTranslation(transform.Position);
                var shape = primitive.Type switch
                {
                    Primitive3DType.Sphere => PrimitiveShape3D.Sphere,
                    Primitive3DType.Cylinder => PrimitiveShape3D.Cylinder,
                    _ => PrimitiveShape3D.Cube,
                };
                _batch.Draw(shape, worldMatrix, primitive.Color, 1f - primitive.Transparency, primitive.Emissive);
            }
            _batch.End();
        }
    }
}
