using System;
using ECS_Base.Mechanics.Audio.Components;
using ECS_Base.Mechanics.Audio.Music;
using ECS_Base.Mechanics.Core;

namespace ECS_Base.Mechanics.Audio.Systems
{
    /// <summary>
    /// Drives a <see cref="ProceduralMusicPlayer"/> from the world's <see cref="MusicCueComponent"/>: switches track
    /// (the player crossfades), forwards intensity, and applies volume x duck with a short smoothing.
    /// Realtime and always-updating, so hit stops, pauses and the editor don't freeze the stream.
    /// </summary>
    public class ProceduralMusicSystem : IRealtimeSystem, IAlwaysUpdateSystem
    {
        private readonly ProceduralMusicPlayer _player;
        private readonly Func<float> _volume;
        private float _duck = 1f;

        /// <param name="volume">Effective music volume 0..1 (master x music, 0 when muted).</param>
        public ProceduralMusicSystem(ProceduralMusicPlayer player, Func<float> volume)
        {
            _player = player;
            _volume = volume;
        }

        public float CurrentDuck => _duck;

        public void Update(World world, float deltaTime)
        {
            if (_player == null) return;
            var cue = new MusicCueComponent(null, 0f, 1f);
            foreach (var entity in world.Query<MusicCueComponent>()) { cue = world.GetComponent<MusicCueComponent>(entity); break; }
            _player.Play(cue.Track);
            _player.SetIntensity(cue.Intensity);
            _duck = SmoothDuck(_duck, Math.Clamp(cue.Duck, 0f, 1f), deltaTime);
            _player.Update(Math.Clamp(_volume() * _duck, 0f, 1f));
        }

        /// <summary>Moves the duck level toward its target at 2 units per second.</summary>
        public static float SmoothDuck(float current, float target, float deltaTime)
        {
            float step = 2f * Math.Max(0f, deltaTime);
            return current < target ? Math.Min(target, current + step) : Math.Max(target, current - step);
        }
    }
}
