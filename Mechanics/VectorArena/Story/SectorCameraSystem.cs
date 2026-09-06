using System;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.VectorArena.Components;

namespace ECS_Base.Mechanics.VectorArena.Story
{
    public enum CameraFramingMode
    {
        ArenaLock,     // Fixed box (e.g. 960x540)
        PlayerFollow,  // Follows player through larger sector
        AutoScroll     // Scrolls along a vector (Star Fox corridor run)
    }

    public struct SectorCameraComponent
    {
        public CameraFramingMode Mode;
        public Rectangle SectorBounds;
        public Vector2 ScrollVelocity;
        public Vector2 CurrentScrollOffset;
        public float BoundaryAlertDistance;

        public SectorCameraComponent(CameraFramingMode mode, Rectangle bounds, Vector2 scrollVelocity = default)
        {
            Mode = mode;
            SectorBounds = bounds;
            ScrollVelocity = scrollVelocity;
            CurrentScrollOffset = Vector2.Zero;
            BoundaryAlertDistance = 64f;
        }
    }

    /// <summary>
    /// Dynamic Camera System for Story Mode: supports ArenaLock, PlayerFollow, and AutoScroll modes.
    /// </summary>
    public class SectorCameraSystem
    {
        private readonly Vector2 _screenSize;

        public SectorCameraSystem(Vector2 screenSize)
        {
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

            // Only run if a SectorCameraComponent exists (Story mode active)
            Entity sectorEntity = null;
            SectorCameraComponent sectorCam = default;
            foreach (var entity in world.Query<SectorCameraComponent>())
            {
                sectorEntity = entity;
                sectorCam = world.GetComponent<SectorCameraComponent>(entity);
                break;
            }
            if (sectorEntity == null) return;

            Vector2 viewport = _screenSize / Math.Max(0.1f, camera.Zoom);

            foreach (var playerEntity in world.Query<PlayerComponent, PositionComponent, VelocityComponent>())
            {
                var playerPosComp = world.GetComponent<PositionComponent>(playerEntity);
                var playerPos = playerPosComp.Value;
                var playerVel = world.GetComponent<VelocityComponent>(playerEntity).Value;

                switch (sectorCam.Mode)
                {
                    case CameraFramingMode.ArenaLock:
                    {
                        Vector2 drag = playerVel * 0.14f;
                        Vector2 target = playerPos + new Vector2(8f, 8f) - viewport * 0.5f + drag;
                        float maxX = Math.Max(sectorCam.SectorBounds.Left, sectorCam.SectorBounds.Right - viewport.X);
                        float maxY = Math.Max(sectorCam.SectorBounds.Top, sectorCam.SectorBounds.Bottom - viewport.Y);
                        target.X = MathHelper.Clamp(target.X, sectorCam.SectorBounds.Left, maxX);
                        target.Y = MathHelper.Clamp(target.Y, sectorCam.SectorBounds.Top, maxY);
                        camera.Position = Vector2.Lerp(camera.Position, target, MathHelper.Clamp(deltaTime * 4.5f, 0f, 1f));
                        camera.TargetPosition = target;
                        break;
                    }

                    case CameraFramingMode.PlayerFollow:
                    {
                        Vector2 lead = playerVel * 0.22f;
                        Vector2 target = playerPos - viewport * 0.5f + lead;
                        float maxX = Math.Max(sectorCam.SectorBounds.Left, sectorCam.SectorBounds.Right - viewport.X);
                        float maxY = Math.Max(sectorCam.SectorBounds.Top, sectorCam.SectorBounds.Bottom - viewport.Y);
                        target.X = MathHelper.Clamp(target.X, sectorCam.SectorBounds.Left, maxX);
                        target.Y = MathHelper.Clamp(target.Y, sectorCam.SectorBounds.Top, maxY);
                        camera.Position = Vector2.Lerp(camera.Position, target, MathHelper.Clamp(deltaTime * 3.5f, 0f, 1f));
                        camera.TargetPosition = target;
                        break;
                    }

                    case CameraFramingMode.AutoScroll:
                    {
                        sectorCam.CurrentScrollOffset += sectorCam.ScrollVelocity * deltaTime;
                        Vector2 scrollPos = new Vector2(sectorCam.SectorBounds.Left, sectorCam.SectorBounds.Top) + sectorCam.CurrentScrollOffset;
                        camera.Position = scrollPos;
                        camera.TargetPosition = scrollPos;

                        // Keep player within the scrolling camera viewport
                        Rectangle viewRect = new Rectangle((int)camera.Position.X + 24, (int)camera.Position.Y + 24, (int)viewport.X - 48, (int)viewport.Y - 48);
                        Vector2 clampedPlayer = new Vector2(
                            MathHelper.Clamp(playerPos.X, viewRect.Left, viewRect.Right),
                            MathHelper.Clamp(playerPos.Y, viewRect.Top, viewRect.Bottom)
                        );
                        if (clampedPlayer != playerPos)
                        {
                            playerPosComp.Value = clampedPlayer;
                            world.AddComponent(playerEntity, playerPosComp);
                        }
                        break;
                    }
                }

                world.AddComponent(cameraEntity, camera);
                world.AddComponent(sectorEntity, sectorCam);
                return;
            }
        }
    }
}
