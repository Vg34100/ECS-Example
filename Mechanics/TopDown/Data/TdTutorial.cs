using System.Collections.Generic;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Tutorial.Data;
using ECS_Base.Mechanics.TopDown.Systems;

namespace ECS_Base.Mechanics.TopDown.Data
{
    /// <summary>The first minutes (shared Tutorial sequence): walk, swing, talk to the elder, then the goal.</summary>
    public static class TdTutorial
    {
        public const string Walk = "walk", Sword = "sword", Talk = "talk", Goal = "goal";

        public static IReadOnlyList<TutorialStep> Steps() => new[]
        {
            new TutorialStep
            {
                Id = Walk, Title = "WALK", Body = _ => InputPrompt.Move() + " to walk.",
                Progress = (w, dt) => (TdQuery.Session(w)?.Walked ?? 0f) / 64f,
            },
            new TutorialStep
            {
                Id = Sword, Title = "SWORD", Body = _ => $"Press {TdText.Prompt(TdControls.Sword)} to swing. Cut some tall grass.",
                Progress = (w, dt) => (TdQuery.Session(w)?.Cuts ?? 0) / 2f,
            },
            new TutorialStep
            {
                Id = Talk, Title = "TALK", Body = _ => $"Walk north to the village, face the elder and press {TdText.Prompt(TdControls.Interact)}.",
                Progress = (w, dt) => TdQuery.Session(w)?.Has("talked:elder") == true ? 1f : 0f,
            },
            new TutorialStep
            {
                Id = Goal, Title = "GOAL", Body = _ => $"Bring the three wardstones to the shrine. {TdText.Prompt(TdControls.Map)} shows the map.",
                Duration = 5f, ShowInPips = false, DoneHold = 0f,
            },
        };

        public static bool Suspended(World world)
        {
            var s = TdQuery.Session(world);
            return s == null || TdQuery.Frozen(world, s);
        }

        public static void Finished(World world, bool skipped)
        {
            var s = TdQuery.Session(world);
            if (s == null) return;
            s.Save.TutorialDone = true;
            TdSaveStore.Save(s.Save);
        }

        /// <summary>Movement prompt for the device in use.</summary>
        public static class InputPrompt
        {
            public static string Move() => ECS_Base.Mechanics.Input.InputDeviceTracker.IsGamepad ? "Use the left stick" : "Use WASD or the arrow keys";
        }
    }
}
