using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Components
{
    /// <summary>Bat..NestHeart are the first set; the rest came with the reasons-to-dig pass (DigCritterSystem): TOPSOIL
    /// Grub (ore guard), Thief (pilferer), Tick (ceiling dropper); CAVERNS Mimic (ore mimic), Spitter (lobs globs), Mole
    /// (undermines ceilings); DEEP FireBat (dives, burns), Worm (hunts by noise), Slug (burning trail).</summary>
    public enum DigEnemyKind { Bat, Crawler, Burrower, NestHeart, Grub, Thief, Tick, Mimic, Spitter, Mole, FireBat, Worm, Slug }

    /// <summary>
    /// Anything the player's tools can hurt: health, contact damage, a display name (the death cause) and a hit
    /// flash. Pickaxe hits deal 2, drill ticks 1, bombs 6. At 0 it dies (DigCombat).
    /// </summary>
    public struct DigEnemyComponent
    {
        public DigEnemyKind Kind;
        public float Health;
        public float MaxHealth;
        public float ContactDamage;
        public string Name;
        public float HitFlash;
        public Color BaseColor;

        public DigEnemyComponent(DigEnemyKind kind, float health, float contactDamage, string name, Color color)
        {
            Kind = kind;
            Health = health;
            MaxHealth = health;
            ContactDamage = contactDamage;
            Name = name;
            HitFlash = 0f;
            BaseColor = color;
        }
    }

    /// <summary>CAVERNS walker: patrols floors, turns at walls and ledges, falls with gravity, speeds up toward a near player.</summary>
    public struct DigCrawlerComponent
    {
        public int Direction;
        public float Speed;
        public float VelocityY;
        public Vector2 Remainder;
        /// <summary>Seconds before the miner can turn it again (DigCritterAiRules.CrawlerTurnCommit after every turn).</summary>
        public float TurnLock;

        public DigCrawlerComponent(int direction, float speed)
        {
            Direction = direction == 0 ? 1 : direction;
            Speed = speed;
            VelocityY = 0f;
            Remainder = Vector2.Zero;
            TurnLock = 0f;
        }
    }

    /// <summary>MAGMA DEEP tunneller: swims through rock toward a near player, carving a tunnel (which can start cave-ins).</summary>
    public struct DigBurrowerComponent
    {
        public float Speed;
        public float AggroRange;
        public Vector2 Heading;
        public float WanderTimer;
        public Vector2 Remainder;
        public float RumbleTimer;

        public DigBurrowerComponent(float speed, float aggroRange)
        {
            Speed = speed;
            AggroRange = aggroRange;
            Heading = new Vector2(1f, 0f);
            WanderTimer = 0f;
            Remainder = Vector2.Zero;
            RumbleTimer = 0f;
        }
    }

    /// <summary>Objective NEST HEART: a pulsing core that spawns crawlers while the player is near. Destroying it completes the objective.</summary>
    public struct DigNestHeartComponent
    {
        public float SpawnTimer;
        public float SpawnInterval;
        public int MaxBrood;

        public DigNestHeartComponent(float spawnInterval, int maxBrood)
        {
            SpawnTimer = spawnInterval * 0.5f;
            SpawnInterval = spawnInterval;
            MaxBrood = maxBrood;
        }
    }

    /// <summary>Objective RELIC: picked up on touch, carried (lost on death), counted when extracted.</summary>
    public struct DigRelicComponent
    {
        public float Bob;
    }
}
