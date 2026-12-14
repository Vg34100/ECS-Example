using System;
using System.Linq;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Combat.Systems;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Components
{
    /// <summary>PRISM: a weapon blast (PULSE, a MINE LAYER mine) whose fan out of any ally inside it is still to come.</summary>
    public struct ArenaPrismBlastComponent { }

    /// <summary>PRISM: a beam already looked at for allies in its path.</summary>
    public struct ArenaPrismCheckedComponent { }
}

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// PRISM's rule, REFRACTION (2026-12-13): rewritten allies are lenses. A shot of yours that crosses one splits into a
    /// fan of 3 (the shot itself in the middle), each at 50% of the shot's un-cut damage, keeping the weapon's modifiers;
    /// fan shots never split again. PRISM's own weapon damage is cut to 80%. Generic half: Combat
    /// <see cref="ProjectileRefractionSystem"/> / <see cref="Refraction"/>; numbers: <see cref="ArenaShipTuning"/> Prism*.
    /// Beams (RAY GUN, LANCE) fan out of every ally they cross and blasts (PULSE, MINE LAYER) out of every ally they cover,
    /// so it works with every weapon.
    /// </summary>
    public static class ArenaPrism
    {
        /// <summary>Shots that went through a lens are drawn in this tint.</summary>
        public static readonly Color ShotTint = new Color(212, 184, 255);

        public static bool IsOn(World world) => ArenaShips.Is(world, ArenaShip.Prism);

        /// <summary>The PRISM cut on its own weapon damage (1 for every other ship and for anything that is not the player).</summary>
        public static float DirectDamageScale(World world, Entity owner) =>
            owner != null && world.HasComponent<PlayerComponent>(owner) && IsOn(world) ? ArenaShipTuning.PrismDirectDamage : 1f;

        public static bool IsSuspended(World world) => ArenaHooks.IsSuspended(world);

        /// <summary>The lens a rewritten ally carries on the PRISM.</summary>
        public static ProjectileRefractorComponent Lens(World world, Entity ally)
        {
            float body = world.TryGetComponent<ColliderComponent>(ally, out var collider) ? Math.Max(collider.Bounds.Width, collider.Bounds.Height) * .5f : 12f;
            return new ProjectileRefractorComponent(ArenaShipTuning.PrismSplitCount, ArenaShipTuning.PrismSplitAngle, ArenaShipTuning.PrismLensMultiplier,
                ProjectileComponent.ProjectileOwner.Player, body + ArenaShipTuning.PrismLensPad);
        }

        /// <summary>Every rewritten ally is a lens while the PRISM flies, and none otherwise (the sandbox can swap ships).</summary>
        public static void SyncLenses(World world)
        {
            bool on = IsOn(world);
            foreach (var ally in world.Query<ArenaRewrittenComponent>().ToList())
            {
                bool has = world.HasComponent<ProjectileRefractorComponent>(ally);
                if (on && !has) world.AddComponent(ally, Lens(world, ally));
                else if (!on && has) world.RemoveComponent<ProjectileRefractorComponent>(ally);
            }
        }

        /// <summary>
        /// Spawns one side shot of a fan: a copy of the shot that crossed (speed, size, pierces, what it already hit, its
        /// modifiers; not an orbit), or, from a beam or blast, a plain bolt.
        /// </summary>
        public static Entity SpawnSide(World world, RefractionSpawn spawn)
        {
            var parent = spawn.Parent;
            float speed = ArenaShipTuning.PrismBeamShotSpeed, life = ArenaShipTuning.PrismBeamShotLifetime;
            int pierces = 0, size = 6;
            if (parent != null)
            {
                if (world.TryGetComponent<VelocityComponent>(parent, out var velocity) && velocity.Value.Length() >= 60f) speed = velocity.Value.Length();
                if (world.TryGetComponent<ArenaProjectileComponent>(parent, out var arena))
                {
                    life = MathHelper.Clamp(arena.Lifetime, .35f, 1.4f);
                    pierces = arena.RemainingPierces;
                }
                if (world.TryGetComponent<ColliderComponent>(parent, out var collider)) size = collider.Bounds.Width;
            }
            var shot = ArenaWorld.SpawnProjectile(world, spawn.Origin, spawn.Direction, true, ShotTint, spawn.Damage, speed, pierces, life);
            if (shot == null) return null;
            if (size != 6) ArenaShotUpgrades.Resize(world, shot, size);
            if (parent != null)
            {
                Refraction.CopyShotModifiers(world, parent, shot);
                if (world.TryGetComponent<ArenaProjectileComponent>(parent, out var source) && source.HitEntityIds != null &&
                    world.TryGetComponent<ArenaProjectileComponent>(shot, out var copy))
                    copy.HitEntityIds.UnionWith(source.HitEntityIds);
            }
            return shot;
        }

        /// <summary>The shot that crossed carries on as the middle one: Vector's own damage copy follows the shared one.</summary>
        public static void ScaleParent(World world, Entity projectile, float multiplier)
        {
            if (!world.TryGetComponent<ArenaProjectileComponent>(projectile, out var arena)) return;
            arena.Damage *= multiplier;
            world.AddComponent(projectile, arena);
        }

        /// <summary>A short prism flash at the ally, pointing along the fan.</summary>
        public static void OnRefracted(World world, RefractionEvent refraction)
        {
            float radius = refraction.Refractor != null && world.TryGetComponent<ProjectileRefractorComponent>(refraction.Refractor, out var lens)
                ? Refraction.RadiusOf(world, refraction.Refractor, lens) : 14f;
            Console.WriteLine($"[prism] split x{refraction.Count} through ally #{refraction.Refractor?.Id} ({(refraction.Parent != null ? "shot" : "beam/blast")}, {refraction.Damage:0.##} each)");
            var flash = world.CreateEntity();
            world.AddComponent(flash, new ArenaRewriteBurstComponent
            {
                Center = refraction.Position, Radius = radius, Duration = ArenaShipTuning.PrismFlashSeconds, Tint = ShotTint,
                Glyph = ArenaGlyphType.Triangle, Prism = true, Rotation = MathF.Atan2(refraction.Direction.Y, refraction.Direction.X),
            });
        }

        /// <summary>Beams fired this frame: a fan out of every ally in the beam's path (the beam itself goes on through).</summary>
        public static void RefractBeams(World world)
        {
            foreach (var beam in world.Query<ArenaRayComponent, PositionComponent>().ToList())
            {
                if (world.HasComponent<ArenaPrismCheckedComponent>(beam)) continue;
                world.AddComponent(beam, new ArenaPrismCheckedComponent());
                var ray = world.GetComponent<ArenaRayComponent>(beam);
                if (ray.HasHit) continue;
                float halfWidth = world.TryGetComponent<LineDamageComponent>(beam, out var line) ? line.HalfWidth : 14f;
                Vector2 start = world.GetComponent<PositionComponent>(beam).Value;
                foreach (var lens in Refraction.AlongLine(world, start, ray.Direction, ray.Range, halfWidth, ProjectileComponent.ProjectileOwner.Player))
                    Refraction.Emit(world, lens, ray.Direction, ray.Damage, SpawnSide, OnRefracted);
            }
        }

        /// <summary>Weapon blasts going off this frame: a fan out of every ally they cover, pointing away from the blast.</summary>
        public static void RefractBlasts(World world)
        {
            foreach (var blast in world.Query<ArenaPrismBlastComponent, AreaDamageComponent, PositionComponent>().ToList())
            {
                var area = world.GetComponent<AreaDamageComponent>(blast);
                if (area.HasApplied || area.Delay > 0f) continue;
                world.RemoveComponent<ArenaPrismBlastComponent>(blast);
                Vector2 center = world.GetComponent<PositionComponent>(blast).Value;
                foreach (var lens in Refraction.InsideBlast(world, center, area.Radius, ProjectileComponent.ProjectileOwner.Player))
                {
                    Vector2 away = ArenaWorld.GetCenter(world, lens, world.GetComponent<PositionComponent>(lens).Value) - center;
                    if (away.LengthSquared() < 1f) away = Vector2.UnitY * -1f;
                    Refraction.Emit(world, lens, away, area.Damage, SpawnSide, OnRefracted);
                }
            }
        }

        /// <summary>Rewritten allies alive now (not the free pieces riding along with a Divider piece).</summary>
        public static int LivingAllies(World world)
        {
            int count = 0;
            foreach (var ally in world.Query<ArenaRewrittenComponent>())
            {
                if (world.TryGetComponent<Conversion.Components.ConvertedComponent>(ally, out var converted) && converted.Free) continue;
                if (world.TryGetComponent<StatsComponent>(ally, out var stats) && (stats.IsDead || stats.Health <= 0f)) continue;
                count++;
            }
            return count;
        }
    }

    /// <summary>
    /// PRISM per frame, before the beams and blasts resolve (ArenaRaySystem, AreaAttackSystem): lenses on allies, fans out
    /// of beams and blasts. Projectiles are refracted by the shared ProjectileRefractionSystem, just before CombatSystem.
    /// </summary>
    public class ArenaPrismSystem
    {
        public void Update(World world, float deltaTime)
        {
            ArenaPrism.SyncLenses(world);
            if (ArenaPrism.IsSuspended(world)) return;
            ArenaPrism.RefractBeams(world);
            ArenaPrism.RefractBlasts(world);
        }
    }
}
