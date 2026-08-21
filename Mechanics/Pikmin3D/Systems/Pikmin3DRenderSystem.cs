using System;
using System.Linq;
using ECS_Base.Mechanics.Camera3D.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Pikmin3D.Components;
using ECS_Base.Mechanics.Rendering3D.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.Pikmin3D.Systems
{
    public class Pikmin3DRenderSystem
    {
        private readonly GraphicsDevice _graphicsDevice;
        private readonly BasicEffect _effect;

        public Pikmin3DRenderSystem(GraphicsDevice graphicsDevice)
        {
            _graphicsDevice = graphicsDevice;
            _effect = new BasicEffect(graphicsDevice)
            {
                VertexColorEnabled = true,
                LightingEnabled = false
            };
        }

        public void Draw(World world)
        {
            var cameraEntity = world.Query<Camera3DComponent>().FirstOrDefault();
            if (cameraEntity == null)
                return;

            var camera = world.GetComponent<Camera3DComponent>(cameraEntity);
            if (!camera.IsActive)
                return;

            _effect.View = Matrix.CreateLookAt(camera.Position, camera.Target, Vector3.Up);
            _effect.Projection = Matrix.CreatePerspectiveFieldOfView(camera.FieldOfView, _graphicsDevice.Viewport.AspectRatio, camera.NearPlane, camera.FarPlane);

            // RENDER 3D WHISTLE EXPANDING RING
            foreach (var whistleEntity in world.Query<SquadWhistleComponent>())
            {
                var whistle = world.GetComponent<SquadWhistleComponent>(whistleEntity);
                if (whistle.IsBlowing && whistle.CurrentRadius > 0.1f)
                {
                    Draw3DRing(whistle.TargetPosition, whistle.CurrentRadius, new Color(255, 230, 80));
                }
            }

            // RENDER 3D AIM RETICLE
            foreach (var reticleEntity in world.Query<AimReticle3DComponent>())
            {
                var reticle = world.GetComponent<AimReticle3DComponent>(reticleEntity);
                if (reticle.IsActive)
                {
                    Draw3DRing(reticle.Position, 0.7f, new Color(100, 220, 255));
                }
            }
        }

        private void Draw3DRing(Vector3 center, float radius, Color color)
        {
            int segments = 24;
            var vertices = new VertexPositionColor[segments + 1];

            for (int i = 0; i <= segments; i++)
            {
                float angle = (i / (float)segments) * MathHelper.TwoPi;
                Vector3 pos = center + new Vector3(MathF.Cos(angle) * radius, 0.05f, MathF.Sin(angle) * radius);
                vertices[i] = new VertexPositionColor(pos, color);
            }

            _graphicsDevice.DepthStencilState = DepthStencilState.Default;
            _effect.World = Matrix.Identity;
            _effect.DiffuseColor = Vector3.One;

            foreach (var pass in _effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                _graphicsDevice.DrawUserPrimitives(PrimitiveType.LineStrip, vertices, 0, segments);
            }
        }
    }
}
