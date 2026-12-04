using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.VectorArena.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>Vector's side of the shared ProjectileReflectSystem (Reflective Coil): when, which shots, and how a shot changes sides.</summary>
    public static class ArenaReflection
    {
        public static bool IsDashing(World world, Entity reflector) =>
            world.TryGetComponent<ArenaDashComponent>(reflector, out var dash) && dash.IsDashing;

        public static IEnumerable<Entity> HostileShots(World world, Entity reflector) =>
            world.Query<ArenaProjectileComponent>().Where(e => !world.GetComponent<ArenaProjectileComponent>(e).IsPlayerOwned);

        /// <summary>The shot becomes the player's: it hurts enemies now (at least the player's base damage) and lives a little longer.</summary>
        public static void TurnAround(World world, Entity shot, Entity reflector, Vector2 direction)
        {
            var projectile = world.GetComponent<ArenaProjectileComponent>(shot);
            projectile.IsPlayerOwned = true;
            projectile.Direction = direction;
            projectile.Damage = System.Math.Max(projectile.Damage, 2f);
            projectile.Lifetime = System.Math.Max(projectile.Lifetime, 1.2f);
            projectile.HitEntityIds?.Clear();
            world.AddComponent(shot, projectile);
            world.AddComponent(shot, new ProjectileComponent(projectile.Damage, projectile.Lifetime, direction * 300f, ProjectileComponent.ProjectileOwner.Player));
            VectorAudioService.PlayUi();
        }
    }
}
