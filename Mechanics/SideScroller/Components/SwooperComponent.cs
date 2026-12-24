using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.SideScroller.Components
{
    public enum SwoopState : byte { Home, WindUp, Dive, Recover, Return }

    /// <summary>Line = a straight dive at where the target was (stops on the ground and recovers there); Arc = a U swoop through the target and up the other side.</summary>
    public enum SwoopPath : byte { Line, Arc }

    /// <summary>
    /// A flyer that waits at <see cref="Home"/> (perched or hanging), and when the target comes below it within range,
    /// winds up, swoops (line or arc), recovers, then flies straight back home (through anything) and rests for
    /// <see cref="Rest"/> seconds. Moved by <see cref="Systems.SwooperSystem"/>; needs a body with gravity 0, an intent and a
    /// tuning (the dive moves through the normal collision step, so it stops on walls and floors).
    /// </summary>
    public struct SwooperComponent
    {
        public Vector2 Home;
        public SwoopPath Path;
        /// <summary>Horizontal reach of the trigger (px from the body center).</summary>
        public float TriggerRange;
        /// <summary>The target must be at least <see cref="TriggerMinBelow"/> and at most <see cref="TriggerBelow"/> px below.</summary>
        public float TriggerBelow, TriggerMinBelow;
        public float WindUp, DiveSpeed, Recover, ReturnSpeed, Rest;
        /// <summary>Line: how far past the aimed point the dive continues (px) if nothing stops it.</summary>
        public float Overshoot;

        public SwoopState State;
        public float Timer;
        public Vector2 Start, Aim, End;
        /// <summary>0..1 along the arc, or the distance travelled on a line dive (px).</summary>
        public float Progress;
        public float Length;

        public SwooperComponent(Vector2 home, SwoopPath path, float triggerRange, float triggerBelow, float diveSpeed)
        {
            this = default;
            Home = home;
            Path = path;
            TriggerRange = triggerRange;
            TriggerBelow = triggerBelow;
            TriggerMinBelow = 12f;
            WindUp = 0.45f;
            DiveSpeed = diveSpeed;
            Recover = 1.2f;
            ReturnSpeed = 70f;
            Rest = 1.5f;
            Overshoot = 60f;
        }

        /// <summary>True while it is swooping (games make it harmful and hard to hit then).</summary>
        public readonly bool Attacking => State == SwoopState.Dive;
    }
}
