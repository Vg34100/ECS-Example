using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Components
{
    /// <summary>
    /// Dig's camera state, on the camera entity next to CameraComponent. DigCameraSystem follows the player from
    /// <see cref="BasePosition"/> (no shake in it), eases CameraComponent.Zoom toward <see cref="TargetZoom"/>
    /// (mouse wheel, clamped between "whole map fits" and <see cref="MaxZoom"/>) and adds a short directional kick on hits.
    /// </summary>
    public struct DigCameraComponent
    {
        public float TargetZoom;
        public float DefaultZoom;
        public float MaxZoom;
        /// <summary>Computed every frame from the map size: the zoom at which the whole map fits on screen.</summary>
        public float MinZoom;
        public Vector2 BasePosition;
        public Vector2 KickOffset;
        public Vector2 KickVelocity;
        public int PreviousWheel;
        public bool Initialized;
        /// <summary>Seconds of the title cutaway's slow scroll (title screen only).</summary>
        public float ShowcaseTime;

        public DigCameraComponent(float defaultZoom, float maxZoom)
        {
            TargetZoom = defaultZoom;
            DefaultZoom = defaultZoom;
            MaxZoom = maxZoom;
            MinZoom = 1f;
            BasePosition = Vector2.Zero;
            KickOffset = Vector2.Zero;
            KickVelocity = Vector2.Zero;
            PreviousWheel = 0;
            Initialized = false;
        }
    }
}
