using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Input.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Progression.Components;
using ECS_Base.Mechanics.Rendering.Components;
using ECS_Base.Mechanics.Stats.Systems;
using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ECS_Base.Mechanics.Combat.Systems
{
    /// <summary>
    /// Bomb fuses and blasts. A blast damages every living <see cref="Stats.Components.StatsComponent"/> in range except
    /// the bomb's owner, and leaves an explosion entity with a <see cref="BombBlastComponent"/> (Fresh on its first frame)
    /// so a prototype can react (break walls). Bombs come from <see cref="Spawn"/>; the old top-down test bed also drops
    /// one on the player's InputComponent.Bomb press (<c>spawnFromInput</c>).
    /// </summary>
    public class BombSystem
    {
        private readonly StatsSystem _statsSystem;
        private readonly bool _spawnFromInput;

        /// <summary>Optional prototype filter: false = this target ignores the blast (in addition to the owner rule).</summary>
        public Func<World, Entity, Entity, bool> CanDamage { get; set; }

        public BombSystem(StatsSystem statsSystem, bool spawnFromInput = true)
        {
            _statsSystem = statsSystem;
            _spawnFromInput = spawnFromInput;
        }

        public void Update(World world, float deltaTime)
        {
            foreach (var blast in world.Query<BombBlastComponent>().ToList())
            {
                var b = world.GetComponent<BombBlastComponent>(blast);
                if (!b.Fresh) continue;
                b.Fresh = false;
                world.AddComponent(blast, b);
            }

            if (_spawnFromInput) SpawnFromPlayerInput(world);

            var toRemove = new List<Entity>();
            foreach (var entity in world.Query<BombComponent, PositionComponent>().ToList())
            {
                var bomb = world.GetComponent<BombComponent>(entity);
                if (bomb.Exploded)
                {
                    toRemove.Add(entity);
                    continue;
                }
                bomb.TimeToExplode -= deltaTime;

                if (bomb.TimeToExplode <= 0f)
                {
                    Explode(world, entity, bomb);
                    bomb.Exploded = true;
                    world.AddComponent(entity, bomb);
                    toRemove.Add(entity);
                }
                else
                {
                    world.AddComponent(entity, bomb);
                }
            }

            foreach (var e in toRemove)
                world.RemoveEntity(e);
        }

        private void SpawnFromPlayerInput(World world)
        {
            foreach (var player in world.Query<PlayerComponent, InputComponent>().ToList())
            {
                var input = world.GetComponent<InputComponent>(player);
                if (!input.Bomb) continue;
                if (!world.TryGetComponent<AmmoComponent>(player, out var ammo) || ammo.Bombs <= 0 ||
                    !world.TryGetComponent<PositionComponent>(player, out var pos))
                    continue;
                ammo.Bombs -= 1;
                world.AddComponent(player, ammo);
                var spawnCenter = pos.Value;
                if (world.TryGetComponent<Collision.Components.ColliderComponent>(player, out var col))
                    spawnCenter += new Vector2(col.Bounds.Width * 0.5f, col.Bounds.Height * 0.5f);
                Spawn(world, spawnCenter, player.Id);
            }
        }

        /// <summary>
        /// Drops a bomb centered on <paramref name="center"/>. <paramref name="withIcon"/> adds the shared bomb world icon
        /// (prototypes that draw bombs themselves pass false). The position is the bomb's center when there is no icon.
        /// </summary>
        public static Entity Spawn(World world, Vector2 center, int ownerId, float fuse = 1.2f, float radius = 50f, float damage = 3f, bool withIcon = true)
        {
            const int pixelSize = 2;
            const int maskSize = 8;
            float iconSize = withIcon ? pixelSize * maskSize : 0f;
            var topLeft = center - new Vector2(iconSize * 0.5f, iconSize * 0.5f);

            var bomb = world.CreateEntity();
            world.AddComponent(bomb, new PositionComponent(topLeft.X, topLeft.Y));
            world.AddComponent(bomb, new BombComponent(fuse, radius, damage, ownerId));
            if (withIcon)
                world.AddComponent(bomb, new WorldIconComponent(UI.Components.UIIconType.Bomb, Color.LightGray, pixelSize));
            return bomb;
        }

        private void Explode(World world, Entity bombEntity, BombComponent bomb)
        {
            if (!world.TryGetComponent<PositionComponent>(bombEntity, out var pos))
                return;

            var explosionCenter = pos.Value;
            bool drawShared = world.TryGetComponent<WorldIconComponent>(bombEntity, out var icon);
            if (drawShared)
            {
                float iconSize = icon.PixelSize * 8f;
                explosionCenter = pos.Value + new Vector2(iconSize * 0.5f, iconSize * 0.5f);
            }

            var explosion = world.CreateEntity();
            world.AddComponent(explosion, new PositionComponent(explosionCenter.X, explosionCenter.Y));
            world.AddComponent(explosion, new ExplosionComponent(center: explosionCenter, duration: 0.4f, maxRadius: bomb.Radius, color: Color.Orange));
            world.AddComponent(explosion, new ShapeComponent(ShapeComponent.ShapeType.Circle, Color.Orange, new Vector2(8, 8)));
            if (!drawShared) world.AddComponent(explosion, new ShapeHiddenComponent());
            world.AddComponent(explosion, new BombBlastComponent { Center = explosionCenter, Radius = bomb.Radius, OwnerId = bomb.OwnerId, Fresh = true });

            // Damage can create or remove entities (death handlers): snapshot first.
            foreach (var target in world.Query<Stats.Components.StatsComponent, PositionComponent>().ToList())
            {
                if (target.Id == bomb.OwnerId) continue;
                if (world.GetComponent<Stats.Components.StatsComponent>(target).IsDead) continue;
                if (CanDamage != null && !CanDamage(world, bombEntity, target)) continue;
                var targetCenter = Collision.EntityBounds.Center(world, target, world.GetComponent<PositionComponent>(target).Value);
                if (Vector2.Distance(explosionCenter, targetCenter) <= bomb.Radius)
                    _statsSystem.ApplyDamage(world, target, bomb.Damage, bombEntity);
            }
        }
    }
}
