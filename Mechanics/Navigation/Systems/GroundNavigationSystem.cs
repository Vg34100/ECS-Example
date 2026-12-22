using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Navigation.Components;
using ECS_Base.Mechanics.Navigation.Data;
using ECS_Base.Mechanics.Rendering3D.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Navigation.Systems
{
    /// <summary>
    /// Feeds active <see cref="GroundBlockerComponent"/>s into the world's <see cref="GroundNavigation"/> (the route graph
    /// only rebuilds when the set changes) and pushes every <see cref="GroundBodyComponent"/> out of the walls. With a terrain
    /// (<c>Terrain3D.TerrainGround</c>) cliffs and deep water become blocked cells of a walk grid.
    /// </summary>
    public class GroundNavigationSystem
    {
        private readonly Vector2 _boundsMin, _boundsMax;
        private readonly Func<World, bool> _isSuspended;
        private readonly List<GroundBox> _boxes = new List<GroundBox>();

        public GroundNavigationSystem(Vector2 boundsMin, Vector2 boundsMax, Func<World, bool> isSuspended = null)
        {
            _boundsMin = boundsMin;
            _boundsMax = boundsMax;
            _isSuspended = isSuspended;
        }

        public void Update(World world)
        {
            Rebuild(world, _boundsMin, _boundsMax, _boxes);
            if (_isSuspended?.Invoke(world) ?? false) return;
            var nav = GroundNavigation.For(world);
            foreach (var entity in world.Query<GroundBodyComponent>())
            {
                var body = world.GetComponent<GroundBodyComponent>(entity);
                if (body.IgnoreWalls || !world.TryGetComponent<Transform3DComponent>(entity, out var transform)) continue;
                var pushed = nav.PushOut(transform.Position, body.Radius);
                if (pushed == transform.Position) continue;
                transform.Position = pushed;
                world.AddComponent(entity, transform);
            }
        }

        /// <summary>Collects the active blockers into the navigation now (tests and world builders call this directly).</summary>
        public static GroundNavigation Rebuild(World world, Vector2 boundsMin, Vector2 boundsMax, List<GroundBox> scratch = null)
        {
            scratch ??= new List<GroundBox>();
            scratch.Clear();
            foreach (var entity in world.Query<GroundBlockerComponent>())
            {
                var b = world.GetComponent<GroundBlockerComponent>(entity);
                if (b.Active) scratch.Add(new GroundBox(b.Center, b.Half));
            }
            var nav = GroundNavigation.For(world);
            // Uneven ground: cliffs and deep water block like walls (routes go round them, ramps connect levels).
            var terrain = ECS_Base.Mechanics.Terrain3D.Data.TerrainGround.For(world);
            if (terrain != null)
                nav.SetWalkability(terrain.Origin, terrain.CellSize, terrain.Columns, terrain.Rows, terrain.IsCellWalkable, terrain.Version);
            nav.SetLayout(scratch, boundsMin, boundsMax);
            return nav;
        }
    }
}
