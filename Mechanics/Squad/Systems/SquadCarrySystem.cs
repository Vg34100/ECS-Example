using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Navigation.Data;
using ECS_Base.Mechanics.Rendering3D.Components;
using ECS_Base.Mechanics.Squad.Components;
using ECS_Base.Mechanics.Squad.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Squad.Systems
{
    /// <summary>
    /// Carrying: members gripping a <see cref="CarryableComponent"/> add their strength; once it reaches the weight the
    /// load travels along the routed path to its destination, faster with spare strength (up to 2x) and as slow as the
    /// slowest carrier. Arrival marks it delivered (the game decides what that pays), adds a delivery to a Build site
    /// destination and releases the carriers there.
    /// </summary>
    public class SquadCarrySystem
    {
        /// <summary>Reference walking speed for the slowest-carrier factor.</summary>
        public const float ReferenceSpeed = 4.5f;
        private readonly Func<World, bool> _isSuspended;

        public SquadCarrySystem(Func<World, bool> isSuspended = null) { _isSuspended = isSuspended; }

        public void Update(World world, float deltaTime)
        {
            if (_isSuspended?.Invoke(world) ?? false) return;
            var nav = GroundNavigation.For(world);
            var ground = Terrain3D.Data.TerrainGround.For(world);

            var grips = new Dictionary<int, List<Entity>>();
            foreach (var e in world.Query<SquadMemberComponent>())
            {
                var m = world.GetComponent<SquadMemberComponent>(e);
                if (m.State != SquadState.Working || m.Job != SquadJob.Carry) continue;
                if (!grips.TryGetValue(m.TargetId, out var list)) grips[m.TargetId] = list = new List<Entity>();
                list.Add(e);
            }

            foreach (var e in world.Query<CarryableComponent>().ToList())
            {
                var c = world.GetComponent<CarryableComponent>(e);
                if (c.Delivered || !world.TryGetComponent<Transform3DComponent>(e, out var t)) continue;
                grips.TryGetValue(e.Id, out var carriers);
                carriers ??= new List<Entity>();

                // Too many hands: the extras let go.
                for (int i = c.MaxCarriers; i < carriers.Count; i++)
                {
                    var m = world.GetComponent<SquadMemberComponent>(carriers[i]);
                    SquadRules.MakeIdle(ref m, world.GetComponent<Transform3DComponent>(carriers[i]).Position);
                    world.AddComponent(carriers[i], m);
                }
                if (carriers.Count > c.MaxCarriers) carriers.RemoveRange(c.MaxCarriers, carriers.Count - c.MaxCarriers);

                float strength = 0f, slowest = float.MaxValue;
                var byKind = new Dictionary<int, float>();
                int arrived = 0;
                foreach (var ce in carriers)
                {
                    var m = world.GetComponent<SquadMemberComponent>(ce);
                    if (!m.Arrived) continue;
                    var a = world.GetComponent<SquadAbilitiesComponent>(ce);
                    strength += a.CarryStrength;
                    slowest = MathF.Min(slowest, a.MoveSpeed);
                    byKind.TryGetValue(m.Kind, out float s);
                    byKind[m.Kind] = s + a.CarryStrength;
                    arrived++;
                }
                c.Strength = strength;
                c.Carriers = arrived;
                c.MajorityKind = byKind.Count == 0 ? -1 : byKind.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key).First().Key;

                Entity destination = null;
                bool hasDestination = world.TryGetEntity(c.DestinationId, out destination) && world.HasComponent<Transform3DComponent>(destination);
                bool wasMoving = c.Moving;
                c.Moving = !c.Stalled && arrived > 0 && strength >= c.Weight - 1e-4f && hasDestination;
                if (c.Moving && !wasMoving) SquadRules.Raise(world, SquadEventType.Lifted, t.Position, c.MajorityKind, e.Id, -1, arrived);

                if (c.Moving)
                {
                    var dt = world.GetComponent<Transform3DComponent>(destination);
                    float destRadius = world.TryGetComponent<SquadDestinationComponent>(destination, out var dc) ? dc.Radius : 1f;
                    Vector3 goal = new Vector3(dt.Position.X, 0f, dt.Position.Z);
                    float extra = MathHelper.Clamp((strength - c.Weight) / MathF.Max(1f, c.Weight), 0f, 1f);
                    float speed = c.BaseSpeed * (1f + extra) * MathHelper.Clamp(slowest / ReferenceSpeed, .4f, 1f);

                    c.ReplanTimer -= deltaTime;
                    if (c.ReplanTimer <= 0f || c.NavVersion != nav.Version || SquadRules.DistanceXZ(t.Position, c.Waypoint) < .5f)
                    {
                        c.Waypoint = nav.NextWaypoint(t.Position, goal, Vector3.Zero);
                        c.ReplanTimer = .35f;
                        c.NavVersion = nav.Version;
                    }
                    // Close to the destination: go straight in (its own blocker would hold the route off).
                    bool close = SquadRules.DistanceXZ(t.Position, goal) <= destRadius + c.Radius + 2.5f;
                    Vector3 dir = close ? SafeDirection(goal - new Vector3(t.Position.X, 0f, t.Position.Z))
                        : nav.SteerAlongWalls(t.Position, c.Waypoint, MathF.Max(.3f, c.Radius * .6f), goal);
                    float dist = SquadRules.DistanceXZ(t.Position, goal);
                    t.Position += dir * MathF.Min(dist, speed * deltaTime);
                    if (!close)
                    {
                        var pushed = nav.PushOut(new Vector3(t.Position.X, 0f, t.Position.Z), MathF.Max(.3f, c.Radius * .6f));
                        t.Position.X = pushed.X;
                        t.Position.Z = pushed.Z;
                    }
                    float carryFloor = Terrain3D.Data.TerrainGround.Height(ground, t.Position);
                    t.Position.Y = MathHelper.Lerp(t.Position.Y, carryFloor + c.CarryHeight + c.Radius * .3f, 1f - MathF.Exp(-8f * deltaTime));
                    if (t.Position.Y < carryFloor + c.RestHeight) t.Position.Y = carryFloor + c.RestHeight;

                    // The destination may itself be a ground blocker (a nest): count the load's own size.
                    if (SquadRules.DistanceXZ(t.Position, goal) <= destRadius + c.Radius)
                    {
                        c.Delivered = true;
                        c.Moving = false;
                        if (world.TryGetComponent<WorkSiteComponent>(destination, out var site) && site.Type == WorkSiteType.Build && !site.Done)
                        {
                            site.Work += 1f;
                            if (site.Work >= site.WorkNeeded) { site.Done = true; SquadRules.Raise(world, SquadEventType.SiteDone, dt.Position, -1, destination.Id); }
                            world.AddComponent(destination, site);
                        }
                        SquadRules.Raise(world, SquadEventType.Delivered, t.Position, c.MajorityKind, e.Id, destination.Id, arrived);
                        foreach (var ce in carriers)
                        {
                            var m = world.GetComponent<SquadMemberComponent>(ce);
                            var mt = world.GetComponent<Transform3DComponent>(ce);
                            SquadRules.MakeIdle(ref m, mt.Position);
                            world.AddComponent(ce, m);
                        }
                        world.AddComponent(e, c);
                        world.AddComponent(e, t);
                        continue;
                    }
                }
                else
                {
                    t.Position.Y = MathHelper.Lerp(t.Position.Y, Terrain3D.Data.TerrainGround.Height(ground, t.Position) + c.RestHeight, 1f - MathF.Exp(-8f * deltaTime));
                }

                // Grips ride along with the load.
                foreach (var ce in carriers)
                {
                    var m = world.GetComponent<SquadMemberComponent>(ce);
                    if (!m.Arrived) continue;
                    var a = world.GetComponent<SquadAbilitiesComponent>(ce);
                    var mt = world.GetComponent<Transform3DComponent>(ce);
                    Vector3 grip = SquadRules.RingPoint(t.Position, c.Radius + a.Radius * .7f, m.Slot, Math.Max(4, c.MaxCarriers));
                    mt.Position = new Vector3(grip.X, Terrain3D.Data.TerrainGround.Height(ground, grip) + SquadRules.RestHeight(a) * (a.Can(SquadAbility.Fly) ? .8f : 1f) + (c.Moving ? MathF.Abs(MathF.Sin(m.StateTime * 14f + m.Slot)) * .06f : 0f), grip.Z);
                    mt.Rotation.Y = MathF.Atan2(-(t.Position.X - grip.X), -(t.Position.Z - grip.Z));
                    world.AddComponent(ce, mt);
                }

                world.AddComponent(e, c);
                world.AddComponent(e, t);
            }
        }

        private static Vector3 SafeDirection(Vector3 v)
        {
            v.Y = 0f;
            return v.LengthSquared() < 1e-6f ? Vector3.Zero : Vector3.Normalize(v);
        }
    }
}
