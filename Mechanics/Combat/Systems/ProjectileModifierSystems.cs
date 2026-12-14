using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;

namespace ECS_Base.Mechanics.Combat.Systems
{
    /// <summary>
    /// Hit-time resolution of the opt-in projectile modifiers (crit, execution, travel damage, knockback,
    /// explode-on-kill, split). Called by <see cref="CombatSystem"/>; usable by any other hit resolver.
    /// </summary>
    public static class ProjectileHitModifiers
    {
        /// <summary>Damage after crit, execution and travel-distance modifiers.</summary>
        public static float ModifyDamage(World world, Entity projectile, Entity target, float damage, Random random) =>
            ModifyDamage(world, projectile, target, damage, random, out _);

        /// <summary>Damage after crit, execution and travel-distance modifiers; <paramref name="critical"/> says whether the crit rolled.</summary>
        public static float ModifyDamage(World world, Entity projectile, Entity target, float damage, Random random, out bool critical)
        {
            critical = false;
            if (world.TryGetComponent<TravelDamageComponent>(projectile, out var travel))
                damage *= travel.Multiplier;
            if (world.TryGetComponent<ExecuteBonusComponent>(projectile, out var execute) &&
                world.TryGetComponent<StatsComponent>(target, out var stats) && stats.MaxHealth > 0f &&
                stats.Health / stats.MaxHealth <= execute.HealthThreshold)
                damage *= execute.Multiplier;
            if (world.TryGetComponent<CriticalHitComponent>(projectile, out var crit) && crit.Chance > 0f &&
                (random ?? Random.Shared).NextDouble() < crit.Chance)
            {
                damage *= crit.Multiplier;
                critical = true;
            }
            return damage;
        }

        /// <summary>
        /// Post-hit effects. Creates entities (blasts, split requests), so never call it while enumerating the live entity list.
        /// </summary>
        public static void ResolveAfterHit(World world, Entity projectile, Entity target, Vector2 direction, float damage, bool killed, bool allowKnockback,
            bool critical = false)
        {
            Vector2 targetCenter = Center(world, target);
            if (allowKnockback && direction.LengthSquared() > .0001f &&
                world.TryGetComponent<HitKnockbackComponent>(projectile, out var knock) && knock.Impulse > 0f)
            {
                Vector2 push = Vector2.Normalize(direction) * knock.Impulse;
                if (world.TryGetComponent<KnockbackComponent>(target, out var existing)) push += existing.Velocity;
                world.AddComponent(target, new KnockbackComponent(push, knock.Decay));
            }
            if (killed && world.TryGetComponent<ExplodeOnKillComponent>(projectile, out var explode) && explode.Radius > 0f)
            {
                var blast = world.CreateEntity();
                world.AddComponent(blast, new PositionComponent(targetCenter.X, targetCenter.Y));
                world.AddComponent(blast, new AreaEffectVisualComponent());
                world.AddComponent(blast, new AreaDamageComponent(explode.Radius, explode.Damage, explode.TargetFaction, 0f, .26f) { ChainLinks = explode.ChainLinks });
            }
            if (critical && world.TryGetComponent<CriticalBlastComponent>(projectile, out var critBlast) && critBlast.Radius > 0f && critBlast.DamageShare > 0f)
            {
                var blast = world.CreateEntity();
                world.AddComponent(blast, new PositionComponent(targetCenter.X, targetCenter.Y));
                world.AddComponent(blast, new AreaEffectVisualComponent());
                world.AddComponent(blast, new AreaDamageComponent(critBlast.Radius, damage * critBlast.DamageShare, critBlast.TargetFaction, 0f, .26f));
            }
            if (world.TryGetComponent<SplitOnHitComponent>(projectile, out var split))
                RequestSplit(world, projectile, targetCenter, direction, damage, split, target.Id);
        }

        /// <summary>Queue a split of <paramref name="projectile"/> (also used when a SplitOnExpire shot runs out of range).</summary>
        public static void RequestSplit(World world, Entity projectile, Vector2 position, Vector2 direction, float damage, SplitOnHitComponent split, int ignoreTargetId = -1)
        {
            if (split.Count <= 0 || split.Generations <= 0) return;
            float speed = world.TryGetComponent<VelocityComponent>(projectile, out var velocity) ? velocity.Value.Length() : 0f;
            if (direction.LengthSquared() < .0001f) direction = speed > .01f ? velocity.Value : Vector2.UnitX;
            var request = world.CreateEntity();
            world.AddComponent(request, new ProjectileSplitRequestComponent(position, Vector2.Normalize(direction), speed, damage, split, ignoreTargetId));
            // A projectile splits at most once per generation, even if it pierces on.
            world.RemoveComponent<SplitOnHitComponent>(projectile);
        }

        internal static Vector2 Center(World world, Entity entity)
        {
            Vector2 position = world.TryGetComponent<PositionComponent>(entity, out var p) ? p.Value : Vector2.Zero;
            if (world.TryGetComponent<ColliderComponent>(entity, out var collider))
                position += new Vector2(collider.Bounds.X + collider.Bounds.Width * .5f, collider.Bounds.Y + collider.Bounds.Height * .5f);
            return position;
        }
    }

