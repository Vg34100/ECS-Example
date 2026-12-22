using System;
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
            float turned = 0f, lastYaw = float.NaN;
            int lastZoom = -1;
            bool zoomed = false;
            return new[]
            {
                new TutorialStep
                {
                    Id = "move", Title = "WALK",
                    Body = _ => $"Walk with {GardenControls.MoveLabel}. The garden is one big place: hills, a ditch, a pond, the rockery and the shed.",
                    Progress = (w, dt) => SquadRules.DistanceXZ(KeeperPos(w), start) / 3f,
                },
                new TutorialStep
                {
                    Id = "camera", Title = "CAMERA",
                    Body = _ => $"Turn the camera with {GardenControls.Label(GardenControls.TurnLeft)} / {GardenControls.Label(GardenControls.TurnRight)}. " +
                                $"{GardenControls.Label(GardenControls.Zoom)} changes the distance, {GardenControls.Label(GardenControls.Recenter)} swings it behind you.",
                    OnEnter = _ => { turned = 0f; lastYaw = float.NaN; lastZoom = -1; zoomed = false; },
                    Progress = (w, dt) =>
                    {
                        foreach (var e in w.Query<ECS_Base.Mechanics.Camera3D.Components.ThirdPersonRigComponent>())
                        {
                            var rig = w.GetComponent<ECS_Base.Mechanics.Camera3D.Components.ThirdPersonRigComponent>(e);
                            if (!float.IsNaN(lastYaw)) turned += MathF.Abs(rig.YawTarget - lastYaw);
                            if (lastZoom >= 0 && rig.Zoom != lastZoom) zoomed = true;
                            lastYaw = rig.YawTarget;
                            lastZoom = rig.Zoom;
                        }
                        return MathF.Min(1f, turned / 1.2f) * .6f + (zoomed ? .4f : 0f);
                    },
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
                new TutorialStep
                {
                    Id = "map", Title = "MAP",
                    Body = _ => $"Press {GardenControls.Label(GardenControls.MapScreen)} to look at the map of the garden.",
                    OnEnter = _ => session.MapSeen = false,
                    Progress = (w, dt) => session.MapSeen ? 1f : 0f,
                },
                TutorialStep.Message("goal", "THE GOAL", "Bring home the four dial pieces. One shines on top of the hill past the ditch. Be back at camp before dusk.", 7f),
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
