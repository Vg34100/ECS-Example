using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Camera.Components
{
    /// <summary>
    /// Flick-screen camera: the view is locked to one room-sized cell of a grid and scrolls to a neighbour over
    /// <see cref="ScrollSeconds"/> (classic top-down adventure screens). Lives on the camera entity next to its
    /// <see cref="CameraComponent"/>; <see cref="Systems.RoomCameraSystem"/> writes the camera position.
    /// </summary>
    public struct RoomCameraComponent
    {
        /// <summary>Size of one room in world pixels.</summary>
        public Vector2 RoomSize;
        /// <summary>World offset of the view from the room's top-left (e.g. negative Y to leave room for a HUD band).</summary>
        public Vector2 ViewOffset;
        /// <summary>World position of the grid cell (0,0)'s top-left.</summary>
        public Vector2 Origin;
        public Point Room;
        public Point ScrollFrom;
        public float ScrollSeconds;
        public float ScrollElapsed;
        public bool Scrolling;

        public RoomCameraComponent(Vector2 roomSize, Vector2 viewOffset, float scrollSeconds = 0.6f)
        {
            RoomSize = roomSize;
            ViewOffset = viewOffset;
            Origin = Vector2.Zero;
            Room = Point.Zero;
            ScrollFrom = Point.Zero;
            ScrollSeconds = scrollSeconds;
            ScrollElapsed = 0f;
            Scrolling = false;
        }

        public readonly float ScrollProgress => !Scrolling || ScrollSeconds <= 0f ? 1f : MathHelper.Clamp(ScrollElapsed / ScrollSeconds, 0f, 1f);

        /// <summary>Top-left world pixel of a room cell.</summary>
        public readonly Vector2 RoomTopLeft(Point room) => Origin + new Vector2(room.X * RoomSize.X, room.Y * RoomSize.Y);

        /// <summary>The room cell a world point is in.</summary>
        public readonly Point RoomAt(Vector2 world) => new Point(
            (int)System.MathF.Floor((world.X - Origin.X) / RoomSize.X),
            (int)System.MathF.Floor((world.Y - Origin.Y) / RoomSize.Y));
    }
}
