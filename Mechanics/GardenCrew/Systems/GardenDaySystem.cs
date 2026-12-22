using System;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.DayCycle.Components;
using ECS_Base.Mechanics.DayCycle.Systems;
using ECS_Base.Mechanics.GardenCrew.Components;
using ECS_Base.Mechanics.GardenCrew.Data;
using ECS_Base.Mechanics.GardenCrew.Presentation;
using ECS_Base.Mechanics.Rendering3D.Components;
using ECS_Base.Mechanics.Squad.Components;
using ECS_Base.Mechanics.Squad.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.GardenCrew.Systems
{
    /// <summary>
    /// Dusk and the end of the day: warns at dusk; when the clock runs out (or the keeper is knocked out) helpers that are
    /// neither following the keeper nor inside the camp are lost, the rest go to the squad / nest, and the day summary opens.
    /// Also tints the light toward evening.
    /// </summary>
    public class GardenDaySystem
    {
        private readonly GardenSession _session;
        private float _knockoutTimer = -1f;

        public GardenDaySystem(GardenSession session) { _session = session; }

        public void Update(World world, float deltaTime)
        {
            if (!DayClockSystem.TryGet(world, out var clock)) return;
            UpdateLight(world, clock);
            if (GardenFlow.IsSuspended(world)) return;

            if (clock.DuskStartedThisFrame)
            {
                _session.Banner("DUSK", "Get everyone back to camp or into your squad before dark.", new Color(255, 170, 110), 5f);
                GardenSounds.Play(GardenSfx.Dusk);
            }

            bool knockedOut = false;
            foreach (var e in world.Query<KeeperComponent>())
                if (world.GetComponent<KeeperComponent>(e).KnockedOut) knockedOut = true;
            if (knockedOut && _knockoutTimer < 0f) _knockoutTimer = 2.2f;
            if (_knockoutTimer >= 0f)
            {
                _knockoutTimer -= deltaTime;
                if (_knockoutTimer < 0f) EndDay(world, knockedOut: true);
                return;
            }
            if (clock.Ended) EndDay(world, knockedOut: false);
        }

        /// <summary>Settles the day: who is saved, who is lost; opens the summary.</summary>
        public void EndDay(World world, bool knockedOut)
        {
            var p = _session.Progress;
            var squad = new int[GardenKinds.Count];
            var camp = new int[GardenKinds.Count];
            int lost = 0;
            foreach (var e in world.Query<SquadMemberComponent>().ToList())
            {
                var m = world.GetComponent<SquadMemberComponent>(e);
                if (world.HasComponent<SquadMemberLostComponent>(e)) continue;
                var pos = world.GetComponent<Transform3DComponent>(e).Position;
                int kind = Math.Clamp(m.Kind, 0, GardenKinds.Count - 1);
                bool following = m.State == SquadState.Following && !knockedOut;
                bool atCamp = SquadRules.DistanceXZ(pos, GardenRules.CampCenter) <= GardenRules.CampRadius + 1f;
                if (following) squad[kind]++;
                else if (atCamp) camp[kind]++;
                else lost++;
            }
            // Cocoons at camp are safe in the nest; wild ones of a known type join the nest too.
            foreach (var e in world.Query<CocoonComponent>().ToList())
            {
                var c = world.GetComponent<CocoonComponent>(e);
                if (!c.Wild || p.IsUnlocked(c.Kind)) camp[(int)c.Kind]++;
            }
            for (int k = 0; k < GardenKinds.Count; k++)
            {
                int toSquad = Math.Min(squad[k], GardenRules.MaxFollowers);
                p.Squad[k] = toSquad;
                p.Stored[k] += camp[k] + (squad[k] - toSquad);
            }
            _session.Report.LostAtDusk = lost;
            _session.Report.Saved = squad.Sum() + camp.Sum();
            _session.Report.KnockedOut = knockedOut;
            p.TotalLost += lost + _session.Report.Eaten;
            p.TotalBorn += _session.Report.Born;
            GardenFlow.Set(world, GardenScreen.DaySummary);
        }

        private static void UpdateLight(World world, DayClockComponent clock)
        {
            foreach (var e in world.Query<Render3DEnvironmentComponent>().ToList())
            {
                var env = world.GetComponent<Render3DEnvironmentComponent>(e);
                float evening = MathHelper.Clamp((clock.Fraction - .6f) / .4f, 0f, 1f);
                float dusk = clock.IsDusk || clock.Ended ? MathHelper.Clamp(1f - clock.Remaining / MathF.Max(1f, clock.DuskSeconds), 0f, 1f) : 0f;
                env.SkyColor = Color.Lerp(Color.Lerp(new Color(150, 206, 236), new Color(236, 176, 130), evening), new Color(70, 60, 96), dusk);
                env.FogColor = Color.Lerp(Color.Lerp(new Color(170, 212, 232), new Color(232, 186, 150), evening), new Color(80, 70, 104), dusk);
                env.SunColor = Color.Lerp(Color.Lerp(new Color(255, 244, 222), new Color(255, 196, 150), evening), new Color(150, 130, 190), dusk);
                env.AmbientColor = Color.Lerp(new Color(118, 124, 136), new Color(84, 80, 110), MathF.Max(evening * .5f, dusk));
                world.AddComponent(e, env);
            }
        }
    }
}
