using System;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Data;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>Player-facing license notices (rate limited, real time).</summary>
    public static class DigLicenseNotices
    {
        private static long _nextLocked;

        /// <summary>A tool key pressed without its license: say where licenses come from (at most every 4 s).</summary>
        public static void Locked(World world, DigLicense license)
        {
            long now = Environment.TickCount64;
            if (now < _nextLocked) return;
            _nextLocked = now + 4000;
            string name = DigLicenses.Info(license)?.Name ?? "TOOL";
            DigFeedbackUtils.Announce(world, $"NO {name} LICENSE YET: PAY DOWN THE DEBT TO EARN IT");
        }
    }
}
