using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.SideScroller.Systems
{
    /// <summary>Shared helpers for side-scroller systems.</summary>
    public static class SideScrollerWorld
    {
        public static TileCollisionMap Map(World world)
        {
            foreach (var entity in world.Query<SideScrollerLevelComponent>())
                return world.GetComponent<SideScrollerLevelComponent>(entity).Map;
            return null;
        }

        /// <summary>Keeps a <see cref="PositionComponent"/> (used by shared systems: lights, checkpoints) on the body's top-left.</summary>
        public static void SyncPosition(World world, Entity entity, in SideScrollerBodyComponent body)
        {
            if (world.HasComponent<PositionComponent>(entity))
                world.AddComponent(entity, new PositionComponent { Value = new Vector2(body.Pixel.X, body.Pixel.Y) });
        }
    }

    /// <summary>
    /// Moves every <see cref="MovingSolidComponent"/>, carries the bodies standing on it, and refills the map's
    /// <see cref="TileCollisionMap.Solids"/> list. Run it before <see cref="SideScrollerMotionSystem"/>.
    /// </summary>
    public sealed class MovingSolidSystem
    {
        private readonly Func<World, bool> _isSuspended;
        private readonly List<(Entity entity, SideScrollerBodyComponent body)> _bodies = new();

        public MovingSolidSystem(Func<World, bool> isSuspended = null) { _isSuspended = isSuspended; }

        public void Update(World world, float deltaTime)
        {
            var map = SideScrollerWorld.Map(world);
            if (map == null) return;
            bool suspended = (_isSuspended?.Invoke(world) ?? false) || deltaTime <= 0f;

            _bodies.Clear();
            foreach (var e in world.Query<SideScrollerBodyComponent>())
                _bodies.Add((e, world.GetComponent<SideScrollerBodyComponent>(e)));

            map.Solids.Clear();
            foreach (var entity in world.Query<MovingSolidComponent>().ToList())
            {
                var solid = world.GetComponent<MovingSolidComponent>(entity);
                if (!suspended && solid.Active)
                {
                    var before = solid.Bounds;
                    solid.Time += deltaTime;
                    var target = solid.PositionAt(solid.Time);
                    var next = new Point((int)MathF.Round(target.X), (int)MathF.Round(target.Y));
                    solid.LastDelta = new Point(next.X - solid.Pixel.X, next.Y - solid.Pixel.Y);
                    solid.Pixel = next;
                    if (solid.LastDelta != Point.Zero) Carry(world, map, before, solid.LastDelta);
                }
                else solid.LastDelta = Point.Zero;
                world.AddComponent(entity, solid);
            }
            foreach (var entity in world.Query<MovingSolidComponent>())
            {
                var solid = world.GetComponent<MovingSolidComponent>(entity);
                map.Solids.Add(new SolidRect(solid.Bounds, solid.OneWay));
            }
        }

        /// <summary>Bodies whose feet rest on the top of <paramref name="before"/> move with it.</summary>
        private void Carry(World world, TileCollisionMap map, Rectangle before, Point delta)
        {
            for (int i = 0; i < _bodies.Count; i++)
            {
                var (entity, body) = _bodies[i];
                if (body.Velocity.Y < 0f) continue;
                bool onTop = body.Bottom == before.Top && body.Pixel.X + body.Box.Width > before.Left && body.Pixel.X < before.Right;
                if (!onTop) continue;
                SideScrollerMotion.Push(ref body, delta, map);
                body.Grounded = true;
                _bodies[i] = (entity, body);
                world.AddComponent(entity, body);
                SideScrollerWorld.SyncPosition(world, entity, body);
            }
        }
    }

    /// <summary>Adds the acceleration of every active <see cref="ForceZoneComponent"/> to the bodies inside it.</summary>
    public sealed class ForceZoneSystem
    {
        private readonly Func<World, bool> _isSuspended;
        public ForceZoneSystem(Func<World, bool> isSuspended = null) { _isSuspended = isSuspended; }

        public void Update(World world, float deltaTime)
        {
            if ((_isSuspended?.Invoke(world) ?? false) || deltaTime <= 0f) return;
            var zones = world.Query<ForceZoneComponent>().ToList();
            foreach (var z in zones)
            {
                var zone = world.GetComponent<ForceZoneComponent>(z);
                zone.Time += deltaTime;
                world.AddComponent(z, zone);
            }
            foreach (var entity in world.Query<SideScrollerBodyComponent>().ToList())
            {
                var body = world.GetComponent<SideScrollerBodyComponent>(entity);
                if (body.GravityScale <= 0f) continue; // flyers ignore wind
                var center = body.Center.ToPoint();
                bool changed = false;
                foreach (var z in zones)
                {
                    var zone = world.GetComponent<ForceZoneComponent>(z);
                    if (!zone.IsOn || !zone.Area.Contains(center)) continue;
                    body.ExternalAcceleration += zone.Acceleration;
                    changed = true;
                }
                if (changed) world.AddComponent(entity, body);
            }
        }
    }

    /// <summary>
    /// Steps every body that has an intent and a tuning on the level's map (<see cref="SideScrollerMotion.Step"/>).
    /// The game fills <see cref="SideScrollerIntentComponent"/> before it (input or AI) and reads
    /// <see cref="SideScrollerBodyComponent.Events"/> after it (sounds, dust, stomps).
    /// </summary>
    public sealed class SideScrollerMotionSystem
    {
        private readonly Func<World, bool> _isSuspended;
        public SideScrollerMotionSystem(Func<World, bool> isSuspended = null) { _isSuspended = isSuspended; }

        public void Update(World world, float deltaTime)
        {
            var map = SideScrollerWorld.Map(world);
            if (map == null || (_isSuspended?.Invoke(world) ?? false) || deltaTime <= 0f) return;
            foreach (var entity in world.Query<SideScrollerBodyComponent, SideScrollerIntentComponent, SideScrollerTuningComponent>().ToList())
            {
                var body = world.GetComponent<SideScrollerBodyComponent>(entity);
                var intent = world.GetComponent<SideScrollerIntentComponent>(entity);
                var tuning = world.GetComponent<SideScrollerTuningComponent>(entity).Tuning;
                SideScrollerMotion.Step(ref body, intent, tuning, map, deltaTime);
                // Pressed flags are one frame only.
                intent.JumpPressed = false;
                world.AddComponent(entity, intent);
                world.AddComponent(entity, body);
                SideScrollerWorld.SyncPosition(world, entity, body);
            }
        }
    }
}
