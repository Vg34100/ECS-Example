using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;

namespace ECS_Base.Mechanics.Dig.Components
{
    public struct DigBombComponent
    {
        public float Fuse;
        public int Radius;
        public Entity Owner;
        public Vector2 Velocity;
        public Vector2 Remainder;
        /// <summary>Damage to every creature in the blast.</summary>
        public float Damage;

        public DigBombComponent(float fuse, int radius, Entity owner, Vector2 velocity, float damage = 8f)
        {
            Fuse = fuse;
            Radius = radius;
            Owner = owner;
            Velocity = velocity;
            Remainder = Vector2.Zero;
            Damage = damage;
        }
    }

    /// <summary>
    /// Ore a bomb knocked loose (DigBlast): one nugget per few cells of the same ore, worth what mining them pays.
    /// It flies out, settles, and is pulled to the miner when they come close (through rock, so rubble cannot bury it).
    /// </summary>
    public struct DigOreNuggetComponent
    {
        public DigCellType Cell;
        public int Cells;
        public int Gold;
        /// <summary>Part of <see cref="Gold"/> that is gem value (gems:resource pays it as gems, DigEconomy.Collect).</summary>
        public int GemGold;
        public int GemCells;
        public int Iron;
        public Vector2 Velocity;
        public Vector2 Remainder;
        public float Age;
    }
}
