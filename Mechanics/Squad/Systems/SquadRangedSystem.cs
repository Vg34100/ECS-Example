using System;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Rendering3D.Components;
using ECS_Base.Mechanics.Squad.Components;
using ECS_Base.Mechanics.Squad.Data;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Squad.Systems
{
    /// <summary>
    /// Ranged attackers (<see cref="SquadRangedComponent"/>): once in range of their attack target they face it and hit it on
    /// their interval (a <see cref="SquadEventType.Latched"/>-free strike: raises <see cref="SquadEventType.RangedHit"/> for the
    /// game's feedback). If the target walks out of range they walk after it again; dead or gone targets release them.
    /// Runs after <see cref="SquadAttackSystem"/>.
    /// </summary>
    public class SquadRangedSystem
    {
        private readonly Func<World, bool> _isSuspended;

        public SquadRangedSystem(Func<World, bool> isSuspended = null) { _isSuspended = isSuspended; }

        public void Update(World world, float deltaTime)
        {
            if (_isSuspended?.Invoke(world) ?? false) return;
            foreach (var e in world.Query<SquadRangedComponent>().ToList())
            {
                if (!world.TryGetComponent<SquadMemberComponent>(e, out var m)) continue;
                var r = world.GetComponent<SquadRangedComponent>(e);
                r.SinceShot += deltaTime;
                if (m.State != SquadState.Working || m.Job != SquadJob.Attack)
                {
                    r.Timer = MathF.Max(0f, r.Timer - deltaTime);
                    world.AddComponent(e, r);
                    continue;
                }
                if (!world.TryGetEntity(m.TargetId, out var target) || !world.TryGetComponent<Transform3DComponent>(target, out var tt) ||
                    !world.TryGetComponent<SwarmTargetComponent>(target, out var st) ||
                    (world.TryGetComponent<StatsComponent>(target, out var stats) && stats.IsDead))
                {
                    var p0 = world.GetComponent<Transform3DComponent>(e).Position;
                    SquadRules.MakeIdle(ref m, p0);
                    world.AddComponent(e, m);
                    world.AddComponent(e, r);
                    continue;
                }
                var mt = world.GetComponent<Transform3DComponent>(e);
                float d = SquadRules.DistanceXZ(mt.Position, tt.Position) - st.Radius;
                if (m.Arrived && d > r.Range * 1.25f)
                {
                    m.Arrived = false; // walk after it
                    m.StateTime = 0f;
                    world.AddComponent(e, m);
                }
                if (m.Arrived)
                {
                    mt.Rotation.Y = MathF.Atan2(-(tt.Position.X - mt.Position.X), -(tt.Position.Z - mt.Position.Z));
                    world.AddComponent(e, mt);
                    r.Timer -= deltaTime;
                    if (r.Timer <= 0f)
                    {
                        r.Timer = r.Interval;
                        r.SinceShot = 0f;
                        var a = world.GetComponent<SquadAbilitiesComponent>(e);
                        float mult = a.Can(SquadAbility.Heavy) || st.LightHitMultiplier <= 0f ? 1f : st.LightHitMultiplier;
                        if (world.TryGetComponent<StatsComponent>(target, out stats))
                        {
                            stats.TakeDamage(r.Damage * mult);
                            world.AddComponent(target, stats);
                        }
                        SquadRules.Raise(world, SquadEventType.RangedHit, tt.Position + new Vector3(0f, .5f, 0f), m.Kind, e.Id, target.Id);
                    }
                }
                world.AddComponent(e, r);
            }
        }
    }
}
