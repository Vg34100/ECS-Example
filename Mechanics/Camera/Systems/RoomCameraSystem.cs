using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Core;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Camera.Systems
{
    /// <summary>
    /// Drives every <see cref="RoomCameraComponent"/>: holds the camera on its room, or eases it from the old room to
    /// the new one during a scroll (smoothstep). The prototype decides when to scroll (<see cref="BeginScroll"/>) and
    /// what to freeze meanwhile (<see cref="IsScrolling"/>). Runs in real time, so hit stop never stalls a scroll.
    /// </summary>
    public class RoomCameraSystem : IRealtimeSystem
    {
        public void Update(World world, float deltaTime)
        {
            foreach (var entity in world.Query<RoomCameraComponent, CameraComponent>())
            {
                var room = world.GetComponent<RoomCameraComponent>(entity);
                var camera = world.GetComponent<CameraComponent>(entity);
                if (room.Scrolling)
                {
                    room.ScrollElapsed += deltaTime;
                    if (room.ScrollElapsed >= room.ScrollSeconds) room.Scrolling = false;
                }
                camera.Position = ViewPosition(room);
                camera.TargetPosition = camera.Position;
                world.AddComponent(entity, room);
                world.AddComponent(entity, camera);
            }
        }

        /// <summary>Where the camera sits for this state (mid-scroll: between the two rooms).</summary>
        public static Vector2 ViewPosition(RoomCameraComponent room)
        {
            Vector2 to = room.RoomTopLeft(room.Room) + room.ViewOffset;
            if (!room.Scrolling) return to;
            Vector2 from = room.RoomTopLeft(room.ScrollFrom) + room.ViewOffset;
            float t = room.ScrollProgress;
            t = t * t * (3f - 2f * t);
            return Vector2.Lerp(from, to, t);
        }

        /// <summary>Starts a scroll from the current room to <paramref name="target"/>.</summary>
        public static void BeginScroll(World world, Point target)
        {
            foreach (var entity in world.Query<RoomCameraComponent>())
            {
                var room = world.GetComponent<RoomCameraComponent>(entity);
                room.ScrollFrom = room.Room;
                room.Room = target;
                room.ScrollElapsed = 0f;
                room.Scrolling = room.ScrollSeconds > 0f && target != room.ScrollFrom;
                world.AddComponent(entity, room);
            }
        }

        /// <summary>Cuts to a room (no scroll), e.g. after a door or a respawn; <paramref name="origin"/> moves the grid.</summary>
        public static void SnapTo(World world, Point target, Vector2? origin = null)
        {
            foreach (var entity in world.Query<RoomCameraComponent>())
            {
                var room = world.GetComponent<RoomCameraComponent>(entity);
                if (origin.HasValue) room.Origin = origin.Value;
                room.Room = target;
                room.ScrollFrom = target;
                room.Scrolling = false;
                world.AddComponent(entity, room);
                if (world.TryGetComponent<CameraComponent>(entity, out var camera))
                {
                    camera.Position = ViewPosition(room);
                    camera.TargetPosition = camera.Position;
                    world.AddComponent(entity, camera);
                }
            }
        }

        public static bool IsScrolling(World world)
        {
            foreach (var entity in world.Query<RoomCameraComponent>())
                if (world.GetComponent<RoomCameraComponent>(entity).Scrolling) return true;
            return false;
        }

        public static bool TryGet(World world, out RoomCameraComponent room)
        {
            foreach (var entity in world.Query<RoomCameraComponent>())
            {
                room = world.GetComponent<RoomCameraComponent>(entity);
                return true;
            }
            room = default;
            return false;
        }
    }
}
