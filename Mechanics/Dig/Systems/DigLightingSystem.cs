using System;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Lighting.Components;
using ECS_Base.Mechanics.Movement.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>
    /// Lantern and darkness (shared Lighting mechanic): no darkness at the surface, easing in over the first 10 m to the
    /// biome's level (TOPSOIL 0.50, CAVERNS 0.66, DEEP 0.76: never black, far tunnels stay faint shapes). The
    /// player's lantern radius comes from the loadout (LANTERN upgrade, Lantern Oil). Grid cell size follows the zoom.
    /// </summary>
    public class DigLightingSystem
    {
        private float _magmaRefresh;
        private World _magmaWorld;

        public void Update(World world, float deltaTime)
        {
            if (!DigWorldUtils.TryGetWorld(world, out _, out var map)) return;
            // Magma lights shine only while their magma is exposed (DigMagmaLights); a new world refreshes at once.
            _magmaRefresh -= deltaTime;
            if (_magmaRefresh <= 0f || !ReferenceEquals(_magmaWorld, world))
            {
                _magmaRefresh = DigMagmaLights.RefreshSeconds;
                _magmaWorld = world;
                DigMagmaLights.Refresh(world, map);
            }
            float zoom = 4f;
            foreach (var e in world.Query<CameraComponent>()) { zoom = world.GetComponent<CameraComponent>(e).Zoom; break; }

            float target = 0f, lantern = 46f;
            foreach (var e in world.Query<DigPlayerComponent, PositionComponent>())
            {
                var player = world.GetComponent<DigPlayerComponent>(e);
                float y = world.GetComponent<PositionComponent>(e).Value.Y + 5f;
                float depth = y - map.SurfaceY;
                target = map.FixedBiome != null ? map.FixedBiome.Darkness // shift level: underground from the first row
                    : DigBiomes.At(y, map.SurfaceY, map.Height).Darkness * MathHelper.Clamp(depth / (10f * DigBiomes.PixelsPerMetre), 0f, 1f);
                lantern = player.LanternRadius;
                if (world.TryGetComponent<LightSourceComponent>(e, out var light) && Math.Abs(light.Radius - lantern) > 0.01f)
                {
                    light.Radius = lantern;
                    world.AddComponent(e, light);
                }
                break;
            }

            foreach (var e in world.Query<DarknessComponent>())
            {
                var dark = world.GetComponent<DarknessComponent>(e);
                dark.Darkness = MathHelper.Lerp(dark.Darkness, target, MathHelper.Clamp(deltaTime * 2f, 0f, 1f));
                dark.ViewerRadius = lantern * 0.7f;
                // ~200 columns across the 1280 px frame at any zoom.
                dark.CellSize = Math.Max(3f, 1280f / Math.Max(0.05f, zoom) / 170f);
                world.AddComponent(e, dark);
                break;
            }
        }
    }
}
