using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Input.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Rendering.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.UI.Systems;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Bosses;
using ECS_Base.Mechanics.VectorArena.Story;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Progression.Components;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    public class ArenaCameraSystem
    {
        private readonly Rectangle _arena;
        private readonly Vector2 _screenSize;

        public ArenaCameraSystem(Rectangle arena, Vector2 screenSize)
        {
            _arena = arena;
            _screenSize = screenSize;
        }

        public void Update(World world, float deltaTime)
        {
            Entity cameraEntity = null;
            CameraComponent camera = default;
            foreach (var entity in world.Query<CameraComponent>())
            {
                cameraEntity = entity;
                camera = world.GetComponent<CameraComponent>(entity);
                break;
            }
            if (cameraEntity == null) return;
            if (world.Query<SectorCameraComponent>().Any()) return;

            foreach (var entity in world.Query<PlayerComponent, PositionComponent, VelocityComponent>())
            {
                var position = world.GetComponent<PositionComponent>(entity).Value;
                var velocity = world.GetComponent<VelocityComponent>(entity).Value;
                Vector2 viewport = _screenSize / camera.Zoom;
                Vector2 drag = velocity * 0.16f;
                if (world.TryGetComponent<ArenaHurtFeedbackComponent>(entity, out var hurt))
                    drag += hurt.NudgeDirection * (hurt.Lifetime / hurt.InitialLifetime) * 6f;
                Vector2 target = position + new Vector2(8f, 8f) - viewport * 0.5f + drag;
                float maxX = Math.Max(_arena.Left, _arena.Right - viewport.X);
                float maxY = Math.Max(_arena.Top, _arena.Bottom - viewport.Y);
                target.X = MathHelper.Clamp(target.X, _arena.Left, maxX);
                target.Y = MathHelper.Clamp(target.Y, _arena.Top, maxY);
                camera.Position = Vector2.Lerp(camera.Position, target, MathHelper.Clamp(deltaTime * 4f, 0f, 1f));
                camera.TargetPosition = target;
                world.AddComponent(cameraEntity, camera);
                return;
            }
        }
    }
}
