using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Navigation.Components;
using ECS_Base.Mechanics.Navigation.Data;

namespace ECS_Base.Mechanics.Navigation.Systems
{
    /// <summary>
    /// Collects static colliders each frame into the world's <see cref="NavigationField"/>.
    /// The prototype supplies the playable bounds (e.g. the current camera sector).
    /// </summary>
    public class NavigationFieldSystem
    {
        private readonly Func<World, Rectangle> _boundsProvider;

        public NavigationFieldSystem(Func<World, Rectangle> boundsProvider)
        {
            _boundsProvider = boundsProvider ?? throw new ArgumentNullException(nameof(boundsProvider));
        }

        public void Update(World world)
        {
            var walls = new List<Rectangle>();
            foreach (var entity in world.Query<ColliderComponent, PositionComponent>())
            {
                var collider = world.GetComponent<ColliderComponent>(entity);
                if (collider.Type != ColliderComponent.ColliderType.Static) continue;
                var position = world.GetComponent<PositionComponent>(entity).Value;
                walls.Add(new Rectangle((int)position.X + collider.Bounds.X, (int)position.Y + collider.Bounds.Y, collider.Bounds.Width, collider.Bounds.Height));
            }

            GetOrCreate(world).SetLayout(walls, _boundsProvider(world));
        }

        public static bool TryGetField(World world, out NavigationField field)
        {
            foreach (var entity in world.Query<NavigationFieldComponent>())
            {
                field = world.GetComponent<NavigationFieldComponent>(entity).Field;
                if (field != null) return true;
            }
            field = null;
            return false;
        }

        private static NavigationField GetOrCreate(World world)
        {
            if (TryGetField(world, out var field)) return field;
            field = new NavigationField();
            var holder = world.CreateEntity();
            world.AddComponent(holder, new NavigationFieldComponent(field));
            return field;
        }
    }
}
