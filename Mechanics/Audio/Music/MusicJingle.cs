using System;

namespace ECS_Base.Mechanics.Audio.Music
{
    /// <summary>
    /// A short musical phrase (fanfare, stinger, jingle) written as data: <see cref="Build"/> writes it as a small
    /// <see cref="MusicTrack"/> in any key, so the game can play it in the key of the music that is running.
    /// Rendered by <see cref="MusicJingleRenderer"/>, played by <see cref="JinglePlayer"/> (2026-12-27).
    /// </summary>
    public sealed class MusicJingle
    {
        public string Name;
        /// <summary>Writes the phrase in the given key. <see cref="MusicTrack.Bars"/> = the phrase length (the renderer adds the tail).</summary>
        public Func<MusicKey, MusicTrack> Build;
        /// <summary>Playback gain on top of the render's peak normalization.</summary>
        public float Gain = 1f;
        /// <summary>Music level while the jingle plays (1 = no duck, 0 = music silent).</summary>
        public float Duck = .4f;
        /// <summary>A jingle can interrupt one of equal or lower priority; a higher one keeps playing and this one is dropped.</summary>
        public int Priority;
        /// <summary>Seconds of ring-out rendered after the last bar (releases, delay and reverb tails).</summary>
        public float TailSeconds = 1.2f;
    }

    /// <summary>A jingle rendered in one key: stereo interleaved floats in [-1, 1] at <see cref="MusicTrack.SampleRate"/>.</summary>
    public sealed class RenderedJingle
    {
        public string Name { get; }
        public MusicKey Key { get; }
        public float[] Samples { get; }
        public int Frames => Samples.Length / 2;
        public double Seconds => Frames / (double)MusicTrack.SampleRate;

        public RenderedJingle(string name, MusicKey key, float[] samples) { Name = name; Key = key; Samples = samples; }

        public float Peak()
        {
            float peak = 0f;
            foreach (float x in Samples) peak = Math.Max(peak, Math.Abs(x));
            return peak;
        }
    }

    /// <summary>Renders a <see cref="MusicJingle"/> (or any short one-pass <see cref="MusicTrack"/>) to a trimmed, faded buffer.</summary>
    public static class MusicJingleRenderer
    {
        /// <summary>Tail trim threshold relative to the peak (-60 dB): quieter ring-out is cut (then faded).</summary>
        public const float TrimLevel = 1e-3f;
        /// <summary>Fade at the very end so a cut tail never clicks.</summary>
        public const float EndFadeSeconds = .04f;

        public static RenderedJingle Render(MusicJingle jingle, MusicKey key)
        {
            var track = jingle.Build(key);
            return new RenderedJingle(jingle.Name, key, RenderOnce(track, jingle.TailSeconds));
        }

        /// <summary>
        /// Renders <paramref name="track"/> once (not as a loop): extra silent bars are added so tails ring out instead of
        /// wrapping onto the start, then the buffer is cut at the last audible frame and faded. All stems at full gain.
        /// </summary>
        public static float[] RenderOnce(MusicTrack track, float tailSeconds)
        {
            int phraseBars = Math.Max(1, track.Bars);
            double barSeconds = 60.0 / track.Bpm * track.BeatsPerBar;
            int tailBars = Math.Max(1, (int)Math.Ceiling(Math.Max(0f, tailSeconds) / barSeconds)) + 1;
            track.Bars = phraseBars + tailBars;
            var rendered = MusicRenderer.Render(track);
            int frames = rendered.LoopFrames;
            var mix = new float[frames * 2];
            foreach (var stem in rendered.StemSamples)
                for (int i = 0; i < frames * 2; i++) mix[i] += stem[i] / 32767f;
            // Cut at the last audible frame (a phrase may end long before its last bar does).
            float peak = 0f;
            foreach (float x in mix) peak = Math.Max(peak, Math.Abs(x));
            float trim = TrimLevel * Math.Max(peak, 1e-6f);
            int length = frames;
            while (length > 1 && Math.Abs(mix[(length - 1) * 2]) < trim && Math.Abs(mix[(length - 1) * 2 + 1]) < trim) length--;
            int fade = Math.Min(length, (int)(EndFadeSeconds * MusicTrack.SampleRate));
            for (int i = 0; i < fade; i++)
            {
                float g = i / (float)fade;
                int f = length - 1 - i;
                mix[f * 2] *= g; mix[f * 2 + 1] *= g;
            }
            var output = new float[length * 2];
            Array.Copy(mix, output, output.Length);
            return output;
        }
    }
}
