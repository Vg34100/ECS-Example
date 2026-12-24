using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Hike.Data;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Hike.Playtest
{
    public sealed partial class HikePlaytestBot
    {
        /// <summary>"summit": plays the round 4 summit trail from the chimney to the top with every gear (HikeSummitRun).</summary>
        private static List<Beat> SummitBeats()
        {
            HikeSummitRun run = null;
            HikeSummitRun.Stage logged = HikeSummitRun.Stage.Climb;
            return new List<Beat>
            {
                new Beat
                {
                    Name = "summit-trail", Seconds = 110f,
                    Setup = (w, g) =>
                    {
                        HikeCheats.GiveGear(w, g, HikeGear.Climb | HikeGear.Glide | HikeGear.Dash | HikeGear.Pound | HikeGear.Swim);
                        HikeCheats.SetSeeds(w, g, HikeProgress.MaxSeeds);
                        var start = HikeSummitRun.Starts[0];
                        HikeCheats.Warp(w, g, new Vector2(start.X * 32 + 16, (start.Y + 1) * 32));
                        run = new HikeSummitRun();
                        logged = HikeSummitRun.Stage.Climb;
                        Console.WriteLine("[hike-summit] start CLIMB");
                    },
                    Drive = c =>
                    {
                        if (run == null || c.Game.Mode != HikeMode.Play) { if (c.Game.Mode == HikeMode.Dialogue) c.Pulse(HikeControls.Talk, .6f); return; }
                        var st = c.World.GetComponent<StaminaComponent>(c.Game.Player);
                        var pad = run.Step(c.Game.Progress, c.Body, c.Motor, st, c.Dt, c.Game.Progress.Has(HikeFlags.Summit));
                        if (run.Current != logged)
                        {
                            logged = run.Current;
                            Console.WriteLine($"[hike-summit] {(run.Current == HikeSummitRun.Stage.Done ? "SUMMIT" : "stage " + run.Current.ToString().ToUpperInvariant())} at {c.T:0.0}s");
                        }
                        if (pad.Left) c.Hold(HikeControls.Left);
                        if (pad.Right) c.Hold(HikeControls.Right);
                        if (pad.Up) c.Hold(HikeControls.Up);
                        if (pad.Down) c.Hold(HikeControls.Down);
                        if (pad.Jump) c.Hold(HikeControls.Jump);
                        if (pad.Dash) c.Hold(HikeControls.Dash);
                    },
                },
            };
        }
    }
}
