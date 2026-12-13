using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Echoes.Components;
using ECS_Base.Mechanics.Echoes.Systems;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// ECHOES, per frame: the player gets the generic recorder / spawner / charge components while ECHOES is on (the
    /// ECHO ship) and loses them (and its echoes) otherwise; EARNED is tracked here (kills charge, hits shatter). Runs
    /// before the weapons (they report shots to the recorder).
    /// </summary>
    public class ArenaHookSystem
    {
        public void Update(World world, float deltaTime)
        {
            Sync(world);
            if (!ArenaHooks.IsSuspended(world))
                foreach (var player in world.Query<PlayerComponent, EchoChargeComponent>().ToList()) ArenaHooks.TrackEarned(world, player);
        }

        /// <summary>Gives the player the ECHOES components when it is on and takes them away when it is not.</summary>
        internal static void Sync(World world)
        {
            bool echoes = ArenaHooks.IsEchoesOn(world);
            foreach (var player in world.Query<PlayerComponent>().ToList())
            {
                bool hasRecorder = world.HasComponent<MotionRecorderComponent>(player);
                if (echoes)
                {
                    if (!hasRecorder || !world.HasComponent<EchoSpawnerComponent>(player))
                    {
                        var spawner = ArenaHooks.EarnedSpawner();
                        world.AddComponent(player, MotionRecorderComponent.Create(ArenaHookTuning.EchoSampleInterval, spawner.ReplayLength));
                        world.AddComponent(player, spawner);
                    }
                    if (!world.HasComponent<EchoChargeComponent>(player)) world.AddComponent(player, new EchoChargeComponent(ArenaHookTuning.EarnedKillsNeeded));
                }
                else if (hasRecorder)
                {
                    world.RemoveComponent<MotionRecorderComponent>(player);
                    world.RemoveComponent<EchoSpawnerComponent>(player);
                    world.RemoveComponent<EchoChargeComponent>(player);
                    world.RemoveComponent<ArenaEchoWatchComponent>(player);
                    EchoSystem.ClearEchoes(world, player.Id);
                }
            }
        }
    }
}
