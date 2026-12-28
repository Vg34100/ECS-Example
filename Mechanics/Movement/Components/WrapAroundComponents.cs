using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Movement.Components
{
    /// <summary>
    /// While one of these exists, marked bodies (<see cref="WrapAroundComponent"/>) that press against an edge of
    /// <see cref="Area"/> on a wrapping axis come back in from the opposite edge (an arena that wraps top to bottom).
    /// </summary>
    public struct WrapAroundAreaComponent
    {
        public Rectangle Area;
        public bool Horizontal, Vertical;
        /// <summary>A body this close to an edge, moving out, wraps (walls and confinement stop it right at the edge).</summary>
        public float EdgeMargin;
        public WrapAroundAreaComponent(Rectangle area, bool horizontal, bool vertical, float edgeMargin = 3f)
        { Area = area; Horizontal = horizontal; Vertical = vertical; EdgeMargin = edgeMargin; }
    }

    /// <summary>This body wraps around a <see cref="WrapAroundAreaComponent"/>'s wrapping edges.</summary>
    public struct WrapAroundComponent
    {
        /// <summary>Times it has wrapped (presentation: a flash at both edges).</summary>
        public int Wraps;
        /// <summary>Where the last wrap left and arrived (presentation).</summary>
        public Vector2 LastFrom, LastTo;
    }
}
