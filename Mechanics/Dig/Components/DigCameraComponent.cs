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
        /// <summary>The smoothed look-ahead offset (map pixels) toward the aim.</summary>
        public Vector2 LookOffset;
        /// <summary>Last frame's follow point (the miner's centre), to spot teleports and swaps (snap, no glide).</summary>
        public Vector2 PreviousFocus;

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
            ShowcaseTime = 0f;
            LookOffset = Vector2.Zero;
            PreviousFocus = Vector2.Zero;
        }
    }

    /// <summary>On the title's screen entity: the level route the title camera scrolls down (points sorted top to bottom).</summary>
    public struct DigTitleCutawayComponent
    {
        public Vector2[] Path;
    }
}
