using System;
using System.Linq;
using ECS_Base.Mechanics.Combat.Components;

namespace ECS_Base.Mechanics.Combat.Data
{
    /// <summary>How to remix a boss recipe (a harder difficulty layer over the same data).</summary>
    public sealed class BossPatternRemixSettings
    {
        /// <summary>Step durations (and fire intervals) are multiplied by this; under 1 = faster. Move speeds are divided by it, so travel distances stay the same.</summary>
        public float TimeScale { get; init; } = 1f;
        /// <summary>Shots added to every volley that already fires (the fan keeps its spacing).</summary>
        public int ExtraShots { get; init; }
        public float ShotSpeedScale { get; init; } = 1f;
        /// <summary>Append one more phase after the last: a copy of the last phase with <see cref="ClosingExtraShots"/> more shots per volley.</summary>
        public bool AddClosingPhase { get; init; }
        public string ClosingPhaseName { get; init; } = "REMIX";
        public int ClosingExtraShots { get; init; } = 2;
    }

    /// <summary>
    /// Makes a harder copy of a <see cref="BossPatternRecipe"/>: faster steps, denser and quicker volleys, and optionally
    /// one closing phase. Phase names, order and indices are kept (scripts that look phases up keep working); the closing
    /// phase is never added to a recipe with a rewrite finish (its last phase is a scripted ending).
    /// </summary>
    public static class BossPatternRemix
    {
        public static BossPatternRecipe Apply(BossPatternRecipe recipe, BossPatternRemixSettings settings)
        {
            if (recipe == null || settings == null) return recipe;
            var phases = recipe.Phases.Select(p => Phase(p, settings, 0, p.Name, p.Loops, p.ExitBelowHealth, p.InterruptBelowHealth, p.EnterActionId)).ToList();
            if (settings.AddClosingPhase && recipe.RewriteFinishSeconds <= 0f && recipe.Phases.Length > 0)
            {
                var last = recipe.Phases[^1];
                phases.Add(Phase(last, settings, settings.ClosingExtraShots, settings.ClosingPhaseName, 1, 0f, false, null));
            }
            return new BossPatternRecipe
            {
                Name = recipe.Name,
                Phases = phases.ToArray(),
                LoopFrom = Math.Clamp(recipe.LoopFrom, 0, Math.Max(0, phases.Count - 1)),
                RewriteFinishSeconds = recipe.RewriteFinishSeconds,
                FinishPhase = recipe.FinishPhase == null ? null : Phase(recipe.FinishPhase, settings, 0, recipe.FinishPhase.Name, recipe.FinishPhase.Loops, recipe.FinishPhase.ExitBelowHealth, recipe.FinishPhase.InterruptBelowHealth, recipe.FinishPhase.EnterActionId),
            };
        }

        private static BossPatternPhase Phase(BossPatternPhase phase, BossPatternRemixSettings s, int bonusShots, string name, int loops, float exitBelow, bool interrupt, string enterAction) => new()
        {
            Name = name, Loops = loops, ExitBelowHealth = exitBelow, InterruptBelowHealth = interrupt,
            EnterActionId = enterAction, EnterMagnitude = phase.EnterMagnitude,
            Steps = phase.Steps.Select(step => Step(step, s, bonusShots)).ToArray(),
        };

        /// <summary>One remixed step (public for tests).</summary>
        public static BossPatternStep Step(BossPatternStep step, BossPatternRemixSettings s, int bonusShots = 0)
        {
            float time = Math.Clamp(s.TimeScale, .2f, 5f);
            int extra = step.ShotCount > 0 ? Math.Max(0, s.ExtraShots + bonusShots) : 0;
            int shots = step.ShotCount + extra;
            float spread = step.ShotCount > 1 ? step.ShotSpread * (shots - 1) / (step.ShotCount - 1) : extra > 0 ? .18f * (shots - 1) : step.ShotSpread;
            return new BossPatternStep
            {
                Kind = step.Kind, Aim = step.Aim,
                Duration = step.Duration * time, DurationJitter = step.DurationJitter * time,
                Speed = step.Speed / time, Distance = step.Distance, StopAtBounds = step.StopAtBounds,
                ActionId = step.ActionId, EndActionId = step.EndActionId,
                // A magnitude of 0 means "send the duration" (telegraphs sized to the step): keep it 0 so they follow.
                Magnitude = step.Magnitude,
                ShotCount = shots, ShotSpread = spread, ShotSpeed = step.ShotSpeed * s.ShotSpeedScale, ShotDamage = step.ShotDamage,
                FireInterval = step.FireInterval * time, TrackTarget = step.TrackTarget,
            };
        }
    }
}
