using ECS_Base.Mechanics.Collision3D.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement3D.Components;
using ECS_Base.Mechanics.Rendering3D.Components;
using Microsoft.Xna.Framework;
using System.Collections.Generic;

namespace ECS_Base.Mechanics.Collision3D.Systems
{
    public class Collision3DSystem
    {
        public void Update(World world, float deltaTime)
        {
            var staticColliders = new List<(Vector3 center, Vector3 halfExtents)>();
            foreach (var entity in world.Query<Transform3DComponent, Collider3DComponent>())
            {
                var collider = world.GetComponent<Collider3DComponent>(entity);
                if (!collider.IsStatic)
                    continue;

                var transform = world.GetComponent<Transform3DComponent>(entity);
                staticColliders.Add((transform.Position, collider.HalfExtents));
            }

            foreach (var entity in world.Query<Transform3DComponent, CharacterController3DComponent, Collider3DComponent>())
            {
                var collider = world.GetComponent<Collider3DComponent>(entity);
                if (collider.IsStatic)
                    continue;

                var transform = world.GetComponent<Transform3DComponent>(entity);
                var controller = world.GetComponent<CharacterController3DComponent>(entity);
                controller.IsGrounded = transform.Position.Y <= controller.HalfExtents.Y + 0.0001f;

                foreach (var (center, half) in staticColliders)
                {
                    ResolveAabb(ref transform, ref controller, collider.HalfExtents, center, half);
                }

                world.AddComponent(entity, transform);
                world.AddComponent(entity, controller);
            }
        }

        private static void ResolveAabb(ref Transform3DComponent dynamicTransform, ref CharacterController3DComponent controller,
            Vector3 dynamicHalf, Vector3 staticCenter, Vector3 staticHalf)
        {
            Vector3 delta = dynamicTransform.Position - staticCenter;
            float overlapX = dynamicHalf.X + staticHalf.X - System.MathF.Abs(delta.X);
            float overlapY = dynamicHalf.Y + staticHalf.Y - System.MathF.Abs(delta.Y);
            float overlapZ = dynamicHalf.Z + staticHalf.Z - System.MathF.Abs(delta.Z);

            if (overlapX <= 0f || overlapY <= 0f || overlapZ <= 0f)
                return;

            if (overlapY <= overlapX && overlapY <= overlapZ)
            {
                dynamicTransform.Position.Y += delta.Y >= 0f ? overlapY : -overlapY;
                if (delta.Y >= 0f)
                {
                    controller.IsGrounded = true;
                    controller.VerticalVelocity = 0f;
                }
            }
            else if (overlapX <= overlapZ)
            {
                dynamicTransform.Position.X += delta.X >= 0f ? overlapX : -overlapX;
            }
            else
            {
                dynamicTransform.Position.Z += delta.Z >= 0f ? overlapZ : -overlapZ;
            }
        }
    }
}
