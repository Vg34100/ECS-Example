using System.Linq;
using ECS_Base.Mechanics.Camera3D.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Rendering3D.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.Camera3D.Systems
{
    public class Camera3DSystem
    {
        public void Update(World world, float deltaTime)
        {
            var keyboard = Keyboard.GetState();
            var gamePad = GamePad.GetState(PlayerIndex.One);

            foreach (var entity in world.Query<Camera3DComponent>())
            {
                var camera = world.GetComponent<Camera3DComponent>(entity);
                if (!camera.IsActive)
                    continue;

                // Rotate Camera Yaw with Arrow Keys or GamePad Right Stick / Triggers
                if (keyboard.IsKeyDown(Keys.Left))
                    camera.Yaw -= 1.8f * deltaTime;
                if (keyboard.IsKeyDown(Keys.Right))
                    camera.Yaw += 1.8f * deltaTime;

                if (keyboard.IsKeyDown(Keys.Up))
                    camera.Pitch = MathHelper.Clamp(camera.Pitch - 1.2f * deltaTime, -1.1f, -0.15f);
                if (keyboard.IsKeyDown(Keys.Down))
                    camera.Pitch = MathHelper.Clamp(camera.Pitch + 1.2f * deltaTime, -1.1f, -0.15f);

                var targetEntity = world.GetEntities().FirstOrDefault(e => e.Id == camera.TargetEntityId);
                if (targetEntity != null && world.TryGetComponent<Transform3DComponent>(targetEntity, out var targetTransform))
                {
                    camera.Target = targetTransform.Position + camera.TargetOffset;
                    var offset = Vector3.Transform(
                        new Vector3(0f, 0f, camera.Distance),
                        Matrix.CreateFromYawPitchRoll(camera.Yaw, camera.Pitch, 0f));
                    camera.Position = camera.Target + offset;
                }

                world.AddComponent(entity, camera);
            }
        }
    }
}
