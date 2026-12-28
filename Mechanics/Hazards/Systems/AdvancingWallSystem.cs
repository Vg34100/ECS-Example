using System;
using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Hazards.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Hazards.Systems
{
    /// <summary>
    /// Advances <see cref="AdvancingWallComponent"/>s toward their limit and pushes <see cref="WallPushableComponent"/>
    /// bodies out of them, hurting the wall's target faction on contact. Register after movement/collision and before
    /// any confinement, so a pinned body ends up between the face and the edge.
    /// </summary>
    public class AdvancingWallSystem
    {
        private readonly StatsSystem _stats;
        private readonly Func<World, bool> _isSuspended;
        private readonly Action<World, Entity, Vector2> _onDamaged;

        public AdvancingWallSystem(StatsSystem stats, Func<World, bool> isSuspended = null, Action<World, Entity, Vector2> onDamaged = null)
        { _stats = stats; _isSuspended = isSuspended; _onDamaged = onDamaged; }

        public void Update(World world, float deltaTime)
        {
            if (GameplayPause.IsActive(world) || (_isSuspended?.Invoke(world) ?? false)) return;
            Step(world, deltaTime, _stats, _onDamaged);
        }

        /// <summary>One step. Exposed for tests (a null stats system pushes without damage).</summary>
        public static void Step(World world, float deltaTime, StatsSystem stats, Action<World, Entity, Vector2> onDamaged = null)
        {
            foreach (var wallEntity in world.Query<AdvancingWallComponent>().ToList())
            {
                var wall = world.GetComponent<AdvancingWallComponent>(wallEntity);
                if (wall.Active && !wall.AtLimit)
                {
                    wall.Face += wall.Direction * wall.Speed * deltaTime;
                    if (wall.AtLimit) wall.Face = wall.Limit;
                    world.AddComponent(wallEntity, wall);
                }
                Vector2 normal = wall.Axis == 0 ? new Vector2(wall.Direction, 0f) : new Vector2(0f, wall.Direction);
                foreach (var body in world.Query<WallPushableComponent, PositionComponent>().ToList())
                {
                    if (world.TryGetComponent<StatsComponent>(body, out var bodyStats) && bodyStats.IsDead) continue;
                    var position = world.GetComponent<PositionComponent>(body);
                    Rectangle box = world.TryGetComponent<ColliderComponent>(body, out var collider) ? collider.Bounds : Rectangle.Empty;
                    float min = (wall.Axis == 0 ? position.Value.X : position.Value.Y) + (wall.Axis == 0 ? box.X : box.Y);
                    float max = min + (wall.Axis == 0 ? box.Width : box.Height);
                    float acrossMin = (wall.Axis == 0 ? position.Value.Y : position.Value.X) + (wall.Axis == 0 ? box.Y : box.X);
                    float acrossMax = acrossMin + (wall.Axis == 0 ? box.Height : box.Width);
                    if (acrossMax < wall.SpanMin || acrossMin > wall.SpanMax) continue;
                    // The edge of the body nearest the solid side.
                    float leading = wall.Direction > 0 ? min : max;
                    if (!wall.IsSolid(leading)) continue;
                    float shift = (wall.Face + wall.Direction * wall.PushMargin) - leading;
                    if (wall.Axis == 0) position.Value.X += shift; else position.Value.Y += shift;
                    world.AddComponent(body, position);
                    if (wall.ContactDamage <= 0f || stats == null) continue;
                    if (!world.TryGetComponent<FactionComponent>(body, out var faction) || faction.Value != wall.Hurts) continue;
                    if (stats.ApplyDamage(world, body, wall.ContactDamage, wallEntity) > 0f) onDamaged?.Invoke(world, body, normal);
                }
            }
        }
    }
}
