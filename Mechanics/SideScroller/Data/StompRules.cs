using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.SideScroller.Data
{
    /// <summary>Platformer contact rule: landing on an enemy from above is a stomp, anything else is a hit.</summary>
    public static class StompRules
    {
        /// <summary>
        /// True if <paramref name="attacker"/> comes down onto <paramref name="target"/>: moving down (or level) and its feet
        /// were at most <paramref name="tolerance"/> px below the target's top at the start of the frame.
        /// </summary>
        public static bool IsStomp(Rectangle attacker, float attackerVelocityY, int attackerPreviousBottom, Rectangle target, int tolerance = 6)
        {
            if (!attacker.Intersects(target)) return false;
            if (attackerVelocityY < -10f) return false;
            return attackerPreviousBottom <= target.Top + tolerance;
        }
    }
}
