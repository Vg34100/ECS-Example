using System;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Conversion.Components;
using ECS_Base.Mechanics.SaveLoad;
using ECS_Base.Mechanics.Telemetry.Data;
using ECS_Base.Mechanics.VectorArena.Bosses;
using ECS_Base.Mechanics.VectorArena.Components;

namespace ECS_Base.Mechanics.VectorArena.Telemetry
{
    /// <summary>What dealt a hit, set on the shot/blast/beam when VECTOR creates it (a weapon, an ability, or the enemy that fired).</summary>
    public struct ArenaDamageTagComponent
    {
        public string Tag;
        public ArenaDamageTagComponent(string tag) { Tag = tag; }
    }

    /// <summary>
    /// VECTOR's run log (the generic Telemetry writer): where runs are stored and how a hit's source is named.
    /// Runs go to <c>%LOCALAPPDATA%\VectorArena\runs\</c> once the game calls <see cref="UseGameSave"/> (autoplay writes into its
    /// sandboxed copy); before that (tests) they stay in memory. Local only.
    /// </summary>
    public static class ArenaTelemetry
    {
        /// <summary>Run files kept on disk (older ones are deleted as new runs start).</summary>
        public const int KeepRuns = 200;
        /// <summary>Log format version, written in every run_start.</summary>
        public const int Version = 1;

        public static IRunLogStore Store { get; set; } = new MemoryRunLogStore();

        /// <summary>Returns the settings object to snapshot at run start (null in tests: no save code there).</summary>
        public static Func<object> Settings { get; set; }

        /// <summary>The game's folder: <c>runs\</c> next to the other VECTOR saves.</summary>
        public static void UseGameSave() => Store = new FileRunLogStore(SaveLocation.File("runs"), KeepRuns);

        /// <summary>Marks a freshly made player shot / blast / beam with what made it (e.g. "SingleShot", "Bomb").</summary>
        internal static void Tag(World world, Entity entity, string tag)
        {
            if (entity != null) world.AddComponent(entity, new ArenaDamageTagComponent(tag));
        }

        /// <summary>
        /// Names a shot made from a generic fire request after the nearest body at the muzzle: the enemy role or boss for
        /// hostile shots, "Drone" / "Ally" for friendly ones. Only runs when a shot spawns.
        /// </summary>
        internal static void TagShooter(World world, Entity shot, Microsoft.Xna.Framework.Vector2 muzzle)
        {
            bool friendly = world.TryGetComponent<ArenaProjectileComponent>(shot, out var projectile) && projectile.IsPlayerOwned;
            Entity best = null;
            float bestDistance = ShooterRadius * ShooterRadius;
            foreach (var entity in world.Query<ECS_Base.Mechanics.Movement.Components.PositionComponent>())
            {
                bool candidate = friendly
                    ? world.HasComponent<OwnerAutoFireComponent>(entity) || world.HasComponent<ConvertedComponent>(entity)
                    : world.HasComponent<ArenaEnemyComponent>(entity) && !world.HasComponent<ConvertedComponent>(entity);
                if (!candidate) continue;
                var center = ECS_Base.Mechanics.VectorArena.Systems.ArenaWorld.GetCenter(world, entity, world.GetComponent<ECS_Base.Mechanics.Movement.Components.PositionComponent>(entity).Value);
                float distance = Microsoft.Xna.Framework.Vector2.DistanceSquared(center, muzzle);
                if (distance < bestDistance) { bestDistance = distance; best = entity; }
            }
            string tag = best == null ? (friendly ? "Shot" : "EnemyShot")
                : world.HasComponent<OwnerAutoFireComponent>(best) ? "Drone"
                : world.HasComponent<ConvertedComponent>(best) ? "Ally"
                : SourceName(world, best);
            Tag(world, shot, tag);
        }

        /// <summary>How far from the muzzle a shooter may be (bosses fire from their edge).</summary>
        private const float ShooterRadius = 90f;

        /// <summary>
        /// Name of a hit's source for the log: a tag if it has one, the enemy role or boss, else a generic kind
        /// ("Shot", "Blast", "Beam", "Ally", "Hazard"). Null source = "Unknown".
        /// </summary>
        internal static string SourceName(World world, Entity source)
        {
            if (source == null) return "Unknown";
            if (world.TryGetComponent<ArenaDamageTagComponent>(source, out var tag) && !string.IsNullOrEmpty(tag.Tag)) return tag.Tag;
            if (world.TryGetComponent<ArenaBossComponent>(source, out var boss)) return "Boss:" + boss.Kind;
            if (world.HasComponent<ConvertedComponent>(source)) return "Ally";
            if (world.TryGetComponent<ArenaEnemyComponent>(source, out var enemy)) return enemy.Role.ToString();
            // Beams and hazards point back at their caster.
            if (world.TryGetComponent<ArenaAttachedSourceComponent>(source, out var attached) && world.TryGetEntity(attached.SourceId, out var caster) && caster != source)
                return SourceName(world, caster);
            if (world.TryGetComponent<ArenaProjectileComponent>(source, out var shot)) return shot.IsPlayerOwned ? "Shot" : "EnemyShot";
            if (world.HasComponent<AreaDamageComponent>(source)) return "Blast";
            if (world.HasComponent<LineDamageComponent>(source)) return "Beam";
            return "Hazard";
        }
    }
}
