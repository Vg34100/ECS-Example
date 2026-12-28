using System.Linq;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.VectorArena.Components;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// Turns the shared <see cref="ProjectileHitEventComponent"/>s flagged <c>IsCritical</c> into Vector's crit feedback
    /// (spark, small hit-stop, shake nudge, ping), boss hits and blocked hits into hit cues (vr3-bossfeel), and ages both.
    /// Runs after CombatSystem; consumes every hit event.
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
                // vr3-bossfeel: every hit says something. No damage (shield, invulnerable phase): a gray glance on any
                // target. Damage on a boss or one of its parts: an impact mark and a tick (plain enemies keep their flash).
                world.TryGetEntity(hit.TargetId, out var target);
                if (hit.Blocked)
                {
                    if (target != null) ArenaImpactFeedback.Blocked(world, hit.Position, hit.Direction, ArenaBossParts.Radius(world, target));
                    continue;
                }
                if (target != null && hit.Damage > 0f && ArenaBossParts.IsBossPart(world, target))
                    ArenaImpactFeedback.BossHit(world, hit.Position, hit.Direction, ArenaBossParts.Radius(world, target), ArenaBossParts.CueColor(world, target));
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
            foreach (var entity in world.Query<ArenaHitCueComponent>().ToList())
            {
                var cue = world.GetComponent<ArenaHitCueComponent>(entity);
                cue.Lifetime -= deltaTime;
                if (cue.Lifetime <= 0f) world.RemoveEntity(entity); else world.AddComponent(entity, cue);
            }
        }
    }
}
