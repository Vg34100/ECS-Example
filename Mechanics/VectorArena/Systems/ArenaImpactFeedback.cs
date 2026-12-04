using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Core;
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
            VectorAudioService.PlayThunk();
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

        /// <summary>Reduced Flashing also calms the camera: shakes land at a third of their strength.</summary>
        public const float ReducedShakeScale = .35f;

        public static void Shake(World world, float trauma) =>
            CameraShakeSystem.TriggerShake(world, ReducedFlashing(world) ? trauma * ReducedShakeScale : trauma);

        public static bool ReducedFlashing(World world)
        {
            foreach (var entity in world.Query<ArenaMetaProgressionComponent>())
                return world.GetComponent<ArenaMetaProgressionComponent>(entity).ReducedFlashing;
            return false;
        }
    }
}
