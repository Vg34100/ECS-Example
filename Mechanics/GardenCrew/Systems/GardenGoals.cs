using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.GardenCrew.Components;
using ECS_Base.Mechanics.GardenCrew.Data;
using ECS_Base.Mechanics.GardenCrew.Presentation;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.GardenCrew.Systems
{
    /// <summary>One thing to do: a line of text and a test on the save / today's report.</summary>
    public sealed class GardenGoal
    {
        public string Id = string.Empty;
        public string Text = string.Empty;
        public Func<GardenProgress, GardenDayReport, bool> Done = (_, _) => false;
        /// <summary>Repeatable fallback (today's report), offered when the garden's list is short.</summary>
        public bool Daily;
    }

    /// <summary>
    /// TODAY: three goals picked at the start of each day from an ordered list (roughly the order the garden opens up),
    /// shown under the clock, ticked when done; all three done hatches <see cref="GardenRules.GoalReward"/> carrier
    /// cocoons by the nest. Nothing is saved: the list is recomputed from the save every day.
    /// </summary>
    public class GardenGoalsSystem
    {
        public const int PerDay = 3;

        private static bool Lit(GardenProgress p, params GardenFlag[] flags) => flags.All(p.Has);

        public static readonly IReadOnlyList<GardenGoal> All = new[]
        {
            new GardenGoal { Id = "bridge", Text = "Build the twig bridge over the ditch", Done = (p, r) => p.Has(GardenFlag.BridgeBuilt) },
            new GardenGoal { Id = "dial1", Text = "Bring DIAL PIECE I down from the hill", Done = (p, r) => p.HasTreasure(0) },
            new GardenGoal { Id = "golems", Text = "Wake the rock golems in the rockery", Done = (p, r) => p.IsUnlocked(HelperKind.Golem) },
            new GardenGoal { Id = "stem", Text = "Clear the fallen stem in the flower bed", Done = (p, r) => p.Has(GardenFlag.FallenStemBroken) },
            new GardenGoal { Id = "dial2", Text = "Bring DIAL PIECE II off the top terrace", Done = (p, r) => p.HasTreasure(3) },
            new GardenGoal { Id = "fairies", Text = "Find the leaf fairies in the shed", Done = (p, r) => p.IsUnlocked(HelperKind.Fairy) },
            new GardenGoal { Id = "shedlight", Text = "Light all five lanterns in the shed", Done = (p, r) => Lit(p, GardenFlag.Lantern0, GardenFlag.Lantern1, GardenFlag.Lantern2, GardenFlag.Lantern3, GardenFlag.Lantern4) },
            new GardenGoal { Id = "roots", Text = "Break the root knot by the old tree", Done = (p, r) => p.Has(GardenFlag.RootKnotBroken) },
            new GardenGoal { Id = "dial3", Text = "Bring DIAL PIECE III out of the shed", Done = (p, r) => p.HasTreasure(6) },
            new GardenGoal { Id = "boss", Text = "Beat IRONHORN at the back of the shed", Done = (p, r) => p.Has(GardenFlag.BossDefeated) },
            new GardenGoal { Id = "decklight", Text = "Light the three lanterns under the deck", Done = (p, r) => Lit(p, GardenFlag.Lantern5, GardenFlag.Lantern6, GardenFlag.Lantern7) },
            new GardenGoal { Id = "dial5", Text = "Bring DIAL PIECE V out from under the deck", Done = (p, r) => p.HasTreasure(10) },
            new GardenGoal { Id = "hose", Text = "Turn off the sprinkler and hook up the hose", Done = (p, r) => p.Has(GardenFlag.HoseBuilt) },
            new GardenGoal { Id = "dial6", Text = "Bring DIAL PIECE VI back from the pond island", Done = (p, r) => p.HasTreasure(11) },
            new GardenGoal { Id = "cap", Text = "Find the bottle cap on the compost heap", Done = (p, r) => p.HasTreasure(9) },
            new GardenGoal { Id = "bead", Text = "Find the blue bead by the old tree", Done = (p, r) => p.HasTreasure(12) },
            new GardenGoal { Id = "food", Text = "Carry 20 food home today", Daily = true, Done = (p, r) => r.LootDelivered >= 20 },
            new GardenGoal { Id = "born", Text = "Hatch 15 helpers today", Daily = true, Done = (p, r) => r.Born >= 15 },
            new GardenGoal { Id = "safe", Text = "Bring everyone home before dusk", Daily = true, Done = (p, r) => false },
        };

        /// <summary>Today's goals for a save: the first open ones in order, topped up with daily ones.</summary>
        public static List<GardenGoal> Pick(GardenProgress p, GardenDayReport r)
        {
            var list = All.Where(g => !g.Daily && !g.Done(p, r)).Take(PerDay).ToList();
            foreach (var g in All.Where(g => g.Daily && g.Id != "safe"))
                if (list.Count < PerDay) list.Add(g);
            return list;
        }

        private readonly GardenSession _session;
        private readonly GardenNestSystem _nest;

        public GardenGoalsSystem(GardenSession session, GardenNestSystem nest) { _session = session; _nest = nest; }

        public void Update(World world, float deltaTime)
        {
            if (GardenFlow.IsSuspended(world)) return;
            var s = _session;
            if (s.TodayGoals == null || s.TodayGoalsDay != s.Progress.Day)
            {
                s.TodayGoals = Pick(s.Progress, s.Report);
                s.TodayGoalsDay = s.Progress.Day;
                s.TodayRewarded = false;
            }
            if (s.TodayRewarded || s.TodayGoals.Count == 0) return;
            if (!s.TodayGoals.All(g => g.Done(s.Progress, s.Report))) return;
            s.TodayRewarded = true;
            _nest?.Hatch(world, HelperKind.Carrier, GardenRules.GoalReward);
            s.Banner("TODAY'S GOALS DONE", $"{GardenRules.GoalReward} cocoons wait by the nest.", new Color(250, 214, 88), 5f);
            GardenSounds.Play(GardenSfx.Treasure, .7f, .2f);
        }
    }
}
