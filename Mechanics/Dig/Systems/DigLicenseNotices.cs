using System;
using ECS_Base.Mechanics.Core;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>Player-facing license notices (rate limited, real time).</summary>
    public static class DigLicenseNotices
    {
        private static long _nextNoTools;

        /// <summary>Q/E with no other licensed tool: explain where tools come from (at most every 4 s).</summary>
        public static void NoOtherTools(World world)
        {
            long now = Environment.TickCount64;
            if (now < _nextNoTools) return;
            _nextNoTools = now + 4000;
            DigFeedbackUtils.Announce(world, "PICKAXE ONLY: PAY THE DEBT TO EARN TOOL LICENSES");
        }
    }
}