    /// <summary>Resolves <see cref="BounceDamageGainComponent"/> for whichever system bounces projectiles off walls.</summary>
    public static class BounceDamageGain
    {
        /// <summary>
        /// One wall bounce: grows the shared <see cref="ProjectileComponent"/> damage and returns the factor applied this bounce
        /// (1 when the projectile has no gain or is capped), so a prototype can scale its own damage copy the same way.
        /// </summary>
        public static float OnBounce(World world, Entity projectile)
        {
            if (!world.TryGetComponent<BounceDamageGainComponent>(projectile, out var gain) || gain.PerBounce <= 0f) return 1f;
            float current = gain.Current <= 0f ? 1f : gain.Current;
            float next = MathF.Min(gain.MaxMultiplier, current * (1f + gain.PerBounce));
            if (next <= current) return 1f;
            float factor = next / current;
            gain.Current = next;
            world.AddComponent(projectile, gain);
            if (world.TryGetComponent<ProjectileComponent>(projectile, out var shared)) { shared.Damage *= factor; world.AddComponent(projectile, shared); }
            return factor;
        }
    }

    /// <summary>Accumulates distance travelled for <see cref="TravelDamageComponent"/>.</summary>
    public class ProjectileTravelSystem
    {
        public void Update(World world, float deltaTime)
        {
            foreach (var entity in world.Query<TravelDamageComponent, PositionComponent>())
            {
                var travel = world.GetComponent<TravelDamageComponent>(entity);
                Vector2 position = world.GetComponent<PositionComponent>(entity).Value;
                if (travel.HasLastPosition) travel.Traveled += Vector2.Distance(travel.LastPosition, position);
                travel.LastPosition = position;
                travel.HasLastPosition = true;
                world.AddComponent(entity, travel);
            }
        }
    }

    /// <summary>Turns homing projectiles toward the nearest live target ahead of them, keeping their speed.</summary>
    public class HomingSystem
    {
        public void Update(World world, float deltaTime)
        {
            if (deltaTime <= 0f || GameplayPause.IsActive(world)) return;
            foreach (var entity in world.Query<HomingComponent, VelocityComponent, PositionComponent>())
            {
                var homing = world.GetComponent<HomingComponent>(entity);
                var velocity = world.GetComponent<VelocityComponent>(entity);
                float speed = velocity.Value.Length();
                if (speed < 1f) continue;
                Vector2 heading = velocity.Value / speed;
                Vector2 origin = ProjectileHitModifiers.Center(world, entity);
                Vector2? best = null;
                float bestScore = float.MaxValue;
                foreach (var target in world.Query<FactionComponent, StatsComponent, PositionComponent>())
                {
                    if (world.GetComponent<FactionComponent>(target).Value != homing.TargetFaction || world.GetComponent<StatsComponent>(target).IsDead) continue;
                    Vector2 offset = ProjectileHitModifiers.Center(world, target) - origin;
                    float distance = offset.Length();
                    if (distance > homing.Range || distance < .01f) continue;
                    // Only bend toward things roughly ahead: homing helps aim, it never turns shots around.
                    if (Vector2.Dot(offset / distance, heading) < homing.MinAheadDot) continue;
                    if (distance < bestScore) { bestScore = distance; best = offset; }
                }
                if (best == null) continue;
                float current = MathF.Atan2(heading.Y, heading.X);
                float desired = MathF.Atan2(best.Value.Y, best.Value.X);
                float delta = MathHelper.WrapAngle(desired - current);
                float maxTurn = homing.TurnRate * deltaTime;
                float angle = current + MathHelper.Clamp(delta, -maxTurn, maxTurn);
                velocity.Value = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * speed;
                world.AddComponent(entity, velocity);
                if (world.TryGetComponent<ProjectileComponent>(entity, out var projectile))
                {
                    projectile.InitialVelocity = velocity.Value;
                    world.AddComponent(entity, projectile);
                }
            }
        }
    }

    /// <summary>
    /// Consumes <see cref="ProjectileSplitRequestComponent"/> events and spawns the child shots through a prototype factory
    /// (the prototype owns what a projectile looks like). Children of multi-generation splits can split again.
    /// </summary>
    public class ProjectileSplitSystem
    {
        /// <summary>(world, request, child direction, child damage) => spawned projectile or null.</summary>
        private readonly Func<World, ProjectileSplitRequestComponent, Vector2, float, Entity> _spawnChild;

        public ProjectileSplitSystem(Func<World, ProjectileSplitRequestComponent, Vector2, float, Entity> spawnChild) { _spawnChild = spawnChild; }

        public void Update(World world, float deltaTime)
        {
            foreach (var requestEntity in world.Query<ProjectileSplitRequestComponent>().ToList())
            {
                var request = world.GetComponent<ProjectileSplitRequestComponent>(requestEntity);
                world.RemoveEntity(requestEntity);
                int count = request.Split.Count;
                float middle = (count - 1) * .5f;
                float baseAngle = MathF.Atan2(request.Direction.Y, request.Direction.X);
                for (int i = 0; i < count; i++)
                {
                    // Spread children around the travel direction; a pair fans out to both sides rather than one going straight.
                    float angle = baseAngle + (i - middle) * request.Split.AngleStep;
                    var child = _spawnChild?.Invoke(world, request, new Vector2(MathF.Cos(angle), MathF.Sin(angle)), request.ParentDamage * request.Split.DamageMultiplier);
                    if (child != null && request.Split.Generations > 1)
                    {
                        var next = request.Split;
                        next.Generations--;
                        world.AddComponent(child, next);
                    }
                }
            }
        }
    }
}
