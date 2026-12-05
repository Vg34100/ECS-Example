using System;
using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;

namespace ECS_Base.Mechanics.Combat.Systems
{
    /// <summary>Marks a <see cref="ProjectileSpawnRequestComponent"/> whose speed was already scaled.</summary>
    public struct ProjectileRequestScaledComponent { }

    /// <summary>
    /// Scales the speed of pending projectile requests fired by one faction (a difficulty rule like "enemy shots are faster").
    /// Each request is scaled once. Run it just before the prototype's request adapter.
    /// </summary>
    public class ProjectileRequestSpeedScaleSystem
    {
        private readonly Faction _owner;
        private readonly Func<World, float> _scale;

        public ProjectileRequestSpeedScaleSystem(Faction owner, Func<World, float> scale)
        {
            _owner = owner;
            _scale = scale;
        }

        public void Update(World world) => Apply(world, _owner, _scale?.Invoke(world) ?? 1f);

        public static void Apply(World world, Faction owner, float scale)
        {
            if (MathF.Abs(scale - 1f) < .0001f) return;
            foreach (var entity in world.Query<ProjectileSpawnRequestComponent>().ToList())
            {
                if (world.HasComponent<ProjectileRequestScaledComponent>(entity)) continue;
                var request = world.GetComponent<ProjectileSpawnRequestComponent>(entity);
                if (request.OwnerFaction != owner) continue;
                request.Speed *= scale;
                world.AddComponent(entity, request);
                world.AddComponent(entity, new ProjectileRequestScaledComponent());
            }
        }
    }
}
