namespace ECS_Base.Mechanics.DefendAlerts.Components
{
    /// <summary>
    /// Something the player has to protect (an objective with integrity or health). The owner writes <see cref="Fraction"/>
    /// (0..1) and <see cref="Active"/> each frame; <see cref="Systems.DefendedObjectAlertSystem"/> turns falls into alerts:
    /// an alarm (rate limited, faster once low), each threshold crossed on the way down (once, re-armed after a recovery),
    /// entering and leaving the low state. It also keeps the "under attack" state that presentation reads (flash, edge
    /// marker). No game references: the game decides what an alert sounds and looks like.
    /// </summary>
    public struct DefendedObjectComponent
    {
        /// <summary>Shown to the player (e.g. "RELAY A").</summary>
        public string Name;
        /// <summary>0..1, written by the owner.</summary>
        public float Fraction;
        /// <summary>False: no alerts (finished, locked, not started).</summary>
        public bool Active;
        /// <summary>Fractions that raise a threshold alert when crossed downward, highest first (e.g. 0.5, 0.25).</summary>
        public float[] Thresholds;
        /// <summary>At or below this the object is low (faster alarm, red look).</summary>
        public float LowThreshold;
        /// <summary>Seconds between alarms while it keeps falling, and while low.</summary>
        public float AlarmInterval, LowAlarmInterval;
        /// <summary>Seconds the under-attack state lasts after the last fall.</summary>
        public float AttackHold;

        // State (owned by the system).
        public float LastFraction;
        public bool Primed;
        public float UnderAttack;
        public float AlarmCooldown;
        /// <summary>Bit i: threshold i was crossed and has not been recovered past yet.</summary>
        public int Crossed;
        public bool Low;

        public bool IsUnderAttack => Active && UnderAttack > 0f;

        public DefendedObjectComponent(string name, float[] thresholds = null, float lowThreshold = .25f, float alarmInterval = 4f, float lowAlarmInterval = 2f, float attackHold = 1.5f)
        {
            Name = name ?? string.Empty; Fraction = 1f; Active = true;
            Thresholds = thresholds ?? Data.DefendedObjectAlerts.DefaultThresholds;
            LowThreshold = lowThreshold; AlarmInterval = alarmInterval; LowAlarmInterval = lowAlarmInterval; AttackHold = attackHold;
            LastFraction = 1f; Primed = false; UnderAttack = 0f; AlarmCooldown = 0f; Crossed = 0; Low = false;
        }
    }
}
