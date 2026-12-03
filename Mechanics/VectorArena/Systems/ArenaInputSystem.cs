using System;
using ECS_Base.Mechanics.Input;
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
    public class ArenaInputSystem
    {
        private readonly Vector2 _screenCenter;

        public ArenaInputSystem(Vector2 screenSize)
        {
            _screenCenter = screenSize * 0.5f;
        }

        public void Update(World world)
        {
            if (ArenaProgressionSystem.IsUpgradeOpen(world) || ArenaMetaSystem.IsHomeOpen(world) || ArenaPauseSystem.IsPaused(world)) return;
            var keyboard = InputDevices.Keyboard();
            var gamePad = InputDevices.GamePad();
            var mouse = InputDevices.Mouse();
            foreach (var entity in world.Query<InputComponent, ArenaAimComponent>())
            {
                var input = world.GetComponent<InputComponent>(entity);
                var aim = world.GetComponent<ArenaAimComponent>(entity);
                if (ArenaRunSystem.IsGameOver(world))
                {
                    input.Movement = Vector2.Zero;
                    world.AddComponent(entity, input);
                    continue;
                }
                Vector2 movement = Vector2.Zero;
                var bindings = VectorSaveService.Settings?.KeyBindings;
                var moveLeft = bindings?.MoveLeft ?? Keys.A;
                var moveRight = bindings?.MoveRight ?? Keys.D;
                var moveUp = bindings?.MoveUp ?? Keys.W;
                var moveDown = bindings?.MoveDown ?? Keys.S;

                if (keyboard.IsKeyDown(moveLeft) || keyboard.IsKeyDown(Keys.A) || keyboard.IsKeyDown(Keys.Left)) movement.X -= 1f;
                if (keyboard.IsKeyDown(moveRight) || keyboard.IsKeyDown(Keys.D) || keyboard.IsKeyDown(Keys.Right)) movement.X += 1f;
                if (keyboard.IsKeyDown(moveUp) || keyboard.IsKeyDown(Keys.W) || keyboard.IsKeyDown(Keys.Up)) movement.Y -= 1f;
                if (keyboard.IsKeyDown(moveDown) || keyboard.IsKeyDown(Keys.S) || keyboard.IsKeyDown(Keys.Down)) movement.Y += 1f;
                if (gamePad.IsConnected && gamePad.ThumbSticks.Left.LengthSquared() > 0.04f)
                    movement = new Vector2(gamePad.ThumbSticks.Left.X, -gamePad.ThumbSticks.Left.Y);
                input.Movement = movement;

                Vector2 controllerAim = new Vector2(gamePad.ThumbSticks.Right.X, -gamePad.ThumbSticks.Right.Y);
                // A connected controller owns aim. Do not let an off-screen mouse override its last stick direction.
                Vector2 nextAim = gamePad.IsConnected ? controllerAim : GetMouseAim(world, entity, mouse);
                float aimThreshold = gamePad.IsConnected ? 0.08f : 36f;
                if (nextAim.LengthSquared() > aimThreshold)
                {
                    nextAim.Normalize();
                    aim.Direction = nextAim;
                    aim.HasAim = true;
                }
                world.AddComponent(entity, input);
                world.AddComponent(entity, aim);
            }
        }

        private Vector2 GetMouseAim(World world, Entity player, MouseState mouse)
        {
            Vector2 mouseWorld = new Vector2(mouse.X, mouse.Y);
            foreach (var cameraEntity in world.Query<CameraComponent>())
            {
                var camera = world.GetComponent<CameraComponent>(cameraEntity);
                mouseWorld = (mouseWorld / camera.Zoom) + camera.Position;
                break;
            }
            if (!world.TryGetComponent<PositionComponent>(player, out var position))
                return new Vector2(mouse.X, mouse.Y) - _screenCenter;
            Vector2 playerCenter = position.Value;
            if (world.TryGetComponent<ColliderComponent>(player, out var collider))
                playerCenter += new Vector2(collider.Bounds.Width, collider.Bounds.Height) * 0.5f;
            return mouseWorld - playerCenter;
        }
    }
}
