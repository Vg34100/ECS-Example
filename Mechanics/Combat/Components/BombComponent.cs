namespace ECS_Base.Mechanics.Combat.Components
{
    /// <summary>
    /// Bomb that explodes after a timer. <see cref="OwnerId"/> (-1 = none) is never hurt by its own blast.
    /// </summary>
    public struct BombComponent
    {
        public float TimeToExplode;
        public float Radius;
        public float Damage;
        public bool Exploded;
        /// <summary>Entity id of the thrower; its own blast skips it. -1 = nobody is spared.</summary>
        public int OwnerId;

        public BombComponent(float timeToExplode, float radius, float damage, int ownerId = -1)
        {
            TimeToExplode = timeToExplode;
            Radius = radius;
            Damage = damage;
            Exploded = false;
            OwnerId = ownerId;
        }
    }

    /// <summary>One-frame record of a bomb blast (center, radius, owner) for prototype reactions such as breaking walls.
    /// Lives on the explosion entity created by <see cref="Systems.BombSystem"/>.</summary>
    public struct BombBlastComponent
    {
        public Microsoft.Xna.Framework.Vector2 Center;
        public float Radius;
        public int OwnerId;
        /// <summary>True only on the frame the bomb went off.</summary>
        public bool Fresh;
    }
}
