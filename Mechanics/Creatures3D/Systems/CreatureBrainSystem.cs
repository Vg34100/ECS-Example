using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Creatures3D.Components;
using ECS_Base.Mechanics.Navigation.Data;
using ECS_Base.Mechanics.Rendering3D.Components;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Creatures3D.Systems
{
    /// <summary>What happens to prey a creature catches. The game decides (remove a helper, hurt the leader...).</summary>
    public interface ICreaturePreyHandler
    {
        void Swallow(World world, Entity prey, Entity creature);
        void Hurt(World world, Entity prey, Entity creature, float damage, Vector3 push);
    }

    /// <summary>Default handler: swallowed prey is removed, hurt prey loses <see cref="StatsComponent"/> health.</summary>
    public sealed class DefaultPreyHandler : ICreaturePreyHandler
    {
        public void Swallow(World world, Entity prey, Entity creature) => world.RemoveEntity(prey);
        public void Hurt(World world, Entity prey, Entity creature, float damage, Vector3 push)
        {
            if (!world.TryGetComponent<StatsComponent>(prey, out var stats)) return;
            stats.TakeDamage(damage);
            world.AddComponent(prey, stats);
        }
    }

    /// <summary>
    /// Runs every <see cref="CreatureComponent"/>: wander / chase / wind-up / strike / recover, routed round walls by
    /// <see cref="GroundNavigation"/>, plus fliers' rest cycle and lobbed projectiles. Dead creatures
    /// (<see cref="StatsComponent.IsDead"/>) are left to the game.
    /// </summary>
    public class CreatureBrainSystem
    {
        private readonly Func<World, bool> _isSuspended;
        private readonly ICreaturePreyHandler _handler;
        private readonly List<(Entity E, CreaturePreyComponent P, Vector3 Pos)> _prey = new();

        public CreatureBrainSystem(ICreaturePreyHandler handler = null, Func<World, bool> isSuspended = null)
        {
            _handler = handler ?? new DefaultPreyHandler();
            _isSuspended = isSuspended;
        }

        public void Update(World world, float deltaTime)
        {
            foreach (var e in world.Query<CreatureEventComponent>().ToList()) world.RemoveEntity(e);
            if (_isSuspended?.Invoke(world) ?? false) return;
            var nav = GroundNavigation.For(world);
            _ground = Terrain3D.Data.TerrainGround.For(world);

            _prey.Clear();
            foreach (var e in world.Query<CreaturePreyComponent>())
            {
                var p = world.GetComponent<CreaturePreyComponent>(e);
                if (p.Hidden || !world.TryGetComponent<Transform3DComponent>(e, out var t)) continue;
                if (world.TryGetComponent<StatsComponent>(e, out var s) && s.IsDead) continue;
                _prey.Add((e, p, t.Position));
            }

            foreach (var e in world.Query<CreatureComponent>().ToList())
            {
                if (!world.TryGetComponent<Transform3DComponent>(e, out var t)) continue;
                if (world.TryGetComponent<StatsComponent>(e, out var stats) && stats.IsDead) continue;
                var c = world.GetComponent<CreatureComponent>(e);
                if (!c.Asleep) Think(world, nav, e, ref c, ref t, deltaTime);
                Fly(world, e, ref c, ref t, deltaTime);
                world.AddComponent(e, c);
                world.AddComponent(e, t);
            }

            UpdateProjectiles(world, deltaTime);
        }

        private void Think(World world, GroundNavigation nav, Entity e, ref CreatureComponent c, ref Transform3DComponent t, float dt)
        {
            c.Timer -= dt;
            c.Cooldown = MathF.Max(0f, c.Cooldown - dt);
            float homeDist = Dist(t.Position, c.Home);
            int target = FindTarget(c, t.Position, out Vector3 targetPos, out float targetDist);

            switch (c.Mode)
            {
                case CreatureMode.Wander:
                    if (target >= 0 && homeDist <= c.LeashRadius) { c.Mode = CreatureMode.Chase; c.TargetId = target; break; }
                    if (c.Stationary) break;
                    if (c.Timer <= 0f || Dist(t.Position, c.MoveGoal) < .4f)
                    {
                        var rng = WorldRandom.Get(world);
                        float a = (float)rng.NextDouble() * MathHelper.TwoPi, r = (float)rng.NextDouble() * c.WanderRadius;
                        c.MoveGoal = c.Home + new Vector3(MathF.Cos(a) * r, 0f, MathF.Sin(a) * r);
                        c.Timer = 2.5f + (float)rng.NextDouble() * 3f;
                    }
                    Move(nav, e, ref c, ref t, c.MoveGoal, c.Speed * .45f, dt);
                    break;

                case CreatureMode.Return:
                    if (c.Stationary || Dist(t.Position, c.Home) < 1f) { c.Mode = CreatureMode.Wander; c.Timer = 0f; break; }
                    Move(nav, e, ref c, ref t, c.Home, c.Speed * .8f, dt);
                    break;

                case CreatureMode.Chase:
                    if (target < 0 || (!c.Stationary && homeDist > c.LeashRadius + 2f)) { c.Mode = c.Stationary ? CreatureMode.Wander : CreatureMode.Return; c.TargetId = -1; break; }
                    c.TargetId = target;
                    Face(ref t, targetPos, c.TurnSpeed, dt);
                    var attack = c.Cooldown <= 0f ? ChooseAttack(world, e, c, targetDist) : CreatureAttack.None;
                    if (attack != CreatureAttack.None)
                    {
                        c.Mode = CreatureMode.Windup;
                        c.PendingAttack = attack;
                        c.Timer = WindupOf(world, e, attack);
                        if (attack == CreatureAttack.Charge) c.ChargeDirection = Ground(targetPos - t.Position);
                        Raise(world, CreatureEventType.Windup, attack, t.Position, e.Id);
                        break;
                    }
                    if (c.Stationary) break;
                    if (world.TryGetComponent<CreatureSpitComponent>(e, out var spit) && targetDist < spit.KeepAway)
                        Move(nav, e, ref c, ref t, t.Position + Ground(t.Position - targetPos) * 3f, c.Speed * .8f, dt, faceMove: false);
                    else if (targetDist > c.Radius + .3f)
                        Move(nav, e, ref c, ref t, targetPos, c.Speed, dt, faceMove: false);
                    break;

                case CreatureMode.Windup:
                    if (c.PendingAttack == CreatureAttack.Charge)
                    {
                        if (target >= 0) c.ChargeDirection = Ground(Vector3.Lerp(c.ChargeDirection, Ground(targetPos - t.Position), MathF.Min(1f, dt * 2f)));
                        t.Rotation.Y = MathF.Atan2(-c.ChargeDirection.X, -c.ChargeDirection.Z);
                    }
                    else if (target >= 0) Face(ref t, targetPos, c.TurnSpeed * .4f, dt);
                    if (c.Timer > 0f) break;
                    Strike(world, nav, e, ref c, ref t, targetPos);
                    break;

                case CreatureMode.Charge:
                    var charge = world.GetComponent<CreatureChargeComponent>(e);
                    Vector3 next = t.Position + c.ChargeDirection * charge.Speed * dt;
                    if (nav.Overlaps(new Vector3(next.X, 0f, next.Z), c.Radius * .8f))
                    {
                        c.Mode = CreatureMode.Recover;
                        c.Stunned = true;
                        c.Timer = charge.StunTime;
                        Raise(world, CreatureEventType.ChargeHitWall, t.Position, e.Id);
                        break;
                    }
                    t.Position = next;
                    Trample(world, e, t.Position, c, charge);
                    if (c.Timer <= 0f) { c.Mode = CreatureMode.Recover; c.Timer = charge.Recover; }
                    break;

                case CreatureMode.Recover:
                    if (c.Timer > 0f) break;
                    c.Stunned = false;
                    c.Mode = CreatureMode.Chase;
                    break;
            }
        }

        private CreatureAttack ChooseAttack(World world, Entity e, in CreatureComponent c, float targetDist)
        {
            if (world.TryGetComponent<CreatureChargeComponent>(e, out var charge) && targetDist >= charge.MinRange && targetDist <= charge.MaxRange)
                return CreatureAttack.Charge;
            if (world.TryGetComponent<CreatureBiteComponent>(e, out var bite) && targetDist <= bite.Range + c.Radius * .5f)
                return CreatureAttack.Bite;
            if (world.TryGetComponent<CreatureSpitComponent>(e, out var spit) && targetDist <= spit.Range && targetDist >= spit.KeepAway * .6f)
                return CreatureAttack.Spit;
            return CreatureAttack.None;
        }

        private static float WindupOf(World world, Entity e, CreatureAttack attack) => attack switch
        {
            CreatureAttack.Bite => world.GetComponent<CreatureBiteComponent>(e).Windup,
            CreatureAttack.Spit => world.GetComponent<CreatureSpitComponent>(e).Windup,
            CreatureAttack.Charge => world.GetComponent<CreatureChargeComponent>(e).Windup,
            _ => .5f,
        };

        private void Strike(World world, GroundNavigation nav, Entity e, ref CreatureComponent c, ref Transform3DComponent t, Vector3 targetPos)
        {
            var attack = c.PendingAttack;
            c.PendingAttack = CreatureAttack.None;
            switch (attack)
            {
                case CreatureAttack.Bite:
                {
                    var bite = world.GetComponent<CreatureBiteComponent>(e);
                    Vector3 fwd = new Vector3(-MathF.Sin(t.Rotation.Y), 0f, -MathF.Cos(t.Rotation.Y));
                    int swallowed = 0, hurt = 0;
                    var origin = t.Position;
                    foreach (var (pe, p, pos) in _prey.OrderBy(x => Dist(x.Pos, origin)).ToList())
                    {
                        if (!world.TryGetEntity(pe.Id, out _)) continue;
                        Vector3 to = pos - t.Position;
                        to.Y = 0f;
                        float d = to.Length();
                        if (d > bite.Range + c.Radius * .5f + p.Radius) continue;
                        if (d > .05f && Vector3.Dot(to / d, fwd) < bite.ConeCos) continue;
                        if (p.Swallowable)
                        {
                            if (swallowed >= bite.MaxSwallow) continue;
                            swallowed++;
                            _handler.Swallow(world, pe, e);
                            Raise(world, CreatureEventType.Swallowed, attack, pos, e.Id, pe.Id);
                        }
                        else
                        {
                            hurt++;
                            _handler.Hurt(world, pe, e, bite.Damage, (d > .05f ? to / d : fwd) * bite.Knockback);
                            Raise(world, CreatureEventType.HurtPrey, attack, pos, e.Id, pe.Id);
                        }
                    }
                    Raise(world, CreatureEventType.Bite, attack, t.Position + fwd * c.Radius, e.Id, -1, swallowed + hurt);
                    c.Mode = CreatureMode.Recover;
                    c.Timer = bite.Recover;
                    c.Cooldown = bite.Recover;
                    break;
                }
                case CreatureAttack.Spit:
                {
                    var spit = world.GetComponent<CreatureSpitComponent>(e);
                    var start = t.Position + new Vector3(0f, c.Radius, 0f);
                    float time = MathF.Max(.4f, spit.FlightTime);
                    var v = new Vector3((targetPos.X - start.X) / time, 0f, (targetPos.Z - start.Z) / time);
                    v.Y = (Floor(targetPos) - start.Y + .5f * 18f * time * time) / time;
                    var glob = world.CreateEntity();
                    world.AddComponent(glob, new Transform3DComponent(start));
                    world.AddComponent(glob, new CreatureProjectileComponent { Velocity = v, SplashRadius = spit.SplashRadius, MaxSwallow = spit.MaxSwallow, Damage = spit.Damage, OwnerId = e.Id });
                    Raise(world, CreatureEventType.Spit, attack, start, e.Id);
                    c.Mode = CreatureMode.Recover;
                    c.Timer = spit.Recover;
                    c.Cooldown = spit.Recover;
                    break;
                }
                case CreatureAttack.Charge:
                {
                    var charge = world.GetComponent<CreatureChargeComponent>(e);
                    c.Mode = CreatureMode.Charge;
                    c.Timer = charge.Duration;
                    _trampled.RemoveWhere(k => (k >> 32) == e.Id);
                    if (c.ChargeDirection == Vector3.Zero) c.ChargeDirection = new Vector3(-MathF.Sin(t.Rotation.Y), 0f, -MathF.Cos(t.Rotation.Y));
                    Raise(world, CreatureEventType.ChargeStart, attack, t.Position, e.Id);
                    break;
                }
                default:
                    c.Mode = CreatureMode.Chase;
                    break;
            }
        }

        private readonly HashSet<long> _trampled = new HashSet<long>();
        /// <summary>This update's terrain (null = flat ground at 0).</summary>
        private Terrain3D.Data.TerrainHeightField _ground;

        /// <summary>Height difference between ground levels a creature still treats as reachable.</summary>
        public const float MaxReachUp = 1.6f;

        private float Floor(Vector3 p) => Terrain3D.Data.TerrainGround.Height(_ground, p);

        private void Trample(World world, Entity e, Vector3 at, in CreatureComponent c, in CreatureChargeComponent charge)
        {
            int swallowed = 0;
            foreach (var (pe, p, pos) in _prey)
            {
                if (!world.TryGetEntity(pe.Id, out var live) || !world.TryGetComponent<Transform3DComponent>(live, out var pt)) continue;
                if (Dist(pt.Position, at) > charge.HitRadius + p.Radius) continue;
                long key = ((long)e.Id << 32) | (uint)pe.Id;
                if (p.Swallowable)
                {
                    if (swallowed >= charge.MaxSwallow) continue;
                    swallowed++;
                    _handler.Swallow(world, pe, e);
                    Raise(world, CreatureEventType.Swallowed, CreatureAttack.Charge, pt.Position, e.Id, pe.Id);
                }
                else if (_trampled.Add(key))
                {
                    _handler.Hurt(world, pe, e, charge.Damage, Ground(pt.Position - at) * charge.Knockback + c.ChargeDirection * charge.Knockback * .5f);
                    Raise(world, CreatureEventType.HurtPrey, CreatureAttack.Charge, pt.Position, e.Id, pe.Id);
                }
            }
        }

        private void Fly(World world, Entity e, ref CreatureComponent c, ref Transform3DComponent t, float dt)
        {
            if (!world.TryGetComponent<CreatureFlyerComponent>(e, out var fly))
            {
                float rest = Floor(t.Position) + c.Radius * .8f;
                t.Position.Y = MathHelper.Lerp(t.Position.Y, rest, 1f - MathF.Exp(-10f * dt));
                if (t.Position.Y < rest - c.Radius * .3f) t.Position.Y = rest - c.Radius * .3f;
                return;
            }
            fly.Timer -= dt;
            if (fly.Timer <= 0f)
            {
                fly.Resting = !fly.Resting;
                fly.Timer = fly.Resting ? fly.RestFor : fly.RestEvery;
            }
            bool landed = fly.Resting || c.Asleep;
            float goal = Floor(t.Position) + (landed ? c.Radius * .8f : fly.CruiseHeight + MathF.Sin(fly.Timer * 3f) * .2f);
            t.Position.Y = MathHelper.Lerp(t.Position.Y, goal, 1f - MathF.Exp(-4f * dt));
            world.AddComponent(e, fly);
        }

        private void UpdateProjectiles(World world, float dt)
        {
            foreach (var g in world.Query<CreatureProjectileComponent>().ToList())
            {
                var p = world.GetComponent<CreatureProjectileComponent>(g);
                var t = world.GetComponent<Transform3DComponent>(g);
                p.Velocity.Y -= 18f * dt;
                t.Position += p.Velocity * dt;
                if (t.Position.Y > Floor(t.Position) + .05f || p.Velocity.Y > 0f)
                {
                    world.AddComponent(g, p);
                    world.AddComponent(g, t);
                    continue;
                }
                world.TryGetEntity(p.OwnerId, out var owner);
                int swallowed = 0;
                foreach (var (pe, prey, _) in _prey.ToList())
                {
                    if (!world.TryGetEntity(pe.Id, out var live) || !world.TryGetComponent<Transform3DComponent>(live, out var pt)) continue;
                    if (Dist(pt.Position, t.Position) > p.SplashRadius + prey.Radius) continue;
                    if (prey.Swallowable)
                    {
                        if (swallowed >= p.MaxSwallow) continue;
                        swallowed++;
                        _handler.Swallow(world, pe, owner ?? g);
                        Raise(world, CreatureEventType.Swallowed, CreatureAttack.Spit, pt.Position, p.OwnerId, pe.Id);
                    }
                    else
                    {
                        _handler.Hurt(world, pe, owner ?? g, p.Damage, Ground(pt.Position - t.Position) * 4f);
                        Raise(world, CreatureEventType.HurtPrey, CreatureAttack.Spit, pt.Position, p.OwnerId, pe.Id);
                    }
                }
                Raise(world, CreatureEventType.Splash, CreatureAttack.Spit, new Vector3(t.Position.X, Floor(t.Position), t.Position.Z), p.OwnerId, -1, swallowed);
                world.RemoveEntity(g);
            }
        }

        private int FindTarget(in CreatureComponent c, Vector3 from, out Vector3 targetPos, out float targetDist)
        {
            int best = -1;
            targetPos = from;
            targetDist = float.MaxValue;
            foreach (var (e, _, pos) in _prey)
            {
                float d = Dist(pos, from);
                if (d > c.AggroRadius || Dist(pos, c.Home) > c.LeashRadius + c.AggroRadius * .5f) continue;
                // Prey up on a ledge or down in a ditch (another level of the terrain) is out of reach.
                if (_ground != null && MathF.Abs(Floor(pos) - Floor(from)) > MaxReachUp) continue;
                // Keep the current target unless something is much closer.
                float score = e.Id == c.TargetId ? d - 1.5f : d;
                if (score < targetDist) { targetDist = score; best = e.Id; targetPos = pos; }
            }
            if (best >= 0) targetDist = Dist(targetPos, from);
            return best;
        }

        private static void Move(GroundNavigation nav, Entity e, ref CreatureComponent c, ref Transform3DComponent t, Vector3 goal, float speed, float dt, bool faceMove = true)
        {
            goal.Y = 0f;
            float dist = Dist(t.Position, goal);
            if (dist < .05f) return;
            c.ReplanTimer -= dt;
            if (c.ReplanTimer <= 0f || c.NavVersion != nav.Version || Dist(t.Position, c.Waypoint) < .5f)
            {
                c.Waypoint = nav.NextWaypoint(t.Position, goal, Vector3.Zero);
                c.ReplanTimer = .3f;
                c.NavVersion = nav.Version;
            }
            Vector3 dir = nav.SteerAlongWalls(t.Position, c.Waypoint, c.Radius, goal);
            t.Position += dir * MathF.Min(dist, speed * dt);
            if (faceMove && dir != Vector3.Zero) t.Rotation.Y = TurnToward(t.Rotation.Y, MathF.Atan2(-dir.X, -dir.Z), c.TurnSpeed * dt);
        }

        private static void Face(ref Transform3DComponent t, Vector3 at, float turnSpeed, float dt)
        {
            Vector3 d = at - t.Position;
            if (d.X * d.X + d.Z * d.Z < 1e-4f) return;
            t.Rotation.Y = TurnToward(t.Rotation.Y, MathF.Atan2(-d.X, -d.Z), turnSpeed * dt);
        }

        private static float TurnToward(float current, float target, float maxStep)
        {
            float diff = MathHelper.WrapAngle(target - current);
            if (MathF.Abs(diff) <= maxStep) return target;
            return MathHelper.WrapAngle(current + MathF.Sign(diff) * maxStep);
        }

        private static Vector3 Ground(Vector3 v)
        {
            v.Y = 0f;
            return v.LengthSquared() < 1e-6f ? Vector3.Zero : Vector3.Normalize(v);
        }

        private static float Dist(Vector3 a, Vector3 b)
        {
            float dx = a.X - b.X, dz = a.Z - b.Z;
            return MathF.Sqrt(dx * dx + dz * dz);
        }

        private static void Raise(World world, CreatureEventType type, Vector3 pos, int creatureId) =>
            Raise(world, type, CreatureAttack.None, pos, creatureId);

        private static void Raise(World world, CreatureEventType type, CreatureAttack attack, Vector3 pos, int creatureId, int victimId = -1, int count = 1)
        {
            var e = world.CreateEntity();
            world.AddComponent(e, new CreatureEventComponent { Type = type, Attack = attack, Position = pos, CreatureId = creatureId, VictimId = victimId, Count = count });
        }

        public static IEnumerable<CreatureEventComponent> Events(World world)
        {
            foreach (var e in world.Query<CreatureEventComponent>())
                yield return world.GetComponent<CreatureEventComponent>(e);
        }
    }
}
