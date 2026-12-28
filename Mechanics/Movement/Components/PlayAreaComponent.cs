using ECS_Base.Mechanics.Core;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Movement.Components
{
    /// <summary>
    /// The rectangle the player may be in right now (inside a level's outer walls). The level builder adds it on an entity
    /// that is cleared with the level; the prototype hands <see cref="PlayArea.Current"/> to ConfineToBoundsSystem, so a body
    /// pushed hard into a wall can never come out on the far side.
    /// </summary>
    public struct PlayAreaComponent
    {
        public Rectangle Bounds;
        public PlayAreaComponent(Rectangle bounds) { Bounds = bounds; }
    }

    public static class PlayArea
    {
        /// <summary>The newest play area in the world, or null when there is none.</summary>
        public static Rectangle? Current(World world)
        {
            Rectangle? found = null;
            int newest = int.MinValue;
            foreach (var entity in world.Query<PlayAreaComponent>())
            {
                if (entity.Id < newest) continue;
                newest = entity.Id;
                found = world.GetComponent<PlayAreaComponent>(entity).Bounds;
            }
            return found;
        }
    }
}
