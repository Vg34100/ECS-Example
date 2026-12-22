using System.Collections.Generic;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.GardenCrew.Components;
using ECS_Base.Mechanics.Rendering3D.Components;
using ECS_Base.Mechanics.Squad.Components;
using ECS_Base.Mechanics.Squad.Data;
using ECS_Base.Mechanics.Tutorial.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.GardenCrew.Data
{
    /// <summary>First-day tutorial steps for the shared Tutorial mechanic (keys follow rebinding and the last device).</summary>
    public static class GardenTutorial
    {
        public static IReadOnlyList<TutorialStep> Steps(GardenSession session)
        {
            Vector3 start = GardenRules.KeeperStart;
            int throws = 0, whistled = 0;
            return new[]
            {
                new TutorialStep
                {
                    Id = "move", Title = "WALK",
                    Body = _ => $"Walk with {GardenControls.MoveLabel}. Turn the camera with {GardenControls.Label(GardenControls.TurnLeft)} / {GardenControls.Label(GardenControls.TurnRight)}.",
                    Progress = (w, dt) => SquadRules.DistanceXZ(KeeperPos(w), start) / 3f,
                },
                new TutorialStep
                {
                    Id = "pull", Title = "PULL UP HELPERS",
                    Body = _ => $"Stand next to a cocoon and press {GardenControls.Label(GardenControls.Interact)} to pull it up.",
                    Progress = (w, dt) => Followers(w) / 3f,
                },
                new TutorialStep
                {
                    Id = "throw", Title = "THROW",
                    Body = _ => $"Aim with the {GardenControls.CursorLabel.ToLowerInvariant()} and throw a bug with {GardenControls.Label(GardenControls.Throw)}.",
                    OnEnter = _ => throws = 0,
                    Progress = (w, dt) => { throws += SquadRules.CountEvents(w, SquadEventType.Thrown); return throws / 2f; },
                },
                new TutorialStep
                {
                    Id = "carry", Title = "CARRY",
                    Body = _ => "Throw bugs at a seed. They carry it to the nest, and it hatches new cocoons.",
                    Progress = (w, dt) => session.Report.LootDelivered > 0 ? 1f : 0f,
                },
                new TutorialStep
                {
                    Id = "whistle", Title = "WHISTLE",
                    Body = _ => $"Hold {GardenControls.Label(GardenControls.Whistle)} to whistle helpers back into your squad.",
                    OnEnter = _ => whistled = 0,
                    Progress = (w, dt) => { foreach (var e in w.Query<SquadLeaderComponent>()) if (w.GetComponent<SquadLeaderComponent>(e).Whistling) whistled++; return whistled / 20f; },
                },
                TutorialStep.Message("goal", "THE GOAL", "Bring home the four dial pieces. Be back at camp before dusk.", 6f),
            };
        }

        private static Vector3 KeeperPos(World w)
        {
            foreach (var e in w.Query<KeeperComponent>()) return w.GetComponent<Transform3DComponent>(e).Position;
            return Vector3.Zero;
        }

        private static int Followers(World w)
        {
            foreach (var e in w.Query<SquadLeaderComponent>()) return w.GetComponent<SquadLeaderComponent>(e).FollowerCount;
            return 0;
        }
    }
}
