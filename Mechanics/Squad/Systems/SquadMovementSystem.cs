using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Navigation.Components;
using ECS_Base.Mechanics.Navigation.Data;
using ECS_Base.Mechanics.Rendering3D.Components;
using ECS_Base.Mechanics.Squad.Components;
using ECS_Base.Mechanics.Squad.Data;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Terrain3D.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Squad.Systems
{
    /// <summary>
    /// Moves members: followers walk to their formation spot behind the leader (routed round walls by
    /// <see cref="GroundNavigation"/>), idle members hold their spot, thrown and knocked members fly an arc and pick a
    /// job where they land, working members walk to their job spot. Members push each other apart.
    /// Carry grips and latched attackers are placed by the carry and attack systems.
    /// </summary>
    public class SquadMovementSystem
    {
        private readonly Func<World, bool> _isSuspended;
        private readonly Dictionary<long, List<int>> _grid = new Dictionary<long, List<int>>();
        private readonly List<(Entity E, SquadMemberComponent M, SquadAbilitiesComponent A, Transform3DComponent T)> _members = new();

        public SquadMovementSystem(Func<World, bool> isSuspended = null) { _isSuspended = isSuspended; }

        public void Update(World world, float deltaTime)
        {
            if (_isSuspended?.Invoke(world) ?? false) return;
            var nav = GroundNavigation.For(world);
            var ground = TerrainGround.For(world);

            _members.Clear();
            foreach (var e in world.Query<SquadMemberComponent>())
            {
                if (!world.TryGetComponent<Transform3DComponent>(e, out var t) || !world.TryGetComponent<SquadAbilitiesComponent>(e, out var a)) continue;
                _members.Add((e, world.GetComponent<SquadMemberComponent>(e), a, t));
            }

            // Formation slots per leader, in a stable order.
            var slotOf = new Dictionary<int, int>();
            foreach (var group in _members.Where(x => x.M.State == SquadState.Following).GroupBy(x => x.M.LeaderId))
            {
                int i = 0;
                foreach (var x in group.OrderBy(x => x.M.Kind).ThenBy(x => x.E.Id)) slotOf[x.E.Id] = i++;
            }

            for (int i = 0; i < _members.Count; i++)
            {
                var (e, m, a, t) = _members[i];
                m.StateTime += deltaTime;
                switch (m.State)
                {
                    case SquadState.Following:
                        Follow(world, nav, ground, e, ref m, a, ref t, slotOf.TryGetValue(e.Id, out int slot) ? slot : 0, deltaTime);
                        break;
                    case SquadState.Idle:
                        WalkTo(nav, ground, e, ref m, a, ref t, m.IdleSpot, a.MoveSpeed * .6f, .15f, deltaTime);
                        break;
                    case SquadState.Thrown:
                    case SquadState.Knocked:
                        Fly(world, nav, ground, e, ref m, a, ref t, deltaTime);
                        break;
                    case SquadState.Working:
                        if (!m.Arrived) ApproachJob(world, nav, ground, e, ref m, a, ref t, deltaTime);
                        break;
                }
                if (world.TryGetComponent<GroundBodyComponent>(e, out var body))
                {
                    bool ignore = m.State == SquadState.Thrown || m.State == SquadState.Knocked || (m.State == SquadState.Working && m.Arrived && m.Job != SquadJob.Site);
                    if (body.IgnoreWalls != ignore) { body.IgnoreWalls = ignore; world.AddComponent(e, body); }
                }
                _members[i] = (e, m, a, t);
            }

            Separate(deltaTime);

            foreach (var (e, m, _, t) in _members)
            {
                world.AddComponent(e, m);
                world.AddComponent(e, t);
            }
        }

        private static void Follow(World world, GroundNavigation nav, TerrainHeightField ground, Entity e, ref SquadMemberComponent m, in SquadAbilitiesComponent a, ref Transform3DComponent t, int slot, float dt)
        {
            if (!world.TryGetEntity(m.LeaderId, out var leaderEntity) || !world.TryGetComponent<Transform3DComponent>(leaderEntity, out var lt))
            {
                SquadRules.MakeIdle(ref m, t.Position);
                return;
            }
            float yaw = lt.Rotation.Y;
            Vector3 back = -SquadRules.Forward(yaw);
            Vector2 s = SquadRules.Sunflower(slot, .42f);
            Vector3 right = new Vector3(-back.Z, 0f, back.X);
            float spread = .42f * MathF.Sqrt(slot + .5f);
            Vector3 spot = lt.Position + back * (1.3f + spread * .6f) + right * s.X + back * (s.Y * .5f);
            spot.Y = 0f;
            float dist = SquadRules.DistanceXZ(t.Position, spot);
            float speed = a.MoveSpeed * (dist > 6f ? 1.35f : 1f);
            WalkTo(nav, ground, e, ref m, a, ref t, spot, speed, .2f, dt);
            if (dist < .6f) t.Rotation.Y = TurnToward(t.Rotation.Y, yaw, 8f * dt);
        }

        /// <summary>Walks toward <paramref name="goal"/> on the ground, routed when the goal is out of sight.</summary>
        private static bool WalkTo(GroundNavigation nav, TerrainHeightField ground, Entity e, ref SquadMemberComponent m, in SquadAbilitiesComponent a, ref Transform3DComponent t, Vector3 goal, float speed, float arriveDistance, float dt)
        {
            SettleHeight(ground, a, ref t, dt);
            float dist = SquadRules.DistanceXZ(t.Position, goal);
            if (dist <= arriveDistance) return true;

            m.ReplanTimer -= dt;
            if (m.ReplanTimer <= 0f || m.NavVersion != nav.Version || SquadRules.DistanceXZ(t.Position, m.Waypoint) < .4f)
            {
                m.Waypoint = a.Can(SquadAbility.Fly) ? goal : nav.NextWaypoint(t.Position, goal, Vector3.Zero);
                m.ReplanTimer = .25f + (e.Id % 7) * .03f;
                m.NavVersion = nav.Version;
            }
            Vector3 dir = a.Can(SquadAbility.Fly)
                ? Vector3.Normalize(new Vector3(goal.X - t.Position.X, 0f, goal.Z - t.Position.Z))
                : nav.SteerAlongWalls(t.Position, m.Waypoint, a.Radius, goal);
            if (dir == Vector3.Zero) return false;
            float step = MathF.Min(dist, speed * MathF.Min(1f, .35f + dist) * dt);
            t.Position += dir * step;
            SettleHeight(ground, a, ref t, 0f);
            t.Rotation.Y = TurnToward(t.Rotation.Y, MathF.Atan2(-dir.X, -dir.Z), 10f * dt);
            return false;
        }

        /// <summary>Eases a walker to its rest height over the ground (terrain or flat); walkers never sink into a slope.</summary>
        private static void SettleHeight(TerrainHeightField ground, in SquadAbilitiesComponent a, ref Transform3DComponent t, float dt)
        {
            float floor = TerrainGround.Height(ground, t.Position);
            float height = floor + SquadRules.RestHeight(a);
            if (dt > 0f) t.Position.Y = MathHelper.Lerp(t.Position.Y, height, 1f - MathF.Exp(-10f * dt));
            if (!a.Can(SquadAbility.Fly) && t.Position.Y < height) t.Position.Y = height;
        }

        private static void Fly(World world, GroundNavigation nav, TerrainHeightField ground, Entity e, ref SquadMemberComponent m, in SquadAbilitiesComponent a, ref Transform3DComponent t, float dt)
        {
            Vector3 next = t.Position + m.Velocity * dt;
            float floorNext = TerrainGround.Height(ground, next);
            // Walls are tall: bonk and drop. Cliff faces bonk too (an arc that meets the ground where it can't be stood on).
            if ((next.Y - floorNext < SquadRules.WallHeight && nav.OverlapsBoxes(new Vector3(next.X, 0f, next.Z), a.Radius * .8f)) ||
                (ground != null && next.Y < floorNext + SquadRules.RestHeight(a) && !nav.IsWalkable(next)))
            {
                m.Velocity.X *= -.15f;
                m.Velocity.Z *= -.15f;
                next = t.Position + new Vector3(0f, m.Velocity.Y * dt, 0f);
            }
            m.Velocity.Y -= SquadRules.Gravity * (a.Can(SquadAbility.Fly) ? .8f : 1f) * dt;
            t.Position = next;
            t.Rotation.X += dt * 14f;
            float rest = SquadRules.RestHeight(a) + TerrainGround.Height(ground, t.Position);
            if (m.Velocity.Y > 0f || t.Position.Y > rest) return;

            t.Position.Y = rest;
            t.Rotation.X = 0f;
            var landed = t.Position;
            bool wasKnocked = m.State == SquadState.Knocked;
            int retarget = m.RetargetId;
            int intended = m.IntendedTargetId;
            m.IntendedTargetId = -1;
            SquadRules.MakeIdle(ref m, landed);
            m.RetargetId = retarget;
            SquadRules.Raise(world, SquadEventType.Landed, landed, m.Kind, e.Id);

            // An aimed throw takes the job it was aimed at, wherever it came down.
            if (!wasKnocked && intended >= 0 && SquadRules.TryAssignJobOn(world, ref m, a, intended))
            {
                SquadRules.Raise(world, SquadEventType.JobStarted, landed, m.Kind, e.Id, m.TargetId);
                return;
            }

            if (wasKnocked && retarget >= 0 && world.TryGetEntity(retarget, out var target) &&
                world.TryGetComponent<Transform3DComponent>(target, out var tt) &&
                world.TryGetComponent<SwarmTargetComponent>(target, out var st) &&
                !(world.TryGetComponent<StatsComponent>(target, out var stats) && stats.IsDead) &&
                SquadRules.DistanceXZ(landed, tt.Position) < st.Radius + 5f &&
                SquadRules.CanReach(world, a, st, tt.Position))
            {
                SquadRules.StartJob(ref m, SquadJob.Attack, retarget, m.Slot);
                return;
            }
            if (!wasKnocked && SquadRules.TryAssignJob(world, ref m, a, landed))
                SquadRules.Raise(world, SquadEventType.JobStarted, landed, m.Kind, e.Id, m.TargetId);
        }

        private static void ApproachJob(World world, GroundNavigation nav, TerrainHeightField ground, Entity e, ref SquadMemberComponent m, in SquadAbilitiesComponent a, ref Transform3DComponent t, float dt)
        {
            if (!world.TryGetEntity(m.TargetId, out var target) || !world.TryGetComponent<Transform3DComponent>(target, out var tt))
            {
                SquadRules.MakeIdle(ref m, t.Position);
                return;
            }
            Vector3 goal;
            float arrive;
            switch (m.Job)
            {
                case SquadJob.Carry:
                    var c = world.GetComponent<CarryableComponent>(target);
                    goal = SquadRules.RingPoint(tt.Position, c.Radius + a.Radius * .7f, m.Slot, Math.Max(4, c.MaxCarriers));
                    arrive = .25f;
                    break;
                case SquadJob.Site:
                    var site = world.GetComponent<WorkSiteComponent>(target);
                    if (site.Type == WorkSiteType.Press)
                    {
                        Vector2 s = SquadRules.Sunflower(m.Slot, .38f);
                        goal = tt.Position + new Vector3(s.X, 0f, s.Y);
                    }
                    else goal = SquadRules.RingPoint(tt.Position, site.Radius + a.Radius * .5f, m.Slot, Math.Max(6, site.MaxWorkers));
                    arrive = .25f;
                    break;
                case SquadJob.Attack:
                    var st = world.GetComponent<SwarmTargetComponent>(target);
                    goal = tt.Position;
                    arrive = st.Radius + a.Radius + .15f;
                    // Rangers stop at their range (they don't latch).
                    if (world.TryGetComponent<SquadRangedComponent>(e, out var ranged)) arrive = MathF.Max(arrive, st.Radius + ranged.Range * .9f);
                    break;
                default:
                    SquadRules.MakeIdle(ref m, t.Position);
                    return;
            }
            if (m.StateTime > 12f) { SquadRules.MakeIdle(ref m, t.Position); return; } // could not get there
            if (WalkTo(nav, ground, e, ref m, a, ref t, goal, a.MoveSpeed, arrive, dt))
            {
                m.Arrived = true;
                if (m.Job == SquadJob.Attack && !world.HasComponent<SquadRangedComponent>(e))
                {
                    var st = world.GetComponent<SwarmTargetComponent>(target);
                    Vector3 d = t.Position - tt.Position;
                    d.Y = 0f;
                    if (d.LengthSquared() < 1e-4f) d = Vector3.UnitX;
                    d.Normalize();
                    float h = .2f + (m.Slot % 4) * .18f * st.Radius;
                    m.Anchor = d * st.Radius * .95f + new Vector3(0f, h, 0f);
                    SquadRules.Raise(world, SquadEventType.Latched, t.Position, m.Kind, e.Id, target.Id);
                }
            }
        }

        private void Separate(float dt)
        {
            const float cell = 1f;
            _grid.Clear();
            for (int i = 0; i < _members.Count; i++)
            {
                if (!Separable(_members[i].M)) continue;
                var p = _members[i].T.Position;
                long key = Key((int)MathF.Floor(p.X / cell), (int)MathF.Floor(p.Z / cell));
                if (!_grid.TryGetValue(key, out var list)) _grid[key] = list = new List<int>();
                list.Add(i);
            }
            for (int i = 0; i < _members.Count; i++)
            {
                var (e, m, a, t) = _members[i];
                if (!Separable(m)) continue;
                int cx = (int)MathF.Floor(t.Position.X / cell), cz = (int)MathF.Floor(t.Position.Z / cell);
                Vector3 push = Vector3.Zero;
                for (int dx = -1; dx <= 1; dx++)
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        if (!_grid.TryGetValue(Key(cx + dx, cz + dz), out var list)) continue;
                        foreach (int j in list)
                        {
                            if (j == i) continue;
                            var o = _members[j];
                            float min = (a.Radius + o.A.Radius) * .95f;
                            float ddx = t.Position.X - o.T.Position.X, ddz = t.Position.Z - o.T.Position.Z;
                            float d2 = ddx * ddx + ddz * ddz;
                            if (d2 >= min * min) continue;
                            float d = MathF.Sqrt(MathF.Max(d2, 1e-6f));
                            if (d2 < 1e-6f) { ddx = (e.Id % 3) - 1; ddz = (e.Id % 5) - 2; d = MathF.Max(.01f, MathF.Sqrt(ddx * ddx + ddz * ddz)); }
                            push += new Vector3(ddx / d, 0f, ddz / d) * (min - d) * .5f;
                        }
                    }
                if (push == Vector3.Zero) continue;
                float max = 3f * dt + .02f;
                if (push.Length() > max) push = Vector3.Normalize(push) * max;
                t.Position += push;
                _members[i] = (e, m, a, t);
            }
        }

        private static bool Separable(in SquadMemberComponent m) =>
            m.State == SquadState.Following || m.State == SquadState.Idle || (m.State == SquadState.Working && (!m.Arrived || m.Job == SquadJob.Site));

        private static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;

        private static float TurnToward(float current, float target, float maxStep)
        {
            float diff = MathHelper.WrapAngle(target - current);
            if (MathF.Abs(diff) <= maxStep) return target;
            return MathHelper.WrapAngle(current + MathF.Sign(diff) * maxStep);
        }
    }
}
