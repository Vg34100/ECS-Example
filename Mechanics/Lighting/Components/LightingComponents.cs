using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Lighting.Components
{
    /// <summary>
    /// Light around an entity's center (collider center when it has one). Full <see cref="Intensity"/> inside
    /// <see cref="Radius"/> x <see cref="InnerFraction"/>, fading smoothly to nothing at <see cref="Radius"/>.
    /// Only matters while a <see cref="DarknessComponent"/> is enabled.
    /// </summary>
    public struct LightSourceComponent
    {
        public float Radius;
        /// <summary>0..1 at the center.</summary>
        public float Intensity;
        /// <summary>Share of the radius that is fully lit (0..1).</summary>
        public float InnerFraction;
        /// <summary>A viewer (the player's own light): darkness is capped within <see cref="DarknessComponent.ViewerRadius"/> of it.</summary>
        public bool IsViewer;

        public LightSourceComponent(float radius, float intensity = 1f, float innerFraction = .45f, bool isViewer = false)
        {
            Radius = radius; Intensity = intensity; InnerFraction = innerFraction; IsViewer = isViewer;
        }
    }

    /// <summary>
    /// Scene darkness: everything outside light is covered by <see cref="Tint"/> at <see cref="Darkness"/> opacity
    /// (keep it below 1 so far things still show as faint outlines). Near a viewer light the cover never exceeds
    /// <see cref="ViewerMaxDarkness"/>, so silhouettes close to the player stay readable. One per world.
    /// </summary>
    public struct DarknessComponent
    {
        public bool Enabled;
        /// <summary>Overlay opacity where no light reaches (0..1).</summary>
        public float Darkness;
        public float ViewerRadius;
        public float ViewerMaxDarkness;
        public Color Tint;
        /// <summary>World pixels between overlay grid vertices (smaller = smoother edges, more vertices).</summary>
        public float CellSize;

        public DarknessComponent(float darkness, float viewerRadius = 220f, float viewerMaxDarkness = .55f, Color? tint = null, float cellSize = 24f)
        {
            Enabled = true; Darkness = darkness; ViewerRadius = viewerRadius; ViewerMaxDarkness = viewerMaxDarkness;
            Tint = tint ?? new Color(4, 3, 10); CellSize = cellSize;
        }
    }
}
