using System;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Rendering3D.Components;
using ECS_Base.Mechanics.Squad.Components;
using ECS_Base.Mechanics.Squad.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Squad.Systems
{
    /// <summary>
    /// Work sites: Break / Light sites gain work from the members standing at them until done (then release them);
    /// Press sites are held while the members on them weigh enough. Build sites are finished by deliveries
    /// (<see cref="SquadCarrySystem"/>).
    /// </summary>
    public class SquadWorkSiteSystem
    {
        private readonly Func<World, bool> _isSuspended;

        public SquadWorkSiteSystem(Func<World, bool> isSuspended = null) { _isSuspended = isSuspended; }

        public void Update(World world, float deltaTime)
        {
            if (_isSuspended?.Invoke(world) ?? false) return;
            var members = world.Query<SquadMemberComponent>().ToList();
            foreach (var siteEntity in world.Query<WorkSiteComponent>().ToList())
            {
                var site = world.GetComponent<WorkSiteComponent>(siteEntity);
                float work = 0f, press = 0f;
                int workers = 0;
                foreach (var e in members)
                {
                    var m = world.GetComponent<SquadMemberComponent>(e);
                    if (m.State != SquadState.Working || m.Job != SquadJob.Site || m.TargetId != siteEntity.Id || !m.Arrived) continue;
                    var a = world.GetComponent<SquadAbilitiesComponent>(e);
                    if (!a.Can(site.Required)) { SquadRules.MakeIdle(ref m, world.GetComponent<Transform3DComponent>(e).Position); world.AddComponent(e, m); continue; }
                    workers++;
                    work += a.WorkRate;
                    press += a.PressWeight;
                }
                site.Workers = workers;
                switch (site.Type)
                {
                    case WorkSiteType.Break:
                    case WorkSiteType.Light:
                        if (!site.Done)
                        {
                            site.Work = MathF.Min(site.WorkNeeded, site.Work + work * deltaTime);
                            if (site.Work >= site.WorkNeeded)
                            {
                                site.Done = true;
                                var pos = world.TryGetComponent<Transform3DComponent>(siteEntity, out var st) ? st.Position : Vector3.Zero;
                                SquadRules.Raise(world, SquadEventType.SiteDone, pos, -1, siteEntity.Id, -1, workers);
                            }
                        }
                        if (site.Done) Release(world, members, siteEntity.Id);
                        break;
                    case WorkSiteType.Press:
                        site.Pressing = press;
                        site.Held = site.PressNeeded > 0f && press >= site.PressNeeded - 1e-4f;
                        break;
                    case WorkSiteType.Build:
                        if (site.Done) Release(world, members, siteEntity.Id);
                        break;
                }
                world.AddComponent(siteEntity, site);
            }
        }

        private static void Release(World world, System.Collections.Generic.List<Entity> members, int siteId)
        {
            foreach (var e in members)
            {
                var m = world.GetComponent<SquadMemberComponent>(e);
                if (m.State != SquadState.Working || m.Job != SquadJob.Site || m.TargetId != siteId) continue;
                SquadRules.MakeIdle(ref m, world.GetComponent<Transform3DComponent>(e).Position);
                world.AddComponent(e, m);
            }
        }
    }
}
