using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Rendering3D.Components;
using ECS_Base.Mechanics.Squad.Components;
using ECS_Base.Mechanics.Squad.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Squad.Systems
{
    /// <summary>
    /// Runs the leader's commands: swap type, throw the nearest member of the selected type at the cursor, whistle
    /// members in a growing circle back into the squad, dismiss the squad into groups by type. Idle members the leader
    /// walks into join. Clears the command fields afterwards.
    /// </summary>
    public class SquadCommandSystem
    {
        private readonly Func<World, bool> _isSuspended;

        public SquadCommandSystem(Func<World, bool> isSuspended = null) { _isSuspended = isSuspended; }

        public void Update(World world, float deltaTime)
        {
            bool suspended = _isSuspended?.Invoke(world) ?? false;
            foreach (var leaderEntity in world.Query<SquadLeaderComponent>().ToList())
            {
                var leader = world.GetComponent<SquadLeaderComponent>(leaderEntity);
                if (!suspended && world.TryGetComponent<Transform3DComponent>(leaderEntity, out var lt))
                    Run(world, leaderEntity, ref leader, lt, deltaTime);
                leader.ThrowRequested = false;
                leader.DismissRequested = false;
                leader.SwapDirection = 0;
                if (suspended) leader.WhistleHeld = false;
                world.AddComponent(leaderEntity, leader);
            }
        }

        private static void Run(World world, Entity leaderEntity, ref SquadLeaderComponent leader, Transform3DComponent lt, float dt)
        {
            Vector3 leaderPos = lt.Position;
            var members = new List<(Entity E, SquadMemberComponent M, Vector3 P)>();
            foreach (var e in world.Query<SquadMemberComponent>())
            {
                var m = world.GetComponent<SquadMemberComponent>(e);
                if (m.LeaderId != leaderEntity.Id || !world.TryGetComponent<Transform3DComponent>(e, out var t)) continue;
                members.Add((e, m, t.Position));
            }

            int followers = members.Count(x => x.M.State == SquadState.Following);

            // Join on touch.
            for (int i = 0; i < members.Count && followers < leader.MaxFollowers; i++)
            {
                var (e, m, p) = members[i];
                if (m.State != SquadState.Idle || SquadRules.DistanceXZ(p, leaderPos) > leader.JoinRadius) continue;
                m.State = SquadState.Following;
                m.StateTime = 0f;
                world.AddComponent(e, m);
                members[i] = (e, m, p);
                followers++;
                SquadRules.Raise(world, SquadEventType.Joined, p, m.Kind, e.Id);
            }

            // Whistle.
            leader.Whistling = leader.WhistleHeld;
            if (leader.WhistleHeld)
            {
                leader.WhistleRadius = MathF.Min(leader.WhistleMaxRadius, leader.WhistleRadius + leader.WhistleGrowth * dt);
                if (leader.WhistleRadius > 0f && leader.WhistleRadius < leader.WhistleGrowth * dt * 1.5f)
                    SquadRules.Raise(world, SquadEventType.Whistled, leader.Cursor, -1, leaderEntity.Id);
                for (int i = 0; i < members.Count && followers < leader.MaxFollowers; i++)
                {
                    var (e, m, p) = members[i];
                    if (m.State == SquadState.Following || m.State == SquadState.Thrown) continue;
                    bool inCircle = SquadRules.DistanceXZ(p, leader.Cursor) <= leader.WhistleRadius;
                    bool nearLeader = SquadRules.DistanceXZ(p, leaderPos) <= leader.JoinRadius * 1.5f;
                    if (!inCircle && !nearLeader) continue;
                    m.State = SquadState.Following;
                    m.Job = SquadJob.None;
                    m.TargetId = -1;
                    m.Arrived = false;
                    m.StateTime = 0f;
                    m.RetargetId = -1;
                    world.AddComponent(e, m);
                    members[i] = (e, m, p);
                    followers++;
                    SquadRules.Raise(world, SquadEventType.Joined, p, m.Kind, e.Id);
                }
            }
            else leader.WhistleRadius = 0f;

            // Selected kind: keep it valid, cycle on request.
            var kinds = members.Where(x => x.M.State == SquadState.Following).Select(x => x.M.Kind).Distinct().OrderBy(k => k).ToList();
            if (kinds.Count > 0)
            {
                int index = kinds.IndexOf(leader.SelectedKind);
                if (index < 0) { leader.SelectedKind = kinds[0]; index = 0; }
                if (leader.SwapDirection != 0 && kinds.Count > 1)
                {
                    index = ((index + leader.SwapDirection) % kinds.Count + kinds.Count) % kinds.Count;
                    leader.SelectedKind = kinds[index];
                    SquadRules.Raise(world, SquadEventType.Swapped, leaderPos, leader.SelectedKind, leaderEntity.Id);
                }
            }

            // Throw.
            leader.ThrowTimer = MathF.Max(0f, leader.ThrowTimer - dt);
            if (leader.ThrowRequested && leader.ThrowTimer <= 0f)
            {
                int pick = -1;
                float best = float.MaxValue;
                for (int i = 0; i < members.Count; i++)
                {
                    var (e, m, p) = members[i];
                    if (m.State != SquadState.Following || m.Kind != leader.SelectedKind) continue;
                    float d = SquadRules.DistanceXZ(p, leaderPos);
                    if (d <= leader.ThrowReach && d < best) { best = d; pick = i; }
                }
                if (pick >= 0)
                {
                    var (e, m, p) = members[pick];
                    var abilities = world.GetComponent<SquadAbilitiesComponent>(e);
                    var t = world.GetComponent<Transform3DComponent>(e);
                    Vector3 start = leaderPos + new Vector3(0f, .9f, 0f);
                    int intended = -1;
                    Vector3 aim = leader.Cursor;
                    if (leader.HasThrowTarget && world.TryGetEntity(leader.ThrowTargetId, out var aimed) && world.TryGetComponent<Transform3DComponent>(aimed, out var at))
                    {
                        intended = aimed.Id;
                        aim = LandingSpot(world, aimed, at.Position, leaderPos);
                    }
                    Vector3 target = ClampThrow(leaderPos, aim, leader.ThrowRange * (abilities.ThrowRangeScale <= 0f ? 1f : abilities.ThrowRangeScale));
                    target.Y = SquadRules.RestHeight(abilities) + Terrain3D.Data.TerrainGround.Height(world, target);
                    m.State = SquadState.Thrown;
                    m.Job = SquadJob.None;
                    m.TargetId = -1;
                    m.StateTime = 0f;
                    m.IntendedTargetId = intended;
                    m.Velocity = LaunchVelocity(start, target, abilities.ThrowAirTime <= 0f ? 1f : abilities.ThrowAirTime);
                    t.Position = start;
                    world.AddComponent(e, m);
                    world.AddComponent(e, t);
                    members[pick] = (e, m, start);
                    followers--;
                    leader.ThrowTimer = leader.ThrowCooldown;
                    SquadRules.Raise(world, SquadEventType.Thrown, start, m.Kind, e.Id);
                }
            }

            // Dismiss: groups by type round the leader.
            if (leader.DismissRequested)
            {
                var allKinds = members.Where(x => x.M.State == SquadState.Following).Select(x => x.M.Kind).Distinct().OrderBy(k => k).ToList();
                var perKind = new Dictionary<int, int>();
                Vector3 back = -SquadRules.Forward(lt.Rotation.Y);
                for (int i = 0; i < members.Count; i++)
                {
                    var (e, m, p) = members[i];
                    if (m.State != SquadState.Following) continue;
                    int k = allKinds.IndexOf(m.Kind);
                    float angle = allKinds.Count <= 1 ? 0f : (k - (allKinds.Count - 1) * .5f) * 1.1f;
                    Vector3 dir = Vector3.Transform(back, Matrix.CreateRotationY(angle));
                    perKind.TryGetValue(m.Kind, out int n);
                    perKind[m.Kind] = n + 1;
                    Vector2 spread = SquadRules.Sunflower(n, .45f);
                    Vector3 spot = leaderPos + dir * 3.2f + new Vector3(spread.X, 0f, spread.Y);
                    SquadRules.MakeIdle(ref m, spot);
                    world.AddComponent(e, m);
                    members[i] = (e, m, p);
                }
                if (perKind.Count > 0) SquadRules.Raise(world, SquadEventType.Dismissed, leaderPos, -1, leaderEntity.Id, -1, perKind.Values.Sum());
                followers = 0;
            }

            leader.FollowerCount = members.Count(x => x.M.State == SquadState.Following);
        }

        /// <summary>
        /// Where a throw aimed at <paramref name="target"/> comes down: on a creature's body, at the near edge of loot and of
        /// work sites (walls stand inside their own blockers, so the arc would bonk off their middle).
        /// </summary>
        public static Vector3 LandingSpot(World world, Entity target, Vector3 targetPos, Vector3 from)
        {
            float edge = 0f;
            if (world.TryGetComponent<CarryableComponent>(target, out var c)) edge = c.Radius * .7f;
            else if (world.TryGetComponent<WorkSiteComponent>(target, out var site)) edge = site.Type == WorkSiteType.Press ? 0f : site.Radius * .75f;
            Vector3 d = new Vector3(from.X - targetPos.X, 0f, from.Z - targetPos.Z);
            float len = d.Length();
            if (edge <= 0f || len < 1e-3f) return targetPos;
            return targetPos + d / len * MathF.Min(edge, len * .9f);
        }

        /// <summary>The landing point: the cursor, pulled in to the throw range.</summary>
        public static Vector3 ClampThrow(Vector3 from, Vector3 cursor, float range)
        {
            Vector3 d = new Vector3(cursor.X - from.X, 0f, cursor.Z - from.Z);
            float len = d.Length();
            if (len > range && len > 1e-4f) d *= range / len;
            return new Vector3(from.X + d.X, cursor.Y, from.Z + d.Z);
        }

        /// <summary>Velocity that lands at <paramref name="target"/> (flight time grows with distance).</summary>
        public static Vector3 LaunchVelocity(Vector3 start, Vector3 target, float airTimeScale)
        {
            float dist = SquadRules.DistanceXZ(start, target);
            float time = MathF.Max(.3f, (.32f + .05f * dist) * airTimeScale);
            Vector3 v = new Vector3((target.X - start.X) / time, 0f, (target.Z - start.Z) / time);
            v.Y = (target.Y - start.Y + .5f * SquadRules.Gravity * time * time) / time;
            return v;
        }
    }
}
