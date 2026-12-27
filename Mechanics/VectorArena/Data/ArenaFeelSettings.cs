using System;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    public enum ArenaShakeLevel { Off = 0, Low = 1, Normal = 2 }
    public enum ArenaRumbleLevel { Off = 0, Low = 1, High = 2 }

    /// <summary>
    /// Settings > Accessibility rules: SCREEN SHAKE, FLASHES and RUMBLE as values the game applies. Pure functions of
    /// <see cref="VectorSettingsData"/>, so tests never need the real settings file.
    /// </summary>
    public static class ArenaFeelSettings
    {
        /// <summary>Shake strength per level. LOW matches what Reduced Flashing used to do to shake (35%).</summary>
        public static float ShakeScale(ArenaShakeLevel level) => level switch
        {
            ArenaShakeLevel.Off => 0f,
            ArenaShakeLevel.Low => .35f,
            _ => 1f
        };

        /// <summary>Rumble strength per level (HIGH = the designed strengths in <see cref="ArenaJuiceTuning"/>).</summary>
        public static float RumbleScale(ArenaRumbleLevel level) => level switch
        {
            ArenaRumbleLevel.Off => 0f,
            ArenaRumbleLevel.Low => .45f,
            _ => 1f
        };

        public static ArenaShakeLevel Shake(VectorSettingsData settings)
        {
            if (settings == null) return ArenaShakeLevel.Normal;
            if (settings.ScreenShake is int stored) return (ArenaShakeLevel)Math.Clamp(stored, 0, 2);
            return settings.ReducedFlashing ? ArenaShakeLevel.Low : ArenaShakeLevel.Normal;
        }

        public static ArenaRumbleLevel RumbleLevel(VectorSettingsData settings) =>
            settings?.Rumble is int stored ? (ArenaRumbleLevel)Math.Clamp(stored, 0, 2) : ArenaRumbleLevel.High;

        public static string ShakeLabel(ArenaShakeLevel level) => level switch
        {
            ArenaShakeLevel.Off => "OFF",
            ArenaShakeLevel.Low => "LOW",
            _ => "NORMAL"
        };

        public static string RumbleLabel(ArenaRumbleLevel level) => level switch
        {
            ArenaRumbleLevel.Off => "OFF",
            ArenaRumbleLevel.Low => "LOW",
            _ => "HIGH"
        };

        /// <summary>Steps a three-value choice: confirm wraps, arrows clamp.</summary>
        public static int Step(int value, int direction, bool wrap)
        {
            int next = value + direction;
            if (wrap) return next > 2 ? 0 : next < 0 ? 2 : next;
            return Math.Clamp(next, 0, 2);
        }
    }
}
