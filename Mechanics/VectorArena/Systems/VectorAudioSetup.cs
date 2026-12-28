using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Audio.UiSounds;
using ECS_Base.Mechanics.VectorArena.Data;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// Round 1 audio wiring (2026-12-27), once per process: the 9 new tracks render lazily (the music system keeps a
    /// startup track playing until they land), the jingles and UI sounds pre-render on worker threads. Skipped while
    /// <see cref="AudioOutput.Silent"/> (autoplay, tests): nothing is heard there, so nothing is rendered.
    /// </summary>
    public static class VectorAudioSetup
    {
        private static bool _done;

        public static void Ensure()
        {
            if (_done || AudioOutput.Silent) return;
            _done = true;
            var player = ArenaMusicSystem.Player;
            player.AddLazy(VectorMusicTracks.Extra);
            player.AddLazy(VectorMusicTracks.Sectors); // vr2 sector tracks
            player.AddLazy(VectorMusicTracks.Finale); // vr2-finale: THE LAST WAVE
            ArenaMusicSystem.Readiness = player.HasTrack;
            ArenaMusicSystem.Prefetch = player.Prefetch;
            var jingles = new JinglePlayer(VectorMusicTracks.Jingles, VectorMusicTracks.JingleBaseKey);
            VectorAudioService.UseJingles(jingles);
            _ = jingles.PrepareAsync();
            var ui = new UiSoundSet(VectorMusicTracks.UiSoundDefinitions);
            VectorAudioService.UseUiSounds(ui);
            _ = ui.PrepareAsync();
        }
    }
}
