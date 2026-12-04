using System.Linq;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.VectorArena.Components;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// Turns the shared <see cref="ProjectileHitEventComponent"/>s flagged <c>IsCritical</c> into Vector's crit feedback
    /// (spark, small hit-stop, shake nudge, ping) and ages the sparks. Runs after CombatSystem; consumes every hit event.
    /// </summary>
    public class ArenaCritFeedbackSystem
    {
        /// <summary>Minimum real time between crit pings, so a spread of crits is one sound, not a buzz.</summary>
        public const float SoundGap = .07f;
        private float _sinceSound = SoundGap;

        public void Update(World world, float deltaTime)
        {
            _sinceSound += deltaTime;
            foreach (var entity in world.Query<ProjectileHitEventComponent>().ToList())
            {
                var hit = world.GetComponent<ProjectileHitEventComponent>(entity);
                world.RemoveEntity(entity);
                if (!hit.IsCritical) continue;
                bool playSound = _sinceSound >= SoundGap;
                if (playSound) _sinceSound = 0f;
                ArenaImpactFeedback.CriticalHit(world, hit.Position, hit.Direction, playSound);
            }
            foreach (var entity in world.Query<ArenaCritSparkComponent>().ToList())
            {
                var spark = world.GetComponent<ArenaCritSparkComponent>(entity);
                spark.Lifetime -= deltaTime;
                if (spark.Lifetime <= 0f) world.RemoveEntity(entity); else world.AddComponent(entity, spark);
            }
        }
    }
}
