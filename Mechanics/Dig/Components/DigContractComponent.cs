using ECS_Base.Mechanics.Dig.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Components
{
    /// <summary>
    /// A CONTRACT day (world singleton, on the run entity): the contract carried across days, the site lift (top of the
    /// map, where haul is banked and the day ends) and the leave confirmation.
    /// </summary>
    public struct DigContractComponent
    {
        public DigContractState State;
        /// <summary>Floor point of the site lift (the arrival cage at the top).</summary>
        public Vector2 LiftFloor;
        /// <summary>Seconds the "use again to leave" confirmation stays armed (0 = not armed).</summary>
        public float LeaveArmed;
        /// <summary>The clock-is-short notice was shown.</summary>
        public bool HurryShown;
    }
}
