using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Camera.Components
{
    /// <summary>
    /// Open-world follow camera: keeps a target inside a dead zone, eases toward it, and clamps the view to the region
    /// the target stands in (named rectangles of a map). Crossing into another region slides the clamp over
    /// <see cref="BlendSeconds"/> instead of cutting, so regions blend into each other. Lives on the camera entity next to
    /// its <see cref="CameraComponent"/>; <see cref="Systems.FollowCameraSystem"/> writes the camera position.
    /// </summary>
    public struct FollowCameraComponent
    {
        /// <summary>Entity id of the target (its PositionComponent plus <see cref="TargetOffset"/> is followed).</summary>
        public int TargetId;
        public Vector2 TargetOffset;
        /// <summary>Visible world size (screen size / zoom).</summary>
        public Vector2 ViewSize;
        /// <summary>World pixels at the view's top-left covered by a HUD (the usable view starts after them).</summary>
        public Vector2 InsetTopLeft;
        /// <summary>Half size of the dead zone around the focus, in world pixels.</summary>
        public Vector2 DeadZone;
        /// <summary>Exponential ease rate toward the wanted position, per second (0 = snap).</summary>
        public float Smoothing;
        public float BlendSeconds;
        /// <summary>The whole map (world pixels); the view never leaves it.</summary>
        public Rectangle Bounds;
        /// <summary>Clamp regions in world pixels (first match wins). Null or empty: only <see cref="Bounds"/>.</summary>
        public Rectangle[] Regions;

        // State
        public Vector2 Focus;
        public int Region;
        public Rectangle BlendFrom;
        public float BlendElapsed;
        public bool Started;

        public FollowCameraComponent(int targetId, Vector2 viewSize, Rectangle bounds, Rectangle[] regions = null)
        {
            TargetId = targetId;
            TargetOffset = Vector2.Zero;
            ViewSize = viewSize;
            InsetTopLeft = Vector2.Zero;
            DeadZone = new Vector2(16f, 10f);
            Smoothing = 9f;
            BlendSeconds = 0.45f;
            Bounds = bounds;
            Regions = regions;
            Focus = Vector2.Zero;
            Region = -1;
            BlendFrom = bounds;
            BlendElapsed = 0f;
            Started = false;
        }

        /// <summary>The part of the view not covered by the HUD.</summary>
        public readonly Vector2 UsableSize => ViewSize - InsetTopLeft;
    }
}
