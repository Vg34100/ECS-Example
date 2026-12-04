using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Checkpoints.Components
{
    /// <summary>
    /// A trigger area that moves a traveller's respawn point once it is entered.
    /// Checkpoints only ever move a respawn point forward: entering one with a lower <see cref="Order"/>
    /// than the traveller's current one does nothing (no back-tracking to an earlier respawn).
    /// </summary>
    public struct CheckpointComponent
    {
        public Rectangle Area;
        /// <summary>Top-left position the traveller is put back at.</summary>
        public Vector2 RespawnPoint;
        public int Order;
        public bool Reached;

        public CheckpointComponent(Rectangle area, Vector2 respawnPoint, int order)
        {
            Area = area;
            RespawnPoint = respawnPoint;
            Order = order;
            Reached = false;
        }
    }

    /// <summary>Where an entity comes back after losing a life. Checkpoints update it; the game decides when to use it.</summary>
    public struct RespawnPointComponent
    {
        public Vector2 Position;
        /// <summary>Order of the checkpoint that set it (-1 = the start position).</summary>
        public int Order;

        public RespawnPointComponent(Vector2 position, int order = -1)
        {
            Position = position;
            Order = order;
        }
    }
}
