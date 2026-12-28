using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.AI.Components
{
    /// <summary>
    /// For keep-range shooters (<see cref="MaintainRangeComponent"/> + a navigation agent) in places with walls: instead of
    /// backing off and strafing blind (which grinds them into walls and keeps losing sight round corners), they pick a
    /// firing spot near their preferred range that can see their target, clear of walls and of other shooters' spots, walk
    /// there round the walls, then hold it (strafing only inside a small leash while sight is kept). Spots are re-picked
    /// every <see cref="RepickInterval"/> s, or at once when the spot loses sight or the target moves away from it.
    /// Without walls in the navigation field nothing changes (plain keep-range). Run by <see cref="Systems.FiringPositionSystem"/>,
    /// read by <see cref="Systems.TargetMovementSystem"/>.
    /// </summary>
    public struct FiringPositionComponent
    {
        public float RepickInterval;
        /// <summary>Close enough to the spot to count as standing on it.</summary>
        public float ArriveRadius;
        /// <summary>How far a holder may strafe away from its spot before turning back.</summary>
        public float LeashRadius;
        /// <summary>Free space wanted round a spot, on top of the body radius.</summary>
        public float WallClearance;

        public Vector2 Spot;
        public bool HasSpot;
        /// <summary>Reached the spot and holding it (strafing inside the leash).</summary>
        public bool Holding;
        public float Timer;
        /// <summary>Strafe direction round the target (+1 / -1), flipped at the leash, a wall or lost sight.</summary>
        public float StrafeSign;

        /// <summary>The usual numbers (an explicit parameterless constructor: plain <c>new()</c> must not zero them).</summary>
        public FiringPositionComponent() : this(.8f, 22f, 46f, 14f) { }

        public FiringPositionComponent(float repickInterval, float arriveRadius = 22f, float leashRadius = 46f, float wallClearance = 14f)
        {
            RepickInterval = repickInterval; ArriveRadius = arriveRadius; LeashRadius = leashRadius; WallClearance = wallClearance;
            Spot = Vector2.Zero; HasSpot = false; Holding = false; Timer = 0f; StrafeSign = 1f;
        }
    }
}
