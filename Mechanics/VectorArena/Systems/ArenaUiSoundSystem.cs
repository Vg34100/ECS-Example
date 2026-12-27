using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Core;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// Round 1 (2026-12-27): plays the frame's menu sound once (the most important request wins, see
    /// <see cref="ECS_Base.Mechanics.Audio.UiSounds.UiSoundBus"/>). Runs every frame, paused or not, after the menu systems.
    /// </summary>
    public class ArenaUiSoundSystem : IAlwaysUpdateSystem, IRealtimeSystem
    {
        public void Update(World world, float deltaTime) => VectorAudioService.FlushUiSounds();
    }
}
