using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Fishing.Data;
using ECS_Base.Mechanics.Hike.Data;
using ECS_Base.Mechanics.Hike.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.Hike.Playtest
{
    /// <summary>
    /// Round 4 footage: "fish" casts at a fishing spot (scenario fishspot:, else Ferris's dock), waits, hooks on the
    /// bite and reels between the fish's pulls; "journal" opens the journal on a mid-game save and pages through the
    /// tabs (journal:&lt;tab&gt; stays on one tab). Logs "[hike-fish] ..." lines.
    /// </summary>
    public sealed partial class HikePlaytestBot
    {
        private float _fishTargetPower = -1f;
        private bool _fishHeldLast;
        private float _fishWaitStart;

        private List<Beat> FishBeats() => new List<Beat> { FishBeat("fish", 9999f, _scenario.FishSpotFor) };

        private Beat FishBeat(string name, float seconds, Func<HikeGame, HikeMarkerSpot?> spotFor) => new Beat
        {
            Name = name, Seconds = seconds,
            Setup = (w, g) =>
            {
                g.Progress.Set(HikeFlags.Met(4));
                var spot = spotFor?.Invoke(g);
                if (spot.HasValue)
                {
                    HikeCheats.Warp(w, g, spot.Value.Foot);
                    HikeFlowSystem.StartFishingAt(w, g, spot.Value);
                }
                else
                {
                    HikeCheats.Warp(w, g, "ferris", 1);
                    HikeFlowSystem.StartFishing(g);
                }
                _fishTargetPower = -1f;
                Console.WriteLine($"[hike-fish] start at {g.FishSpot.Id} region {g.FishRegion} fish {g.Fishing?.Fish.Count ?? 0}");
            },
            Drive = DriveFishing,
        };

        private void DriveFishing(Ctx c)
        {
            var g = c.Game;
            var f = g.Fishing;
            bool hold = false, press = false;
            if (g.Mode == HikeMode.Fishing && f != null && g.FishResultTime <= 0f && g.ModeTime > .4f)
            {
                switch (f.State)
                {
                    case FishingState.Aiming:
                        if (_fishTargetPower < 0f) _fishTargetPower = PickPower(f);
                        press = true;
                        break;
                    case FishingState.Charging:
                        hold = Math.Abs(f.Power - _fishTargetPower) > .025f || f.StateTime < .1f;
                        if (!hold) { Console.WriteLine($"[hike-fish] cast power {f.Power:0.00}"); _fishTargetPower = -1f; _fishWaitStart = c.T; }
                        break;
                    case FishingState.Waiting:
                        foreach (var fish in f.Fish) if (fish.Mood == FishMood.Bite && fish.Timer < fish.Species.HookWindow - .12f) press = true;
                        bool engaged = false;
                        foreach (var fish in f.Fish) if (fish.Mood is FishMood.Approach or FishMood.Nibble or FishMood.Bite) engaged = true;
                        if (!engaged && c.T - _fishWaitStart > 5f) { press = true; _fishWaitStart = c.T - 2f; } // a twitch now and then
                        break;
                    case FishingState.Hooked:
                        hold = f.Tension < .2f || (f.Fight == FightPhase.Calm && f.Tension < .72f);
                        break;
                }
            }
            if ((g.Fishing?.Events & FishingEvents.Caught) != 0) Console.WriteLine($"[hike-fish] caught {g.FishResultFish?.Id} t={c.T:0.0}");
            if ((g.Fishing?.Events & (FishingEvents.Snapped | FishingEvents.Escaped | FishingEvents.MissedWater)) != 0) Console.WriteLine($"[hike-fish] lost {g.Fishing.Events} t={c.T:0.0}");
            if (press && _fishHeldLast) press = false; // needs a fresh press
            if (hold || press) c.Hold(HikeControls.Jump);
            _fishHeldLast = hold || press;
        }

        /// <summary>The cast power whose arc lands well out in the water (about 60% of the way to the far side).</summary>
        private static float PickPower(FishingSession f)
        {
            var reel = f.ReelPoint;
            float far = f.Facing > 0 ? f.Water.Right : f.Water.Left;
            float targetX = reel.X + (far - reel.X) * .6f;
            float best = .5f, bestD = float.MaxValue;
            for (float p = .05f; p <= 1f; p += .02f)
            {
                var pts = f.Trajectory(p, 80, .03f);
                if (pts.Count == 0) continue;
                var end = pts[pts.Count - 1];
                if (end.Y < f.Water.Surface - 1f || !f.Water.IsWater(new Vector2(end.X, f.Water.Surface + 3f))) continue;
                float d = Math.Abs(end.X - targetX);
                if (d < bestD) { bestD = d; best = p; }
            }
            return best;
        }

        private List<Beat> JournalBeats() => new List<Beat>
        {
            new Beat
            {
                Name = "journal", Seconds = 9999f,
                Setup = (w, g) =>
                {
                    if (!_scenario.JournalDemo) HikeCheats.JournalDemo(w, g);
                    HikeCheats.Warp(w, g, "village");
                    var tab = _scenario.JournalTab ?? HikeJournalTab.Quests;
                    HikeFlowSystem.OpenJournal(g, HikeMode.Play);
                    g.Journal.Tab = tab;
                },
                Drive = c =>
                {
                    if (c.Game.Mode != HikeMode.Journal) return;
                    // Page through the tabs (3 s each) unless one was asked for; step down the list once per tab.
                    float k = c.T % 3f;
                    if (_scenario.JournalTab == null && c.T > 2.9f && k < c.Dt * 1.5f) c.Input.Hold(Keys.E, true);
                    if (k > 1.5f && k < 1.5f + c.Dt * 1.5f) c.Hold(HikeControls.Down);
                },
            },
        };
    }
}
