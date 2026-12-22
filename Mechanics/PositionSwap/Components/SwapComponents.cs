using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.PositionSwap.Components
{
    /// <summary>Something a swap bolt can trade places with (the game decides who carries it: enemies, props...).</summary>
    public struct SwappableComponent
    {
        /// <summary>Seconds the thing is dazed after being swapped (0 = none).</summary>
        public float DazeSeconds;
        public SwappableComponent(float dazeSeconds = 0f) { DazeSeconds = dazeSeconds; }
    }

    /// <summary>A swap bolt in flight: travels straight from its owner until it hits something or runs out of range.</summary>
    public struct SwapBoltComponent
    {
        public int OwnerId;
        public Vector2 Position;
        public Vector2 Direction;
        public float Speed;
        public float Range;
        public float Traveled;
        public bool Done;

        public SwapBoltComponent(int ownerId, Vector2 position, Vector2 direction, float speed, float range)
        {
            OwnerId = ownerId; Position = position; Direction = direction; Speed = speed; Range = range; Traveled = 0f; Done = false;
        }
    }
}
