using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Noise.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Noise.Systems
{
    /// <summary>Ages noise events and removes the faded ones.</summary>
    public class NoiseSystem
    {
        public void Update(World world, float deltaTime) => NoiseEvents.Age(world, deltaTime);
    }

    /// <summary>
    /// Emit and hear sounds (generic "hunt by noise"). A new sound near a live one of the same or smaller reach
    /// refreshes it instead of adding another, so a held drill is one event, not hundreds.
    /// </summary>
    public static class NoiseEvents
    {
        public const float MergeDistance = 10f;

        public static void Emit(World world, Vector2 at, float radius, float lifetime)
        {
            if (radius <= 0f || lifetime <= 0f) return;
            foreach (var e in world.Query<NoiseEventComponent>())
            {
                var n = world.GetComponent<NoiseEventComponent>(e);
                if (Vector2.DistanceSquared(n.Position, at) > MergeDistance * MergeDistance) continue;
                n.Position = at;
                n.Radius = Math.Max(n.Strength > 0f ? n.Radius : 0f, radius);
                n.Age = 0f;
                n.Lifetime = Math.Max(n.Lifetime, lifetime);
                world.AddComponent(e, n);
                return;
            }
            world.AddComponent(world.CreateEntity(), new NoiseEventComponent(at, radius, lifetime));
        }

        public static void Age(World world, float deltaTime)
        {
            if (deltaTime <= 0f) return;
            List<Entity> dead = null;
            foreach (var e in world.Query<NoiseEventComponent>().ToList())
            {
                var n = world.GetComponent<NoiseEventComponent>(e);
                n.Age += deltaTime;
                if (n.Age >= n.Lifetime) (dead ??= new List<Entity>()).Add(e);
                else world.AddComponent(e, n);
            }
            if (dead != null) foreach (var e in dead) world.RemoveEntity(e);
        }

        /// <summary>The loudest sound that reaches <paramref name="listener"/> (strength = fade x how far inside its reach).</summary>
        public static bool TryHear(World world, Vector2 listener, out Vector2 source, out float strength) => TryHear(world, listener, 1f, out source, out strength);

        /// <summary>As <see cref="TryHear(World, Vector2, out Vector2, out float)"/> for a listener with sharper (or duller)
        /// ears: a sound reaches it within its radius x <paramref name="hearing"/>.</summary>
        public static bool TryHear(World world, Vector2 listener, float hearing, out Vector2 source, out float strength)
        {
            source = Vector2.Zero;
            strength = 0f;
            foreach (var e in world.Query<NoiseEventComponent>())
            {
                var n = world.GetComponent<NoiseEventComponent>(e);
                float d = Vector2.Distance(n.Position, listener);
                float reach = n.Radius * hearing;
                if (d > reach) continue;
                float s = n.Strength * (1f - d / Math.Max(1f, reach) * 0.5f);
                if (s <= strength) continue;
                strength = s;
                source = n.Position;
            }
            return strength > 0f;
        }
    }
}
