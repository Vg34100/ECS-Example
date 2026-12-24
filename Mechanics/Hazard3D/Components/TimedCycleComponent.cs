namespace ECS_Base.Mechanics.Hazard3D.Components
{
    /// <summary>
    /// Something that switches on and off on a timer (a sprinkler, a vent, a crusher): <see cref="Active"/> for
    /// <see cref="OnTime"/> seconds, then off for <see cref="OffTime"/>. <see cref="Held"/> forces it off (a valve, a
    /// switch held by the game); it restarts its cycle from "off" when released. <see cref="Warning"/> is true for the
    /// last <see cref="WarnTime"/> seconds before it turns on (for a tell). No game references.
    /// </summary>
    public struct TimedCycleComponent
    {
        public float OnTime, OffTime, WarnTime;
        public float Timer;
        public bool Active, Warning, Held;
        /// <summary>True on the frame it switched on.</summary>
        public bool JustOn;

        public TimedCycleComponent(float onTime, float offTime, float warnTime = .8f, float phase = 0f)
        {
            OnTime = onTime;
            OffTime = offTime;
            WarnTime = warnTime;
            Timer = phase;
            Active = false;
            Warning = false;
            Held = false;
            JustOn = false;
        }

        public readonly float Period => OnTime + OffTime;
    }
}
