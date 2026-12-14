using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Collision;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Combat.Systems
{
    /// <summary>
    /// Lenses (<see cref="ProjectileRefractorComponent"/>): a projectile whose path this frame crosses a lens of its side
    /// splits into a fan. The projectile carries on as the shot nearest its own heading (scaled damage, its components
    /// untouched) and the prototype spawns the others (<see cref="RefractionSpawn"/>). Every shot of the fan is marked
    /// <see cref="RefractedShotComponent"/>, so a projectile refracts once, through one lens, and its fan never again.
    /// Lines and blasts (prototype weapons that are not projectiles) can use <see cref="Refraction"/> by hand.
    /// Run it after projectiles move and before the hit resolver (CombatSystem).
    /// </summary>
    public class ProjectileRefractionSystem
    {
        private readonly Func<World, bool> _isSuspended;
        private readonly Func<World, RefractionSpawn, Entity> _spawnSide;
        private readonly Action<World, Entity, float> _scaleParent;
        private readonly Action<World, RefractionEvent> _onRefracted;

        /// <param name="spawnSide">Spawns one side shot (null = none). The system marks it refracted.</param>
        /// <param name="scaleParent">(world, projectile, multiplier): scale a prototype's own damage copy too (the shared
        /// <see cref="ProjectileComponent.Damage"/> is scaled already).</param>
        /// <param name="onRefracted">Flash, sound...</param>
        public ProjectileRefractionSystem(Func<World, bool> isSuspended, Func<World, RefractionSpawn, Entity> spawnSide,
            Action<World, Entity, float> scaleParent = null, Action<World, RefractionEvent> onRefracted = null)
        {
            _isSuspended = isSuspended;
            _spawnSide = spawnSide;
            _scaleParent = scaleParent;
            _onRefracted = onRefracted;
        }

        public void Update(World world, float deltaTime)
        {
            if (_isSuspended != null && _isSuspended(world)) return;
            var lenses = Refraction.LiveLenses(world);
            var projectiles = world.Query<ProjectileComponent, PositionComponent, ColliderComponent>()
                .Where(p => !world.HasComponent<RefractedShotComponent>(p)).ToList();
            foreach (var projectile in projectiles)
            {
                Vector2 now = ProjectileHitModifiers.Center(world, projectile);
                Vector2 velocity = world.TryGetComponent<VelocityComponent>(projectile, out var v) ? v.Value : Vector2.Zero;
                Vector2 before = world.TryGetComponent<RefractionTrackComponent>(projectile, out var track) ? track.LastCenter : now - velocity * deltaTime;
                world.AddComponent(projectile, new RefractionTrackComponent(now));
                if (lenses.Count == 0) continue;
                var shot = world.GetComponent<ProjectileComponent>(projectile);
                var collider = world.GetComponent<ColliderComponent>(projectile);
                float pad = Math.Max(collider.Bounds.Width, collider.Bounds.Height) * .5f;

                Entity lens = null;
                float nearest = float.MaxValue;
                foreach (var (candidate, data, center, radius) in lenses)
                {
                    if (data.Owner != shot.Owner || data.Count <= 0) continue;
                    if (SegmentMath.PointDistance(before, now, center) > radius + pad) continue;
                    float along = Vector2.DistanceSquared(before, center);
                    if (along < nearest) { nearest = along; lens = candidate; }
                }
                if (lens == null) continue;
                var (_, lensData, lensCenter, _) = lenses.First(l => l.Entity == lens);

                // The heading: how it moved this frame (orbiting shots move by position), else its velocity.
                Vector2 heading = now - before;
                if (heading.LengthSquared() < .0001f) heading = velocity;
                if (heading.LengthSquared() < .0001f) heading = shot.InitialVelocity;
                if (heading.LengthSquared() < .0001f) heading = Vector2.UnitX;
                heading.Normalize();
                Refract(world, projectile, lens, lensData, lensCenter, heading, velocity);
            }
        }

        private void Refract(World world, Entity projectile, Entity lens, ProjectileRefractorComponent data, Vector2 lensCenter, Vector2 heading, Vector2 velocity)
        {
            var shot = world.GetComponent<ProjectileComponent>(projectile);
            float damage = shot.Damage * data.DamageMultiplier;
            float[] angles = Refraction.FanAngles(data.Count, data.AngleStep);
            int keep = Refraction.MiddleIndex(angles);

            // The projectile becomes the fan's middle shot.
            shot.Damage = damage;
            if (angles[keep] != 0f)
            {
                velocity = Refraction.Rotate(velocity, angles[keep]);
                world.AddComponent(projectile, new VelocityComponent(velocity.X, velocity.Y));
                shot.InitialVelocity = Refraction.Rotate(shot.InitialVelocity, angles[keep]);
            }
            world.AddComponent(projectile, shot);
            world.AddComponent(projectile, new RefractedShotComponent(lens.Id));
            _scaleParent?.Invoke(world, projectile, data.DamageMultiplier);

            for (int i = 0; i < angles.Length; i++)
            {
                if (i == keep) continue;
                var side = _spawnSide?.Invoke(world, new RefractionSpawn
                {
                    Parent = projectile, Refractor = lens, Origin = lensCenter, Direction = Refraction.Rotate(heading, angles[i]), Damage = damage,
                });
                if (side != null) world.AddComponent(side, new RefractedShotComponent(lens.Id));
            }
            _onRefracted?.Invoke(world, new RefractionEvent
            {
                Refractor = lens, Parent = projectile, Position = lensCenter, Direction = heading, Count = data.Count, Damage = damage,
            });
        }
    }

    /// <summary>Lens helpers shared by <see cref="ProjectileRefractionSystem"/> and prototype weapons that are not projectiles.</summary>
    public static class Refraction
    {
        /// <summary>Living lenses with their centre and radius.</summary>
        public static List<(Entity Entity, ProjectileRefractorComponent Data, Vector2 Center, float Radius)> LiveLenses(World world)
        {
            var result = new List<(Entity, ProjectileRefractorComponent, Vector2, float)>();
            foreach (var lens in world.Query<ProjectileRefractorComponent, PositionComponent>())
            {
                if (world.TryGetComponent<StatsComponent>(lens, out var stats) && (stats.IsDead || stats.Health <= 0f)) continue;
                var data = world.GetComponent<ProjectileRefractorComponent>(lens);
                result.Add((lens, data, ProjectileHitModifiers.Center(world, lens), RadiusOf(world, lens, data)));
            }
            return result;
        }

        public static float RadiusOf(World world, Entity lens, ProjectileRefractorComponent data)
        {
            if (data.Radius > 0f) return data.Radius;
            return world.TryGetComponent<ColliderComponent>(lens, out var collider) ? Math.Max(collider.Bounds.Width, collider.Bounds.Height) * .5f : 12f;
        }

        /// <summary>Fan angles around the heading, spread evenly: 3 at step s = -s, 0, +s.</summary>
        public static float[] FanAngles(int count, float step)
        {
            count = Math.Max(1, count);
            float middle = (count - 1) * .5f;
            var angles = new float[count];
            for (int i = 0; i < count; i++) angles[i] = (i - middle) * step;
            return angles;
        }

        /// <summary>The angle nearest straight ahead (the shot the projectile itself becomes).</summary>
        public static int MiddleIndex(float[] angles)
        {
            int best = 0;
            for (int i = 1; i < angles.Length; i++) if (Math.Abs(angles[i]) < Math.Abs(angles[best])) best = i;
            return best;
        }

        public static Vector2 Rotate(Vector2 vector, float angle)
        {
            float cos = MathF.Cos(angle), sin = MathF.Sin(angle);
            return new Vector2(vector.X * cos - vector.Y * sin, vector.X * sin + vector.Y * cos);
        }

        /// <summary>
        /// Lenses of <paramref name="owner"/>'s side that a line from <paramref name="start"/> along <paramref name="direction"/>
        /// (length <paramref name="range"/>, half width <paramref name="halfWidth"/>) crosses, nearest first.
        /// </summary>
        public static List<Entity> AlongLine(World world, Vector2 start, Vector2 direction, float range, float halfWidth, ProjectileComponent.ProjectileOwner owner)
        {
            if (direction.LengthSquared() < .0001f) return new List<Entity>();
            direction.Normalize();
            Vector2 end = start + direction * range;
            return LiveLenses(world)
                .Where(l => l.Data.Owner == owner && l.Data.Count > 0 && SegmentMath.PointDistance(start, end, l.Center) <= l.Radius + halfWidth)
                .OrderBy(l => Vector2.DistanceSquared(start, l.Center)).Select(l => l.Entity).ToList();
        }

        /// <summary>Lenses of <paramref name="owner"/>'s side inside a blast of <paramref name="radius"/> at <paramref name="center"/>.</summary>
        public static List<Entity> InsideBlast(World world, Vector2 center, float radius, ProjectileComponent.ProjectileOwner owner) =>
            LiveLenses(world).Where(l => l.Data.Owner == owner && l.Data.Count > 0 && Vector2.Distance(center, l.Center) <= radius + l.Radius * .5f)
                .Select(l => l.Entity).ToList();

        /// <summary>
        /// A whole fan out of <paramref name="lens"/> for something that is not a projectile (a beam, a blast): every shot is
        /// spawned (none carries on), each at the lens's DamageMultiplier x <paramref name="damage"/>, marked refracted.
        /// Returns the shots spawned.
        /// </summary>
        public static List<Entity> Emit(World world, Entity lens, Vector2 heading, float damage, Func<World, RefractionSpawn, Entity> spawnSide,
            Action<World, RefractionEvent> onRefracted = null)
        {
            var shots = new List<Entity>();
            if (lens == null || !world.TryGetComponent<ProjectileRefractorComponent>(lens, out var data) || data.Count <= 0 || spawnSide == null) return shots;
            if (heading.LengthSquared() < .0001f) heading = Vector2.UnitX;
            heading.Normalize();
            Vector2 center = ProjectileHitModifiers.Center(world, lens);
            float each = damage * data.DamageMultiplier;
            foreach (float angle in FanAngles(data.Count, data.AngleStep))
            {
                var shot = spawnSide(world, new RefractionSpawn { Parent = null, Refractor = lens, Origin = center, Direction = Rotate(heading, angle), Damage = each });
                if (shot == null) continue;
                world.AddComponent(shot, new RefractedShotComponent(lens.Id));
                shots.Add(shot);
            }
            onRefracted?.Invoke(world, new RefractionEvent { Refractor = lens, Parent = null, Position = center, Direction = heading, Count = data.Count, Damage = each });
            return shots;
        }

        /// <summary>
        /// Copies the shared projectile modifiers (crit, execution, travel, knockback, blasts, bounce, homing, split, chain,
        /// boomerang) from one shot to another, so a side shot keeps its weapon's upgrades. Orbiting is not copied (a side
        /// shot flies out).
        /// </summary>
        public static void CopyShotModifiers(World world, Entity from, Entity to)
        {
            if (from == null || to == null) return;
            Copy<CriticalHitComponent>(world, from, to);
            Copy<ExecuteBonusComponent>(world, from, to);
            Copy<TravelDamageComponent>(world, from, to);
            Copy<HitKnockbackComponent>(world, from, to);
            Copy<ExplodeOnKillComponent>(world, from, to);
            Copy<CriticalBlastComponent>(world, from, to);
            Copy<BounceDamageGainComponent>(world, from, to);
            Copy<BoundsBounceComponent>(world, from, to);
            Copy<HomingComponent>(world, from, to);
            Copy<SplitOnHitComponent>(world, from, to);
            Copy<ChainOnHitComponent>(world, from, to);
            Copy<ReturnToOwnerComponent>(world, from, to);
        }

        private static void Copy<T>(World world, Entity from, Entity to) where T : struct
        {
            if (world.TryGetComponent<T>(from, out var component)) world.AddComponent(to, component);
        }
    }
}
