using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.SideScroller.Components
{
    /// <summary>
    /// Crawls along the surface of solid terrain (floors, walls, ceilings, round any corner) at <see cref="Speed"/> px/s,
    /// clockwise or counter-clockwise (<see cref="Spin"/>). <see cref="Normal"/> points from the body into the surface it
    /// clings to (0,1 = standing on a floor). Moved whole pixels by <see cref="Systems.SurfaceCrawlerSystem"/>, never by
    /// the move step (give the body no tuning). Square boxes turn cleanly.
    /// </summary>
    public struct SurfaceCrawlerComponent
    {
        public float Speed;
        /// <summary>+1 or -1: which way round the surface it goes.</summary>
        public int Spin;
        public Point Normal;
        public float Remainder;
        /// <summary>Smoothed angle for drawing (radians; 0 = on a floor).</summary>
        public float DrawAngle;
        public bool Attached;
        /// <summary>Turns back when this far (px) from <see cref="Home"/> (0 = roams the whole surface).</summary>
        public float Leash;
        public Point Home;
        public float LeashCooldown;

        public SurfaceCrawlerComponent(float speed, int spin = 1)
        {
            this = default;
            Speed = speed;
            Spin = spin >= 0 ? 1 : -1;
            Normal = new Point(0, 1);
        }
    }
}
