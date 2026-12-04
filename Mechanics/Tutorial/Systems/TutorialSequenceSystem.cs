using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Tutorial.Components;
using ECS_Base.Mechanics.Tutorial.Data;
using ECS_Base.Mechanics.UI.Components;

namespace ECS_Base.Mechanics.Tutorial.Systems
{
    /// <summary>
    /// Runs a list of <see cref="TutorialStep"/>s on every entity with a <see cref="TutorialSequenceComponent"/>:
    /// enter a step, poll its completion check, show a "done" tick for <see cref="TutorialStep.DoneHold"/>, move on.
    /// The prototype supplies the steps, a suspend gate (pause, menus: nothing advances and the prompt hides),
    /// a skip check and a finish callback (e.g. persist "tutorial done"). If the entity also has a
    /// <see cref="UITutorialPromptComponent"/>, it is filled every frame.
    /// </summary>
    public sealed class TutorialSequenceSystem
    {
        private readonly IReadOnlyList<TutorialStep> _steps;
        private readonly Func<World, bool> _isSuspended;
        private readonly Func<World, bool> _skipRequested;
        private readonly Action<World, bool> _onFinished;
        private readonly Func<World, string> _skipHint;

        /// <param name="steps">Steps in order.</param>
        /// <param name="isSuspended">True while the game is paused or a menu owns input.</param>
        /// <param name="skipRequested">Polled every frame (even while suspended, so edge detectors stay current).</param>
        /// <param name="onFinished">Called once when the last step completes (false) or the player skips (true).</param>
        /// <param name="skipHint">Corner hint on the prompt, e.g. "[TAB] SKIP".</param>
        public TutorialSequenceSystem(IReadOnlyList<TutorialStep> steps, Func<World, bool> isSuspended = null,
            Func<World, bool> skipRequested = null, Action<World, bool> onFinished = null, Func<World, string> skipHint = null)
        {
            _steps = steps ?? Array.Empty<TutorialStep>();
            _isSuspended = isSuspended;
            _skipRequested = skipRequested;
            _onFinished = onFinished;
            _skipHint = skipHint;
        }

        public IReadOnlyList<TutorialStep> Steps => _steps;

        /// <summary>Creates a tutorial entity (with a prompt panel when <paramref name="promptBounds"/> is given).</summary>
        public static Entity Start(World world, Rectangle? promptBounds = null)
        {
            var entity = world.CreateEntity();
            world.AddComponent(entity, new TutorialSequenceComponent { StepId = string.Empty });
            if (promptBounds.HasValue) world.AddComponent(entity, new UITutorialPromptComponent(promptBounds.Value));
            return entity;
        }

        /// <summary>True while any tutorial in the world has not finished.</summary>
        public static bool IsRunning(World world)
        {
            foreach (var entity in world.Query<TutorialSequenceComponent>())
                if (!world.GetComponent<TutorialSequenceComponent>(entity).Finished) return true;
            return false;
        }

        /// <summary>Id of the current step of the first running tutorial, or null.</summary>
        public static string CurrentStepId(World world)
        {
            foreach (var entity in world.Query<TutorialSequenceComponent>())
            {
                var sequence = world.GetComponent<TutorialSequenceComponent>(entity);
                if (!sequence.Finished) return sequence.StepId;
            }
            return null;
        }

        public void Update(World world, float deltaTime)
        {
            bool suspended = _isSuspended?.Invoke(world) ?? false;
            bool skip = _skipRequested?.Invoke(world) ?? false;
            // Callbacks may spawn entities (OnEnter): snapshot first.
            foreach (var entity in world.Query<TutorialSequenceComponent>().ToList())
            {
                var sequence = world.GetComponent<TutorialSequenceComponent>(entity);
                if (sequence.Finished) { HidePrompt(world, entity); continue; }
                bool finished = false;
                if (!suspended)
                {
                    if (skip) { sequence.Finished = true; sequence.Skipped = true; finished = true; }
                    else finished = Advance(world, ref sequence, deltaTime);
                }
                world.AddComponent(entity, sequence);
                if (finished) { HidePrompt(world, entity); _onFinished?.Invoke(world, sequence.Skipped); }
                else UpdatePrompt(world, entity, sequence, visible: !suspended);
            }
        }

        /// <summary>One unsuspended frame of a sequence. Returns true when it has just finished.</summary>
        internal bool Advance(World world, ref TutorialSequenceComponent sequence, float deltaTime)
        {
            if (sequence.StepIndex >= _steps.Count) { sequence.Finished = true; return true; }
            var step = _steps[sequence.StepIndex];
            if (!sequence.Entered)
            {
                sequence.Entered = true;
                sequence.StepId = step.Id;
                sequence.StepTime = 0f;
                sequence.Progress = 0f;
                sequence.StepDone = false;
                step.OnEnter?.Invoke(world);
            }
            sequence.StepTime += deltaTime;
            if (!sequence.StepDone)
            {
                float progress = step.Progress != null ? step.Progress(world, deltaTime)
                    : step.Duration > 0f ? sequence.StepTime / step.Duration : 1f;
                sequence.Progress = MathHelper.Clamp(progress, 0f, 1f);
                if (progress >= 1f)
                {
                    sequence.StepDone = true;
                    sequence.DoneTimer = step.DoneHold;
                }
            }
            else sequence.DoneTimer -= deltaTime;

            if (sequence.StepDone && sequence.DoneTimer <= 0f)
            {
                sequence.StepIndex++;
                sequence.Entered = false;
                sequence.StepDone = false;
                if (sequence.StepIndex >= _steps.Count) { sequence.Finished = true; return true; }
            }
            return false;
        }

        private void UpdatePrompt(World world, Entity entity, TutorialSequenceComponent sequence, bool visible)
        {
            if (!world.TryGetComponent<UITutorialPromptComponent>(entity, out var prompt)) return;
            prompt.Visible = visible && sequence.Entered && sequence.StepIndex < _steps.Count;
            if (sequence.StepIndex < _steps.Count)
            {
                var step = _steps[sequence.StepIndex];
                prompt.Title = step.Title ?? string.Empty;
                prompt.Body = step.Body?.Invoke(world) ?? string.Empty;
                prompt.Hint = _skipHint?.Invoke(world) ?? string.Empty;
                prompt.Progress = sequence.Progress;
                // A timed message has no tick: it just moves on.
                prompt.Done = sequence.StepDone && step.DoneHold > 0f;
                prompt.StepCount = _steps.Count(s => s.ShowInPips);
                prompt.Step = step.ShowInPips ? _steps.Take(sequence.StepIndex).Count(s => s.ShowInPips) : -1;
            }
            world.AddComponent(entity, prompt);
        }

        private static void HidePrompt(World world, Entity entity)
        {
            if (!world.TryGetComponent<UITutorialPromptComponent>(entity, out var prompt) || !prompt.Visible) return;
            prompt.Visible = false;
            world.AddComponent(entity, prompt);
        }
    }
}
