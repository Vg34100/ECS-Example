using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Navigation.Components;
using ECS_Base.Mechanics.Rendering3D.Components;
using ECS_Base.Mechanics.Squad.Components;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Squad.Data
{
    /// <summary>Shared rules and helpers of the swarm mechanic (spawning, events, picking a job, geometry).</summary>
    public static class SquadRules
    {
        public const float Gravity = 22f;
        /// <summary>Height fliers hover at when not working.</summary>
        public const float HoverHeight = .95f;
        /// <summary>Thrown members landing this close to a job take it.</summary>
        public const float JobSearchRadius = 1.6f;
        /// <summary>Walls are tall: thrown members bonk off them below this height.</summary>
        public const float WallHeight = 2.6f;

        public static Entity SpawnMember(World world, int leaderId, int kind, SquadAbilitiesComponent abilities, Vector3 position, SquadState state)
        {
            var e = world.CreateEntity();
            var member = new SquadMemberComponent(leaderId, kind, state) { IdleSpot = position };
            position.Y = RestHeight(abilities) + Terrain3D.Data.TerrainGround.Height(world, position);
            world.AddComponent(e, member);
            world.AddComponent(e, abilities);
            world.AddComponent(e, new Transform3DComponent(position));
            world.AddComponent(e, new GroundBodyComponent(abilities.Radius));
            return e;
        }

        public static float RestHeight(in SquadAbilitiesComponent abilities) =>
            abilities.Can(SquadAbility.Fly) ? HoverHeight : abilities.Radius;

        public static void Raise(World world, SquadEventType type, Vector3 position, int kind = -1, int subjectId = -1, int otherId = -1, int count = 1)
        {
            var e = world.CreateEntity();
            world.AddComponent(e, new SquadEventComponent { Type = type, Position = position, Kind = kind, SubjectId = subjectId, OtherId = otherId, Count = count });
        }

        /// <summary>Events raised since the last squad cleanup (this frame).</summary>
        public static IEnumerable<SquadEventComponent> Events(World world)
        {
            foreach (var e in world.Query<SquadEventComponent>())
                yield return world.GetComponent<SquadEventComponent>(e);
        }

        public static int CountEvents(World world, SquadEventType type)
        {
            int n = 0;
            foreach (var ev in Events(world)) if (ev.Type == type) n++;
            return n;
        }

        /// <summary>Marks a member as lost (eaten, drowned); it is removed at the next squad cleanup.</summary>
        public static void Lose(World world, Entity member, int byId = -1)
        {
            if (!world.HasComponent<SquadMemberLostComponent>(member))
                world.AddComponent(member, new SquadMemberLostComponent(byId));
        }

        /// <summary>Puts a member down where it stands.</summary>
        public static void MakeIdle(ref SquadMemberComponent member, Vector3 position)
        {
            member.State = SquadState.Idle;
            member.Job = SquadJob.None;
            member.TargetId = -1;
            member.Arrived = false;
            member.StateTime = 0f;
            member.IdleSpot = new Vector3(position.X, 0f, position.Z);
        }

        public static void StartJob(ref SquadMemberComponent member, SquadJob job, int targetId, int slot)
        {
            member.State = SquadState.Working;
            member.Job = job;
            member.TargetId = targetId;
            member.Arrived = false;
            member.StateTime = 0f;
            member.Slot = slot;
            member.ReplanTimer = 0f;
            if (job == SquadJob.Attack) member.RetargetId = targetId;
        }

        /// <summary>Forward (facing) of a yaw angle, matching <c>PlayerInput3DSystem</c>.</summary>
        public static Vector3 Forward(float yaw) => new Vector3(-MathF.Sin(yaw), 0f, -MathF.Cos(yaw));

        public static float DistanceXZ(Vector3 a, Vector3 b)
        {
            float dx = a.X - b.X, dz = a.Z - b.Z;
            return MathF.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Sunflower spread: point <paramref name="index"/> of a packed disc with the given spacing.</summary>
        public static Vector2 Sunflower(int index, float spacing)
        {
            float r = spacing * MathF.Sqrt(index + .5f);
            float a = index * 2.39996f;
            return new Vector2(MathF.Cos(a) * r, MathF.Sin(a) * r);
        }

        /// <summary>Spot on a ring round a job (carry grips, site places).</summary>
        public static Vector3 RingPoint(Vector3 center, float radius, int slot, int slotsAround)
        {
            float a = slot * MathHelper.TwoPi / Math.Max(1, slotsAround) + (slot / Math.Max(1, slotsAround)) * .4f;
            return new Vector3(center.X + MathF.Cos(a) * radius, 0f, center.Z + MathF.Sin(a) * radius);
        }

        /// <summary>
        /// A job near <paramref name="position"/> for a member with these abilities: an attackable target, then loot with
        /// a free grip, then a work site that needs it. Returns false (and leaves the member alone) when nothing fits.
        /// </summary>
        public static bool TryAssignJob(World world, ref SquadMemberComponent member, in SquadAbilitiesComponent abilities, Vector3 position, float searchRadius = JobSearchRadius)
        {
            Entity best = null;
            SquadJob bestJob = SquadJob.None;
            float bestScore = float.MaxValue;

            if (abilities.Can(SquadAbility.Attack))
                foreach (var e in world.Query<SwarmTargetComponent>())
                {
                    if (world.HasComponent<SquadIgnoredComponent>(e) || !world.TryGetComponent<Transform3DComponent>(e, out var t)) continue;
                    if (world.TryGetComponent<StatsComponent>(e, out var stats) && stats.IsDead) continue;
                    var target = world.GetComponent<SwarmTargetComponent>(e);
                    if (!CanReach(world, abilities, target, t.Position)) continue;
                    float d = DistanceXZ(position, t.Position) - target.Radius;
                    if (d < searchRadius && d < bestScore) { best = e; bestJob = SquadJob.Attack; bestScore = d; }
                }

            if (best == null && abilities.Can(SquadAbility.Carry) && abilities.CarryStrength > 0f)
                foreach (var e in world.Query<CarryableComponent>())
                {
                    if (world.HasComponent<SquadIgnoredComponent>(e) || !world.TryGetComponent<Transform3DComponent>(e, out var t)) continue;
                    var c = world.GetComponent<CarryableComponent>(e);
                    if (c.Delivered || !CanGrip(abilities, c) || CountJob(world, SquadJob.Carry, e.Id) >= c.MaxCarriers) continue;
                    float d = DistanceXZ(position, t.Position) - c.Radius;
                    if (d < searchRadius && d < bestScore) { best = e; bestJob = SquadJob.Carry; bestScore = d; }
                }

            if (best == null)
                foreach (var e in world.Query<WorkSiteComponent>())
                {
                    if (world.HasComponent<SquadIgnoredComponent>(e) || !world.TryGetComponent<Transform3DComponent>(e, out var t)) continue;
                    var site = world.GetComponent<WorkSiteComponent>(e);
                    if (site.Type == WorkSiteType.Build || (site.Done && site.Type != WorkSiteType.Press)) continue;
                    if (!abilities.Can(site.Required)) continue;
                    if (CountJob(world, SquadJob.Site, e.Id) >= site.MaxWorkers) continue;
                    float d = DistanceXZ(position, t.Position) - site.Radius;
                    if (d < searchRadius && d < bestScore) { best = e; bestJob = SquadJob.Site; bestScore = d; }
                }

            if (best == null) return false;
            StartJob(ref member, bestJob, best.Id, CountJob(world, bestJob, best.Id));
            return true;
        }

        /// <summary>Can a member with these abilities strike a target standing at <paramref name="at"/> (fliers and reach hit it in the air)?</summary>
        public static bool CanReach(World world, in SquadAbilitiesComponent abilities, in SwarmTargetComponent target, Vector3 at) =>
            at.Y - Terrain3D.Data.TerrainGround.Height(world, at) <= target.AirborneHeight || abilities.Can(SquadAbility.Fly) || abilities.Can(SquadAbility.Reach);

        /// <summary>Can a member with these abilities grip this load (strength aside)?</summary>
        public static bool CanGrip(in SquadAbilitiesComponent abilities, in CarryableComponent load)
        {
            if (!abilities.Can(SquadAbility.Carry) || abilities.CarryStrength <= 0f) return false;
            if (load.Requires != SquadAbility.None && !abilities.Can(load.Requires)) return false;
            if (abilities.CarryOnlyMatching && load.Requires == SquadAbility.None) return false;
            return true;
        }

        /// <summary>
        /// The job a member with these abilities would do on <paramref name="e"/> (attack it, carry it, work at it), or
        /// <see cref="SquadJob.None"/> when it can't (wrong ability, full, done, out of reach).
        /// </summary>
        public static SquadJob JobOn(World world, in SquadAbilitiesComponent abilities, Entity e)
        {
            if (e == null || world.HasComponent<SquadIgnoredComponent>(e) || !world.TryGetComponent<Transform3DComponent>(e, out var t)) return SquadJob.None;
            if (abilities.Can(SquadAbility.Attack) && world.TryGetComponent<SwarmTargetComponent>(e, out var target))
            {
                if (world.TryGetComponent<StatsComponent>(e, out var stats) && stats.IsDead) return SquadJob.None;
                return CanReach(world, abilities, target, t.Position) ? SquadJob.Attack : SquadJob.None;
            }
            if (world.TryGetComponent<CarryableComponent>(e, out var c))
                return !c.Delivered && CanGrip(abilities, c) && CountJob(world, SquadJob.Carry, e.Id) < c.MaxCarriers ? SquadJob.Carry : SquadJob.None;
            if (world.TryGetComponent<WorkSiteComponent>(e, out var site))
            {
                if (site.Type == WorkSiteType.Build || (site.Done && site.Type != WorkSiteType.Press) || !abilities.Can(site.Required)) return SquadJob.None;
                return CountJob(world, SquadJob.Site, e.Id) < site.MaxWorkers ? SquadJob.Site : SquadJob.None;
            }
            return SquadJob.None;
        }

        /// <summary>Starts the job on one chosen entity (an aimed throw's target); false when this member can't do it.</summary>
        public static bool TryAssignJobOn(World world, ref SquadMemberComponent member, in SquadAbilitiesComponent abilities, int targetId)
        {
            if (targetId < 0 || !world.TryGetEntity(targetId, out var e)) return false;
            var job = JobOn(world, abilities, e);
            if (job == SquadJob.None) return false;
            StartJob(ref member, job, e.Id, CountJob(world, job, e.Id));
            return true;
        }

        /// <summary>How many members have <paramref name="job"/> on entity <paramref name="targetId"/>.</summary>
        public static int CountJob(World world, SquadJob job, int targetId)
        {
            int n = 0;
            foreach (var e in world.Query<SquadMemberComponent>())
            {
                var m = world.GetComponent<SquadMemberComponent>(e);
                if (m.State == SquadState.Working && m.Job == job && m.TargetId == targetId) n++;
            }
            return n;
        }

        /// <summary>Members following <paramref name="leaderId"/>, counted per kind (index = kind).</summary>
        public static int CountFollowers(World world, int leaderId, int kind = -1)
        {
            int n = 0;
            foreach (var e in world.Query<SquadMemberComponent>())
            {
                var m = world.GetComponent<SquadMemberComponent>(e);
                if (m.LeaderId == leaderId && m.State == SquadState.Following && (kind < 0 || m.Kind == kind)) n++;
            }
            return n;
        }
    }
}
