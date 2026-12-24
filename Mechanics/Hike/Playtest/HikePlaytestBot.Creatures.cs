using System.Collections.Generic;
using ECS_Base.Mechanics.Hike.Data;

namespace ECS_Base.Mechanics.Hike.Playtest
{
    public sealed partial class HikePlaytestBot
    {
        /// <summary>
        /// "creatures": pairs with --scenario lineup:creatures (or lineup:frogs): Moss waits so the creatures show their
        /// tells, walks west through the lineup hopping now and then, waits, and walks back.
        /// </summary>
        private static List<Beat> CreatureBeats() => new List<Beat>
        {
            new Beat
            {
                Name = "lineup", Seconds = 15f,
                Drive = c =>
                {
                    if (c.T > 2.5f && c.T < 8f)
                    {
                        c.Hold(HikeControls.Left);
                        c.Pulse(HikeControls.Jump, 1.4f, .25f, 3f);
                    }
                    else if (c.T > 10f && c.T < 14f)
                    {
                        c.Hold(HikeControls.Right);
                        c.Pulse(HikeControls.Jump, 1.7f, .2f, 10.5f);
                    }
                },
            },
        };
    }
}
