using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.GardenCrew.Components;
using ECS_Base.Mechanics.GardenCrew.Data;
using ECS_Base.Mechanics.Navigation.Components;
using ECS_Base.Mechanics.Rendering3D.Components;
using ECS_Base.Mechanics.Squad.Components;
using ECS_Base.Mechanics.Squad.Data;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.GardenCrew.Systems
{
    /// <summary>
    /// What a throw can be aimed at in the garden (creatures, loot and treasures, walls, plates, lanterns, puddles, dig
    /// spots) as body spheres for the shared <see cref="ThrowAim"/>, and whether a lock is still good.
    /// </summary>
    public static class GardenAim
    {
        /// <summary>Every aimable thing within <paramref name="range"/> of <paramref name="from"/>; with <paramref name="forKind"/> &gt;= 0 only what that helper type can work on.</summary>
        public static List<AimCandidate> Candidates(World world, Vector3 from, float range, int forKind = -1)
        {
            var list = new List<AimCandidate>();
            SquadAbilitiesComponent? abilities = forKind >= 0 ? GardenKinds.Of(forKind).Abilities : null;
            bool Fits(Entity e) => abilities == null || SquadRules.JobOn(world, abilities.Value, e) != SquadJob.None;
            bool Near(Vector3 p) => SquadRules.DistanceXZ(p, from) <= range;

            foreach (var e in world.Query<SwarmTargetComponent>())
            {
                if (world.HasComponent<SquadIgnoredComponent>(e) || !world.TryGetComponent<Transform3DComponent>(e, out var t) || !Near(t.Position)) continue;
                if (world.TryGetComponent<StatsComponent>(e, out var st) && st.IsDead) continue;
                if (world.TryGetComponent<GardenCreatureComponent>(e, out var gc) && gc.Dead) continue;
                if (!Fits(e)) continue;
                var target = world.GetComponent<SwarmTargetComponent>(e);
                list.Add(new AimCandidate(e.Id, t.Position + new Vector3(0f, target.Radius * .6f, 0f), target.Radius));
            }
            foreach (var e in world.Query<CarryableComponent>())
            {
                var c = world.GetComponent<CarryableComponent>(e);
                if (c.Delivered || !world.TryGetComponent<Transform3DComponent>(e, out var t) || !Near(t.Position) || !Fits(e)) continue;
                list.Add(new AimCandidate(e.Id, t.Position, MathF.Max(.45f, c.Radius)));
            }
            foreach (var e in world.Query<WorkSiteComponent>())
            {
                var s = world.GetComponent<WorkSiteComponent>(e);
                if (s.Type == WorkSiteType.Build || (s.Done && s.Type != WorkSiteType.Press)) continue;
                if (!world.TryGetComponent<Transform3DComponent>(e, out var t) || !Near(t.Position) || !Fits(e)) continue;
                // Flat sites (plates, valves) are low and small to the ray; walls stand up (below).
                float radius = s.Type == WorkSiteType.Press ? s.Radius * .5f : s.Radius * .7f;
                float up = s.Type == WorkSiteType.Press ? .1f : .3f;
                if (world.TryGetComponent<GroundBlockerComponent>(e, out var blocker) && blocker.Active)
                {
                    radius = MathF.Max(radius, MathF.Max(blocker.Half.X, blocker.Half.Y));
                    up = 1f;
                }
                list.Add(new AimCandidate(e.Id, t.Position + new Vector3(0f, up, 0f), MathF.Max(.5f, radius)));
            }
            return list;
        }

        /// <summary>Lock still good: the thing exists, isn't finished / dead / delivered, and is within reach.</summary>
        public static bool StillValid(World world, Vector3 from, int id, float range)
        {
            if (id < 0 || !world.TryGetEntity(id, out var e) || !world.TryGetComponent<Transform3DComponent>(e, out var t)) return false;
            if (world.TryGetComponent<GardenCreatureComponent>(e, out var gc) && gc.Dead) return false;
            if (world.TryGetComponent<StatsComponent>(e, out var st) && st.IsDead) return false;
            if (world.TryGetComponent<CarryableComponent>(e, out var c) && c.Delivered) return false;
            if (world.TryGetComponent<WorkSiteComponent>(e, out var s) && s.Done && s.Type != WorkSiteType.Press) return false;
            return SquadRules.DistanceXZ(t.Position, from) <= range;
        }
    }
}
