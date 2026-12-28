using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.VectorArena.Components;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// Vector's tuning for hit weight. The mechanisms are shared (Core HitStop, Camera shake);
    /// this only decides how hard each event lands.
    /// </summary>
    public static class ArenaImpactFeedback
    {
        // Kills: a tiny freeze, rate-limited so kill streams don't stutter.
        public const float KillStop = .04f, KillStopGap = .16f, KillTrauma = .34f;
        public const float BossKillStop = .14f, BossKillTrauma = .8f;
        // Player hit: longer freeze, harder shake, red screen edge (drawn by ArenaVisualSystem from the hurt component).
        public const float HurtStop = .09f, HurtTrauma = .45f;

        public static void PlayerHurt(World world, Entity player, Vector2 direction)
        {
            world.AddComponent(player, new ArenaHurtFeedbackComponent(direction));
            HitStop.Trigger(world, HurtStop);
            Shake(world, HurtTrauma);
            ECS_Base.Mechanics.Input.Rumble.Rumble.Request(world, ECS_Base.Mechanics.VectorArena.Data.ArenaJuiceTuning.HitTaken);
            VectorAudioService.PlayThunk();
        }

        // Critical hit: a smaller, rate-limited freeze and a light shake nudge on top of the normal hit.
        public const float CritStop = .03f, CritStopGap = .2f, CritTrauma = .14f;
        /// <summary>Gold-white, distinct from the white player shots and the red/pink enemy palette.</summary>
        public static readonly Color CritColor = new Color(255, 226, 120);

        /// <summary>Spark at the hit point plus the crit freeze, nudge and ping. The spark is a marker entity the presentation draws.</summary>
        public static Entity CriticalHit(World world, Vector2 position, Vector2 direction, bool playSound = true)
        {
            var spark = world.CreateEntity();
            world.AddComponent(spark, new PositionComponent(position.X, position.Y));
            world.AddComponent(spark, new ArenaCritSparkComponent(direction));
            HitStop.Trigger(world, CritStop, CritStopGap);
            Shake(world, CritTrauma);
            if (playSound) VectorAudioService.PlayCrit();
            return spark;
        }

        public static void EnemyKilled(World world, bool isBoss)
        {
            if (isBoss)
            {
                HitStop.Trigger(world, BossKillStop);
                Shake(world, BossKillTrauma);
                VectorAudioService.PlayThunk();
                return;
            }
            HitStop.Trigger(world, KillStop, KillStopGap);
            Shake(world, KillTrauma);
        }

        /// <summary>
        /// vr3-bossfeel: a player shot damaged a boss (or one of its parts): a short burst at the impact point in the boss's
        /// color and a quiet grouped tick. The body's own hit flash comes from DamageFlashOnHit (contrast-checked when drawn).
        /// </summary>
        public static Entity BossHit(World world, Vector2 targetCenter, Vector2 direction, float targetRadius, Color color, bool playSound = true)
        {
            var cue = Cue(world, targetCenter, direction, targetRadius, new ArenaHitCueComponent(direction, color, Data.ArenaHitFeedbackTuning.HitCueSeconds, false));
            if (playSound) VectorAudioService.PlayBossHit();
            return cue;
        }

        /// <summary>vr3-bossfeel: a player shot did no damage (shielded, invulnerable phase, a decoy): a gray glance and a dull tick.</summary>
        public static Entity Blocked(World world, Vector2 targetCenter, Vector2 direction, float targetRadius, bool playSound = true)
        {
            var cue = Cue(world, targetCenter, direction, targetRadius, new ArenaHitCueComponent(direction, Data.ArenaHitFeedbackTuning.BlockedColor, Data.ArenaHitFeedbackTuning.BlockedCueSeconds, true));
            if (playSound) VectorAudioService.PlayBlocked();
            return cue;
        }

        private static Entity Cue(World world, Vector2 targetCenter, Vector2 direction, float targetRadius, ArenaHitCueComponent cue)
        {
            // On the body's edge facing the shot (the event only knows the target's center).
            Vector2 at = direction.LengthSquared() > .0001f ? targetCenter - Vector2.Normalize(direction) * targetRadius * .8f : targetCenter;
            var entity = world.CreateEntity();
            world.AddComponent(entity, new PositionComponent(at.X, at.Y));
            world.AddComponent(entity, cue);
            return entity;
        }

        /// <summary>Camera shake. Its strength follows Settings > SCREEN SHAKE through the camera's own scale
        /// (CameraShakeScaleComponent, set in ArenaMetaSystem.ApplySettings); FLASHES no longer touches it.</summary>
        public static void Shake(World world, float trauma) => CameraShakeSystem.TriggerShake(world, trauma);

        public static bool ReducedFlashing(World world)
        {
            foreach (var entity in world.Query<ArenaMetaProgressionComponent>())
                return world.GetComponent<ArenaMetaProgressionComponent>(entity).ReducedFlashing;
            return false;
        }
    }
}
