using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Companion.Components
{
    public enum CompanionState : byte { Following, Aiming, Outbound, Returning }

    /// <summary>
    /// A partner that follows its owner and can be thrown like a boomerang: hold to aim, release to throw, it flies out
    /// to <see cref="Range"/> (or until it hits something) and comes back. The game writes the owner anchor and the
    /// intent each frame and reads <see cref="Position"/> / <see cref="State"/> to resolve hits.
    /// </summary>
    public struct CompanionComponent
    {
        public Vector2 Position;
        public Vector2 Velocity;
        public CompanionState State;
        public Vector2 AimDirection;
        public float Travelled;
        public float Range;
        public float ThrowSpeed;
        public float ReturnSpeed;
        /// <summary>Resting spot relative to the owner anchor, for an owner facing right (mirrored when facing left).</summary>
        public Vector2 FollowOffset;
        /// <summary>Higher = tighter follow (exponential smoothing rate per second).</summary>
        public float FollowSharpness;
        public float Time;
        public float Cooldown;
        public float AimTime;

        /// <summary>Owner position (e.g. its center) and facing, written by the game every frame.</summary>
        public Vector2 OwnerAnchor;
        public int OwnerFacing;

        public CompanionComponent(Vector2 position, float range, float throwSpeed, float returnSpeed, Vector2 followOffset)
        {
            this = default;
            Position = position;
            Range = range;
            ThrowSpeed = throwSpeed;
            ReturnSpeed = returnSpeed;
            FollowOffset = followOffset;
            FollowSharpness = 10f;
            OwnerFacing = 1;
            AimDirection = Vector2.UnitX;
        }

        public readonly bool IsThrown => State == CompanionState.Outbound || State == CompanionState.Returning;
    }

    /// <summary>What the owner wants from the companion this frame.</summary>
    public struct CompanionIntentComponent
    {
        public bool ThrowHeld;
        /// <summary>Aim from the stick / keys (zero = throw where the owner faces).</summary>
        public Vector2 Aim;
    }
}
