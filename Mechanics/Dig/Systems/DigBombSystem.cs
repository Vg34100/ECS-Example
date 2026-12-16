using System.Collections.Generic;
using System;
using System.Linq;
using ECS_Base.Mechanics.Dig.Data;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Rendering.Components;
using ECS_Base.Mechanics.UI.Systems;

namespace ECS_Base.Mechanics.Dig.Systems
{
    public class DigBombSystem
    {
        private readonly struct PendingExplosion
        {
            public readonly Vector2 Center;
            public readonly int Radius;

            public PendingExplosion(Vector2 center, int radius)
            {
                Center = center;
                Radius = radius;
            }
        }

        public void Update(World world, float deltaTime)
        {
            if (DigFeedbackUtils.IsHitStopActive(world))
                return;

            if (DigFlowSystem.BlocksGameplay(world))
                return;

            if (!DigWorldUtils.TryGetWorld(world, out var worldEntity, out var digWorld))
                return;

            bool terrainChanged = false;
            var bombsToRemove = new List<Entity>();
            var nuggets = new List<DigNuggetSpawn>();
            var barsToRemove = new List<Entity>();
            var pendingExplosions = new List<PendingExplosion>();

            foreach (var entity in world.Query<DigBombComponent, PositionComponent, ColliderComponent, ShapeComponent>().ToList())
            {
                var bomb = world.GetComponent<DigBombComponent>(entity);
                var position = world.GetComponent<PositionComponent>(entity);
                var shape = world.GetComponent<ShapeComponent>(entity);

                DigBlast.StepBomb(digWorld, ref position.Value, ref bomb.Velocity, ref bomb.Remainder, deltaTime);
                bomb.Fuse -= deltaTime;
                if (bomb.Fuse > 0f)
                {
                    world.AddComponent(entity, bomb);
                    world.AddComponent(entity, position);
                    shape.Color = bomb.Fuse < 0.28f
                        ? Color.Lerp(new Color(32, 32, 32), new Color(255, 160, 80), 0.75f)
                        : (bomb.Fuse < DigToolTuning.BombHotFuse ? new Color(76, 48, 36) : new Color(32, 32, 32));
                    world.AddComponent(entity, shape);
                    continue;
                }

                Vector2 center = position.Value + new Vector2(DigBlast.BombSize / 2f, DigBlast.BombSize / 2f);
                Explode(ref digWorld, center, bomb.Radius, bomb.Damage, world, barsToRemove, pendingExplosions, nuggets);
                terrainChanged = true;
                bombsToRemove.Add(entity);
            }

            foreach (var bar in barsToRemove)
                world.RemoveEntity(bar);
            DigCombat.RemoveDead(world);
            foreach (var bomb in bombsToRemove)
                world.RemoveEntity(bomb);
            foreach (var explosion in pendingExplosions)
            {
                SpawnExplosionVisual(world, explosion.Center, explosion.Radius);
                DigFeedbackUtils.TriggerExplosionBurst(world, explosion.Center);
            }
            DigBlast.SpawnNuggets(world, nuggets);

            if (terrainChanged)
                world.AddComponent(worldEntity, digWorld);

            DigBlast.StepNuggets(world, digWorld, deltaTime);
        }

        private static void Explode(
            ref DigWorldComponent digWorld,
            Vector2 center,
            int radius,
            float damage,
            World world,
            List<Entity> barsToRemove,
            List<PendingExplosion> pendingExplosions,
            List<DigNuggetSpawn> nuggets)
        {
            int radiusSq = radius * radius;
            ECS_Base.Mechanics.Noise.Systems.NoiseEvents.Emit(world, center, DigReasonsRules.BombNoise, 2.5f); // bombs are very loud

            foreach (var entity in world.Query<DigResourceBarComponent, PositionComponent, ColliderComponent>())
            {
                var pos = world.GetComponent<PositionComponent>(entity);
                var collider = world.GetComponent<ColliderComponent>(entity);
                var bounds = DigWorldUtils.GetBounds(pos, collider);
                if (Vector2.DistanceSquared(new Vector2(bounds.Center.X, bounds.Center.Y), center) <= radiusSq)
                    barsToRemove.Add(entity);
            }

            // Rock goes; ore, crystal and gems are knocked loose as nuggets (worth what mining them pays).
            var loose = new List<DigLooseOre>();
            int removed = DigBlast.Carve(ref digWorld, center, radius, loose);
            var planned = DigBlast.PlanNuggets(digWorld, center, radius, loose);
            nuggets.AddRange(planned);

            int hits = DigCombat.DamageEnemiesInRadius(world, center, radius, damage, Vector2.Zero);
            Console.WriteLine($"[dig-bomb] blast r{radius} at {center.X:0},{center.Y:0}: {removed} cells, {loose.Count} ore cells -> {planned.Count} nuggets ({planned.Sum(n => n.Nugget.Gold)} gold, {planned.Sum(n => n.Nugget.Iron)} iron), {hits} creatures hit");

            pendingExplosions.Add(new PendingExplosion(center, radius));
        }

        private static void SpawnExplosionVisual(World world, Vector2 center, int radius)
        {
            var explosion = world.CreateEntity();
            world.AddComponent(explosion, new PositionComponent(center.X, center.Y));
            world.AddComponent(explosion, new ExplosionComponent(center, duration: 0.32f, maxRadius: radius, color: new Color(255, 160, 80)));
            world.AddComponent(explosion, new ShapeComponent(ShapeComponent.ShapeType.Circle, new Color(255, 160, 80), new Vector2(8, 8)));
        }
    }
}
