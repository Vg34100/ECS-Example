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
        // Targets are gathered once per frame per faction (in entity order, so ties pick the same target as the old
        // per-shot scan); 2026-12-27: hundreds of homing shards each scanned every entity.
        private readonly List<(Faction faction, Vector2 center)> _targets = new List<(Faction, Vector2)>();
        private readonly List<Entity> _homing = new List<Entity>();

        public void Update(World world, float deltaTime)
        {
            if (deltaTime <= 0f || GameplayPause.IsActive(world)) return;
            _homing.Clear();
            foreach (var entity in world.Query<HomingComponent, VelocityComponent, PositionComponent>()) _homing.Add(entity);
            if (_homing.Count == 0) return;
            _targets.Clear();
            foreach (var target in world.Query<FactionComponent, StatsComponent, PositionComponent>())
            {
                if (world.GetComponent<StatsComponent>(target).IsDead) continue;
                _targets.Add((world.GetComponent<FactionComponent>(target).Value, ProjectileHitModifiers.Center(world, target)));
            }
            foreach (var entity in _homing)
            {
                var homing = world.GetComponent<HomingComponent>(entity);
                var velocity = world.GetComponent<VelocityComponent>(entity);
                float speed = velocity.Value.Length();
                if (speed < 1f) continue;
                Vector2 heading = velocity.Value / speed;
                Vector2 origin = ProjectileHitModifiers.Center(world, entity);
                Vector2? best = null;
                float bestScore = float.MaxValue;
                float rangeSq = homing.Range * homing.Range;
                foreach (var (faction, center) in _targets)
                {
                    if (faction != homing.TargetFaction) continue;
                    Vector2 offset = center - origin;
                    float distanceSq = offset.LengthSquared();
                    if (distanceSq > rangeSq) continue;
                    float distance = MathF.Sqrt(distanceSq);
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

        /// <summary>
        /// Most player-side projectiles allowed alive before splits start MERGING children (fewer shards, each carrying the
        /// damage of the ones it replaces, same fan width). 0 = no budget. Split-on-hit stacks (SPLIT + CLUSTER + HAILSTORM)
        /// grew into thousands of shards and dropped frames (2026-12-27).
        /// </summary>
        public int Budget;
        private readonly List<Entity> _requests = new List<Entity>();

        public ProjectileSplitSystem(Func<World, ProjectileSplitRequestComponent, Vector2, float, Entity> spawnChild, int budget = 0) { _spawnChild = spawnChild; Budget = budget; }

        /// <summary>
        /// How many children a split of <paramref name="count"/> may spawn with <paramref name="live"/> projectiles already
        /// alive: all of them under the budget, otherwise what is left (at least 1, so damage is never lost).
        /// </summary>
        public static int ChildrenAllowed(int count, int live, int budget)
        {
            if (budget <= 0 || live + count <= budget) return count;
            return Math.Clamp(budget - live, 1, count);
        }

        public void Update(World world, float deltaTime)
        {
            _requests.Clear();
            foreach (var requestEntity in world.Query<ProjectileSplitRequestComponent>()) _requests.Add(requestEntity);
            if (_requests.Count == 0) return;
            int live = 0;
            if (Budget > 0)
                foreach (var entity in world.Query<ProjectileComponent>())
                    if (world.GetComponent<ProjectileComponent>(entity).Owner == ProjectileComponent.ProjectileOwner.Player) live++;
            foreach (var requestEntity in _requests)
            {
                var request = world.GetComponent<ProjectileSplitRequestComponent>(requestEntity);
                world.RemoveEntity(requestEntity);
                int full = request.Split.Count;
                int count = ChildrenAllowed(full, live, Budget);
                live += count;
                // Merged children keep the whole fan (same outer angles) and the whole damage.
                float angleStep = count > 1 ? request.Split.AngleStep * (full - 1) / (count - 1) : 0f;
                float damage = request.ParentDamage * request.Split.DamageMultiplier * full / Math.Max(1, count);
                float middle = (count - 1) * .5f;
                float baseAngle = MathF.Atan2(request.Direction.Y, request.Direction.X);
                for (int i = 0; i < count; i++)
                {
                    // Spread children around the travel direction; a pair fans out to both sides rather than one going straight.
                    float angle = baseAngle + (i - middle) * angleStep;
                    var child = _spawnChild?.Invoke(world, request, new Vector2(MathF.Cos(angle), MathF.Sin(angle)), damage);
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
