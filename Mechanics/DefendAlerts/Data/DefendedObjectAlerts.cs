using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.DefendAlerts.Components;

namespace ECS_Base.Mechanics.DefendAlerts.Data
{
    public enum DefendAlertKind
    {
        /// <summary>It is losing integrity (rate limited by AlarmInterval / LowAlarmInterval).</summary>
        Alarm,
        /// <summary>Fell past Thresholds[ThresholdIndex] (once until it recovers past it).</summary>
        Threshold,
        /// <summary>Entered the low state.</summary>
        Low,
        /// <summary>Left the low state (recovered past LowThreshold + Rearm).</summary>
        Recovered,
    }

    public readonly struct DefendAlert
    {
        public readonly DefendAlertKind Kind;
        public readonly int ThresholdIndex;
        public readonly float Fraction;
        public DefendAlert(DefendAlertKind kind, float fraction, int thresholdIndex = -1) { Kind = kind; Fraction = fraction; ThresholdIndex = thresholdIndex; }
        public override string ToString() => ThresholdIndex >= 0 ? $"{Kind}[{ThresholdIndex}] at {Fraction:0.00}" : $"{Kind} at {Fraction:0.00}";
    }

    /// <summary>The alert rules of <see cref="DefendedObjectComponent"/> as a pure step (tests drive it directly).</summary>
    public static class DefendedObjectAlerts
    {
        public static readonly float[] DefaultThresholds = { .5f, .25f };
        /// <summary>A crossed threshold (or the low state) re-arms once the object recovers this far past it.</summary>
        public const float Rearm = .1f;
        /// <summary>Smaller changes are not a fall (float noise).</summary>
        public const float MinDrop = .00001f;

        /// <summary>One frame: reads <c>Fraction</c>/<c>Active</c>, updates the state, appends what happened to <paramref name="alerts"/>.</summary>
        public static void Step(ref DefendedObjectComponent d, float deltaTime, List<DefendAlert> alerts)
        {
            float fraction = Math.Clamp(d.Fraction, 0f, 1f);
            if (!d.Active)
            {
                d.UnderAttack = 0f; d.Low = false; d.Primed = false; d.Crossed = 0; d.AlarmCooldown = 0f;
                d.LastFraction = fraction;
                return;
            }
            if (!d.Primed) { d.Primed = true; d.LastFraction = fraction; return; }

            d.AlarmCooldown = Math.Max(0f, d.AlarmCooldown - deltaTime);
            d.UnderAttack = Math.Max(0f, d.UnderAttack - deltaTime);
            float last = d.LastFraction;
            if (last - fraction > MinDrop)
            {
                d.UnderAttack = d.AttackHold;
                if (d.AlarmCooldown <= 0f)
                {
                    alerts?.Add(new DefendAlert(DefendAlertKind.Alarm, fraction));
                    d.AlarmCooldown = fraction <= d.LowThreshold ? d.LowAlarmInterval : d.AlarmInterval;
                }
            }

            var thresholds = d.Thresholds ?? DefaultThresholds;
            for (int i = 0; i < thresholds.Length && i < 31; i++)
            {
                int bit = 1 << i;
                float t = thresholds[i];
                if ((d.Crossed & bit) == 0 && fraction <= t && last > t)
                {
                    d.Crossed |= bit;
                    alerts?.Add(new DefendAlert(DefendAlertKind.Threshold, fraction, i));
                }
                else if ((d.Crossed & bit) != 0 && fraction > t + Rearm) d.Crossed &= ~bit;
            }

            if (!d.Low && fraction <= d.LowThreshold)
            {
                d.Low = true;
                alerts?.Add(new DefendAlert(DefendAlertKind.Low, fraction));
            }
            else if (d.Low && fraction > d.LowThreshold + Rearm)
            {
                d.Low = false;
                alerts?.Add(new DefendAlert(DefendAlertKind.Recovered, fraction));
            }
            d.LastFraction = fraction;
        }
    }
}
