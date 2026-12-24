using System;
using ECS_Base.Mechanics.Camera3D.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Rendering3D.Components;
using ECS_Base.Mechanics.Terrain3D.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Camera3D.Systems
{
    /// <summary>
    /// Places every camera that has a <see cref="ThirdPersonRigComponent"/>: eases yaw / zoom / pitch toward the rig's
    /// requests, follows <see cref="Camera3DComponent.TargetEntityId"/> smoothly, frames the lock-on entity, shakes
    /// (<see cref="Camera3DSystem.Shake"/>) and keeps the camera and its view line above the terrain
    /// (<see cref="TerrainGround"/>): hills pull it in toward the target instead of clipping. Input-free: the game sets
    /// the rig's requests from its own controls. Runs instead of <see cref="Camera3DSystem"/> for rigged cameras.
    /// </summary>
    public class ThirdPersonCameraSystem
    {
        private float _time;

        public void Update(World world, float deltaTime)
        {
            _time += deltaTime;
            var terrain = TerrainGround.For(world);
            foreach (var entity in world.Query<ThirdPersonRigComponent>())
            {
                if (!world.TryGetComponent<Camera3DComponent>(entity, out var cam) || !cam.IsActive) continue;
                var rig = world.GetComponent<ThirdPersonRigComponent>(entity);
                Place(world, terrain, ref cam, ref rig, deltaTime, _time);
                world.AddComponent(entity, rig);
                world.AddComponent(entity, cam);
            }
        }

        /// <summary>One camera step (public so tests can drive it without a world loop).</summary>
        public static void Place(World world, TerrainHeightField terrain, ref Camera3DComponent cam, ref ThirdPersonRigComponent rig, float dt, float time = 0f)
        {
            if (!world.TryGetEntity(cam.TargetEntityId, out var targetEntity) ||
                !world.TryGetComponent<Transform3DComponent>(targetEntity, out var tt)) return;
            Vector3 anchor = tt.Position + cam.TargetOffset;

            if (rig.RecenterRequested)
            {
                rig.YawTarget = cam.Yaw + MathHelper.WrapAngle(tt.Rotation.Y - cam.Yaw);
                rig.RecenterRequested = false;
            }
            else AutoFollow(ref rig, tt.Position, dt);

            // Lock-on: lean the look point toward the locked entity and swing round to keep it ahead.
            Vector3 lockPos = anchor;
            bool locked = rig.LockTargetId >= 0 && world.TryGetEntity(rig.LockTargetId, out var lockEntity) &&
                          world.TryGetComponent<Transform3DComponent>(lockEntity, out var lt) && Use(lt.Position, out lockPos);
            if (!locked) rig.LockTargetId = -1;
            rig.LockBlend = Ease(rig.LockBlend, locked ? 1f : 0f, rig.LockSharpness, dt);
            float lockDistance = 0f;
            if (locked)
            {
                Vector3 to = lockPos - tt.Position;
                to.Y = 0f;
                lockDistance = to.Length();
                if (lockDistance > .5f && rig.LockYawFollow > 0f)
                {
                    // Targets right beside the player don't spin the camera (they sweep across the view as they move);
                    // the swing fades in over 2 m past LockYawMinDistance.
                    float near = rig.LockYawMinDistance > 0f ? MathHelper.Clamp((lockDistance - rig.LockYawMinDistance) / 2f, 0f, 1f) : 1f;
                    float want = MathF.Atan2(-to.X, -to.Z);
                    rig.YawTarget += MathHelper.WrapAngle(want - rig.YawTarget) * MathF.Min(1f, rig.LockYawFollow * near * dt);
                }
            }

            Vector3 look = Vector3.Lerp(anchor, new Vector3(lockPos.X, MathF.Max(anchor.Y, lockPos.Y), lockPos.Z), rig.LockFraming * rig.LockBlend);
            float wantDistance = rig.ZoomDistance + rig.LockZoomPerMeter * lockDistance * rig.LockBlend;
            if (!rig.Initialized)
            {
                rig.Initialized = true;
                rig.CurrentDistance = wantDistance;
                rig.CurrentPitch = rig.ZoomPitch;
                cam.Yaw = rig.YawTarget;
                cam.Target = look;
            }
            else
            {
                cam.Yaw += MathHelper.WrapAngle(rig.YawTarget - cam.Yaw) * (1f - MathF.Exp(-rig.YawSharpness * dt));
                rig.CurrentPitch = Ease(rig.CurrentPitch, rig.ZoomPitch, rig.ZoomSharpness, dt);
                rig.CurrentDistance = Ease(rig.CurrentDistance, wantDistance, rig.ZoomSharpness, dt);
                cam.Target = Vector3.Lerp(cam.Target - ShakeOffset(cam, time), look, 1f - MathF.Exp(-cam.FollowSharpness * dt));
            }
            cam.Pitch = rig.CurrentPitch;
            cam.Distance = rig.CurrentDistance;

            Vector3 focus = cam.Target;
            Vector3 position = CameraPosition(focus, cam.Yaw, cam.Pitch, rig.CurrentDistance);
            if (terrain != null) position = KeepAboveGround(terrain, focus, position, rig.GroundClearance);

            Vector3 shake = Vector3.Zero;
            if (cam.ShakeTime > 0f)
            {
                cam.ShakeTime = MathF.Max(0f, cam.ShakeTime - dt);
                shake = ShakeOffset(cam, time);
                if (cam.ShakeTime <= 0f) cam.ShakeStrength = 0f;
            }
            cam.Target = focus + shake;
            cam.Position = position + shake;
        }

        /// <summary>Swings the yaw target slowly behind the target's motion (see <see cref="ThirdPersonRigComponent.AutoFollowRate"/>).</summary>
        public static void AutoFollow(ref ThirdPersonRigComponent rig, Vector3 target, float dt)
        {
            if (rig.AutoFollowRate <= 0f || dt <= 0f) return;
            Vector3 move = rig.HasLastTarget ? target - rig.LastTargetPosition : Vector3.Zero;
            move.Y = 0f;
            rig.LastTargetPosition = target;
            rig.HasLastTarget = true;
            rig.ManualTurnTimer = MathF.Max(0f, rig.ManualTurnTimer - dt);
            float speed = move.Length() / dt;
            bool walking = speed >= rig.AutoFollowMinSpeed && speed < 60f; // a jump of 1 m+ per frame is a teleport
            rig.AutoFollowWalk = walking ? rig.AutoFollowWalk + dt : 0f;
            if (!walking || rig.AutoFollowWalk < rig.AutoFollowDelay || rig.ManualTurnTimer > 0f || rig.LockTargetId >= 0) return;
            float want = MathF.Atan2(-move.X, -move.Z);
            float diff = MathHelper.WrapAngle(want - rig.YawTarget);
            if (MathF.Abs(diff) > rig.AutoFollowMaxAngle) return;
            rig.YawTarget += diff * (1f - MathF.Exp(-rig.AutoFollowRate * dt));
        }

        private static bool Use(Vector3 p, out Vector3 o) { o = p; return true; }

        private static Vector3 ShakeOffset(in Camera3DComponent cam, float time)
        {
            if (cam.ShakeTime <= 0f) return Vector3.Zero;
            float s = cam.ShakeStrength * MathF.Min(1f, cam.ShakeTime * 4f);
            return new Vector3(MathF.Sin(time * 61f), MathF.Sin(time * 47f + 1.3f), MathF.Cos(time * 53f)) * s;
        }

        public static Vector3 CameraPosition(Vector3 focus, float yaw, float pitch, float distance) =>
            focus + Vector3.Transform(new Vector3(0f, 0f, distance), Matrix.CreateFromYawPitchRoll(yaw, pitch, 0f));

        /// <summary>
        /// Pulls the camera in along the view line where a hill crosses it, then lifts it over the ground under it.
        /// </summary>
        public static Vector3 KeepAboveGround(TerrainHeightField terrain, Vector3 focus, Vector3 position, float clearance)
        {
            var hit = terrain.Raycast(focus, position, clearance * .5f);
            if (hit.HasValue)
            {
                Vector3 d = position - focus;
                float full = d.Length();
                float keep = MathF.Max(1.5f, Vector3.Distance(focus, hit.Value) - clearance);
                if (full > 1e-3f) position = focus + d / full * MathF.Min(full, keep);
            }
            float floor = terrain.HeightAt(position.X, position.Z) + clearance;
            if (position.Y < floor) position.Y = floor;
            return position;
        }

        private static float Ease(float value, float target, float sharpness, float dt) =>
            value + (target - value) * (1f - MathF.Exp(-sharpness * dt));
    }
}
