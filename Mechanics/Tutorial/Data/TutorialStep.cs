using System;
using ECS_Base.Mechanics.Core;

namespace ECS_Base.Mechanics.Tutorial.Data
{
    /// <summary>
    /// One step of a tutorial sequence. The prototype supplies the text and the completion check;
    /// <see cref="Systems.TutorialSequenceSystem"/> runs them in order.
    /// </summary>
    public sealed class TutorialStep
    {
        /// <summary>Stable name (bots, logs, tests). Not shown.</summary>
        public string Id = string.Empty;
        public string Title = string.Empty;
        /// <summary>Body text, re-evaluated every frame (so key labels follow rebinding or a gamepad being plugged in).</summary>
        public Func<World, string> Body;
        /// <summary>
        /// Completion check, called every unsuspended frame with the step time delta: returns 0..1, done at 1 or more.
        /// Null: the step is a timed message that completes after <see cref="Duration"/> seconds.
        /// </summary>
        public Func<World, float, float> Progress;
        /// <summary>Called once when the step becomes current (spawn dummies, reset counters...).</summary>
        public Action<World> OnEnter;
        /// <summary>Length of a timed step (only used when <see cref="Progress"/> is null).</summary>
        public float Duration = 1.5f;
        /// <summary>How long the "done" tick stays up before the next step.</summary>
        public float DoneHold = .7f;
        /// <summary>Counts toward the step pips (false for an intro/outro message).</summary>
        public bool ShowInPips = true;

        public static TutorialStep Message(string id, string title, string body, float duration) => new TutorialStep
        {
            Id = id, Title = title, Body = _ => body, Duration = duration, DoneHold = 0f, ShowInPips = false
        };
    }
}
