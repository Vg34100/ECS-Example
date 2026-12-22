using System;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Camera.Data;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Camera.Systems
{
    /// <summary>
    /// Drives every <see cref="FollowCameraComponent"/>: dead-zone focus on the target, region lookup, blended region
    /// clamps and exponential easing; writes the camera position. Runs in real time (hit stop never stalls it).
    /// </summary>
    public class FollowCameraSystem : IRealtimeSystem
    {
        public void Update(World world, float deltaTime)
        {
            foreach (var entity in world.Query<FollowCameraComponent, CameraComponent>())
            {
                var cam = world.GetComponent<FollowCameraComponent>(entity);
                var camera = world.GetComponent<CameraComponent>(entity);
                if (!TryTarget(world, cam, out var target)) continue;
                Step(ref cam, ref camera, target, deltaTime);
                world.AddComponent(entity, cam);
                world.AddComponent(entity, camera);
            }
        }

        /// <summary>One camera step toward <paramref name="target"/> (world point).</summary>
        public static void Step(ref FollowCameraComponent cam, ref CameraComponent camera, Vector2 target, float deltaTime)
        {
            if (!cam.Started)
            {
                Snap(ref cam, ref camera, target);
                return;
            }
            int region = FollowCameraRules.RegionAt(cam.Regions, target, cam.Region);
            if (region != cam.Region)
            {
                cam.BlendFrom = FollowCameraRules.CurrentClamp(cam);
                cam.Region = region;
                cam.BlendElapsed = 0f;
            }
            cam.BlendElapsed += deltaTime;
            cam.Focus = FollowCameraRules.ApplyDeadZone(cam.Focus, target, cam.DeadZone);
            var clamp = FollowCameraRules.CurrentClamp(cam);
            var wanted = FollowCameraRules.ViewFor(cam.Focus, clamp, cam.UsableSize, cam.InsetTopLeft);
            float t = cam.Smoothing <= 0f ? 1f : 1f - MathF.Exp(-cam.Smoothing * deltaTime);
            camera.Position = Vector2.Lerp(camera.Position, wanted, t);
            camera.TargetPosition = wanted;
        }

        /// <summary>Cuts straight to the target (area entry, respawn): no easing, no blend.</summary>
        public static void Snap(ref FollowCameraComponent cam, ref CameraComponent camera, Vector2 target)
        {
            cam.Started = true;
            cam.Focus = target;
            cam.Region = FollowCameraRules.RegionAt(cam.Regions, target, -1);
            cam.BlendElapsed = cam.BlendSeconds;
            cam.BlendFrom = FollowCameraRules.TargetClamp(cam);
            camera.Position = FollowCameraRules.ViewFor(target, cam.BlendFrom, cam.UsableSize, cam.InsetTopLeft);
            camera.TargetPosition = camera.Position;
        }

        /// <summary>Snaps every follow camera to its target now.</summary>
        public static void SnapAll(World world)
        {
            foreach (var entity in world.Query<FollowCameraComponent, CameraComponent>())
            {
                var cam = world.GetComponent<FollowCameraComponent>(entity);
                var camera = world.GetComponent<CameraComponent>(entity);
                if (!TryTarget(world, cam, out var target)) continue;
                Snap(ref cam, ref camera, target);
                world.AddComponent(entity, cam);
                world.AddComponent(entity, camera);
            }
        }

        public static bool TryGet(World world, out FollowCameraComponent cam)
        {
            foreach (var entity in world.Query<FollowCameraComponent>())
            {
                cam = world.GetComponent<FollowCameraComponent>(entity);
                return true;
            }
            cam = default;
            return false;
        }

        private static bool TryTarget(World world, in FollowCameraComponent cam, out Vector2 target)
        {
            target = default;
            var e = EntityLookup.Find(world, cam.TargetId);
            if (e == null || !world.TryGetComponent<PositionComponent>(e, out var pos)) return false;
            target = pos.Value + cam.TargetOffset;
            return true;
        }
    }
}
